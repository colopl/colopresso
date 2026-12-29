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

import Foundation

/// Keeps the settings in a JSON file with the layout of the exported-settings.json of the Electron app, so the first
/// start can take over the settings of an Electron version. Parts that this app does not use yet are kept as they are.
final class SettingsStore {
    static let version = 2
    private static let saveDelay = 0.3

    private let file: URL
    private var document: [String: Any]
    private var pendingSave: DispatchWorkItem?

    init() {
        let environment = ProcessInfo.processInfo.environment["COLOPRESSO_E2E_DATA_DIR"]
        let support = FileManager.default.urls(for: .applicationSupportDirectory, in: .userDomainMask)[0]
        let directory = environment.map { URL(fileURLWithPath: $0) } ?? support.appendingPathComponent("jp.colopl.colopresso.prototype")
        let electron = environment.map { URL(fileURLWithPath: $0) } ?? support.appendingPathComponent("colopresso")

        file = directory.appendingPathComponent("settings.json")
        document =
            Self.read(file) ?? Self.read(electron.appendingPathComponent("exported-settings.json")) ?? ["version": Self.version]
    }

    var theme: String? {
        get { document["theme"] as? String }
        set { update("theme", newValue) }
    }

    var language: Language? {
        get { (document["language"] as? String).flatMap(Language.init) }
        set { update("language", newValue?.rawValue) }
    }

    var selectedFormat: OutputFormat? {
        get { (document["selectedFormat"] as? String).flatMap(OutputFormat.init) }
        set { update("selectedFormat", newValue?.rawValue) }
    }

    var options: ConversionOptions {
        get { ConversionOptions(document["settings"] as? [String: Any] ?? [:]) }
        set { update("settings", newValue.merged(into: document["settings"] as? [String: Any] ?? [:])) }
    }

    subscript(format: OutputFormat) -> FormatSettings {
        get {
            let config = (formats[format.rawValue] as? [String: Any])?["config"] as? [String: Any]
            return config.map { FormatSettings(format: format, config: $0) } ?? FormatSettings(format: format)
        }
        set {
            var formats = formats
            var entry = formats[format.rawValue] as? [String: Any] ?? ["profiles": [String: Any]()]
            entry["config"] = newValue.config
            formats[format.rawValue] = entry
            update("formats", formats)
        }
    }

    /// The profiles of a format in the order of their names.
    func profiles(_ format: OutputFormat) -> [Profile] {
        let entry = formats[format.rawValue] as? [String: Any]
        let profiles = entry?["profiles"] as? [String: Any] ?? [:]

        return profiles.compactMap { name, config in
            (config as? [String: Any]).map { Profile(name: name, settings: FormatSettings(format: format, config: $0)) }
        }.sorted { $0.name < $1.name }
    }

    /// Adds or replaces a profile. nil removes it.
    func setProfile(_ name: String, _ settings: FormatSettings?, for format: OutputFormat) {
        var formats = formats
        var entry = formats[format.rawValue] as? [String: Any] ?? [:]
        var profiles = entry["profiles"] as? [String: Any] ?? [:]

        profiles[name] = settings?.config
        entry["profiles"] = profiles
        formats[format.rawValue] = entry
        update("formats", formats)
    }

    /// Forgets everything. The file stays, because the next start would take over the settings of the Electron app again.
    func reset() {
        document = [:]
        update("version", Self.version)
    }

    /// Writes changes that are still waiting for the delay.
    func flush() {
        guard let save = pendingSave else { return }
        save.perform()
        save.cancel()
    }

    private var formats: [String: Any] { document["formats"] as? [String: Any] ?? [:] }

    private func update(_ key: String, _ value: Any?) {
        document[key] = value
        pendingSave?.cancel()

        let save = DispatchWorkItem { [weak self] in self?.write() }
        pendingSave = save
        DispatchQueue.main.asyncAfter(deadline: .now() + Self.saveDelay, execute: save)
    }

    private func write() {
        pendingSave = nil
        do {
            try FileManager.default.createDirectory(at: file.deletingLastPathComponent(), withIntermediateDirectories: true)
            try JSONSerialization.data(withJSONObject: document, options: [.prettyPrinted, .sortedKeys])
                .write(to: file, options: .atomic)
        } catch {
            NSLog("The settings could not be saved: %@", error.localizedDescription)
        }
    }

    private static func read(_ url: URL) -> [String: Any]? {
        guard let data = try? Data(contentsOf: url),
            let document = try? JSONSerialization.jsonObject(with: data) as? [String: Any],
            document["version"] as? Int == version
        else { return nil }

        return document
    }
}

struct Profile: Identifiable {
    let name: String
    let settings: FormatSettings

    var id: String { name }
}

struct ProfileError: LocalizedError {
    let key: String
    var arguments: [String: String] = [:]

    var errorDescription: String? { Strings.text(key, arguments) }
}

/// The profile files that the Electron app exports and imports.
enum ProfileFile {
    static func encode(_ settings: FormatSettings) throws -> Data {
        let document: [String: Any] = [
            "version": SettingsStore.version, "format": settings.format.rawValue, "config": settings.config,
        ]
        return try JSONSerialization.data(withJSONObject: document, options: [.prettyPrinted, .sortedKeys])
    }

    static func decode(_ data: Data, for format: OutputFormat) throws -> FormatSettings {
        guard let document = try? JSONSerialization.jsonObject(with: data) as? [String: Any] else {
            throw ProfileError(key: "profileInvalid")
        }

        // Files of the first versions hold the settings without the outer object.
        let isCurrent = document["version"] is NSNumber
        if isCurrent && document["version"] as? Int != SettingsStore.version {
            throw ProfileError(key: "profileOtherVersion")
        }
        guard let stored = document[isCurrent ? "format" : "_formatId"] as? String else {
            throw ProfileError(key: "profileNoFormat")
        }
        guard stored == format.rawValue else {
            let name = OutputFormat(rawValue: stored)?.definition.name ?? stored
            let arguments = ["profileFormat": name, "currentFormat": format.definition.name]
            throw ProfileError(key: "profileOtherFormat", arguments: arguments)
        }
        guard let config = isCurrent ? document["config"] as? [String: Any] : document else {
            throw ProfileError(key: "profileInvalid")
        }
        return FormatSettings(format: format, config: config)
    }
}
