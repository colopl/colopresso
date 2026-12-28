#!/usr/bin/env python3
# SPDX-License-Identifier: GPL-3.0-or-later
#
# This file is part of colopresso
#
# Copyright (C) 2025-2026 COLOPL, Inc.
#
# Author: Go Kudo <g-kudo@colopl.co.jp>
# Developed with AI (LLM) code assistance. See `NOTICE` for details.
"""Reads archives of the shared core with another implementation.

Usage: check_zip.py <colopresso_gui_core library>
"""

import ctypes
import io
import os
import sys
import time
import zipfile


def load(path):
    core = ctypes.CDLL(path)
    core.cgui_zip_create.restype = ctypes.c_void_p
    core.cgui_zip_add.argtypes = [ctypes.c_void_p, ctypes.c_char_p, ctypes.c_char_p, ctypes.c_size_t]
    core.cgui_zip_add.restype = ctypes.c_bool
    core.cgui_zip_finish.argtypes = [ctypes.c_void_p, ctypes.POINTER(ctypes.c_void_p), ctypes.POINTER(ctypes.c_size_t)]
    core.cgui_zip_finish.restype = ctypes.c_bool
    core.cgui_zip_destroy.argtypes = [ctypes.c_void_p]
    return core


def create(core, files):
    archive = core.cgui_zip_create()
    data, size = ctypes.c_void_p(), ctypes.c_size_t()
    try:
        for name, content in files:
            assert core.cgui_zip_add(archive, name.encode(), content, len(content)), name
        assert core.cgui_zip_finish(archive, ctypes.byref(data), ctypes.byref(size))
        assert not core.cgui_zip_add(archive, b"late", b"", 0), "a finished archive took another file"
        return ctypes.string_at(data, size.value)
    finally:
        core.cgui_zip_destroy(archive)


def check(core, files):
    with zipfile.ZipFile(io.BytesIO(create(core, files))) as archive:
        assert archive.testzip() is None
        assert [entry.filename for entry in archive.infolist()] == [name for name, _ in files]
        for entry, (name, content) in zip(archive.infolist(), files):
            assert archive.read(entry) == content, name
            # The format keeps two seconds and the local time.
            assert abs(time.mktime((*entry.date_time, 0, 0, -1)) - time.time()) < 60, entry.date_time


def main():
    core = load(os.path.abspath(sys.argv[1]))

    check(core, [])
    check(core, [("a.webp", b"content"), ("画像 (2).png", os.urandom(300000)), ("empty", b"")])
    check(core, [(f"{index}.webp", b"x") for index in range(65535)])

    archive = core.cgui_zip_create()
    assert not core.cgui_zip_add(archive, b"", b"", 0), "an empty name was accepted"
    assert not core.cgui_zip_add(archive, b"x" * 65536, b"", 0), "a name that is too long was accepted"
    for index in range(65535):
        assert core.cgui_zip_add(archive, b"%d" % index, b"", 0)
    assert not core.cgui_zip_add(archive, b"more", b"", 0), "more files than the format allows were accepted"
    core.cgui_zip_destroy(archive)
    print("The archives are valid")


if __name__ == "__main__":
    main()
