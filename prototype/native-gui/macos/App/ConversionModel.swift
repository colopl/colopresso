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
    var thumbnail: NSImage?
}

struct ConversionRequest: Sendable {
    let format: UInt8
    let options: [String: Double]
    let protectedColors: [UInt8]
    let suffix: String
}

struct ConversionOutcome: Sendable {
    var inputSize = 0
    var outputSize = 0
    var error: String?
}

@MainActor
final class ConversionModel: ObservableObject {
    let store = SettingsStore()
    @Published var format: OutputFormat {
        didSet { store.selectedFormat = format }
    }
    @Published private var settings: [OutputFormat: FormatSettings]
    @Published private(set) var items: [FileItem] = []
    @Published private(set) var completed = 0
    @Published private(set) var isRunning = false
    @Published private(set) var status = Strings.text("statusReady")

    private var task: Task<Void, Never>?

    var current: FormatSettings {
        get { settings[format] ?? FormatSettings(format: format) }
        set {
            settings[format] = newValue
            store[format] = newValue
        }
    }

    init() {
        format = store.selectedFormat ?? .webp
        settings = Dictionary(uniqueKeysWithValues: OutputFormat.allCases.map { [store] in ($0, store[$0]) })
    }

    func start(_ urls: [URL]) {
        guard !isRunning else { return }

        let files = Self.collectPngFiles(urls)
        items = files.map { FileItem(url: $0) }
        completed = 0

        guard !files.isEmpty else {
            status = Strings.text("statusNoPng")
            return
        }

        let request = ConversionRequest(
            format: format.coreValue, options: current.values,
            protectedColors: current.protectedColors.flatMap(\.bytes), suffix: format.definition.suffix)
        isRunning = true
        status = Strings.text("statusRunning")
        task = Task { await run(request) }
    }

    func cancel() {
        task?.cancel()
    }

    private func run(_ request: ConversionRequest) async {
        var failures = 0

        for index in items.indices {
            if Task.isCancelled {
                break
            }

            let url = items[index].url
            items[index].state = .processing
            items[index].thumbnail = Self.thumbnail(url)

            let outcome = await Task.detached(priority: .userInitiated) {
                Self.process(url, request)
            }.value

            items[index].inputSize = outcome.inputSize
            items[index].outputSize = outcome.outputSize
            if let error = outcome.error {
                items[index].state = .failed(error)
                failures += 1
            } else {
                items[index].state = .done
            }
            completed = index + 1
        }

        if completed < items.count {
            status = Strings.text("statusCanceled")
        } else if failures > 0 {
            status = Strings.text("statusDoneWithFailures", ["count": items.count - failures, "failures": failures])
        } else {
            status = Strings.text("statusDone", ["count": items.count])
        }
        isRunning = false
    }

    nonisolated static func collectPngFiles(_ urls: [URL]) -> [URL] {
        var files: [URL] = []

        for url in urls {
            var isDirectory: ObjCBool = false
            guard FileManager.default.fileExists(atPath: url.path, isDirectory: &isDirectory) else { continue }

            if isDirectory.boolValue {
                let children = FileManager.default.enumerator(at: url, includingPropertiesForKeys: nil)
                while let child = children?.nextObject() as? URL {
                    files.append(child)
                }
            } else {
                files.append(url)
            }
        }

        return files
            .filter { $0.pathExtension.lowercased() == "png" }
            .sorted { $0.path < $1.path }
    }

    nonisolated static func process(_ url: URL, _ request: ConversionRequest) -> ConversionOutcome {
        var outcome = ConversionOutcome()

        do {
            let input = try Data(contentsOf: url)
            var output: UnsafeMutablePointer<UInt8>?
            var outputSize = 0
            let options = request.options.map { cgui_option_t(id: UnsafePointer(strdup($0.key)), value: $0.value) }
            defer { options.forEach { free(UnsafeMutablePointer(mutating: $0.id)) } }

            outcome.inputSize = input.count
            let result = input.withUnsafeBytes { (buffer: UnsafeRawBufferPointer) -> Int32 in
                cgui_convert(
                    request.format, options, options.count, request.protectedColors, request.protectedColors.count / 4,
                    buffer.bindMemory(to: UInt8.self).baseAddress, buffer.count, &output, &outputSize)
            }
            defer { cgui_free(output) }

            guard result == 0, let output else {
                outcome.error = String(cString: cgui_error_string(result))
                return outcome
            }

            let target = url.deletingPathExtension().path + request.suffix
            try Data(bytes: output, count: outputSize).write(to: URL(fileURLWithPath: target), options: .atomic)
            outcome.outputSize = outputSize
        } catch {
            outcome.error = error.localizedDescription
        }

        return outcome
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
