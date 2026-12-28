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
# The app reads its settings from here in the electron-settings scenario.
mkdir "${TARGET}/data-electron"
cp "${REPO_ROOT}/prototype/native-gui/tests/exported-settings.json" "${TARGET}/data-electron/"
mkdir "${TARGET}/dialog"
cp "${REPO_ROOT}/assets/128x128.png" "${TARGET}/dialog/"
