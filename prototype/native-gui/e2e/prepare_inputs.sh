#!/usr/bin/env bash
# SPDX-License-Identifier: GPL-3.0-or-later
#
# This file is part of colopresso
#
# Copyright (C) 2025-2026 COLOPL, Inc.
#
# Author: Go Kudo <g-kudo@colopl.co.jp>
# Developed with AI (LLM) code assistance. See `NOTICE` for details.

# Creates one input folder per scenario, with the same assets as app/electron/e2e/smoke.sh.
# Usage: prepare_inputs.sh <new directory>

set -euo pipefail

REPO_ROOT="$(cd "$(dirname "${BASH_SOURCE[0]}")/../../.." && pwd)"
TARGET="$1"

mkdir "${TARGET}"
for scenario in webp avif pngx-palette256 pngx-limited pngx-reduced; do
  mkdir "${TARGET}/${scenario}"
  for asset in example.png 128x128.png 16bit.png banding.png; do
    cp "${REPO_ROOT}/assets/${asset}" "${TARGET}/${scenario}/"
  done
done
# The app reads its settings from here in the scenarios electron-settings and reset-everything.
for folder in data-electron data-reset; do
  mkdir "${TARGET}/${folder}"
  cp "${REPO_ROOT}/prototype/native-gui/tests/exported-settings.json" "${TARGET}/${folder}/"
done
# The settings of this scenario name the folder, so the path must be native on Windows.
NATIVE_TARGET="$(if command -v cygpath > /dev/null; then cygpath -m "${TARGET}"; else echo "${TARGET}"; fi)"
mkdir -p "${TARGET}/output-folder/sub" "${TARGET}/data-output-folder"
cp "${REPO_ROOT}/assets/128x128.png" "${TARGET}/output-folder/"
cp "${REPO_ROOT}/assets/128x128.png" "${TARGET}/output-folder/sub/"
printf '{"version": 2, "language": "ja-jp", "selectedFormat": "pngx", "settings": {"useOriginalOutput": true, "outputDirectoryPath": "%s/output-folder-results", "deletePng": true}}' \
  "${NATIVE_TARGET}" > "${TARGET}/data-output-folder/exported-settings.json"
# upper.PNG and its result upper.png are the same file on macOS and Windows.
mkdir "${TARGET}/delete-originals" "${TARGET}/zip" "${TARGET}/copy-error"
cp "${REPO_ROOT}/assets/128x128.png" "${TARGET}/delete-originals/lower.png"
cp "${REPO_ROOT}/assets/128x128.png" "${TARGET}/delete-originals/upper.PNG"
cp "${REPO_ROOT}/assets/128x128.png" "${REPO_ROOT}/assets/example.png" "${TARGET}/zip/"
echo "not a PNG" > "${TARGET}/copy-error/broken.png"
mkdir -p "${TARGET}/drop/folder"
cp "${REPO_ROOT}/assets/128x128.png" "${TARGET}/drop/"
cp "${REPO_ROOT}/assets/128x128.png" "${TARGET}/drop/folder/"
mkdir "${TARGET}/dialog" "${TARGET}/files-dialog" "${TARGET}/output-dialog" "${TARGET}/output-dialog-results" "${TARGET}/zip-dialog" "${TARGET}/profile-dialogs"
cp "${REPO_ROOT}/assets/128x128.png" "${TARGET}/dialog/"
cp "${REPO_ROOT}/assets/128x128.png" "${TARGET}/output-dialog/"
cp "${REPO_ROOT}/assets/128x128.png" "${TARGET}/files-dialog/chosen.png"
cp "${REPO_ROOT}/assets/128x128.png" "${TARGET}/files-dialog/other.png"
# One of these takes more than a second.
mkdir "${TARGET}/cancel"
for number in $(seq 10 29); do
  cp "${REPO_ROOT}/assets/16bit.png" "${TARGET}/cancel/${number}.png"
done
