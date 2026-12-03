#!/usr/bin/env python3
import contextlib
import hashlib
import importlib.util
import io
import json
import sys
import tempfile
import unittest
from pathlib import Path
from unittest.mock import patch

HERE = Path(__file__).resolve().parent
SCRIPT = HERE / "mspec_reconcile.py"
OWNER, VERSION, DIGEST = "language/fixture_spec.rb", "1.0.0", "a" * 64


def load():
    spec = importlib.util.spec_from_file_location("reconcile_fixture", SCRIPT)
    module = importlib.util.module_from_spec(spec)
    assert spec.loader
    spec.loader.exec_module(module)
    return module


def source(label, description, line, index=None):
    item = {"version": VERSION, "id": f"{OWNER} | {label}",
            "exampleDescription": description, "exampleLine": line}
    if index is not None:
        item["assertionIndex"] = index
    return item


def observed(description, ordinal=1, present=True):
    identity = {"release": VERSION, "owner_file": OWNER, "full_description": description, "ordinal": ordinal}
    canonical = json.dumps(identity, sort_keys=True, separators=(",", ":")).encode()
    return {"id": hashlib.sha256(canonical).hexdigest(), "identity": identity,
            "owner_file": OWNER, "full_description": description, "ordinal": ordinal,
            "body_present": present, "registration_kind": "runnable" if present else "pending", "body": None}


class ReconcileTests(unittest.TestCase):
    def setUp(self):
        self.module, self.temp = load(), tempfile.TemporaryDirectory()
        self.root = Path(self.temp.name)
        (self.root / "releases.json").write_text(json.dumps({VERSION: DIGEST}))
        (self.root / "selection.txt").write_text(OWNER + "\n")
        (self.root / "Skips.json").write_text("{}")

    def tearDown(self): self.temp.cleanup()

    def test_literal_separator_and_suffix_are_structural_metadata_not_id_heuristics(self):
        item = source("human / id (assertion 9)", "literal / text (assertion 9)", 7)
        self.assertEqual((OWNER, "literal / text (assertion 9)", 7, None), self.module.case_parts(item))

    def test_explicit_multi_assertion_group_and_duplicate_lines(self):
        cases = [source("one", "same", 10, 1), source("two", "same", 10, 2),
                 source("three", "duplicate", 11), source("four", "duplicate", 12)]
        groups, descriptions = self.module.source_groups(cases, {}, VERSION, {OWNER})
        self.assertEqual([1, 2], [x["assertion_index"] for x in groups[(OWNER, 10, "same")]])
        result, _, _ = self.module.reconcile_owner(OWNER, {"owner_file": OWNER, "status": "registered", "examples": [observed("duplicate")]}, groups, descriptions, VERSION)
        self.assertEqual("ambiguous", result["registrations"][0]["status"])
        self.assertEqual([11, 12], [x["example_line"] for x in result["registrations"][0]["candidate_source_groups"]])

    def test_plain_duplicate_or_bad_assertion_indices_reject(self):
        with self.assertRaisesRegex(self.module.ReconcileError, "duplicate unnumbered"):
            self.module.source_groups([source("a", "x", 1), source("b", "x", 1)], {}, VERSION, {OWNER})
        with self.assertRaisesRegex(self.module.ReconcileError, "non-consecutive"):
            self.module.source_groups([source("a", "x", 2, 1), source("b", "x", 2, 3)], {}, VERSION, {OWNER})

    def test_duplicate_description_matches_by_registration_ordinal_and_body_location(self):
        cases = [dict(source("first", "duplicate", 11), registrationOrdinal=1),
                 dict(source("second", "duplicate", 12), registrationOrdinal=2)]
        groups, descriptions = self.module.source_groups(cases, {}, VERSION, {OWNER})
        registrations = [dict(observed("duplicate", ordinal), body={"path": f"spec/ruby/{OWNER}", "line": line})
                         for ordinal, line in [(2, 12), (1, 11)]]
        owner = {"owner_file": OWNER, "status": "registered", "examples": registrations}
        result, _, _ = self.module.reconcile_owner(OWNER, owner, groups, descriptions, VERSION)
        self.assertEqual([("matched_unique", 11), ("matched_unique", 12)],
                         [(item["status"], item["source_group"]["example_line"])
                          for item in result["registrations"]])

        result, _, unobserved = self.module.reconcile_owner(
            OWNER, dict(owner, examples=registrations[1:]), groups, descriptions, VERSION)
        self.assertEqual("matched_unique", result["registrations"][0]["status"])
        self.assertEqual([12], [group["example_line"] for group in unobserved])

        registrations[0]["body"]["line"] = 11
        result, _, _ = self.module.reconcile_owner(OWNER, owner, groups, descriptions, VERSION)
        self.assertEqual(["matched_unique", "ambiguous"],
                         [item["status"] for item in result["registrations"]])

    def report(self, host=VERSION, status="complete", owners=None, files=None):
        return {"schema_version": 1, "mode": "mspec_registration_only", "assertions_executed": False,
                "archive": {"ruby_version": VERSION, "sha256": DIGEST},
                "host_ruby": {"engine": "ruby", "version": host, "patchlevel": 1, "platform": "fixture", "description": "fixture"},
                "registration_status": status, "requested_owner_files": [OWNER] if owners is None else owners,
                "files": [{"owner_file": OWNER, "status": "registered", "examples": []}] if files is None else files}

    def invoke(self, report):
        (self.root / "Cases.json").write_text("[]")
        path = self.root / "report.json"; path.write_text(json.dumps(report)); out = io.StringIO(); old = sys.argv
        try:
            sys.argv = ["reconcile", "--report", str(path)]
            with patch.object(self.module, "ROOT", self.root), contextlib.redirect_stdout(out): status = self.module.main()
        finally: sys.argv = old
        return status, json.loads(out.getvalue())

    def test_partial_host_mismatch_and_missing_owner_exit_nonzero(self):
        reports = [(self.report(status="partial", files=[{"owner_file": OWNER, "status": "process_error", "error": {}}]), "registration_report_is_partial"),
                   (self.report(host="9.9.9"), "host_version_or_engine_differs_from_target_release"),
                   (self.report(owners=[], files=[]), "registration_report_does_not_cover_full_manifest")]
        for report, diagnostic in reports:
            status, output = self.invoke(report)
            self.assertEqual(1, status); self.assertEqual("partial", output["reconciliation_status"]); self.assertIn(diagnostic, output["diagnostics"])


if __name__ == "__main__": unittest.main()
