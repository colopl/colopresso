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
import XCTest

/// Drives the real app through accessibility. E2E_DIR holds one prepared input folder per scenario;
/// the converted files are validated afterwards by e2e/check_outputs.py. E2E_FEED is the address of the appcast that
/// e2e/prepare_update.mjs wrote.
final class ColopressoUITests: XCTestCase {
    private static let pngModes = ["256 色パレット", "Limited RGBA4444", "Reduced RGBA32"]

    private var root: String { ProcessInfo.processInfo.environment["E2E_DIR"] ?? "" }

    override func setUp() {
        continueAfterFailure = false
        XCTAssertFalse(root.isEmpty, "E2E_DIR is not set")
    }

    func testWebp() { convertFolder("webp", format: "WebP") }
    func testAvif() { convertFolder("avif", format: "AVIF") }
    func testPngxPalette256() { convertFolder("pngx-palette256", format: "PNG", mode: "256 色パレット") }
    func testPngxLimited() { convertFolder("pngx-limited", format: "PNG", mode: "Limited RGBA4444") }
    func testPngxReduced() { convertFolder("pngx-reduced", format: "PNG", mode: "Reduced RGBA32") }

    /// Selects the folder in the real NSOpenPanel instead of using the test hook.
    func testRealFolderDialog() {
        let app = launch(input: nil)

        window(app).buttons["selectFolder"].firstMatch.click()
        // The panel is a window of its own, not a dialog.
        let panel = app.windows["open-panel"].firstMatch
        XCTAssertTrue(panel.waitForExistence(timeout: 120), "the open panel did not appear")
        app.typeKey("g", modifierFlags: [.command, .shift])
        Thread.sleep(forTimeInterval: 2)
        app.typeText(root + "/dialog")
        Thread.sleep(forTimeInterval: 1)
        attach(panel.screenshot(), "dialog")
        app.typeKey(.return, modifierFlags: [])
        Thread.sleep(forTimeInterval: 2)
        panel.buttons["OKButton"].firstMatch.click()
        waitForStatus(app, "完了: 1 件", timeout: 120)
    }

    func testThemeSwitch() throws {
        let app = launch(input: nil)
        let button = window(app).buttons["themeButton"].firstMatch
        XCTAssertTrue(button.waitForExistence(timeout: 30))

        let before = try brightness(app)
        button.click()
        Thread.sleep(forTimeInterval: 1)
        let after = try brightness(app)
        attach(app.windows.firstMatch.screenshot(), "theme-switched")
        XCTAssertGreaterThan(abs(before - after), 0.3, "brightness \(before) -> \(after)")
    }

    func testAdvancedSettings() {
        let app = launch(input: nil)

        window(app).staticTexts["format-PNG"].firstMatch.click()
        window(app).buttons["advancedSettings"].firstMatch.click()
        let level = window(app).textFields["setting-pngx_level"].firstMatch
        XCTAssertTrue(level.waitForExistence(timeout: 10), "the advanced settings did not appear")
        attach(app.windows.firstMatch.screenshot(), "advanced-settings")

        level.click()
        level.typeKey("a", modifierFlags: .command)
        level.typeText("9")
        XCTAssertFalse(window(app).buttons["settingsApply"].firstMatch.isEnabled, "an out-of-range value can be applied")
        level.typeKey("a", modifierFlags: .command)
        level.typeText("3")
        window(app).buttons["settingsApply"].firstMatch.click()
        XCTAssertTrue(window(app).staticTexts["1 項目を変更"].firstMatch.waitForExistence(timeout: 10), "the change was not applied")
    }

    /// Queries on the whole app also open every menu of the menu bar, which can take minutes on the Intel runners.
    private func window(_ app: XCUIApplication) -> XCUIElement {
        // SwiftUI derives the identifier from the scene id "main" and may add a suffix.
        app.windows.matching(NSPredicate(format: "identifier BEGINSWITH 'main'")).firstMatch
    }

    func testProfiles() {
        let app = launch(input: nil)

        window(app).staticTexts["format-PNG"].firstMatch.click()
        window(app).buttons["advancedSettings"].firstMatch.click()
        let level = window(app).textFields["setting-pngx_level"].firstMatch
        XCTAssertTrue(level.waitForExistence(timeout: 10), "the advanced settings did not appear")
        level.click()
        level.typeKey("a", modifierFlags: .command)
        level.typeText("3")

        window(app).buttons["profileSave"].firstMatch.click()
        // The name field has the focus, and Return presses the default button.
        Thread.sleep(forTimeInterval: 2)
        app.typeText("fast")
        app.typeKey(.return, modifierFlags: [])
        waitForText(app, "settingsMessage", "プロファイル \"fast\" を保存しました")

        window(app).buttons["settingsReset"].firstMatch.click()
        waitForText(app, "settingsChanged", "すべて既定値")
        let profiles = window(app).popUpButtons["profiles"].firstMatch
        profiles.click()
        app.typeKey(.downArrow, modifierFlags: [])
        app.typeKey(.return, modifierFlags: [])
        waitForText(app, "settingsChanged", "1 項目を変更")
        attach(app.windows.firstMatch.screenshot(), "profiles")

        window(app).buttons["profileDelete"].firstMatch.click()
        // The question is a sheet on top of the sheet with the settings.
        let confirm = window(app).sheets.sheets.buttons["削除"].firstMatch
        XCTAssertTrue(confirm.waitForExistence(timeout: 10), "the question did not appear")
        confirm.click()
        waitForText(app, "settingsMessage", "プロファイル \"fast\" を削除しました")
    }

    func testSettingsPersistence() {
        let data = root + "/data-" + UUID().uuidString
        let app = launch(input: nil, data: data)

        window(app).staticTexts["format-PNG"].firstMatch.click()
        window(app).switches["lossless"].firstMatch.click()
        waitForText(app, "changedCount", "1 項目を変更")
        // The app saves a moment after the last change.
        Thread.sleep(forTimeInterval: 2)
        app.terminate()

        let restarted = launch(input: nil, data: data)
        XCTAssertTrue(window(restarted).popUpButtons["pngMode"].firstMatch.waitForExistence(timeout: 10), "PNG is not selected")
        waitForText(restarted, "changedCount", "1 項目を変更")
    }

    /// The first start takes over the settings that the Electron app exported.
    func testElectronSettings() throws {
        let app = launch(input: nil, data: root + "/data-electron")

        waitForText(app, "changedCount", "2 項目を変更")
        XCTAssertLessThan(try brightness(app), 0.5, "the dark theme was not taken over")
        attach(app.windows.firstMatch.screenshot(), "electron-settings")
    }

    /// The settings of the Electron app name the folder. They also ask for the originals to be deleted, which the folder turns off.
    func testOutputFolder() {
        let app = launch(input: root + "/output-folder", data: root + "/data-output-folder")

        waitForText(app, "optionsSummary", "出力先: " + root + "/output-folder-results")
        window(app).buttons["selectFolder"].firstMatch.click()
        waitForStatus(app, "完了: 2 件", timeout: 120)
    }

    func testDeleteOriginals() {
        let app = launch(input: root + "/delete-originals")

        window(app).staticTexts["format-PNG"].firstMatch.click()
        openOptions(app)
        window(app).switches["deleteOriginals"].firstMatch.click()
        window(app).switches["specifyThreads"].firstMatch.click()
        XCTAssertTrue(window(app).textFields["threadCount"].firstMatch.waitForExistence(timeout: 10), "the number of threads did not appear")
        attach(app.windows.firstMatch.screenshot(), "conversion-options")
        window(app).buttons["optionsClose"].firstMatch.click()
        waitForText(app, "optionsSummary", "元のファイルと同じ場所に出力 / 元の PNG を削除")
        window(app).buttons["selectFolder"].firstMatch.click()
        waitForStatus(app, "完了: 2 件", timeout: 120)
        attach(app.windows.firstMatch.screenshot(), "delete-originals")
    }

    func testZip() {
        let app = launch(input: root + "/zip/128x128.png\n" + root + "/zip/example.png", archive: root + "/results.zip")

        openOptions(app)
        window(app).switches["createZip"].firstMatch.click()
        window(app).buttons["optionsClose"].firstMatch.click()
        window(app).buttons["selectFolder"].firstMatch.click()
        waitForStatus(app, "ZIP ファイルを作成しました", timeout: 120)
    }

    func testCopyError() {
        let app = launch(input: root + "/copy-error")

        window(app).buttons["selectFolder"].firstMatch.click()
        waitForStatus(app, "完了: 0 件 / 失敗: 1 件", timeout: 60)
        attach(app.windows.firstMatch.screenshot(), "copy-error")
        NSPasteboard.general.clearContents()
        window(app).buttons["copyError"].firstMatch.click()
        waitForStatus(app, "エラーメッセージをクリップボードにコピーしました", timeout: 10)
        XCTAssertFalse((NSPasteboard.general.string(forType: .string) ?? "").isEmpty, "nothing was copied")
    }

    private func openOptions(_ app: XCUIApplication) {
        window(app).buttons["conversionOptions"].firstMatch.click()
        XCTAssertTrue(window(app).buttons["optionsClose"].firstMatch.waitForExistence(timeout: 10), "the options did not appear")
    }

    /// The window of Sparkle appears by itself and shows the text of the GitHub release.
    func testUpdateNotes() throws {
        let feed = try XCTUnwrap(ProcessInfo.processInfo.environment["E2E_FEED"], "E2E_FEED is not set")
        let app = launch(input: nil, feed: feed)

        let notes = app.windows.textViews.firstMatch
        XCTAssertTrue(notes.waitForExistence(timeout: 60), "the update window did not appear")
        let text = notes.value as? String ?? ""
        attach(XCUIScreen.main.screenshot(), "update-notes")
        for expected in ["What's Changed", "Add Electron GUI E2E smoke test", "#352", "v14.2.2...v15.0.0"] {
            XCTAssertTrue(text.contains(expected), "\"\(expected)\" is not in: \(text)")
        }
    }

    private func waitForText(_ app: XCUIApplication, _ identifier: String, _ expected: String) {
        let element = window(app).staticTexts[identifier].firstMatch
        let matches = NSPredicate(format: "value == %@ OR label == %@", expected, expected)
        wait(for: [expectation(for: matches, evaluatedWith: element)], timeout: 30)
    }

    /// Every start gets settings of its own, unless a test passes a folder.
    private func launch(input: String?, data: String? = nil, feed: String? = nil, archive: String? = nil) -> XCUIApplication {
        let app = XCUIApplication()
        app.launchEnvironment["COLOPRESSO_E2E_DATA_DIR"] = data ?? root + "/data-" + UUID().uuidString
        app.launchEnvironment[feed == nil ? "COLOPRESSO_DISABLE_UPDATER" : "COLOPRESSO_E2E_FEED"] = feed ?? "1"
        app.launchEnvironment["COLOPRESSO_E2E_ZIP"] = archive
        if let input {
            app.launchEnvironment["COLOPRESSO_E2E_INPUT"] = input
        }
        app.launchArguments = ["-ApplePersistenceIgnoreState", "YES"]
        app.launch()
        app.activate()
        XCTAssertTrue(window(app).buttons["selectFolder"].firstMatch.waitForExistence(timeout: 60))
        return app
    }

    private func convertFolder(_ scenario: String, format: String, mode: String? = nil) {
        let app = launch(input: root + "/" + scenario)

        window(app).staticTexts["format-" + format].firstMatch.click()
        if let mode {
            let popUp = window(app).popUpButtons["pngMode"].firstMatch
            XCTAssertTrue(popUp.waitForExistence(timeout: 10), "the PNG mode did not appear")
            // The keys avoid a query for the menu items, which opens the menus of the menu bar as well.
            popUp.click()
            for _ in 0..<(Self.pngModes.firstIndex(of: mode) ?? 0) {
                app.typeKey(.downArrow, modifierFlags: [])
            }
            app.typeKey(.return, modifierFlags: [])
            let selected = expectation(for: NSPredicate(format: "value == %@", mode), evaluatedWith: popUp)
            wait(for: [selected], timeout: 30)
        }
        window(app).buttons["selectFolder"].firstMatch.click()
        waitForStatus(app, "完了: 4 件", timeout: 600)
        attach(app.windows.firstMatch.screenshot(), scenario)
    }

    private func waitForStatus(_ app: XCUIApplication, _ expected: String, timeout: TimeInterval) {
        let element = window(app).staticTexts["statusText"].firstMatch
        let deadline = Date().addingTimeInterval(timeout)
        var text = ""

        while Date() < deadline {
            text = element.exists ? ((element.value as? String).flatMap { $0.isEmpty ? nil : $0 } ?? element.label) : ""
            if text == expected {
                return
            }
            Thread.sleep(forTimeInterval: 0.5)
        }
        attach(XCUIScreen.main.screenshot(), "timeout")
        XCTFail("status is \"\(text)\", expected \"\(expected)\"")
    }

    private func brightness(_ app: XCUIApplication) throws -> Double {
        let bitmap = try XCTUnwrap(NSBitmapImageRep(data: app.windows.firstMatch.screenshot().pngRepresentation))
        var total = 0.0
        var count = 0.0

        for y in stride(from: 0, to: bitmap.pixelsHigh, by: 20) {
            for x in stride(from: 0, to: bitmap.pixelsWide, by: 20) {
                guard let color = bitmap.colorAt(x: x, y: y)?.usingColorSpace(.deviceRGB) else { continue }
                total += (color.redComponent + color.greenComponent + color.blueComponent) / 3
                count += 1
            }
        }
        return total / max(count, 1)
    }

    private func attach(_ screenshot: XCUIScreenshot, _ name: String) {
        let attachment = XCTAttachment(screenshot: screenshot)
        attachment.name = name
        attachment.lifetime = .keepAlways
        add(attachment)
    }
}
