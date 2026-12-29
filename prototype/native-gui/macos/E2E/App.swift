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

/// The app under test. It does not take the focus when it starts.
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

    /// The copy of an app that something else started.
    init(running bundle: URL, timeout: TimeInterval) throws {
        let path = bundle.resolvingSymlinksInPath().path
        let found = poll(timeout) { () -> NSRunningApplication? in
            // The list only changes while the main run loop runs.
            RunLoop.main.run(until: Date().addingTimeInterval(0.1))
            return NSWorkspace.shared.runningApplications.first { $0.bundleURL?.resolvingSymlinksInPath().path == path && !$0.isTerminated }
        }

        guard let found else { throw Failure("\(path) is not running") }
        process = found
        element = Element(reference: AXUIElementCreateApplication(process.processIdentifier))
    }

    var isRunning: Bool { kill(process.processIdentifier, 0) == 0 }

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

    func select(_ identifier: String) throws {
        try select(find(identifier))
    }

    /// Selects the entry of a list that holds the element.
    func select(_ element: Element) throws {
        var entry = element

        while let parent = entry.parent {
            if entry.role == kAXRowRole {
                return try entry.set(kAXSelectedAttribute, to: kCFBooleanTrue)
            }
            // The columns and the icons of a file panel have no rows.
            if parent.role == kAXListRole {
                return try parent.set(kAXSelectedChildrenAttribute, to: [entry.reference] as CFArray)
            }
            entry = parent
        }
        throw Failure("the element is not in a list")
    }

    /// Chooses an entry of a pop-up button.
    func choose(_ entry: String, in identifier: String) throws {
        try press(identifier)
        try find("\(entry) in \(identifier)") { $0.role == kAXMenuItemRole && $0.label == entry }.perform(kAXPressAction)
        try waitForText(identifier, entry)
    }

    /// Presses a button of a question. It is a sheet, on the one with the settings of a format or on a window. SwiftUI
    /// drops the identifiers of these buttons.
    func answer(_ label: String, sheetDepth: Int = 2) throws {
        try find("the answer \(label)") { $0.role == kAXButtonRole && $0.label == label && $0.sheetDepth == sheetDepth }.perform(kAXPressAction)
    }

    /// Selects an entry of the file panel, unless there is nothing to select, and confirms the panel.
    func confirmPanel(_ entry: String? = nil) throws {
        if let entry {
            let element = try find("\(entry) in the panel", timeout: 90) { $0.role != kAXPopUpButtonRole && $0.text == entry }
            // The panel adds a preview and then reports an error, although it selected the file. The scenarios check
            // what it opened.
            try? select(element)
        }
        try press("OKButton", timeout: 90)
    }

    /// Expects the same text in one of the languages of the app.
    func waitForText(_ identifier: String, anyOf expected: [String]) throws {
        let isReached = poll(30) { search { $0.identifier == identifier && expected.contains($0.text) } }

        if isReached == nil {
            throw Failure("\(identifier) is \"\(try find(identifier).text)\", expected one of \(expected)")
        }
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
