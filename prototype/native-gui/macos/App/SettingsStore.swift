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
    private static let version = 2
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

    var selectedFormat: OutputFormat? {
        get { (document["selectedFormat"] as? String).flatMap(OutputFormat.init) }
        set { update("selectedFormat", newValue?.rawValue) }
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
