# SPDX-License-Identifier: GPL-3.0-or-later
#
# This file is part of colopresso
#
# Copyright (C) 2025-2026 COLOPL, Inc.
#
# Author: Go Kudo <g-kudo@colopl.co.jp>
# Developed with AI (LLM) code assistance. See `NOTICE` for details.

"""Validates the prototype outputs with the checks of the Electron E2E. Usage: check_outputs.py <input root>"""

import importlib.util
import pathlib
import sys
import zipfile

sys.dont_write_bytecode = True
CHECKER = pathlib.Path(__file__).resolve().parents[3] / "app/electron/e2e/check_outputs.py"


def check_archive(checks, folder, archive):
    """The results are in the archive only, not next to the originals."""
    if archive is None:
        print("MISSING the archive of the dialog")
        return 1
    sizes = {f"{path.stem}.webp": checks.png_info(path.read_bytes())[:2] for path in folder.glob("*.png")}
    left = sorted(path.name for path in folder.iterdir())

    if not archive.exists():
        print(f"MISSING {archive.name}")
        return 1
    with zipfile.ZipFile(archive) as bundle:
        found = {name: checks.webp_size(bundle.read(name)) for name in bundle.namelist()}
    valid = found == sizes and left == ["128x128.png", "example.png"]
    print(f"{'OK ' if valid else 'BAD'} {archive.name} {found}, left in the folder: {left}")
    return 0 if valid else 1


def main():
    spec = importlib.util.spec_from_file_location("electron_checks", CHECKER)
    checks = importlib.util.module_from_spec(spec)
    spec.loader.exec_module(checks)

    root = pathlib.Path(sys.argv[1])
    failures = 0
    checked = 0
    for scenario, suffix in {**checks.FOLDER_SCENARIOS, "dialog": ".webp"}.items():
        for source in sorted((root / scenario).glob("*.png")):
            if source.name.endswith("_optimized.png"):
                continue
            output = source.with_name(source.stem + suffix)
            label = f"{scenario}/{output.name}"
            checked += 1
            if not output.exists():
                print(f"MISSING {label}")
                failures += 1
                continue
            failures += checks.check(label, str(output), checks.png_info(source.read_bytes())[:2])

    asset = pathlib.Path(__file__).resolve().parents[3] / "assets/128x128.png"
    size = checks.png_info(asset.read_bytes())[:2]

    # Only these files may exist afterwards. A file that must have changed is followed by True.
    for scenario, expected in {
        "output-folder": {"128x128.png": False, "sub/128x128.png": False},
        "output-folder-results": {"128x128.png": True, "sub/128x128.png": True},
        "delete-originals": {"lower.png": True, "upper.PNG": True},
        "files-dialog": {"chosen.png": False, "other.png": False, "chosen.webp": True},
        "output-dialog": {"128x128.png": False},
        "output-dialog-results": {"128x128.webp": True},
    }.items():
        found = {path.relative_to(root / scenario).as_posix(): path for path in (root / scenario).rglob("*") if path.is_file()}
        checked += len(expected)
        if found.keys() != expected.keys():
            print(f"BAD {scenario} contains {sorted(found)}")
            failures += 1
        for name in sorted(found.keys() & expected.keys()):
            failures += checks.check(f"{scenario}/{name}", str(found[name]), size)
            if (found[name].read_bytes() != asset.read_bytes()) != expected[name]:
                print(f"BAD {scenario}/{name} is {'the original' if expected[name] else 'changed'}")
                failures += 1

    # The dialog scenario gets its name from the app.
    for archive in (root / "results.zip", next((root / "zip-dialog").glob("*.zip"), None)):
        checked += 1
        failures += check_archive(checks, root / "zip", archive)

    print(f"{checked} output(s) checked, {failures} problem(s)")
    return 1 if failures or checked != 34 else 0


if __name__ == "__main__":
    sys.exit(main())
