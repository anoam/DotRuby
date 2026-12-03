#!/usr/bin/env python3
"""Reconcile one MSpec registration observation with selected adapter sources.

This is adapter-discovery accounting, not a DotRuby execution/pass report.
"""
import argparse
import hashlib
import json
import sys
from collections import defaultdict
from pathlib import Path

sys.dont_write_bytecode = True
ROOT = Path(__file__).resolve().parent
class ReconcileError(Exception): pass


def read_json(path):
    try:
        return json.loads(path.read_text())
    except (OSError, json.JSONDecodeError) as error:
        raise ReconcileError(f"Cannot read {path}: {error}") from error


def case_parts(case):
    try:
        owner, _ = case["id"].split(" | ", 1)
    except (KeyError, ValueError) as error:
        raise ReconcileError(f"Invalid Case id: {case!r}") from error
    description, line, index = case.get("exampleDescription"), case.get("exampleLine"), case.get("assertionIndex")
    if not isinstance(description, str) or not isinstance(line, int) or \
            (index is not None and (not isinstance(index, int) or index < 1)):
        raise ReconcileError(f"Case lacks generator registration metadata: {case!r}")
    return owner, description, line, index


def declared_skip(version, case_id, skips):
    return skips.get(f"{version} | {case_id}") or skips.get(case_id)


def source_groups(cases, skips, version, selected):
    grouped = defaultdict(list)
    for case in cases:
        if case.get("version") != version:
            continue
        owner, description, line, assertion_index = case_parts(case)
        if owner not in selected:
            raise ReconcileError(f"{version}: Case outside selection: {owner}")
        variant = {
            "case_id": case["id"], "assertion_index": assertion_index,
            "declared_skip": declared_skip(version, case["id"], skips),
        }
        ordinal = case.get("registrationOrdinal")
        if ordinal is not None:
            if type(ordinal) is not int or ordinal < 1:
                raise ReconcileError(f"{version}: invalid registration ordinal for {case['id']}")
            variant["registration_ordinal"] = ordinal
        grouped[(owner, line, description)].append(variant)
    for variants in grouped.values():
        variants.sort(key=lambda item: item["case_id"])
        indices = [item["assertion_index"] for item in variants]
        if len({item.get("registration_ordinal") for item in variants}) != 1:
            raise ReconcileError(f"{version}: inconsistent registration ordinal for {variants[0]['case_id']}")
        if all(index is not None for index in indices):
            if len(indices) < 2 or sorted(indices) != list(range(1, len(indices) + 1)):
                raise ReconcileError(f"{version}: non-consecutive assertion suffixes: {variants[0]['case_id']}")
        elif any(index is not None for index in indices):
            raise ReconcileError(f"{version}: mixed assertion metadata: {variants[0]['case_id']}")
        elif len(variants) != 1:
            raise ReconcileError(f"{version}: duplicate unnumbered source group: {variants[0]['case_id']}")
    by_description = defaultdict(list)
    for owner, line, description in grouped:
        by_description[(owner, description)].append((owner, line, description))
    return grouped, by_description


def validate_observation(report, releases, selected):
    if report.get("schema_version") != 1 or report.get("mode") != "mspec_registration_only" or \
            report.get("assertions_executed") is not False:
        raise ReconcileError("Input is not an MSpec registration-only report")
    archive = report.get("archive")
    if not isinstance(archive, dict) or not isinstance(archive.get("ruby_version"), str):
        raise ReconcileError("Registration report lacks archive version")
    version = archive["ruby_version"]
    if version not in releases or archive.get("sha256") != releases[version]:
        raise ReconcileError(f"{version}: registration archive SHA-256 is not pinned")
    host = report.get("host_ruby")
    required_host = ("engine", "version", "patchlevel", "platform", "description")
    if not isinstance(host, dict) or any(field not in host for field in required_host):
        raise ReconcileError(f"{version}: registration report lacks complete host facts")
    owners = report.get("requested_owner_files")
    files = report.get("files")
    if not isinstance(owners, list) or not isinstance(files, list) or len(owners) != len(set(owners)):
        raise ReconcileError(f"{version}: invalid requested owner list")
    unexpected = sorted(set(owners) - selected)
    if unexpected:
        raise ReconcileError(f"{version}: report owner is outside selection: {unexpected[0]}")
    by_owner = {}
    for file in files:
        if not isinstance(file, dict) or not isinstance(file.get("owner_file"), str):
            raise ReconcileError(f"{version}: malformed owner result")
        owner = file["owner_file"]
        if owner not in owners or owner in by_owner:
            raise ReconcileError(f"{version}: unexpected or duplicate owner result: {owner}")
        by_owner[owner] = file
    missing = sorted(set(owners) - set(by_owner))
    if missing:
        raise ReconcileError(f"{version}: report omitted requested owner: {missing[0]}")
    report_status = report.get("registration_status")
    statuses = [file.get("status") for file in by_owner.values()]
    if report_status not in {"complete", "partial"} or (report_status == "complete") != all(status == "registered" for status in statuses):
        raise ReconcileError(f"{version}: registration status disagrees with owner results")
    return version, host, by_owner


def registration_key(example):
    identity = example.get("identity")
    if not isinstance(identity, dict) or not isinstance(example.get("id"), str):
        raise ReconcileError("Example lacks stable registration identity")
    required = ("release", "owner_file", "full_description", "ordinal")
    if any(field not in identity for field in required) or identity["owner_file"] != example.get("owner_file") or \
            identity["full_description"] != example.get("full_description") or identity["ordinal"] != example.get("ordinal"):
        raise ReconcileError("Example identity disagrees with registration fields")
    canonical = json.dumps(identity, ensure_ascii=False, sort_keys=True, separators=(",", ":")).encode("utf-8")
    if hashlib.sha256(canonical).hexdigest() != example["id"]:
        raise ReconcileError("Example id disagrees with registration identity")
    present, kind = example.get("body_present"), example.get("registration_kind")
    if not isinstance(present, bool) or kind != ("runnable" if present else "pending"):
        raise ReconcileError("Example has invalid body registration state")
    return identity["owner_file"], identity["full_description"]


def matching_source_group(example, observed, group_keys, groups):
    body = example.get("body")
    matches = [key for key in group_keys
               if groups[key][0].get("registration_ordinal") == example["ordinal"]
               and isinstance(body, dict) and body.get("path") == f"spec/ruby/{key[0]}"
               and body.get("line") == key[1]]
    if len(matches) == 1:
        return matches[0]
    if len(observed) == 1 and len(group_keys) == 1 and "registration_ordinal" not in groups[group_keys[0]][0]:
        return group_keys[0]
    return None


def reconcile_owner(owner, file, groups, by_description, version):
    status = file.get("status")
    if status != "registered":
        return {"owner_file": owner, "status": f"owner_{status}", "error": file.get("error")}, set(), []
    examples = file.get("examples")
    if not isinstance(examples, list):
        raise ReconcileError(f"{version}: {owner}: registered owner lacks examples")
    candidates = defaultdict(list)
    ids = set()
    for example in examples:
        if not isinstance(example, dict) or example.get("owner_file") != owner or not isinstance(example.get("ordinal"), int):
            raise ReconcileError(f"{version}: {owner}: malformed example")
        key = registration_key(example)
        if key[0] != owner or example["identity"].get("release") != version:
            raise ReconcileError(f"{version}: {owner}: example identity is outside report scope")
        if example["id"] in ids:
            raise ReconcileError(f"{version}: {owner}: repeated registration identity")
        ids.add(example["id"])
        candidates[key].append(example)
    items, matched, unresolved, unobserved = [], set(), set(), []
    for key in sorted(candidates):
        observed = sorted(candidates[key], key=lambda item: (item["ordinal"], item["id"]))
        group_keys = sorted(by_description.get(key, []))
        for example in observed:
            base = {"registration_id": example["id"], "identity": example["identity"],
                    "body": example.get("body"), "registration_kind": example.get("registration_kind")}
            if example.get("body_present") is False:
                base["status"] = "inconsistent_pending" if group_keys else "pending"
                unresolved.update(group_keys)
            elif (source_group := matching_source_group(example, observed, group_keys, groups)) is not None:
                base["status"] = "matched_unique"
                base["source_group"] = {"owner_file": owner, "example_line": source_group[1],
                                        "example_description": source_group[2]}
                base["assertion_variants"] = groups[source_group]
                matched.add(source_group)
            elif not group_keys:
                base["status"] = "unadapted"
            else:
                base["status"] = "ambiguous"
                unresolved.update(group_keys)
                base["candidate_registration_ids"] = [item["id"] for item in observed]
                base["candidate_source_groups"] = [{"example_line": source_group[1],
                                                    "example_description": source_group[2]}
                                                   for source_group in group_keys]
            items.append(base)
    for key in sorted(key for key in groups if key[0] == owner and key not in matched and key not in unresolved):
        unobserved.append({"example_line": key[1], "example_description": key[2], "assertion_variants": groups[key],
                           "status": "example_unobserved"})
    owner_status = "owner_registered_zero" if not examples else "registered"
    return {"owner_file": owner, "status": owner_status, "registrations": items,
            "unobserved_adapter_groups": unobserved}, matched, unobserved


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--report", type=Path, required=True, help="JSON from mspec_registration.py")
    args = parser.parse_args()
    report = read_json(args.report)
    releases = read_json(ROOT / "releases.json")
    selection = {line for line in (ROOT / "selection.txt").read_text().splitlines() if line}
    cases = read_json(ROOT / "Cases.json")
    skips = read_json(ROOT / "Skips.json")
    version, host, by_owner = validate_observation(report, releases, selection)
    groups, by_description = source_groups(cases, skips, version, selection)
    owners, all_unobserved = [], []
    for owner in sorted(selection):
        if owner not in by_owner:
            owners.append({"owner_file": owner, "status": "owner_not_requested"})
            continue
        result, _, unobserved = reconcile_owner(owner, by_owner[owner], groups, by_description, version)
        owners.append(result)
        all_unobserved.extend(unobserved)
    registrations = [entry for owner in owners for entry in owner.get("registrations", [])]
    summary = {
        "matched_unique_registrations": sum(entry["status"] == "matched_unique" for entry in registrations),
        "generated_assertion_rows": sum(len(entry["assertion_variants"]) for entry in registrations if entry["status"] == "matched_unique"),
        "declared_skip_assertion_rows": sum(sum(variant["declared_skip"] is not None for variant in entry["assertion_variants"])
                                              for entry in registrations if entry["status"] == "matched_unique"),
        "unadapted_runnable_registrations": sum(entry["status"] == "unadapted" for entry in registrations),
        "ambiguous_registrations": sum(entry["status"] == "ambiguous" for entry in registrations),
        "pending_registrations": sum(entry["status"] in {"pending", "inconsistent_pending"} for entry in registrations),
        "inconsistent_pending_registrations": sum(entry["status"] == "inconsistent_pending" for entry in registrations),
        "unobserved_adapter_groups": len(all_unobserved),
    }
    exact_host = host["engine"] == "ruby" and host["version"] == version
    complete_scope = set(report["requested_owner_files"]) == selection and report.get("registration_status") == "complete"
    diagnostics = []
    if not exact_host:
        diagnostics.append("host_version_or_engine_differs_from_target_release")
    if report.get("registration_status") != "complete":
        diagnostics.append("registration_report_is_partial")
    if set(report["requested_owner_files"]) != selection:
        diagnostics.append("registration_report_does_not_cover_full_manifest")
    diagnostics.sort()
    output = {
        "schema_version": 1, "mode": "mspec_adapter_reconciliation", "execution_claim": "none",
        "coverage_note": "This is registration-to-adapter accounting. It does not report DotRuby execution, pass, or fail.",
        "reconciliation_status": "complete" if exact_host and complete_scope else "partial",
        "diagnostics": diagnostics,
        "registration_observation": {"archive": report["archive"], "host_ruby": host, "mspec": report.get("mspec"),
                                     "registration_status": report.get("registration_status"),
                                     "host_exact_release": exact_host},
        "scope": {"manifest_selected_owner_files": sorted(selection), "report_requested_owner_files": report["requested_owner_files"],
                  "complete_for_manifest": complete_scope},
        "summary": summary, "owners": owners,
    }
    print(json.dumps(output, ensure_ascii=False, sort_keys=True, indent=2))
    return 0 if output["reconciliation_status"] == "complete" else 1


if __name__ == "__main__":
    try:
        raise SystemExit(main())
    except ReconcileError as error:
        print(f"error: {error}", file=sys.stderr)
        raise SystemExit(1)
