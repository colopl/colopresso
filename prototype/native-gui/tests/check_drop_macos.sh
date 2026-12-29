#!/usr/bin/env bash
# SPDX-License-Identifier: GPL-3.0-or-later
#
# This file is part of colopresso
#
# Copyright (C) 2025-2026 COLOPL, Inc.
#
# Author: Go Kudo <g-kudo@colopl.co.jp>
# Developed with AI (LLM) code assistance. See `NOTICE` for details.

# Drops a file and a folder on the main window of the macOS app and checks that both are converted.
# Usage: check_drop_macos.sh <directory with libcolopresso_gui_core.dylib>

set -euo pipefail

ROOT="$(cd "$(dirname "${BASH_SOURCE[0]}")/.." && pwd)"
CORE_DIR="$(cd "$1" && pwd)"
WORK_DIR="$(mktemp -d)"
trap 'rm -rf "${WORK_DIR}"' EXIT

cp "${ROOT}"/shared/*.json "${WORK_DIR}/"
mkdir -p "${WORK_DIR}/in/folder/sub"
cp "${ROOT}/../../assets/128x128.png" "${WORK_DIR}/in/file.png"
cp "${ROOT}/../../assets/128x128.png" "${WORK_DIR}/in/folder/sub/inner.PNG"
echo "not an image" > "${WORK_DIR}/in/folder/note.txt"

# The entry point and the updater belong to the real app only.
SOURCES=()
for source in "${ROOT}"/macos/App/*.swift; do
  case "${source}" in
    */ColopressoPrototypeApp.swift | */Updater.swift) ;;
    *) SOURCES+=("${source}") ;;
  esac
done
xcrun swiftc -swift-version 5 -target "$(uname -m)-apple-macos15.0" -module-name DropCheck -I "${ROOT}/core" \
  -L "${CORE_DIR}" -lcolopresso_gui_core -Xlinker -rpath -Xlinker "${CORE_DIR}" \
  "${SOURCES[@]}" "${ROOT}/macos/DropCheck/main.swift" -o "${WORK_DIR}/drop"

COLOPRESSO_E2E_DATA_DIR="${WORK_DIR}/data" "${WORK_DIR}/drop" "${WORK_DIR}/in/file.png" "${WORK_DIR}/in/folder" &
for _ in $(seq 1 120); do
  if test -s "${WORK_DIR}/in/file.webp" && test -s "${WORK_DIR}/in/folder/sub/inner.webp"; then
    break
  fi
  kill -0 "$!" 2> /dev/null || break
  sleep 0.5
done

kill "$!" 2> /dev/null || true
wait "$!" 2> /dev/null || true

FOUND="$(cd "${WORK_DIR}/in" && find . -type f | LC_ALL=C sort | tr '\n' ' ')"
if test "${FOUND}" != "./file.png ./file.webp ./folder/note.txt ./folder/sub/inner.PNG ./folder/sub/inner.webp "; then
  echo "Unexpected files after the drop: ${FOUND}" >&2
  exit 1
fi
echo "The dropped file and folder were converted"
