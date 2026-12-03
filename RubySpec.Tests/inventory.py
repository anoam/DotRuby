#!/usr/bin/env python3
"""Report the pinned RubySpec corpus without importing or executing it."""
import argparse
import hashlib
import json
import re
import sys
import tarfile
from collections import Counter
from pathlib import Path


ROOT = Path(__file__).resolve().parent
DEFAULT_GROUPS = ("command_line", "language", "core", "library", "security")
CAPI_GROUP = "capi"
CAPI_REASON = "C extension API specs require CRuby C extensions, which DotRuby does not support."


class InventoryError(Exception):
    pass


def read_json(path):
    try:
        return json.loads(path.read_text())
    except (OSError, json.JSONDecodeError) as error:
        raise InventoryError(f"Cannot read {path.name}: {error}") from error


def archive_digest(path):
    try:
        with path.open("rb") as stream:
            return hashlib.file_digest(stream, "sha256").hexdigest()
    except OSError as error:
        raise InventoryError(f"Cannot read archive {path}: {error}") from error


def parse_default_mspec(data, version):
    groups = {}
    for name, values in re.findall(r"set\s+:(\w+),\s*\[([^]]*)\]", data):
        groups[name] = re.findall(r"['\"]([^'\"]+)['\"]", values)

    expected = (*DEFAULT_GROUPS, CAPI_GROUP)
    missing = [name for name in expected if name not in groups]
    if missing:
        raise InventoryError(f"{version}: default.mspec lacks group(s): {', '.join(missing)}")
    if groups[CAPI_GROUP] != ["optional/capi"]:
        raise InventoryError(f"{version}: unexpected capi group in default.mspec: {groups[CAPI_GROUP]}")
    return groups


def location(case):
    try:
        path, separator, _ = case["id"].partition(" | ")
    except (AttributeError, KeyError) as error:
        raise InventoryError(f"Invalid case entry: {case!r}") from error
    if not separator or not path:
        raise InventoryError(f"Case has no RubySpec source path: {case!r}")
    return path


def matching_skip(version, case_id, skips):
    return skips.get(f"{version} | {case_id}") or skips.get(case_id)


def verify_skips(cases, skips):
    known = {case["id"] for case in cases} | {f"{case['version']} | {case['id']}" for case in cases}
    for key in skips:
        if key not in known:
            raise InventoryError(f"Skip entry has no generated case: {key}")


def verify_cases(cases, releases, skips, milestones):
    identities = set()
    runner_locations = set()
    for case in cases:
        if not isinstance(case, dict) or not isinstance(case.get("version"), str) or \
                not isinstance(case.get("id"), str) or not isinstance(case.get("line"), int):
            raise InventoryError(f"Invalid case entry: {case!r}")
        version = case["version"]
        if version not in releases:
            raise InventoryError(f"Case refers to unknown release: {version}")
        identity = (version, case["id"])
        if identity in identities:
            raise InventoryError(f"Duplicate generated case: {version} | {case['id']}")
        identities.add(identity)
        runner_location = (version, location(case), case["line"])
        if runner_location in runner_locations:
            raise InventoryError(f"Duplicate xUnit location: {version} | {location(case)}:{case['line']}")
        runner_locations.add(runner_location)

    for key, exclusion in skips.items():
        if not isinstance(exclusion, dict) or not isinstance(exclusion.get("milestone"), str) or \
                not isinstance(exclusion.get("reason"), str) or not exclusion["reason"].strip() or \
                exclusion["milestone"] not in milestones:
            raise InventoryError(f"Invalid milestone or reason for skip entry: {key}")


def archive_spec_paths(archive, version):
    prefix = f"ruby-{version}/spec/ruby/"
    default_name = prefix + "default.mspec"
    try:
        with tarfile.open(archive, "r:gz") as tar:
            members = {member.name: member for member in tar.getmembers() if member.isfile()}
            default = members.get(default_name)
            if default is None:
                raise InventoryError(f"{version}: archive lacks spec/ruby/default.mspec")
            source = tar.extractfile(default)
            if source is None:
                raise InventoryError(f"{version}: cannot read spec/ruby/default.mspec")
            groups = parse_default_mspec(source.read().decode("utf-8"), version)
            specs = sorted(name[len(prefix):] for name in members
                           if name.startswith(prefix) and name.endswith("_spec.rb"))
    except (OSError, EOFError, tarfile.TarError, UnicodeDecodeError) as error:
        raise InventoryError(f"{version}: invalid archive: {error}") from error
    return groups, specs


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--archives", type=Path, required=True,
                        help="Directory containing ruby-VERSION.tar.gz archives")
    args = parser.parse_args()

    releases = read_json(ROOT / "releases.json")
    if not isinstance(releases, dict) or not all(isinstance(version, str) and isinstance(digest, str)
                                                 for version, digest in releases.items()):
        raise InventoryError("releases.json must map versions to SHA-256 digests")
    selection = [line for line in (ROOT / "selection.txt").read_text().splitlines() if line]
    if len(selection) != len(set(selection)):
        raise InventoryError("selection.txt contains duplicate paths")
    cases = read_json(ROOT / "Cases.json")
    skips = read_json(ROOT / "Skips.json")
    milestones = read_json(ROOT / "Milestones.json")
    if not isinstance(cases, list) or not isinstance(skips, dict) or not isinstance(milestones, dict):
        raise InventoryError("Cases.json must be an array; Skips.json and Milestones.json must be objects")
    verify_cases(cases, releases, skips, milestones)
    verify_skips(cases, skips)

    report = {
        "schema_version": 1,
        "coverage_note": (
            "Archive and adapter counts are separate denominators. This report does not execute RubySpec "
            "and does not claim a complete RubySpec pass/fail rate. File counts mirror MSpec's recursive "
            "*_spec.rb glob beneath default.mspec roots."),
        "releases": [],
    }
    for version, expected_digest in releases.items():
        archive = args.archives / f"ruby-{version}.tar.gz"
        if not archive.is_file():
            raise InventoryError(f"{version}: missing archive {archive}")
        actual_digest = archive_digest(archive)
        if actual_digest != expected_digest:
            raise InventoryError(f"{version}: SHA-256 mismatch for {archive.name}")

        groups, archive_specs = archive_spec_paths(archive, version)
        group_paths = {group: tuple(groups[group]) for group in (*DEFAULT_GROUPS, CAPI_GROUP)}
        by_group = {
            group: sorted(path for path in archive_specs if any(path == root or path.startswith(root + "/")
                                                                 for root in roots))
            for group, roots in group_paths.items()
        }
        for group, roots in group_paths.items():
            for root in roots:
                if not any(path == root or path.startswith(root + "/") for path in archive_specs):
                    raise InventoryError(f"{version}: default.mspec root has no spec files: {root}")
        groups_by_path = Counter(path for paths in by_group.values() for path in paths)
        duplicate_group_path = next((path for path, count in groups_by_path.items() if count != 1), None)
        if duplicate_group_path is not None:
            raise InventoryError(f"{version}: spec file belongs to multiple default.mspec groups: {duplicate_group_path}")
        indexed = set().union(*map(set, by_group.values()))
        if indexed != set(archive_specs):
            unexpected = sorted(set(archive_specs) - indexed)
            raise InventoryError(f"{version}: spec files are not classified by default.mspec: {unexpected[0]}")

        selected_missing = sorted(set(selection) - set(archive_specs))
        if selected_missing:
            raise InventoryError(f"{version}: selected file is absent from archive: {selected_missing[0]}")
        capi = set(by_group[CAPI_GROUP])
        selected_capi = sorted(set(selection) & capi)
        if selected_capi:
            raise InventoryError(f"{version}: selected C API spec is scope-excluded: {selected_capi[0]}")

        version_cases = [case for case in cases if case.get("version") == version]
        unknown_cases = sorted({location(case) for case in version_cases} - set(selection))
        if unknown_cases:
            raise InventoryError(f"{version}: generated case is not selected: {unknown_cases[0]}")
        generated = Counter(location(case) for case in version_cases)
        runtime_skipped = []
        for case in version_cases:
            exclusion = matching_skip(version, case["id"], skips)
            if exclusion is not None:
                runtime_skipped.append({"id": case["id"], "reason": exclusion.get("reason"),
                                        "milestone": exclusion.get("milestone")})

        in_scope = set(archive_specs) - capi
        report["releases"].append({
            "version": version,
            "archive": {"path": archive.name, "sha256": actual_digest},
            "default_groups": [
                {"name": group, "roots": list(group_paths[group]), "spec_files": len(by_group[group])}
                for group in (*DEFAULT_GROUPS, CAPI_GROUP)
            ],
            "scope_excluded": {"reason": CAPI_REASON, "spec_files": by_group[CAPI_GROUP]},
            "selected": [{"path": path, "generated_cases": generated[path]} for path in selection],
            "generated": {"files": sum(count > 0 for count in generated.values()), "cases": len(version_cases)},
            "runtime_skipped": {"instances": len(runtime_skipped), "cases": runtime_skipped},
            "not_yet_indexed": sorted(in_scope - set(selection)),
        })

    print(json.dumps(report, ensure_ascii=False, indent=2) + "\n")


if __name__ == "__main__":
    try:
        main()
    except InventoryError as error:
        print(f"error: {error}", file=sys.stderr)
        raise SystemExit(1)
