#!/usr/bin/env python3
"""Observe one checked CRuby release's MSpec registrations, without running bodies."""
import argparse
import hashlib
import importlib.util
import json
import os
import platform
import subprocess
import sys
import tarfile
import tempfile
from pathlib import Path, PurePosixPath

sys.dont_write_bytecode = True
ROOT = Path(__file__).resolve().parent
PREFIX = "DOTRUBY_MSPEC_EVENT "
CLEARED = ("RUBYOPT", "RUBYLIB", "GEM_HOME", "GEM_PATH", "BUNDLE_GEMFILE")


class RegistrationError(Exception): pass


def inventory():
    spec = importlib.util.spec_from_file_location("dotruby_inventory", ROOT / "inventory.py")
    module = importlib.util.module_from_spec(spec)
    assert spec.loader
    spec.loader.exec_module(module)
    return module


INVENTORY = inventory()


def digest(path):
    with path.open("rb") as source:
        return hashlib.file_digest(source, "sha256").hexdigest()


def example_id(release, example):
    identity = {"release": release, "owner_file": example["owner_file"],
                "full_description": example["full_description"], "ordinal": example["ordinal"]}
    canonical = json.dumps(identity, ensure_ascii=False, sort_keys=True, separators=(",", ":")).encode("utf-8")
    example["identity"] = identity
    example["id"] = hashlib.sha256(canonical).hexdigest()


def clean_environment(extra=None):
    environment = os.environ.copy()
    for name in CLEARED:
        environment.pop(name, None)
    environment.update(LC_ALL="C", TZ="UTC")
    if extra:
        environment.update(extra)
    return environment


def ruby_facts(ruby):
    program = ("require 'json'; require 'rbconfig'; puts JSON.generate({executable: RbConfig.ruby, "
               "engine: RUBY_ENGINE, version: RUBY_VERSION, patchlevel: RUBY_PATCHLEVEL, "
               "platform: RUBY_PLATFORM, description: RUBY_DESCRIPTION, gem_paths: Gem.path})")
    result = subprocess.run([str(ruby), "-e", program], text=True, capture_output=True, env=clean_environment())
    if result.returncode:
        raise RegistrationError(f"Cannot probe host Ruby {ruby}: {result.stderr.strip()}")
    data = json.loads(result.stdout)
    data.update(requested_executable=str(ruby), host_os=platform.system(), host_arch=platform.machine())
    return data


def owner_path(value):
    path = PurePosixPath(value)
    if not value or "\\" in value or "\x00" in value or path.is_absolute() or ".." in path.parts or not value.endswith("_spec.rb"):
        raise RegistrationError(f"Invalid owner path: {value!r}")
    return path.as_posix()


def events(stdout, owner):
    parsed = []
    for line in stdout.split("\n"):
        if line.startswith(PREFIX):
            try:
                event = json.loads(line[len(PREFIX):])
            except json.JSONDecodeError as error:
                raise RegistrationError(f"{owner}: malformed formatter event: {error}") from error
            if not isinstance(event, dict) or event.get("type") not in {"example", "load_error", "registration_error", "complete"}:
                raise RegistrationError(f"{owner}: unknown formatter event")
            if event.get("owner_file") != owner:
                raise RegistrationError(f"{owner}: formatter event has a different owner")
            parsed.append(event)
    complete_indexes = [index for index, event in enumerate(parsed) if event["type"] == "complete"]
    if complete_indexes and complete_indexes != [len(parsed) - 1]:
        raise RegistrationError(f"{owner}: formatter completion is not terminal")
    return parsed


def normalize_error(text, release_root):
    return text.replace(str(release_root), "$RELEASE_ROOT").strip()


def normalize_error_value(value, release_root):
    if isinstance(value, dict):
        return {key: normalize_error_value(item, release_root) for key, item in value.items()}
    if isinstance(value, list):
        return [normalize_error_value(item, release_root) for item in value]
    return value.replace(str(release_root), "$RELEASE_ROOT") if isinstance(value, str) else value


def run_owner(release_root, ruby, owner):
    command = [str(ruby), str(release_root / "spec/mspec/bin/mspec-run"), "--dry-run", "--format",
               str(ROOT / "mspec_registration_formatter.rb"), str(release_root / "spec/ruby" / owner)]
    try:
        process = subprocess.run(command, cwd=release_root / "spec/ruby", encoding="utf-8", errors="replace", capture_output=True,
                                 timeout=120, env=clean_environment({"DOTRUBY_MSPEC_OWNER": owner,
                                                                      "DOTRUBY_MSPEC_ROOT": str(release_root)}))
    except OSError as error:
        return {"owner_file": owner, "status": "process_error",
                "error": {"phase": "process", "class": type(error).__name__, "message": str(error)}}
    except subprocess.TimeoutExpired:
        return {"owner_file": owner, "status": "process_error",
                "error": {"phase": "process", "class": "TimeoutExpired", "message": "MSpec exceeded 120 seconds"}}
    try:
        received = events(process.stdout, owner)
    except RegistrationError as error:
        return {"owner_file": owner, "status": "process_error",
                "error": {"phase": "protocol", "class": "FormatterProtocolError", "message": str(error)}}
    examples = [event for event in received if event.get("type") == "example"]
    complete = [event for event in received if event.get("type") == "complete"]
    for type_, status in (("load_error", "load_error"), ("registration_error", "registration_error")):
        failures = [event["error"] for event in received if event.get("type") == type_]
        if failures:
            return {"owner_file": owner, "status": status, "observed_examples": examples,
                    "error": normalize_error_value(failures[0], release_root), "exit_code": process.returncode}
    if process.returncode or len(complete) != 1:
        message = normalize_error(process.stderr, release_root)
        if len(complete) != 1:
            message = (message + "\n" if message else "") + f"formatter completion events: {len(complete)}"
        return {"owner_file": owner, "status": "process_error", "observed_examples": examples,
                "error": {"phase": "process", "class": "MSpecProcessError", "exit_code": process.returncode,
                          "stderr": message}}
    expected = complete[0]["registration_counts"]
    if expected != {"runnable_examples": sum(e["body_present"] for e in examples),
                    "pending_examples": sum(not e["body_present"] for e in examples), "errors": 0}:
        return {"owner_file": owner, "status": "process_error", "observed_examples": examples,
                "error": {"phase": "protocol", "class": "FormatterProtocolError", "message": "inconsistent completion counts"}}
    return {"owner_file": owner, "status": "registered", "examples": examples}


def extract(archive, directory):
    try:
        with tarfile.open(archive, "r:gz") as source:
            source.extractall(directory, filter="data")
    except (OSError, EOFError, tarfile.TarError) as error:
        raise RegistrationError(f"Cannot extract verified archive: {error}") from error


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--archives", type=Path, required=True)
    parser.add_argument("--release", required=True)
    parser.add_argument("--ruby", type=Path, required=True, help="Explicit Ruby used to run vendored MSpec")
    parser.add_argument("--group", default="language", help="default.mspec group when --owner is absent")
    parser.add_argument("--owner", action="append", default=[], help="spec/ruby-relative *_spec.rb; repeat for explicit set")
    args = parser.parse_args()
    try:
        args.ruby = args.ruby.resolve(strict=True)
    except OSError as error:
        raise RegistrationError(f"Cannot resolve host Ruby {args.ruby}: {error}") from error
    if not args.ruby.is_file():
        raise RegistrationError(f"Host Ruby is not a file: {args.ruby}")
    host_facts = ruby_facts(args.ruby)
    releases = INVENTORY.read_json(ROOT / "releases.json")
    if args.release not in releases:
        raise RegistrationError(f"Unknown archive version {args.release}")
    archive = args.archives / f"ruby-{args.release}.tar.gz"
    actual = INVENTORY.archive_digest(archive)
    if actual != releases[args.release]:
        raise RegistrationError(f"{args.release}: SHA-256 mismatch for {archive.name}")
    groups, sources = INVENTORY.archive_spec_paths(archive, args.release)
    owners = sorted(owner_path(item) for item in args.owner) if args.owner else sorted(
        source for source in sources if args.group in groups and any(source == root or source.startswith(root + "/") for root in groups[args.group]))
    if args.group not in groups:
        raise RegistrationError(f"{args.release}: default.mspec lacks group {args.group}")
    if not owners:
        raise RegistrationError(f"{args.release}: requested group has no *_spec.rb files")
    if len(owners) != len(set(owners)):
        raise RegistrationError(f"{args.release}: duplicate owner path")
    invalid = [owner for owner in owners if owner not in sources or owner.startswith("optional/capi/")]
    if invalid:
        raise RegistrationError(f"{args.release}: owner is outside the allowed corpus: {invalid[0]}")
    with tempfile.TemporaryDirectory(prefix="dotruby-mspec-") as temporary:
        extract(archive, temporary)
        release_root = Path(temporary) / f"ruby-{args.release}"
        if not (release_root / "spec/mspec/bin/mspec-run").is_file():
            raise RegistrationError(f"{args.release}: archive lacks vendored mspec-run")
        files = [run_owner(release_root, args.ruby, owner) for owner in owners]
        for file in files:
            for example in file.get("examples", file.get("observed_examples", [])):
                example_id(args.release, example)
        examples = [example for file in files if file["status"] == "registered" for example in file["examples"]]
        report = {"schema_version": 1, "mode": "mspec_registration_only", "assertions_executed": False,
                  "coverage_note": "MSpec --dry-run observes CRuby/MSpec registration only; it is not DotRuby runtime coverage.",
                  "registration_status": "complete" if all(file["status"] == "registered" for file in files) else "partial",
                  "host_conditional": True, "archive": {"ruby_version": args.release, "filename": archive.name, "sha256": actual},
                  "host_ruby": host_facts, "environment": {"cleared": list(CLEARED), "locale": "C", "timezone": "UTC"},
                  "mspec": {"runner_source_digest": digest(release_root / "spec/mspec/bin/mspec-run"), "formatter_digest": digest(ROOT / "mspec_registration_formatter.rb")},
                  "requested_owner_files": owners,
                  "registration_counts": {"registered_examples": len(examples), "runnable_examples": sum(e["body_present"] for e in examples), "pending_examples": sum(not e["body_present"] for e in examples)},
                  "files": files}
        print(json.dumps(report, ensure_ascii=False, sort_keys=True, indent=2))
        return 0 if report["registration_status"] == "complete" else 1


if __name__ == "__main__":
    try:
        raise SystemExit(main())
    except (RegistrationError, INVENTORY.InventoryError, OSError, json.JSONDecodeError) as error:
        print(f"error: {error}", file=sys.stderr)
        raise SystemExit(1)
