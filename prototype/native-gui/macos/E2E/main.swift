/*
 * SPDX-License-Identifier: GPL-3.0-or-later
 *
 * This file is part of colopresso
 *
 * Copyright (C) 2025-2026 COLOPL, Inc.
 *
 * Author: Go Kudo <g-kudo@colopl.co.jp>
 * Developed with AI (LLM) code assistance. See `NOTICE` for details.
 */

import AppKit

// Drives the real app through the accessibility API. Every action addresses an element of the app instead of a place on
// the screen, so other windows on top, the mouse and the keyboard do not matter. Real clicks and drags are not covered.
// Usage: ColopressoE2E <app> <input root> <screenshot dir> [scenario]...
// The input root holds one prepared folder per scenario; e2e/check_outputs.py validates the results.
// E2E_FEED is the address of the appcast that e2e/prepare_update.mjs wrote for version 99.0.0 of the app.
// The program that starts this one needs the permissions for accessibility and for screen recording. The scenario
// copy-error replaces the contents of the clipboard.

let arguments = CommandLine.arguments
guard arguments.count >= 4 else { stop("usage: ColopressoE2E <app> <input root> <screenshot dir> [scenario]...") }
let bundle = URL(fileURLWithPath: arguments[1])
let root = URL(fileURLWithPath: arguments[2]).path
let shots = URL(fileURLWithPath: arguments[3])
let selected = Set(arguments.dropFirst(4))
var passed = 0
var failures = 0
var current = ""

/// Ends the program without a crash report.
func stop(_ message: String) -> Never {
    FileHandle.standardError.write(Data((message + "\n").utf8))
    exit(2)
}

func run(_ name: String, _ scenario: () throws -> Void) {
    let start = Date()

    if !selected.isEmpty && !selected.contains(name) {
        return
    }
    current = name
    do {
        try scenario()
        passed += 1
        print("PASS \(name) (\(seconds(since: start))s)")
    } catch {
        failures += 1
        print("FAIL \(name) (\(seconds(since: start))s): \(error)")
    }
}

func seconds(since start: Date) -> String {
    String(format: "%.1f", Date().timeIntervalSince(start))
}

setvbuf(stdout, nil, _IOLBF, 0)
// Without this, the program has no connection to the window server, which the screenshots need.
NSApplication.shared.setActivationPolicy(.prohibited)
guard AXIsProcessTrusted() else { stop("the permission for accessibility is missing") }
guard CGPreflightScreenCaptureAccess() else { stop("the permission for screen recording is missing") }
// The default is too short for a panel or the first start on a busy runner. The value applies to every app.
AXUIElementSetMessagingTimeout(AXUIElementCreateSystemWide(), 60)
try FileManager.default.createDirectory(at: shots, withIntermediateDirectories: true)

run("webp") { try convertFolder("webp", format: "WebP") }
run("avif") { try convertFolder("avif", format: "AVIF") }
run("pngx-palette256") { try convertFolder("pngx-palette256", format: "PNG", mode: "256 色パレット") }
run("pngx-limited") { try convertFolder("pngx-limited", format: "PNG", mode: "Limited RGBA4444") }
run("pngx-reduced") { try convertFolder("pngx-reduced", format: "PNG", mode: "Reduced RGBA32") }
run("cancel", cancel)
run("real-folder-dialog", realFolderDialog)
run("files-dialog", filesDialog)
run("output-folder-dialog", outputFolderDialog)
run("zip-dialog", zipDialog)
run("profile-dialogs", profileDialogs)
run("theme-switch", themeSwitch)
run("app-settings", appSettings)
run("reset-everything", resetEverything)
run("advanced-settings", advancedSettings)
run("profiles", profiles)
run("settings-persistence", settingsPersistence)
run("electron-settings", electronSettings)
run("update-notes", updateNotes)
run("install-update", installUpdate)
run("output-folder", outputFolder)
run("delete-originals", deleteOriginals)
run("zip", zip)
run("copy-error", copyError)

print("\(passed) scenario(s) passed, \(failures) failed")
exit(failures == 0 && passed > 0 ? 0 : 1)
