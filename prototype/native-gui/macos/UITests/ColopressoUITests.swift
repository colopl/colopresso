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
/// the converted files are validated afterwards by e2e/check_outputs.py.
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
        let panel = openPanel(app)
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

    /// macOS 27 reports the panel as a window, older versions as a dialog.
    private func openPanel(_ app: XCUIApplication) -> XCUIElement {
        if #available(macOS 27, *) {
            return app.windows["open-panel"].firstMatch
        }
        return app.dialogs["open-panel"].firstMatch
    }

    private func launch(input: String?) -> XCUIApplication {
        let app = XCUIApplication()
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
            XCTAssertEqual(popUp.value as? String, mode)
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
