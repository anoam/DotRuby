#!/usr/bin/env python3
"""Regression tests for the read-only RubySpec inventory CLI."""
import contextlib
import hashlib
import importlib.util
import io
import json
import sys
import tarfile
import tempfile
import unittest
from pathlib import Path


PROJECT_ROOT = Path(__file__).resolve().parent
INVENTORY_PATH = PROJECT_ROOT / "inventory.py"


def load_inventory():
    spec = importlib.util.spec_from_file_location("dotruby_inventory", INVENTORY_PATH)
    module = importlib.util.module_from_spec(spec)
    assert spec.loader is not None
    spec.loader.exec_module(module)
    return module


class InventoryTests(unittest.TestCase):
    version = "1.0.0"

    def setUp(self):
        self.temporary = tempfile.TemporaryDirectory()
        self.root = Path(self.temporary.name) / "metadata"
        self.archives = Path(self.temporary.name) / "archives"
        self.root.mkdir()
        self.archives.mkdir()
        self.inventory = load_inventory()
        self.original_root = self.inventory.ROOT
        self.inventory.ROOT = self.root

    def tearDown(self):
        self.inventory.ROOT = self.original_root
        self.temporary.cleanup()

    def write_metadata(self, digest):
        (self.root / "releases.json").write_text(json.dumps({self.version: digest}))
        (self.root / "selection.txt").write_text("language/example_spec.rb\ncore/example_spec.rb\n")
        (self.root / "Cases.json").write_text(json.dumps([
            {"version": self.version, "id": "language/example_spec.rb | passes", "line": 1},
            {"version": self.version, "id": "core/example_spec.rb | passes", "line": 2},
        ]))
        (self.root / "Milestones.json").write_text(json.dumps({"TEST": "fixture milestone"}))
        (self.root / "Skips.json").write_text(json.dumps({
            "language/example_spec.rb | passes": {"milestone": "TEST", "reason": "fixture skip"},
        }))

    def make_archive(self, include_default=True):
        archive = self.archives / f"ruby-{self.version}.tar.gz"
        prefix = f"ruby-{self.version}/spec/ruby/"
        members = {
            "command_line/example_spec.rb": "# command line\n",
            "language/example_spec.rb": "# language\n",
            "core/example_spec.rb": "# core\n",
            "library/not_indexed_spec.rb": "# library\n",
            "security/security_spec.rb": "# security\n",
            "optional/capi/capi_spec.rb": "# capi\n",
            "core/fixtures/helper.rb": "# fixture, not a spec\n",
        }
        default = "\n".join([
            'set :command_line, ["command_line"]',
            'set :language, ["language"]',
            'set :core, ["core"]',
            'set :library, ["library"]',
            'set :security, ["security"]',
            'set :capi, ["optional/capi"]',
        ])
        with tarfile.open(archive, "w:gz") as output:
            if include_default:
                self.add_member(output, prefix + "default.mspec", default)
            for path, contents in members.items():
                self.add_member(output, prefix + path, contents)
        return archive

    @staticmethod
    def add_member(output, name, contents):
        data = contents.encode()
        member = tarfile.TarInfo(name)
        member.size = len(data)
        output.addfile(member, io.BytesIO(data))

    @staticmethod
    def digest(path):
        return hashlib.sha256(path.read_bytes()).hexdigest()

    def run_inventory(self):
        old_argv = sys.argv
        output = io.StringIO()
        try:
            sys.argv = ["inventory.py", "--archives", str(self.archives)]
            with contextlib.redirect_stdout(output):
                self.inventory.main()
        finally:
            sys.argv = old_argv
        return output.getvalue()

    def test_reports_categories_and_is_deterministic_without_side_effects(self):
        archive = self.make_archive()
        self.write_metadata(self.digest(archive))
        inputs = [self.root / name for name in
                  ("releases.json", "selection.txt", "Cases.json", "Skips.json", "Milestones.json")]
        before = {path: self.digest(path) for path in inputs}

        first = self.run_inventory()
        second = self.run_inventory()
        report = json.loads(first)

        self.assertEqual(first, second)
        self.assertEqual(before, {path: self.digest(path) for path in inputs})
        release = report["releases"]
        self.assertEqual(1, len(release))
        release = release[0]
        counts = {group["name"]: group["spec_files"] for group in release["default_groups"]}
        self.assertEqual({"command_line": 1, "language": 1, "core": 1, "library": 1,
                          "security": 1, "capi": 1}, counts)
        self.assertEqual(["optional/capi/capi_spec.rb"], release["scope_excluded"]["spec_files"])
        self.assertEqual(2, len(release["selected"]))
        self.assertEqual({"files": 2, "cases": 2}, release["generated"])
        self.assertEqual(1, release["runtime_skipped"]["instances"])
        self.assertEqual(["command_line/example_spec.rb", "library/not_indexed_spec.rb", "security/security_spec.rb"],
                         release["not_yet_indexed"])

    def test_rejects_missing_archive(self):
        self.write_metadata("0" * 64)

        with self.assertRaisesRegex(self.inventory.InventoryError, "missing archive"):
            self.run_inventory()

    def test_rejects_checksum_mismatch(self):
        self.make_archive()
        self.write_metadata("0" * 64)

        with self.assertRaisesRegex(self.inventory.InventoryError, "SHA-256 mismatch"):
            self.run_inventory()

    def test_rejects_archive_without_default_mspec(self):
        archive = self.make_archive(include_default=False)
        self.write_metadata(self.digest(archive))

        with self.assertRaisesRegex(self.inventory.InventoryError, "lacks spec/ruby/default.mspec"):
            self.run_inventory()

    def test_rejects_selected_source_absent_from_archive(self):
        archive = self.make_archive()
        self.write_metadata(self.digest(archive))
        (self.root / "selection.txt").write_text("language/example_spec.rb\nlibrary/missing_spec.rb\n")

        with self.assertRaisesRegex(self.inventory.InventoryError, "selected file is absent from archive"):
            self.run_inventory()

    def test_rejects_skip_without_generated_case(self):
        archive = self.make_archive()
        self.write_metadata(self.digest(archive))
        (self.root / "Skips.json").write_text(json.dumps({
            "language/missing_spec.rb | absent": {"milestone": "TEST", "reason": "fixture skip"},
        }))

        with self.assertRaisesRegex(self.inventory.InventoryError, "Skip entry has no generated case"):
            self.run_inventory()

    def test_rejects_selected_capi_source(self):
        archive = self.make_archive()
        self.write_metadata(self.digest(archive))
        (self.root / "selection.txt").write_text("optional/capi/capi_spec.rb\n")

        with self.assertRaisesRegex(self.inventory.InventoryError, "selected C API spec is scope-excluded"):
            self.run_inventory()


if __name__ == "__main__":
    unittest.main()
