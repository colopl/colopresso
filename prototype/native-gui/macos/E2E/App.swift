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
import ScreenCaptureKit

/// Waits for a function that hands over its result later.
private func result<T>(of start: (@escaping (T?, Error?) -> Void) -> Void) throws -> T {
    let finished = DispatchSemaphore(value: 0)
    var outcome: Result<T, Error> = .failure(Failure("the system did not answer"))

    start { value, error in
        if let value {
            outcome = .success(value)
        } else if let error {
            outcome = .failure(error)
        }
        finished.signal()
    }
    _ = finished.wait(timeout: .now() + 60)
    return try outcome.get()
}

/// The app under test. It starts in the background and stays there.
final class App {
    private let process: NSRunningApplication
    private let element: Element

    init(_ bundle: URL, environment: [String: String]) throws {
        let configuration = NSWorkspace.OpenConfiguration()

        configuration.activates = false
        configuration.addsToRecentItems = false
        configuration.createsNewApplicationInstance = true
        configuration.arguments = ["-ApplePersistenceIgnoreState", "YES"]
        configuration.environment = environment
        process = try result { NSWorkspace.shared.openApplication(at: bundle, configuration: configuration, completionHandler: $0) }
        element = Element(reference: AXUIElementCreateApplication(process.processIdentifier))
    }

    func quit() {
        process.forceTerminate()
        _ = poll(10) { kill(process.processIdentifier, 0) == 0 ? nil : true }
    }

    /// The menu bar is not searched, because it is no part of a window.
    private func search(_ matches: (Element) -> Bool) -> Element? {
        for window in element.windows {
            if let found = window.first(where: matches) {
                return found
            }
        }
        return nil
    }

    func find(_ what: String, timeout: TimeInterval = 30, where matches: (Element) -> Bool) throws -> Element {
        guard let found = poll(timeout, { search(matches) }) else { throw Failure("\(what) not found") }
        return found
    }

    @discardableResult
    func find(_ identifier: String, timeout: TimeInterval = 30) throws -> Element {
        try find(identifier, timeout: timeout) { $0.identifier == identifier }
    }

    /// Presses a button or a switch as assistive technology does.
    func press(_ identifier: String, timeout: TimeInterval = 30) throws {
        try find("enabled \(identifier)", timeout: timeout) { $0.identifier == identifier && $0.isEnabled }.perform(kAXPressAction)
    }

    /// Selects the row of a list by the identifier of a text in it.
    func select(_ identifier: String) throws {
        var row = try find(identifier)

        while row.role != kAXRowRole {
            guard let parent = row.parent else { throw Failure("\(identifier) is not in a list") }
            row = parent
        }
        try row.set(kAXSelectedAttribute, to: kCFBooleanTrue)
    }

    /// Chooses an entry of a pop-up button.
    func choose(_ entry: String, in identifier: String) throws {
        try press(identifier)
        try find("\(entry) in \(identifier)") { $0.role == kAXMenuItemRole && $0.label == entry }.perform(kAXPressAction)
        try waitForText(identifier, entry)
    }

    /// Presses a button of the question on the sheet with the settings. SwiftUI drops the identifiers of these buttons.
    func answer(_ label: String) throws {
        try find("the answer \(label)") { $0.role == kAXButtonRole && $0.label == label && $0.sheetDepth == 2 }.perform(kAXPressAction)
    }

    func waitForText(_ identifier: String, _ expected: String, timeout: TimeInterval = 30) throws {
        var text = ""
        let isReached = poll(timeout) { () -> Bool? in
            text = search { $0.identifier == identifier }?.text ?? ""
            return text == expected ? true : nil
        }

        if isReached == nil {
            throw Failure("\(identifier) is \"\(text)\", expected \"\(expected)\"")
        }
    }

    func outline() -> String {
        element.windows.map { $0.outline() }.joined()
    }

    /// Draws only the windows of the app, so the picture is complete although other windows cover them.
    func picture() throws -> NSBitmapImageRep {
        let content = try result { SCShareableContent.getExcludingDesktopWindows(true, onScreenWindowsOnly: true, completionHandler: $0) }
        let windows = content.windows.filter { $0.owningApplication?.processID == process.processIdentifier }
        let frame = windows.map(\.frame).reduce(CGRect.null) { $0.union($1) }

        guard let display = content.displays.first(where: { $0.frame.intersects(frame) }) else { throw Failure("the app has no window on a display") }

        let area = frame.intersection(display.frame)
        let configuration = SCStreamConfiguration()
        configuration.sourceRect = area.offsetBy(dx: -display.frame.minX, dy: -display.frame.minY)
        configuration.width = Int(area.width)
        configuration.height = Int(area.height)
        configuration.showsCursor = false
        let filter = SCContentFilter(display: display, including: windows)
        return NSBitmapImageRep(
            cgImage: try result { SCScreenshotManager.captureImage(contentFilter: filter, configuration: configuration, completionHandler: $0) })
    }
}
