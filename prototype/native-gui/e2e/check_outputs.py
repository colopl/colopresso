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

sys.dont_write_bytecode = True
CHECKER = pathlib.Path(__file__).resolve().parents[3] / "app/electron/e2e/check_outputs.py"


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

    print(f"{checked} output(s) checked, {failures} problem(s)")
    return 1 if failures or checked != 21 else 0


if __name__ == "__main__":
    sys.exit(main())
