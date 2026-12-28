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
    case webp = "WebP"
    case avif = "AVIF"
    case png = "PNG"

    var id: String { rawValue }

    var coreValue: UInt8 {
        switch self {
        case .webp: return UInt8(CGUI_FORMAT_WEBP)
        case .avif: return UInt8(CGUI_FORMAT_AVIF)
        case .png: return UInt8(CGUI_FORMAT_PNG)
        }
    }

    var outputSuffix: String {
        switch self {
        case .webp: return ".webp"
        case .avif: return ".avif"
        case .png: return "_optimized.png"
        }
    }

    var defaultQuality: Double {
        switch self {
        case .webp: return 80
        case .avif: return 50
        case .png: return 95
        }
    }

    var summary: String {
        switch self {
        case .webp: return "広い互換性"
        case .avif: return "最高の圧縮率"
        case .png: return "減色で最適化"
        }
    }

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

enum PngMode: UInt8, CaseIterable, Identifiable {
    case palette256 = 0
    case limited = 1
    case reduced = 2

    var id: UInt8 { rawValue }

    var label: String {
        switch self {
        case .palette256: return "256 色パレット"
        case .limited: return "Limited RGBA4444"
        case .reduced: return "Reduced RGBA32"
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

    var reductionText: String {
        guard inputSize > 0 else { return "" }
        let percent = (Double(outputSize) / Double(inputSize) - 1) * 100
        return String(format: "%+.0f%%", percent)
    }
}

struct ConversionRequest: Sendable {
    let format: UInt8
    let quality: UInt8
    let lossless: Bool
    let mode: UInt8
    let suffix: String
}

struct ConversionOutcome: Sendable {
    var inputSize = 0
    var outputSize = 0
    var error: String?
}

@MainActor
final class ConversionModel: ObservableObject {
    @Published var format: OutputFormat = .webp {
        didSet { quality = format.defaultQuality }
    }
    @Published var quality: Double = OutputFormat.webp.defaultQuality
    @Published var lossless = false
    @Published var pngMode: PngMode = .palette256
    @Published private(set) var items: [FileItem] = []
    @Published private(set) var completed = 0
    @Published private(set) var isRunning = false
    @Published private(set) var status = "準備完了"

    private var task: Task<Void, Never>?

    func start(_ urls: [URL]) {
        guard !isRunning else { return }

        let files = Self.collectPngFiles(urls)
        items = files.map { FileItem(url: $0) }
        completed = 0

        guard !files.isEmpty else {
            status = "PNG ファイルが見つかりませんでした"
            return
        }

        let request = ConversionRequest(
            format: format.coreValue, quality: UInt8(quality.rounded()), lossless: lossless,
            mode: pngMode.rawValue, suffix: format.outputSuffix)
        isRunning = true
        status = "変換中"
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
            status = "キャンセルしました"
        } else if failures > 0 {
            status = "完了: \(items.count - failures) 件 / 失敗: \(failures) 件"
        } else {
            status = "完了: \(items.count) 件"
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

            outcome.inputSize = input.count
            let result = input.withUnsafeBytes { (buffer: UnsafeRawBufferPointer) -> Int32 in
                cgui_convert(
                    request.format, request.quality, request.lossless, request.mode,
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
