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
import ColopressoCore
import Foundation
import ImageIO
import SwiftUI
import UniformTypeIdentifiers

enum OutputFormat: String, CaseIterable, Identifiable {
    case webp, avif
    case png = "pngx"

    var id: String { rawValue }
    var coreValue: UInt8 { UInt8(FormatDefinition.all.firstIndex { $0.id == rawValue }!) }
    var definition: FormatDefinition { FormatDefinition.all[Int(coreValue)] }

    var symbol: String {
        switch self {
        case .webp: return "globe"
        case .avif: return "sparkles"
        case .png: return "paintpalette"
        }
    }

    var tint: Color {
        switch self {
        case .webp: return .blue
        case .avif: return .purple
        case .png: return .teal
        }
    }
}

struct FileItem: Identifiable {
    enum State: Equatable {
        case waiting
        case processing
        case done
        case failed(String)
    }

    let id = UUID()
    let url: URL
    var state: State = .waiting
    var inputSize = 0
    var outputSize = 0
    var milliseconds = 0
    var thumbnail: NSImage?
}

/// A text that follows the language, also after it was shown.
struct Message {
    let key: String
    var arguments: [String: CustomStringConvertible] = [:]

    var text: String { Strings.text(key, arguments) }
}

struct ConversionRequest: Sendable {
    let format: UInt8
    let options: [String: Double]
    let protectedColors: [UInt8]
    let threads: UInt32
}

struct ConversionOutcome: Sendable {
    var inputSize = 0
    var outputSize = 0
    var milliseconds = 0
    var error: String?
}

/// Holds the converted files until the user chose a name for the archive.
final class ZipArchive: @unchecked Sendable {
    private let archive = cgui_zip_create()

    deinit { cgui_zip_destroy(archive) }

    func add(_ name: String, _ data: UnsafePointer<UInt8>, _ size: Int) -> Bool {
        cgui_zip_add(archive, name, data, size)
    }

    func write(to url: URL) throws {
        var data: UnsafePointer<UInt8>?
        var size = 0

        guard cgui_zip_finish(archive, &data, &size), let data else { throw CocoaError(.fileWriteOutOfSpace) }
        // The archive keeps the memory, which is only read here.
        try Data(bytesNoCopy: UnsafeMutableRawPointer(mutating: data), count: size, deallocator: .none).write(to: url, options: .atomic)
    }
}

@MainActor
final class ConversionModel: ObservableObject {
    let store = SettingsStore()
    @Published var format: OutputFormat {
        didSet { store.selectedFormat = format }
    }
    @Published var options: ConversionOptions {
        didSet { store.options = options }
    }
    @Published private var settings: [OutputFormat: FormatSettings]
    @Published private(set) var items: [FileItem] = []
    @Published private(set) var completed = 0
    @Published private(set) var isRunning = false
    @Published private(set) var status = Message(key: "statusReady")
    @Published private(set) var language: Language
    @Published private(set) var isDark = false
    /// Whether the main window edits a copy of the settings, which must not change meanwhile.
    @Published var isEditing = false

    private var task: Task<Void, Never>?

    var current: FormatSettings {
        get { settings[format] ?? FormatSettings(format: format) }
        set {
            settings[format] = newValue
            store[format] = newValue
        }
    }

    init() {
        Language.current = store.language ?? .system
        language = .current
        format = store.selectedFormat ?? .webp
        options = store.options
        settings = Dictionary(uniqueKeysWithValues: OutputFormat.allCases.map { [store] in ($0, store[$0]) })
        // The settings of the Electron app can bring a language that the Mac does not know yet.
        if store.language != nil && language != .system {
            Language.setForSystemParts(language)
        }
    }

    /// Uses the stored theme, or the one of the Mac.
    func applyTheme() {
        let isSystemDark = NSApplication.shared.effectiveAppearance.bestMatch(from: [.darkAqua, .aqua]) == .darkAqua
        isDark = store.theme.map { $0 == "dark" } ?? isSystemDark
    }

    func toggleTheme() {
        isDark.toggle()
        store.theme = isDark ? "dark" : "light"
    }

    func choose(_ language: Language) {
        store.language = language
        Language.setForSystemParts(language)
        show(language)
    }

    private func show(_ language: Language) {
        Language.current = language
        self.language = language
    }

    /// Brings the app back to the state of its first start.
    func resetEverything() {
        store.reset()
        Language.setForSystemParts(nil)
        show(.system)
        format = .webp
        options = store.options
        settings = Dictionary(uniqueKeysWithValues: OutputFormat.allCases.map { ($0, store[$0]) })
        applyTheme()
        items = []
        status = Message(key: "resetEverythingDone")
    }

    func start(_ urls: [URL]) {
        guard !isRunning else { return }

        let files = Self.collectPngFiles(urls)
        items = files.map { FileItem(url: URL(fileURLWithPath: $0.path)) }
        completed = 0

        guard !files.isEmpty else {
            status = Message(key: "statusNoPng")
            return
        }

        let request = ConversionRequest(
            format: format.coreValue, options: current.values,
            protectedColors: current.protectedColors.flatMap(\.bytes), threads: UInt32(options.threads(format.definition)))
        let plan = OutputPlan(files, format.definition, options)
        isRunning = true
        status = Message(key: "statusRunning")
        task = Task { await run(request, plan) }
    }

    func copyError(_ message: String) {
        NSPasteboard.general.clearContents()
        NSPasteboard.general.setString(message, forType: .string)
        status = Message(key: "errorCopied")
    }

    func cancel() {
        task?.cancel()
    }

    private func run(_ request: ConversionRequest, _ plan: OutputPlan) async {
        let archive = plan.isArchive ? ZipArchive() : nil
        var failures = 0

        for index in items.indices {
            if Task.isCancelled {
                break
            }

            let entry = plan.entries[index]
            items[index].state = .processing
            items[index].thumbnail = Self.thumbnail(items[index].url)

            let outcome = await Task.detached(priority: .userInitiated) {
                Self.process(entry, request, archive)
            }.value

            items[index].inputSize = outcome.inputSize
            items[index].outputSize = outcome.outputSize
            items[index].milliseconds = outcome.milliseconds
            if let error = outcome.error {
                items[index].state = .failed(error)
                failures += 1
            } else {
                items[index].state = .done
            }
            completed = index + 1
        }

        if completed < items.count {
            status = Message(key: "statusCanceled")
        } else if failures > 0 {
            status = Message(key: "statusDoneWithFailures", arguments: ["count": items.count - failures, "failures": failures])
        } else {
            status = Message(key: "statusDone", arguments: ["count": items.count])
        }
        if let archive, completed == items.count, failures < items.count {
            await save(archive, hasFailures: failures > 0)
        }
        isRunning = false
    }

    private func save(_ archive: ZipArchive, hasFailures: Bool) async {
        guard let url = await Self.chooseArchive() else {
            status = Message(key: "saveCanceled")
            return
        }

        do {
            try archive.write(to: url)
            // The number of failures is more important than the archive.
            if !hasFailures {
                status = Message(key: "zipCreated")
            }
        } catch {
            status = Message(key: "zipFailed", arguments: ["path": url.path])
        }
    }

    private static func chooseArchive() async -> URL? {
        if let path = ProcessInfo.processInfo.environment["COLOPRESSO_E2E_ZIP"] {
            return URL(fileURLWithPath: path)
        }

        let formatter = DateFormatter()
        formatter.locale = Locale(identifier: "en_US_POSIX")
        formatter.dateFormat = "yyyy-MM-dd'T'HH-mm-ss"
        let panel = NSSavePanel()
        panel.nameFieldStringValue = "colopresso-\(formatter.string(from: Date())).zip"
        panel.allowedContentTypes = [.zip]
        return await panel.isConfirmed() ? panel.url : nil
    }

    nonisolated static func collectPngFiles(_ urls: [URL]) -> [SourceFile] {
        var files: [SourceFile] = []

        for url in urls {
            var isDirectory: ObjCBool = false
            guard FileManager.default.fileExists(atPath: url.path, isDirectory: &isDirectory) else { continue }

            if isDirectory.boolValue {
                let children = FileManager.default.enumerator(atPath: url.path)
                while let child = children?.nextObject() as? String {
                    files.append(SourceFile(path: url.appendingPathComponent(child).path, relativePath: child, isFromFolder: true))
                }
            } else {
                files.append(SourceFile(path: url.path, relativePath: url.lastPathComponent, isFromFolder: false))
            }
        }

        return files
            .filter { ($0.path as NSString).pathExtension.lowercased() == "png" }
            .sorted { $0.path < $1.path }
    }

    nonisolated static func process(_ entry: OutputPlan.Entry, _ request: ConversionRequest, _ archive: ZipArchive?) -> ConversionOutcome {
        var outcome = ConversionOutcome()

        do {
            let input = try Data(contentsOf: URL(fileURLWithPath: entry.source.path))
            var output: UnsafeMutablePointer<UInt8>?
            var outputSize = 0
            let options = request.options.map { cgui_option_t(id: UnsafePointer(strdup($0.key)), value: $0.value) }
            defer { options.forEach { free(UnsafeMutablePointer(mutating: $0.id)) } }

            outcome.inputSize = input.count
            let start = ContinuousClock.now
            let result = input.withUnsafeBytes { (buffer: UnsafeRawBufferPointer) -> Int32 in
                cgui_convert(
                    request.format, options, options.count, request.protectedColors, request.protectedColors.count / 4,
                    request.threads, buffer.bindMemory(to: UInt8.self).baseAddress, buffer.count, &output, &outputSize)
            }
            let elapsed = start.duration(to: .now)
            defer { cgui_free(output) }

            guard result == 0, let output else {
                outcome.error = String(cString: cgui_error_string(result))
                return outcome
            }

            if let archive {
                guard archive.add(entry.target, output, outputSize) else { throw CocoaError(.fileWriteOutOfSpace) }
            } else {
                try write(Data(bytes: output, count: outputSize), entry)
            }
            outcome.outputSize = outputSize
            outcome.milliseconds = Int((elapsed / .milliseconds(1)).rounded())
        } catch {
            outcome.error = error.localizedDescription
        }

        return outcome
    }

    /// Deletes the original only after its result is complete on the disk.
    nonisolated private static func write(_ data: Data, _ entry: OutputPlan.Entry) throws {
        let target = URL(fileURLWithPath: entry.target)

        try FileManager.default.createDirectory(at: target.deletingLastPathComponent(), withIntermediateDirectories: true)
        try data.write(to: target, options: .atomic)
        if entry.deletesOriginal {
            do {
                try FileManager.default.removeItem(atPath: entry.source.path)
            } catch {
                throw DeletionError(path: entry.source.path)
            }
        }
    }

    nonisolated static func thumbnail(_ url: URL) -> NSImage? {
        let options: [CFString: Any] = [
            kCGImageSourceCreateThumbnailFromImageAlways: true,
            kCGImageSourceThumbnailMaxPixelSize: 80,
        ]
        guard let source = CGImageSourceCreateWithURL(url as CFURL, nil),
            let image = CGImageSourceCreateThumbnailAtIndex(source, 0, options as CFDictionary)
        else { return nil }

        return NSImage(cgImage: image, size: .zero)
    }
}

extension NSSavePanel {
    /// Shows the panel on the main window, or on its sheet, and returns whether the user chose something.
    func isConfirmed() async -> Bool {
        var window = NSApplication.shared.mainWindow ?? NSApplication.shared.windows.first { $0.isVisible && $0.canBecomeMain }

        // Panels start where they were closed the last time, unless the E2E names a folder.
        directoryURL = ProcessInfo.processInfo.environment["COLOPRESSO_E2E_FOLDER"].map { URL(fileURLWithPath: $0) }
        while let sheet = window?.attachedSheet {
            window = sheet
        }

        let response = if let window { await beginSheetModal(for: window) } else { await begin() }
        // Otherwise the panel is still there when the next question appears.
        orderOut(nil)
        return response == .OK
    }
}

struct DeletionError: LocalizedError {
    let path: String

    var errorDescription: String? { Strings.text("deleteFailed", ["path": path]) }
}
