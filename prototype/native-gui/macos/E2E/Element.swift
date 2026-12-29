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

import ApplicationServices
import Foundation

struct Failure: Error, CustomStringConvertible {
    let description: String

    init(_ description: String) { self.description = description }
}

/// Repeats the function until it returns a value, for as long as the timeout allows.
func poll<T>(_ timeout: TimeInterval, _ function: () throws -> T?) rethrows -> T? {
    let deadline = Date().addingTimeInterval(timeout)

    while true {
        if let value = try function() {
            return value
        }
        if Date() > deadline {
            return nil
        }
        Thread.sleep(forTimeInterval: 0.2)
    }
}

/// An element of the app, as the accessibility API shows it to assistive technology.
struct Element {
    let reference: AXUIElement

    var role: String { self[kAXRoleAttribute] ?? "" }
    var identifier: String { self[kAXIdentifierAttribute] ?? "" }
    var isEnabled: Bool { self[kAXEnabledAttribute] ?? false }
    var parent: Element? { (self[kAXParentAttribute] as AXUIElement?).map(Element.init) }
    var windows: [Element] { elements(kAXWindowsAttribute) }
    var children: [Element] { elements(kAXChildrenAttribute) }

    /// The name that assistive technology reads.
    var label: String { nonempty(kAXTitleAttribute) ?? nonempty(kAXDescriptionAttribute) ?? "" }

    /// The contents of texts, fields and pop-up buttons.
    var text: String { nonempty(kAXValueAttribute) ?? label }

    /// How many sheets the element is in. A question of the settings is a sheet on their sheet.
    var sheetDepth: Int { (role == kAXSheetRole ? 1 : 0) + (parent?.sheetDepth ?? 0) }

    subscript<T>(attribute: String) -> T? {
        var value: CFTypeRef?

        AXUIElementCopyAttributeValue(reference, attribute as CFString, &value)
        return value.flatMap { $0 as? T }
    }

    private func nonempty(_ attribute: String) -> String? {
        (self[attribute] as String?).flatMap { $0.isEmpty ? nil : $0 }
    }

    private func elements(_ attribute: String) -> [Element] {
        (self[attribute] as [AXUIElement]? ?? []).map(Element.init)
    }

    func first(where matches: (Element) -> Bool) -> Element? {
        if matches(self) {
            return self
        }
        for child in children {
            if let found = child.first(where: matches) {
                return found
            }
        }
        return nil
    }

    func set(_ attribute: String, to value: CFTypeRef) throws {
        try check(AXUIElementSetAttributeValue(reference, attribute as CFString, value), "set \(attribute) of")
    }

    func perform(_ action: String) throws {
        let result = AXUIElementPerformAction(reference, action as CFString)

        // A button that closes its own window is gone before it can answer. The scenarios check what it did.
        if result != .success && poll(2, { role.isEmpty ? true : nil }) == nil {
            try check(result, "perform \(action) on")
        }
    }

    private func check(_ result: AXError, _ operation: String) throws {
        if result != .success {
            throw Failure("could not \(operation) \(summary): error \(result.rawValue)")
        }
    }

    private var summary: String {
        let value: Any? = self[kAXValueAttribute]
        let state = isEnabled ? "" : " (disabled)"

        return "\(role) id=\"\(identifier)\" label=\"\(label)\" value=\"\(value.map { "\($0)" } ?? "")\"\(state)"
    }

    /// The element and everything in it, one per line.
    func outline(_ depth: Int = 0) -> String {
        String(repeating: "  ", count: depth) + summary + "\n" + children.map { $0.outline(depth + 1) }.joined()
    }
}
