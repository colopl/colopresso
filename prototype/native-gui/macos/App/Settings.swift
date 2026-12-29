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

import ColopressoCore
import Foundation
import SwiftUI

/// The languages of the texts in shared/. The raw value is the name that the Electron app stores.
enum Language: String, CaseIterable, Identifiable {
    case ja = "ja-jp"
    case en = "en-us"

    private static let systemKey = "AppleLanguages"

    /// The language of the texts on screen.
    static var current = system

    /// The first language that the user chose for the Mac or in its settings for this app.
    static var system: Language {
        UserDefaults.standard.stringArray(forKey: systemKey)?.first?.hasPrefix("ja") == true ? .ja : .en
    }

    var id: String { rawValue }

    var name: String {
        switch self {
        case .ja: return Strings.text("languageJa")
        case .en: return Strings.text("languageEn")
        }
    }

    /// Changes the menus and the panels of the system as well, from the next start on. nil follows the Mac again.
    static func setForSystemParts(_ language: Language?) {
        if let language {
            UserDefaults.standard.set(["\(language)"], forKey: systemKey)
        } else {
            UserDefaults.standard.removeObject(forKey: systemKey)
        }
    }
}

/// The JSON files in shared/ hold everything that must be the same on every platform.
enum SharedResource {
    static func load<Value: Decodable>(_ name: String) -> [Language: Value] {
        guard let url = Bundle.main.url(forResource: name, withExtension: "json") else {
            fatalError("\(name).json is missing")
        }

        do {
            let document = try JSONSerialization.jsonObject(with: Data(contentsOf: url))
            return try Dictionary(
                uniqueKeysWithValues: Language.allCases.map { language in
                    let data = try JSONSerialization.data(withJSONObject: translate(document, to: language))
                    return (language, try JSONDecoder().decode(Value.self, from: data))
                })
        } catch {
            fatalError("\(name).json is invalid: \(error)")
        }
    }

    /// A text is an object with one entry per language, unless it is the same in all of them.
    private static func translate(_ value: Any, to language: Language) -> Any {
        switch value {
        case let entries as [String: Any]: return entries["\(language)"] ?? entries.mapValues { translate($0, to: language) }
        case let entries as [Any]: return entries.map { translate($0, to: language) }
        default: return value
        }
    }
}

enum Strings {
    private static let tables: [Language: [String: String]] = {
        let groups: [Language: [String: [String: String]]] = SharedResource.load("strings")
        return groups.mapValues { ($0["common"] ?? [:]).merging($0["macos"] ?? [:]) { $1 } }
    }()

    static func text(_ key: String, _ arguments: [String: CustomStringConvertible] = [:]) -> String {
        arguments.reduce(tables[Language.current]?[key] ?? key) { text, argument in
            text.replacingOccurrences(of: "{\(argument.key)}", with: argument.value.description)
        }
    }

    static func size(_ bytes: Int) -> String {
        coreText { cgui_format_size(UInt64(bytes), $0, $1) }
    }

    static func change(from inputSize: Int, to outputSize: Int) -> String {
        coreText { cgui_format_change(UInt64(inputSize), UInt64(outputSize), $0, $1) }
    }

    static var buildInfo: String {
        coreText(capacity: 1024) { cgui_build_info($0, $1) }
    }

    private static func coreText(capacity: Int = 32, _ write: (UnsafeMutablePointer<CChar>, Int) -> Void) -> String {
        var buffer = [CChar](repeating: 0, count: capacity)
        write(&buffer, buffer.count)
        return String(cString: buffer)
    }
}

/// One entry of shared/formats.json. The position in the file is the CGUI_FORMAT value.
struct FormatDefinition: Decodable {
    struct Quality: Decodable {
        struct Follower: Decodable {
            let field: String
            let offset: Double
        }

        let field: String
        let follower: Follower?
    }

    struct Lossless: Decodable {
        let field: String
        let value: Double
    }

    let id: String
    let name: String
    let summary: String
    /// The end of the name for a result next to its original.
    let suffix: String
    let fileExtension: String
    /// Whether the number of threads can be chosen.
    let hasThreadCount: Bool
    let quality: Quality
    let lossless: Lossless

    private static let definitions: [Language: [FormatDefinition]] = SharedResource.load("formats")

    static var all: [FormatDefinition] { definitions[.current] ?? [] }
}

/// Definitions in shared/settings.json. The default values come from the library through the core.
struct SettingCondition: Decodable {
    let id: String
    let values: [Double]

    private enum CodingKeys: String, CodingKey {
        case id
        case values = "in"
    }
}

struct SettingVariant: Decodable {
    let when: SettingCondition
    let min: Double?
    let max: Double?
    let note: String?
    let enabledWhen: SettingCondition?
}

struct SettingOption: Decodable {
    let value: Double
    let label: String
    /// Other settings to change while this option is selected. The values before come back afterwards.
    let sets: [String: Double]?
}

struct SettingField: Decodable, Identifiable {
    enum Kind: String, Decodable {
        case slider, number, toggle, select, colors
    }

    let id: String
    let type: Kind
    let label: String
    let min: Double?
    let max: Double?
    let step: Double?
    let note: String?
    let options: [SettingOption]?
    let visibleWhen: SettingCondition?
    let enabledWhen: SettingCondition?
    let variants: [SettingVariant]?

    var fractionDigits: Int {
        guard let step, step < 1 else { return 0 }
        return step < 0.1 ? 2 : 1
    }
}

struct SettingSection: Decodable, Identifiable {
    let id: String
    let label: String
    let note: String?
    let collapsed: Bool?
    let visibleWhen: SettingCondition?
    let enabledWhen: SettingCondition?
    let fields: [SettingField]
}

struct ProtectedColor: Equatable, Identifiable {
    let id = UUID()
    var red: UInt8 = 0
    var green: UInt8 = 0
    var blue: UInt8 = 0
    var alpha: UInt8 = 255

    static func == (lhs: Self, rhs: Self) -> Bool { lhs.bytes == rhs.bytes }

    var bytes: [UInt8] { [red, green, blue, alpha] }
    var hex: String { String(format: "#%02X%02X%02X", red, green, blue) }

    var color: Color {
        get {
            Color(
                .sRGB, red: Double(red) / 255, green: Double(green) / 255, blue: Double(blue) / 255,
                opacity: Double(alpha) / 255)
        }
        set {
            guard let value = NSColor(newValue).usingColorSpace(.sRGB) else { return }
            red = Self.byte(value.redComponent)
            green = Self.byte(value.greenComponent)
            blue = Self.byte(value.blueComponent)
            alpha = Self.byte(value.alphaComponent)
        }
    }

    private static func byte(_ component: CGFloat) -> UInt8 {
        UInt8((Swift.min(Swift.max(component, 0), 1) * 255).rounded())
    }
}

struct FormatSettings: Equatable {
    static let maxProtectedColors = 256
    private static let reductionType = "pngx_lossy_type"
    private static let limitedType = 1.0
    private static let ditherLevel = "pngx_lossy_dither_level"
    private static let ditherAuto = "pngx_lossy_dither_auto"
    private static let catalog: [Language: [String: [SettingSection]]] = SharedResource.load("settings")

    let format: OutputFormat
    private(set) var values: [String: Double]
    var protectedColors: [ProtectedColor] = []
    /// The values that the selected options replaced.
    private var replaced: [String: Double] = [:]

    init(format: OutputFormat) {
        self.format = format
        values = [:]
        for field in Self.fields(format) where field.type != .colors {
            values[field.id] = Self.libraryDefault(format, field)
        }
    }

    /// Reads the `config` of a stored setting or profile. Fields that are missing or invalid keep the default.
    init(format: OutputFormat, config: [String: Any]) {
        self.init(format: format)
        // The reduction type comes first, because the ranges of other fields depend on it.
        for field in Self.fields(format).sorted(by: { $0.type == .select && $1.type != .select }) {
            switch field.type {
            case .toggle:
                if let value = config[field.id] as? Bool {
                    values[field.id] = value ? 1 : 0
                }
            case .select:
                if let value = Self.number(config[field.id]), field.options?.contains(where: { $0.value == value }) == true {
                    values[field.id] = value
                }
            case .colors:
                protectedColors = Self.colors(config[field.id])
            case .slider, .number:
                if field.id == Self.ditherLevel {
                    readDither(config)
                } else if let value = Self.number(config[field.id]) {
                    let range = range(field)
                    values[field.id] = min(max(value, range.lowerBound), range.upperBound)
                }
            }
        }
    }

    /// The form in which the Electron app stores and exports the settings of a format.
    var config: [String: Any] {
        var config: [String: Any] = [:]

        for field in Self.fields(format) {
            switch field.type {
            case .toggle: config[field.id] = self[field.id] != 0
            case .colors:
                config[field.id] = protectedColors.map {
                    ["r": Int($0.red), "g": Int($0.green), "b": Int($0.blue), "a": Int($0.alpha)]
                }
            default: config[field.id] = self[field.id]
            }
        }
        if values[Self.ditherLevel] != nil {
            let isAutomatic = self[Self.reductionType] == Self.limitedType && self[Self.ditherAuto] != 0
            let level = self[Self.ditherLevel]

            // A stored 1 means 100%, because values up to 1 are fractions.
            config[Self.ditherLevel] = isAutomatic ? -1.0 : level == 1 ? 0.01 : level
            config[Self.ditherAuto] = isAutomatic
        }
        return config
    }

    /// Whether both are stored in the same way. Values without an effect, such as the level of an automatic dither, may differ.
    func isEquivalent(to other: Self) -> Bool {
        Self(format: format, config: config) == Self(format: other.format, config: other.config)
    }

    private mutating func readDither(_ config: [String: Any]) {
        guard let level = Self.number(config[Self.ditherLevel]) else { return }

        let isLimited = values[Self.reductionType] == Self.limitedType
        values[Self.ditherAuto] = isLimited && (level < 0 || config[Self.ditherAuto] as? Bool == true) ? 1 : 0
        if level >= 0 {
            values[Self.ditherLevel] = min((level <= 1 ? level * 100 : level).rounded(), 100)
        }
    }

    static func number(_ value: Any?) -> Double? {
        guard let number = value as? NSNumber, CFGetTypeID(number) != CFBooleanGetTypeID() else { return nil }
        return number.doubleValue
    }

    private static func colors(_ value: Any?) -> [ProtectedColor] {
        let entries = (value as? [Any] ?? []).compactMap { $0 as? [String: Any] }

        func byte(_ value: Any?, _ fallback: UInt8) -> UInt8 {
            number(value).map { UInt8(min(max($0, 0), 255)) } ?? fallback
        }
        return entries.prefix(maxProtectedColors).map {
            ProtectedColor(red: byte($0["r"], 0), green: byte($0["g"], 0), blue: byte($0["b"], 0), alpha: byte($0["a"], 255))
        }
    }

    static func == (lhs: Self, rhs: Self) -> Bool {
        lhs.format == rhs.format && lhs.protectedColors == rhs.protectedColors && lhs.values == rhs.values
    }

    static func sections(_ format: OutputFormat) -> [SettingSection] {
        catalog[.current]?[format.rawValue] ?? []
    }

    static func fields(_ format: OutputFormat) -> [SettingField] {
        sections(format).flatMap(\.fields)
    }

    /// Rounds away the float error, such as 0.78 stored as 0.7799999713897705.
    static func libraryDefault(_ format: OutputFormat, _ field: SettingField) -> Double {
        var value = 0.0
        guard cgui_option_default(format.coreValue, field.id, &value) else {
            fatalError("the core does not know \(field.id)")
        }

        let scale = pow(10, Double(field.fractionDigits))
        return (value * scale).rounded() / scale
    }

    subscript(id: String) -> Double {
        get { values[id] ?? 0 }
        set {
            let previous = values[id]
            values[id] = newValue
            if let previous, previous != newValue {
                applySideEffects(of: id, from: previous, to: newValue)
            }
        }
    }

    var changedText: String {
        changedCount == 0 ? Strings.text("allDefaults") : Strings.text("changedCount", ["count": changedCount])
    }

    /// The quality slider of the main window.
    var quality: Double {
        get { self[format.definition.quality.field] }
        set {
            let quality = format.definition.quality
            let value = newValue.rounded()

            self[quality.field] = value
            if let follower = quality.follower {
                self[follower.field] = max(value + follower.offset, 0)
            }
        }
    }

    /// The lossless switch of the main window.
    var lossless: Bool {
        get { self[format.definition.lossless.field] == format.definition.lossless.value }
        set {
            let lossless = format.definition.lossless
            self[lossless.field] = newValue ? lossless.value : 1 - lossless.value
        }
    }

    var changedCount: Int {
        Self.fields(format).filter { isVisible($0) && isChanged($0) }.count
    }

    /// The library default, or the value that the selected option of another setting implies.
    func baseline(_ field: SettingField) -> Double {
        for other in Self.fields(format) {
            let selected = other.options?.first { $0.value == values[other.id] }
            if let implied = selected?.sets?[field.id] {
                return implied
            }
        }
        return Self.libraryDefault(format, field)
    }

    func isChanged(_ field: SettingField) -> Bool {
        field.type == .colors ? !protectedColors.isEmpty : self[field.id] != baseline(field)
    }

    mutating func reset(_ field: SettingField) {
        if field.type == .colors {
            protectedColors = []
        } else {
            self[field.id] = baseline(field)
        }
    }

    func isVisible(_ field: SettingField) -> Bool {
        let section = Self.sections(format).first { $0.fields.contains { $0.id == field.id } }
        return holds(section?.visibleWhen) && holds(field.visibleWhen)
    }

    func isEnabled(_ field: SettingField) -> Bool {
        let section = Self.sections(format).first { $0.fields.contains { $0.id == field.id } }
        return holds(section?.enabledWhen) && holds(field.enabledWhen) && holds(variant(field)?.enabledWhen)
    }

    func holds(_ condition: SettingCondition?) -> Bool {
        guard let condition else { return true }
        return condition.values.contains(self[condition.id])
    }

    func note(_ field: SettingField) -> String? {
        variant(field)?.note ?? field.note
    }

    func range(_ field: SettingField) -> ClosedRange<Double> {
        let variant = variant(field)
        return (variant?.min ?? field.min ?? 0)...(variant?.max ?? field.max ?? Double(Int32.max))
    }

    private func variant(_ field: SettingField) -> SettingVariant? {
        field.variants?.first { holds($0.when) }
    }

    private mutating func applySideEffects(of id: String, from previous: Double, to value: Double) {
        let options = Self.fields(format).first { $0.id == id }?.options ?? []
        let left = options.first { $0.value == previous }?.sets ?? [:]
        let sets = options.first { $0.value == value }?.sets ?? [:]

        for target in Self.fields(format) {
            if let implied = sets[target.id] {
                if left[target.id] == nil {
                    replaced[target.id] = self[target.id]
                }
                self[target.id] = implied
            } else if left[target.id] != nil {
                // Settings that were stored with the option do not contain the earlier value.
                self[target.id] = replaced.removeValue(forKey: target.id) ?? Self.libraryDefault(format, target)
            }
        }
    }
}

extension SettingField {
    func text(_ value: Double) -> String {
        String(format: "%.\(fractionDigits)f", value)
    }
}
