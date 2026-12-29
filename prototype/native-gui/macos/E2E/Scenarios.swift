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

/// Every start gets settings of its own, unless a scenario passes a folder.
func withApp(
    _ copy: URL? = nil, input: String? = nil, data: String? = nil, feed: String? = nil, archive: String? = nil, folder: String? = nil,
    _ action: (App) throws -> Void
) throws {
    var environment = ["COLOPRESSO_E2E_DATA_DIR": try data ?? newDataFolder()]

    environment[feed == nil ? "COLOPRESSO_DISABLE_UPDATER" : "COLOPRESSO_E2E_FEED"] = feed ?? "1"
    environment["COLOPRESSO_E2E_INPUT"] = input
    environment["COLOPRESSO_E2E_ZIP"] = archive
    environment["COLOPRESSO_E2E_FOLDER"] = folder

    let app = try App(copy ?? bundle, environment: environment)
    defer { app.quit() }
    do {
        try app.find("selectFolder", timeout: 60)
        try action(app)
    } catch {
        // Recorded before the app closes, so it shows what the scenario saw.
        try? app.outline().write(to: shots.appendingPathComponent("FAILED-\(current).txt"), atomically: true, encoding: .utf8)
        try? shoot(app, "FAILED-\(current)")
        throw error
    }
}

/// The scenarios expect Japanese texts, whatever the language of the Mac is.
func newDataFolder() throws -> String {
    let folder = root + "/settings/" + UUID().uuidString

    try FileManager.default.createDirectory(atPath: folder, withIntermediateDirectories: true)
    try #"{"version": 2, "language": "ja-jp"}"#.write(toFile: folder + "/exported-settings.json", atomically: true, encoding: .utf8)
    return folder
}

func convertFolder(_ scenario: String, format: String, mode: String? = nil) throws {
    try withApp(input: root + "/" + scenario) { app in
        try app.select("format-" + format)
        if let mode {
            try app.choose(mode, in: "pngMode")
        }
        try app.press("selectFolder")
        try app.waitForText("statusText", "完了: 4 件", timeout: 600)
        try shoot(app, scenario)
    }
}

/// Uses the real NSOpenPanel, which starts in the folder with the inputs.
func realFolderDialog() throws {
    try withApp(folder: root) { app in
        try app.press("selectFolder")
        try app.find("OKButton", timeout: 90)
        try shoot(app, "dialog")
        try app.confirmPanel("dialog")
        try app.waitForText("statusText", "完了: 1 件", timeout: 120)
    }
}

func filesDialog() throws {
    try withApp(folder: root + "/files-dialog") { app in
        try app.press("selectFolder")
        try app.confirmPanel("chosen.png")
        try app.waitForText("statusText", "完了: 1 件", timeout: 120)
    }
}

func outputFolderDialog() throws {
    try withApp(input: root + "/output-dialog", folder: root) { app in
        try app.press("conversionOptions")
        try app.press("outputFolder")
        try app.confirmPanel("output-dialog-results")
        try app.waitForText("outputFolderPath", root + "/output-dialog-results")
        try app.press("optionsClose")
        try app.press("selectFolder")
        try app.waitForText("statusText", "完了: 1 件", timeout: 120)
    }
}

/// The panel suggests a name with the time.
func zipDialog() throws {
    try withApp(input: root + "/zip/128x128.png\n" + root + "/zip/example.png", folder: root + "/zip-dialog") { app in
        try app.press("conversionOptions")
        try app.press("createZip")
        try app.press("optionsClose")
        try app.press("selectFolder")
        try app.confirmPanel()
        try app.waitForText("statusText", "ZIP ファイルを作成しました", timeout: 120)
    }
}

/// Writes a profile to a file and reads it again.
func profileDialogs() throws {
    try withApp(folder: root + "/profile-dialogs") { app in
        try app.select("format-PNG")
        try app.press("advancedSettings")
        try app.find("setting-pngx_level").set(kAXValueAttribute, to: "3" as CFString)
        try app.waitForText("settingsChanged", "1 項目を変更")
        try app.press("profileExport")
        try app.confirmPanel()
        try app.waitForText("settingsMessage", "プロファイル \"current\" をエクスポートしました")

        try app.press("settingsReset")
        try app.waitForText("settingsChanged", "すべて既定値")
        try app.press("profileImport")
        try app.confirmPanel("colopresso-pngx-profile-current.json")
        try app.answer("保存")
        try app.waitForText("settingsMessage", "プロファイル \"imported\" をインポートしました")
        try app.waitForText("settingsChanged", "1 項目を変更")
    }
}

/// The files take long enough that the conversion cannot end by itself before.
func cancel() throws {
    let folder = root + "/cancel"

    try withApp(input: folder) { app in
        try app.press("selectFolder")
        try app.press("cancel")
        try app.waitForText("statusText", "キャンセルしました", timeout: 120)
        _ = try app.find("enabled selectFolder") { $0.identifier == "selectFolder" && $0.isEnabled }
        try shoot(app, "cancel")
    }

    let names = try FileManager.default.contentsOfDirectory(atPath: folder)
    let results = names.filter { $0.hasSuffix(".webp") }.count
    try expect(results < names.count - results, "all \(results) files were converted")
}

func themeSwitch() throws {
    try withApp { app in
        let before = try brightness(app)

        try app.press("themeButton")
        Thread.sleep(forTimeInterval: 1)
        let after = try brightness(app)
        try shoot(app, "theme-switched")
        try expect(abs(before - after) > 0.3, "brightness \(before) -> \(after)")
    }
}

/// The texts change at once, and the language is still there after the next start.
func appSettings() throws {
    let data = try newDataFolder()

    try withApp(data: data) { app in
        try app.waitForText("changedCount", "すべて既定値")
        try app.press("openSettings")
        let details = try app.find("buildInfo").text
        try expect(details.contains("libcolopresso: ") && details.contains("Build time: "), "the build information is: \(details)")
        try app.choose("English", in: "language")
        try app.waitForText("changedCount", "All defaults")
        try app.waitForText("statusText", "Ready")
        try shoot(app, "app-settings")
        Thread.sleep(forTimeInterval: 2)
    }
    try withApp(data: data) { app in
        try app.waitForText("changedCount", "All defaults")
        try app.select("format-PNG")
        try app.press("advancedSettings")
        try app.waitForText("settingsChanged", "All defaults")
        try shoot(app, "english")
    }
}

/// The settings of the Electron app must not come back with the next start. The language is the one of the Mac again.
func resetEverything() throws {
    let data = root + "/data-reset"
    let defaults = ["すべて既定値", "All defaults"]

    try withApp(data: data) { app in
        try app.waitForText("changedCount", "2 項目を変更")
        try app.press("openSettings")
        try app.press("resetEverything")
        try app.answer("リセット", sheetDepth: 1)
        try app.waitForText("statusText", anyOf: ["すべての設定をリセットしました", "All settings were reset"])
        try app.waitForText("changedCount", anyOf: defaults)
        try shoot(app, "reset-everything")
        Thread.sleep(forTimeInterval: 2)
    }
    try withApp(data: data) { app in
        try app.waitForText("changedCount", anyOf: defaults)
    }
    let stored = try String(contentsOfFile: data + "/settings.json", encoding: .utf8)
    try expect(!stored.contains("My profile"), "the profile was not deleted: \(stored)")
}

func advancedSettings() throws {
    try withApp { app in
        try app.select("format-PNG")
        try app.press("advancedSettings")
        let level = try app.find("setting-pngx_level")
        try shoot(app, "advanced-settings")

        try level.set(kAXValueAttribute, to: "9" as CFString)
        _ = try app.find("disabled settingsApply for an out-of-range value", timeout: 10) { $0.identifier == "settingsApply" && !$0.isEnabled }
        try level.set(kAXValueAttribute, to: "3" as CFString)
        try app.press("settingsApply")
        try app.waitForText("changedCount", "1 項目を変更")
    }
}

func profiles() throws {
    try withApp { app in
        try app.select("format-PNG")
        try app.press("advancedSettings")
        try app.find("setting-pngx_level").set(kAXValueAttribute, to: "3" as CFString)
        try app.waitForText("settingsChanged", "1 項目を変更")
        try app.press("profileSave")
        try app.find("the field for the name") { $0.role == kAXTextFieldRole && $0.sheetDepth == 2 }.set(kAXValueAttribute, to: "fast" as CFString)
        try app.answer("保存")
        try app.waitForText("settingsMessage", "プロファイル \"fast\" を保存しました")

        try app.press("settingsReset")
        try app.waitForText("settingsChanged", "すべて既定値")
        try app.choose("fast", in: "profiles")
        try app.waitForText("settingsChanged", "1 項目を変更")
        try shoot(app, "profiles")

        try app.press("profileDelete")
        try app.answer("削除")
        try app.waitForText("settingsMessage", "プロファイル \"fast\" を削除しました")
    }
}

func settingsPersistence() throws {
    let data = try newDataFolder()

    try withApp(data: data) { app in
        try app.select("format-PNG")
        try app.press("lossless")
        try app.waitForText("changedCount", "1 項目を変更")
        // The app saves a moment after the last change.
        Thread.sleep(forTimeInterval: 2)
    }
    try withApp(data: data) { app in
        try app.find("pngMode")
        try app.waitForText("changedCount", "1 項目を変更")
    }
}

/// The first start takes over the settings that the Electron app exported.
func electronSettings() throws {
    try withApp(data: root + "/data-electron") { app in
        try app.waitForText("changedCount", "2 項目を変更")
        try shoot(app, "electron-settings")
        let brightness = try brightness(app)
        try expect(brightness < 0.5, "the dark theme was not taken over: \(brightness)")
    }
}

/// The settings of the Electron app name the folder. They also ask for the originals to be deleted, which the folder turns off.
func outputFolder() throws {
    try withApp(input: root + "/output-folder", data: root + "/data-output-folder") { app in
        try app.waitForText("optionsSummary", "出力先: \(root)/output-folder-results")
        try app.press("selectFolder")
        try app.waitForText("statusText", "完了: 2 件", timeout: 120)
    }
}

func deleteOriginals() throws {
    try withApp(input: root + "/delete-originals") { app in
        try app.select("format-PNG")
        try app.press("conversionOptions")
        try app.press("deleteOriginals")
        try app.press("specifyThreads")
        try app.find("threadCount")
        try shoot(app, "conversion-options")
        try app.press("optionsClose")
        try app.waitForText("optionsSummary", "元のファイルと同じ場所に出力 / 元の PNG を削除")
        try app.press("selectFolder")
        try app.waitForText("statusText", "完了: 2 件", timeout: 120)
        try shoot(app, "delete-originals")
    }
}

func zip() throws {
    try withApp(input: root + "/zip/128x128.png\n" + root + "/zip/example.png", archive: root + "/results.zip") { app in
        try app.press("conversionOptions")
        try app.press("createZip")
        try app.press("optionsClose")
        try app.press("selectFolder")
        try app.waitForText("statusText", "ZIP ファイルを作成しました", timeout: 120)
    }
}

func copyError() throws {
    try withApp(input: root + "/copy-error") { app in
        let before = NSPasteboard.general.changeCount

        try app.press("selectFolder")
        try app.waitForText("statusText", "完了: 0 件 / 失敗: 1 件", timeout: 60)
        try shoot(app, "copy-error")
        try app.press("copyError")
        try app.waitForText("statusText", "エラーメッセージをクリップボードにコピーしました")
        try expect(NSPasteboard.general.changeCount > before, "nothing was copied")
    }
}

/// The window of Sparkle appears by itself and shows the text of the GitHub release.
func updateNotes() throws {
    guard let feed = ProcessInfo.processInfo.environment["E2E_FEED"] else { throw Failure("E2E_FEED is not set") }

    try withApp(feed: feed) { app in
        let notes = try app.find("the release notes", timeout: 60) { $0.role == kAXTextAreaRole }
        let text = notes.text

        try shoot(app, "update-notes")
        for expected in ["What's Changed", "Add Electron GUI E2E smoke test", "#352", "v14.2.2...v15.0.0"] {
            try expect(text.contains(expected), "\"\(expected)\" is not in: \(text)")
        }
    }
}

/// Sparkle replaces a copy of the app and starts the new version. The language of its window is the one of the Mac.
func installUpdate() throws {
    guard let feed = ProcessInfo.processInfo.environment["E2E_FEED"] else { throw Failure("E2E_FEED is not set") }

    let folder = URL(fileURLWithPath: root + "/install-update")
    let copy = folder.appendingPathComponent(bundle.lastPathComponent)
    let info = copy.appendingPathComponent("Contents/Info.plist")

    func version() -> String? { NSDictionary(contentsOf: info)?["CFBundleShortVersionString"] as? String }

    try FileManager.default.createDirectory(at: folder, withIntermediateDirectories: true)
    try FileManager.default.copyItem(at: bundle, to: copy)
    try expect(version() == "0.0.0", "the version before is \(version() ?? "unknown")")
    try withApp(copy, feed: feed) { app in
        let labels = ["アップデートをインストール", "Install Update"]
        try app.find("one of \(labels)", timeout: 60) { $0.role == kAXButtonRole && labels.contains($0.label) }.perform(kAXPressAction)
        try app.press("SUStatusInstallAndRelaunch", timeout: 120)
        try expect(poll(120) { app.isRunning ? nil : true } != nil, "the old version is still running")
    }

    let updated = try App(running: copy, timeout: 60)
    defer { updated.quit() }
    try updated.find("selectFolder", timeout: 60)
    try expect(version() == "99.0.0", "the version afterwards is \(version() ?? "unknown")")
    try shoot(updated, "install-update")
}

func expect(_ condition: Bool, _ message: String) throws {
    if !condition {
        throw Failure(message)
    }
}

func shoot(_ app: App, _ name: String) throws {
    Thread.sleep(forTimeInterval: 0.5)
    try app.picture().representation(using: .png, properties: [:])?.write(to: shots.appendingPathComponent(name + ".png"))
}

func brightness(_ app: App) throws -> Double {
    let picture = try app.picture()
    var total = 0.0
    var count = 0.0

    for y in stride(from: 0, to: picture.pixelsHigh, by: 20) {
        for x in stride(from: 0, to: picture.pixelsWide, by: 20) {
            guard let color = picture.colorAt(x: x, y: y)?.usingColorSpace(.deviceRGB) else { continue }
            total += (color.redComponent + color.greenComponent + color.blueComponent) / 3
            count += 1
        }
    }
    return total / max(count, 1)
}
