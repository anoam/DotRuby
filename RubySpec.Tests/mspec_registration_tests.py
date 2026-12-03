#!/usr/bin/env python3
"""Protocol regressions for MSpec registration reporting."""
import importlib.util
import json
import subprocess
import tempfile
import unittest
from pathlib import Path
from unittest.mock import patch


ROOT = Path(__file__).resolve().parent
SCRIPT = ROOT / "mspec_registration.py"
PREFIX = "DOTRUBY_MSPEC_EVENT "
OWNER = "language/fixture_spec.rb"


def load_registration():
    spec = importlib.util.spec_from_file_location("dotruby_mspec_registration", SCRIPT)
    module = importlib.util.module_from_spec(spec)
    assert spec.loader is not None
    spec.loader.exec_module(module)
    return module


def event(payload):
    return PREFIX + json.dumps({"owner_file": OWNER, **payload}) + "\n"


class RegistrationProtocolTests(unittest.TestCase):
    def setUp(self):
        self.module = load_registration()
        self.temporary = tempfile.TemporaryDirectory()
        self.release_root = Path(self.temporary.name) / "ruby-1.0.0"
        self.release_root.mkdir()

    def tearDown(self):
        self.temporary.cleanup()

    def run_owner(self, stdout, returncode=0, stderr=""):
        completed = subprocess.CompletedProcess(["mspec-run"], returncode, stdout, stderr)
        with patch.object(self.module.subprocess, "run", return_value=completed):
            return self.module.run_owner(self.release_root, Path("/ruby"), OWNER)

    def test_preserves_plain_shared_generated_and_duplicate_examples(self):
        stdout = "".join([
            event({"type": "example", "full_description": "plain", "ordinal": 1,
                   "body_present": True, "registration_kind": "runnable", "body": {"path": "a", "line": 1, "column": None}}),
            event({"type": "example", "full_description": "shared consumer", "ordinal": 1,
                   "body_present": True, "registration_kind": "runnable", "body": {"path": "shared", "line": 2, "column": None}}),
            event({"type": "example", "full_description": "generated 1", "ordinal": 1,
                   "body_present": True, "registration_kind": "runnable", "body": {"path": "generated", "line": 3, "column": None}}),
            event({"type": "example", "full_description": "duplicate", "ordinal": 1,
                   "body_present": True, "registration_kind": "runnable", "body": {"path": "first", "line": 4, "column": None}}),
            event({"type": "example", "full_description": "duplicate", "ordinal": 2,
                   "body_present": True, "registration_kind": "runnable", "body": {"path": "second", "line": 5, "column": None}}),
            event({"type": "example", "full_description": "pending", "ordinal": 1,
                   "body_present": False, "registration_kind": "pending", "body": None}),
            event({"type": "complete", "registration_counts":
                   {"runnable_examples": 5, "pending_examples": 1, "errors": 0}}),
        ])

        result = self.run_owner(stdout)

        self.assertEqual("registered", result["status"])
        self.assertEqual(6, len(result["examples"]))
        self.assertEqual([1, 2], [item["ordinal"] for item in result["examples"]
                                if item["full_description"] == "duplicate"])
        pending = result["examples"][-1]
        self.assertEqual(("pending", False, None),
                         (pending["registration_kind"], pending["body_present"], pending["body"]))

    def test_load_error_is_not_false_registered_even_with_observed_examples(self):
        stdout = "".join([
            event({"type": "example", "full_description": "before load failure", "ordinal": 1,
                   "body_present": True, "registration_kind": "runnable", "body": None}),
            event({"type": "load_error", "error": {"phase": "load", "class": "RuntimeError",
                   "message": "fixture load failure", "location": None}}),
            event({"type": "complete", "registration_counts":
                   {"runnable_examples": 1, "pending_examples": 0, "errors": 1}}),
        ])

        result = self.run_owner(stdout, returncode=1)

        self.assertEqual("load_error", result["status"])
        self.assertNotIn("examples", result)
        self.assertEqual(1, len(result["observed_examples"]))
        self.assertEqual("load", result["error"]["phase"])

    def test_process_failure_is_not_false_registered_even_after_completion(self):
        stdout = "".join([
            event({"type": "example", "full_description": "observed", "ordinal": 1,
                   "body_present": True, "registration_kind": "runnable", "body": None}),
            event({"type": "complete", "registration_counts":
                   {"runnable_examples": 1, "pending_examples": 0, "errors": 0}}),
        ])

        result = self.run_owner(stdout, returncode=17, stderr="controlled process failure")

        self.assertEqual("process_error", result["status"])
        self.assertNotIn("examples", result)
        self.assertEqual(1, len(result["observed_examples"]))
        self.assertEqual(17, result["error"]["exit_code"])

    def test_owner_mismatch_is_reported_as_a_protocol_error(self):
        stdout = PREFIX + json.dumps({"owner_file": "language/other_spec.rb", "type": "complete",
                                      "registration_counts": {"runnable_examples": 0,
                                                              "pending_examples": 0, "errors": 0}}) + "\n"

        result = self.run_owner(stdout)

        self.assertEqual("process_error", result["status"])
        self.assertEqual("protocol", result["error"]["phase"])
        self.assertEqual("FormatterProtocolError", result["error"]["class"])
        self.assertIn("different owner", result["error"]["message"])


if __name__ == "__main__":
    unittest.main()
