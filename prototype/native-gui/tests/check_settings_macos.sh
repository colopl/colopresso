#!/usr/bin/env bash
# SPDX-License-Identifier: GPL-3.0-or-later
#
# This file is part of colopresso
#
# Copyright (C) 2025-2026 COLOPL, Inc.
#
# Author: Go Kudo <g-kudo@colopl.co.jp>
# Developed with AI (LLM) code assistance. See `NOTICE` for details.

# Runs the shared settings steps with the Swift code and compares the result with settings_expected.txt.
# Usage: check_settings_macos.sh <directory with libcolopresso_gui_core.dylib> [--update]

set -euo pipefail

ROOT="$(cd "$(dirname "${BASH_SOURCE[0]}")/.." && pwd)"
CORE_DIR="$(cd "$1" && pwd)"
WORK_DIR="$(mktemp -d)"
trap 'rm -rf "${WORK_DIR}"' EXIT

cp "${ROOT}"/shared/*.json "${WORK_DIR}/"
xcrun swiftc -swift-version 5 -target "$(uname -m)-apple-macos15.0" -module-name SettingsDump -I "${ROOT}/core" \
  -L "${CORE_DIR}" -lcolopresso_gui_core -Xlinker -rpath -Xlinker "${CORE_DIR}" \
  "${ROOT}/macos/App/ConversionModel.swift" "${ROOT}/macos/App/Settings.swift" "${ROOT}/macos/App/SettingsStore.swift" "${ROOT}/macos/App/OutputPlan.swift" "${ROOT}/macos/SettingsDump/main.swift" -o "${WORK_DIR}/dump"

if test "${2:-}" = "--update"; then
  "${WORK_DIR}/dump" "${ROOT}/tests/settings_cases.txt" "${ROOT}/tests/config_cases.json" "${ROOT}/tests/profile_cases.json" "${ROOT}/tests/options_cases.json" > "${ROOT}/tests/settings_expected.txt"
else
  "${WORK_DIR}/dump" "${ROOT}/tests/settings_cases.txt" "${ROOT}/tests/config_cases.json" "${ROOT}/tests/profile_cases.json" "${ROOT}/tests/options_cases.json" | diff "${ROOT}/tests/settings_expected.txt" -
  echo "The settings behave as expected"
fi
