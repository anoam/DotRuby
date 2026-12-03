#!/usr/bin/env python3
"""Import the pinned CRuby releases and regenerate the xUnit cases."""
import argparse
import hashlib
import json
import shutil
import subprocess
import tarfile
import tempfile
import urllib.request
from pathlib import Path

ROOT = Path(__file__).resolve().parent


def base64_files(tar, version):
    root = f"ruby-{version}/"
    bundled = [name.removesuffix("/lib/base64.rb") for name in tar.getnames()
               if name.startswith(root + ".bundle/gems/base64-") and name.endswith("/lib/base64.rb")]
    if not bundled:
        return {"base64.rb": root + "lib/base64.rb",
                "COPYING": root + "COPYING", "BSDL": root + "BSDL"}
    if len(bundled) != 1:
        raise ValueError(f"{version}: more than one bundled Base64 source")

    gem = bundled[0]
    names = ("LICENSE.txt",) if f"{gem}/LICENSE.txt" in tar.getnames() else ("COPYING", "BSDL")
    return {"base64.rb": f"{gem}/lib/base64.rb", **{name: f"{gem}/{name}" for name in names}}


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--archives", type=Path, help="Directory containing local ruby-VERSION.tar.gz files")
    args = parser.parse_args()
    releases = json.loads((ROOT / "releases.json").read_text())
    selection = (ROOT / "selection.txt").read_text().splitlines()
    paths = ["LICENSE", *selection]

    # Validate all archives and regenerate before modifying the vendored files.
    with tempfile.TemporaryDirectory(prefix="dotruby-rubyspec-") as directory:
        stage = Path(directory)
        expected = set()
        for version, digest in releases.items():
            series = version.rsplit(".", 1)[0]
            archive_name = f"ruby-{version}.tar.gz"
            archive = (args.archives or stage) / archive_name
            if args.archives is None:
                url = f"https://cache.ruby-lang.org/pub/ruby/{series}/{archive_name}"
                with urllib.request.urlopen(url, timeout=120) as response, archive.open("wb") as output:
                    shutil.copyfileobj(response, output)
            with archive.open("rb") as stream:
                actual = hashlib.file_digest(stream, "sha256").hexdigest()
            if actual != digest:
                raise ValueError(f"SHA-256 mismatch for {archive_name}")

            with tarfile.open(archive, "r:gz") as tar:
                sources = {path: f"ruby-{version}/spec/ruby/{path}" for path in paths}
                if any(path.startswith("library/base64/") for path in selection):
                    sources.update({f"stdlib/base64/{path}": member
                                    for path, member in base64_files(tar, version).items()})
                for relative, member_name in sources.items():
                    target = stage / "Upstream" / version / relative
                    member = tar.getmember(member_name)
                    if not member.isfile():
                        raise ValueError(f"Expected a regular file: {member.name}")
                    target.parent.mkdir(parents=True, exist_ok=True)
                    with tar.extractfile(member) as source, target.open("wb") as target_file:
                        shutil.copyfileobj(source, target_file)
                    expected.add(Path(version) / relative)

        for name in ("generate.rb", "releases.json", "selection.txt"):
            shutil.copyfile(ROOT / name, stage / name)
        subprocess.run(["ruby", str(stage / "generate.rb")], check=True)
        upstream = ROOT / "Upstream"
        for relative in sorted(expected):
            target = upstream / relative
            target.parent.mkdir(parents=True, exist_ok=True)
            shutil.copyfile(stage / "Upstream" / relative, target)
        for obsolete in upstream.glob("**/*"):
            if obsolete.is_file() and obsolete.relative_to(upstream) not in expected:
                obsolete.unlink()
        shutil.copyfile(stage / "Cases.json", ROOT / "Cases.json")


if __name__ == "__main__":
    main()
