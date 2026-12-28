# SPDX-License-Identifier: GPL-3.0-or-later
#
# This file is part of colopresso
#
# Copyright (C) 2025-2026 COLOPL, Inc.
#
# Author: Go Kudo <g-kudo@colopl.co.jp>
# Developed with AI (LLM) code assistance. See `NOTICE` for details.

"""Finds differences between the macOS and Windows apps that the compilers cannot see. Usage: check_consistency.py

The rules are in AGENTS.md. Fix the apps or the shared definitions instead of loosening a check. A difference that is
intended goes to PLATFORM_ONLY_IDS (with a reason) or to the platform group of shared/strings.json.
"""

import json
import pathlib
import re
import sys

ROOT = pathlib.Path(__file__).resolve().parents[1]
REPOSITORY = ROOT.parents[1]
SOURCES = {
    "macos": sorted((ROOT / "macos/App").glob("*.swift")),
    "windows": sorted([*(ROOT / "windows/App").glob("*.cs"), *(ROOT / "windows/App").glob("*.xaml")]),
}
# ContentDialog names its own buttons, so the Windows app cannot set these. On macOS Sparkle shows the update
# window, and the check is a command of the app menu.
PLATFORM_ONLY_IDS = {
    "macos": {"settingsApply", "settingsCancel", "settingsReset", "optionsClose"},
    "windows": {"checkForUpdates", "releaseNotes", "updateMessage"},
}
# tests/check_drop_macos.sh covers the drop on macOS, inside the app and without the mouse.
WINDOWS_ONLY_SCENARIOS = {"drop"}
JAPANESE = re.compile(r"[\u3040-\u30ff\u3400-\u9fff\uff00-\uffef\u3000-\u303f]")
# These helpers take one key, or the keys of a text and its note, and look them up themselves.
KEY_HELPERS = "CreateButton|CreateSection|ProfileError|ProfileException"
STRING_CALL = re.compile(
    rf"""(?:Strings\.(?:text|Text|Format)|{KEY_HELPERS})\(([^,)\[]*)|\.text\((?=")([^,)]*),|\b(?:label|CreateRow)\(("\w+", (?:note: )?"\w+")"""
)

problems = []


def report(place, message):
    problems.append(f"{place}: {message}")


def read(path):
    return path.read_text(encoding="utf-8")


def load(name):
    return json.loads(read(ROOT / "shared" / f"{name}.json"))


def code_lines(path):
    """Yields the lines without comments."""
    text = re.sub(r"/\*.*?\*/|<!--.*?-->", lambda match: "\n" * match[0].count("\n"), read(path), flags=re.S)
    for number, line in enumerate(text.splitlines(), 1):
        yield number, re.sub(r"(^|\s)//.*", "", line)


def compare(what, macos, windows):
    for name in sorted(macos - windows):
        report("windows", f"{what} {name} exists only in the macOS app")
    for name in sorted(windows - macos):
        report("macos", f"{what} {name} exists only in the Windows app")


def check_strings():
    groups = load("strings")
    for platform, paths in SOURCES.items():
        defined = groups["common"].keys() | groups[platform].keys()
        used = set()

        for path in paths:
            for number, line in code_lines(path):
                place = f"{path.relative_to(ROOT)}:{number}"
                if JAPANESE.search(line):
                    report(place, "Japanese text belongs in shared/strings.json or shared/settings.json")
                for match in STRING_CALL.finditer(line):
                    for key in re.findall(r"""["'](\w+)["']""", match[1] or match[2] or match[3] or ""):
                        used.add(key)
                        if key not in defined:
                            report(place, f"shared/strings.json has no text {key!r} for {platform}")
        for key in sorted(defined - used):
            report("shared/strings.json", f"{key!r} is not used by the {platform} app")


def automation_ids(platform):
    patterns = {
        "macos": [r'accessibilityIdentifier\("((?:[^"\\]|\\\([^)]*\))*)"\)'],
        "windows": [r'AutomationId="([^"]*)"', r'(?:SetId|SetAutomationId)\(\w+, \$?"([^"]*)"( \+)?'],
    }
    found = set()

    for path in SOURCES[platform]:
        for _, line in code_lines(path):
            for pattern in patterns[platform]:
                for match in re.finditer(pattern, line):
                    # Turns "setting-\(field.id)", "setting-" + field.Id and $"color-{index}" into "setting-*" and so on.
                    name = re.sub(r"\\\([^)]*\)|\{[^}]*\}", "*", match[1])
                    found.add(name + "*" if match.re.groups > 1 and match[2] else name)
    return found


def check_automation_ids():
    ids = {platform: automation_ids(platform) for platform in SOURCES}

    for platform, names in PLATFORM_ONLY_IDS.items():
        for name in sorted(names - ids[platform]):
            report(platform, f"automation id {name} is listed in PLATFORM_ONLY_IDS but not used")
    compare("automation id", ids["macos"] - PLATFORM_ONLY_IDS["macos"], ids["windows"] - PLATFORM_ONLY_IDS["windows"])


def check_scenarios():
    tests = "".join(read(path) for path in sorted((ROOT / "macos/UITests").glob("*.swift")))
    swift = {re.sub(r"(?<!^)(?=[A-Z])", "-", name).lower() for name in re.findall(r"func test(\w+)\(", tests)}

    windows = set(re.findall(r'^Run\("([\w-]+)"', read(ROOT / "windows/E2E/Program.cs"), re.M))

    for name in sorted(WINDOWS_ONLY_SCENARIOS - windows):
        report("windows", f"E2E scenario {name} is listed in WINDOWS_ONLY_SCENARIOS but does not exist")
    compare("E2E scenario", swift, windows - WINDOWS_ONLY_SCENARIOS)


def check_settings():
    settings = load("settings")
    formats = load("formats")
    header = read(ROOT / "core/colopresso_gui_core.h")
    core = read(ROOT / "core/colopresso_gui_core.c")
    order = [name.lower() for name, _ in sorted(re.findall(r"#define CGUI_FORMAT_(\w+)\s+(\d+)", header), key=lambda entry: int(entry[1]))]

    if [entry["id"] for entry in formats] != order:
        report("shared/formats.json", f"the formats must be in the order of CGUI_FORMAT: {order}")

    for name, table, schema in (("webp", "WEBP", "webp"), ("avif", "AVIF", "avif"), ("pngx", "PNGX", "pngx")):
        fields = {field["id"]: field for section in settings[name] for field in section["fields"]}
        plain = {key for key, field in fields.items() if field["type"] != "colors"}
        body = re.search(rf"{table}_OPTIONS\[\] = \{{(.*?)\n\}};", core, re.S)[1]
        compare_core = set(re.findall(r'(?:CONFIG_OPTION\(|\{)"(\w+)"', body))

        for key in sorted(plain ^ compare_core):
            report("shared/settings.json", f"{name} {key} must be in both settings.json and the {table}_OPTIONS table of the core")
        check_electron(name, fields, REPOSITORY / f"app/shared/formats/{schema}.ts")


def check_electron(name, fields, path):
    """The Electron app is still shipped, so its settings must stay the same as well."""
    if not path.exists():
        return

    source = read(path).split("const defaultOptions")[0]
    electron = {}
    for key, kind, rest in re.findall(r"\{\s*id: '(\w+)',\s*type: '([\w-]+)'(.*?)labelKey", source, re.S):
        numbers = {item: float(value) for item, value in re.findall(r"\b(min|max|step): (-?[\d.]+)", rest)}
        electron[key] = (kind, numbers.get("min"), numbers.get("max"), numbers.get("step", 1))

    for key in sorted(fields.keys() ^ electron.keys()):
        report("shared/settings.json", f"{name} {key} exists only in {'settings.json' if key in fields else path.name}")
    for key in sorted(fields.keys() & electron.keys()):
        field = fields[key]
        ranges = [field, *({**field, **variant} for variant in field.get("variants", []))]
        lowest = min((item["min"] for item in ranges if "min" in item), default=None)
        highest = max((item["max"] for item in ranges if "max" in item), default=None)

        if (lowest, highest, field.get("step", 1)) != electron[key][1:]:
            report("shared/settings.json", f"{name} {key} has another range than {path.name}: {electron[key][1:]}")


def main():
    check_strings()
    check_automation_ids()
    check_scenarios()
    check_settings()

    for problem in problems:
        print(problem)
    print(f"{len(problems)} problem(s)")
    return 1 if problems else 0


if __name__ == "__main__":
    sys.exit(main())
