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
import SwiftUI
import UniformTypeIdentifiers

@main
struct ColopressoPrototypeApp: App {
    var body: some Scene {
        Window("colopresso", id: "main") {
            ContentView()
                .frame(minWidth: 820, minHeight: 600)
        }
        .defaultSize(width: 900, height: 680)
    }
}

struct ContentView: View {
    @StateObject private var model = ConversionModel()
    @State private var isDark = NSApplication.shared.effectiveAppearance.bestMatch(from: [.darkAqua, .aqua]) == .darkAqua
    @State private var isTargeted = false

    private var selection: Binding<OutputFormat?> {
        Binding(
            get: { model.format },
            set: { value in
                if let value {
                    model.format = value
                }
            })
    }

    var body: some View {
        NavigationSplitView {
            sidebar
                .navigationSplitViewColumnWidth(220)
        } detail: {
            detail
        }
        .preferredColorScheme(isDark ? .dark : .light)
        .tint(model.format.tint)
    }

    private var sidebar: some View {
        List(selection: selection) {
            Section("出力形式") {
                ForEach(OutputFormat.allCases) { format in
                    HStack(spacing: 10) {
                        Image(systemName: format.symbol)
                            .font(.system(size: 14, weight: .semibold))
                            .foregroundStyle(.white)
                            .frame(width: 28, height: 28)
                            .background(format.tint.gradient, in: RoundedRectangle(cornerRadius: 7))
                        VStack(alignment: .leading, spacing: 1) {
                            Text(format.rawValue).fontWeight(.medium)
                                .accessibilityIdentifier("format-\(format.rawValue)")
                            Text(format.summary).font(.caption).foregroundStyle(.secondary)
                        }
                    }
                    .padding(.vertical, 3)
                    .tag(format)
                }
            }
        }
        .disabled(model.isRunning)
        .safeAreaInset(edge: .bottom) {
            HStack(spacing: 10) {
                if let icon = NSImage(named: "icon") {
                    Image(nsImage: icon).resizable().frame(width: 32, height: 32)
                }
                VStack(alignment: .leading, spacing: 0) {
                    Text("colopresso").font(.headline)
                    Text("SwiftUI 試作").font(.caption).foregroundStyle(.secondary)
                }
                Spacer()
            }
            .padding(12)
        }
    }

    private var detail: some View {
        VStack(spacing: 0) {
            dropZone
                .padding([.horizontal, .top], 20)
            Form {
                settings
                files
            }
            .formStyle(.grouped)
            statusBar
        }
        .navigationTitle(model.format.rawValue)
        .navigationSubtitle(model.format.summary)
        .toolbar {
            ToolbarItem(placement: .primaryAction) {
                Button {
                    isDark.toggle()
                } label: {
                    Label("テーマ切替", systemImage: isDark ? "sun.max" : "moon")
                }
                .accessibilityIdentifier("themeButton")
            }
        }
    }

    private var dropZone: some View {
        VStack(spacing: 10) {
            Image(systemName: "photo.badge.arrow.down")
                .font(.system(size: 38, weight: .light))
                .foregroundStyle(model.format.tint.gradient)
            Text("PNG ファイルやフォルダをここにドロップ").font(.title3.weight(.medium))
            Button("フォルダを選択…", action: pickFolder)
                .buttonStyle(.borderedProminent)
                .controlSize(.large)
                .disabled(model.isRunning)
                .accessibilityIdentifier("selectFolder")
        }
        .frame(maxWidth: .infinity, minHeight: 170)
        .background(
            model.format.tint.opacity(isTargeted ? 0.18 : 0.06), in: RoundedRectangle(cornerRadius: 16)
        )
        .overlay {
            RoundedRectangle(cornerRadius: 16)
                .strokeBorder(model.format.tint.opacity(0.5), style: StrokeStyle(lineWidth: 1.5, dash: [7, 5]))
        }
        .dropDestination(for: URL.self) { urls, _ in
            model.start(urls)
            return true
        } isTargeted: { isTargeted = $0 }
        .animation(.easeOut(duration: 0.15), value: isTargeted)
    }

    @ViewBuilder private var settings: some View {
        Section("変換設定") {
            if model.format == .png {
                Picker("減色タイプ", selection: $model.pngMode) {
                    ForEach(PngMode.allCases) { mode in
                        Text(mode.label).tag(mode)
                    }
                }
                .accessibilityIdentifier("pngMode")
            }
            LabeledContent("品質") {
                HStack {
                    Slider(value: $model.quality, in: 0...100)
                        .accessibilityIdentifier("quality")
                    Text("\(Int(model.quality.rounded()))").monospacedDigit().frame(width: 32, alignment: .trailing)
                }
            }
            .disabled(model.lossless)
            Toggle("ロスレス圧縮", isOn: $model.lossless)
                .accessibilityIdentifier("lossless")
        }
        .disabled(model.isRunning)
    }

    @ViewBuilder private var files: some View {
        Section("ファイル") {
            if model.items.isEmpty {
                Text("変換したファイルがここに表示されます")
                    .foregroundStyle(.secondary)
                    .frame(maxWidth: .infinity, minHeight: 60)
            } else {
                ForEach(model.items) { item in
                    FileRow(item: item)
                }
            }
        }
    }

    private var statusBar: some View {
        HStack(spacing: 12) {
            Text(model.status).foregroundStyle(.secondary).accessibilityIdentifier("statusText")
            if model.isRunning {
                ProgressView(value: Double(model.completed), total: Double(max(model.items.count, 1)))
                Button("キャンセル", action: model.cancel)
                    .keyboardShortcut(.cancelAction)
                    .accessibilityIdentifier("cancel")
            } else {
                Spacer()
            }
        }
        .padding(.horizontal, 20)
        .frame(height: 44)
        .background(.bar)
    }

    private func pickFolder() {
        if let path = ProcessInfo.processInfo.environment["COLOPRESSO_E2E_INPUT"] {
            model.start([URL(fileURLWithPath: path)])
            return
        }

        let panel = NSOpenPanel()
        panel.canChooseDirectories = true
        panel.canChooseFiles = true
        panel.allowsMultipleSelection = true
        panel.allowedContentTypes = [.png, .folder]
        panel.begin { response in
            if response == .OK {
                model.start(panel.urls)
            }
        }
    }
}

struct FileRow: View {
    let item: FileItem

    var body: some View {
        HStack(spacing: 12) {
            Group {
                if let thumbnail = item.thumbnail {
                    Image(nsImage: thumbnail).resizable().aspectRatio(contentMode: .fill)
                } else {
                    Image(systemName: "photo").foregroundStyle(.tertiary)
                }
            }
            .frame(width: 36, height: 36)
            .clipShape(RoundedRectangle(cornerRadius: 6))
            VStack(alignment: .leading, spacing: 2) {
                Text(item.url.lastPathComponent).lineLimit(1).truncationMode(.middle)
                Text(detailText).font(.caption).foregroundStyle(.secondary)
            }
            Spacer()
            badge
        }
        .padding(.vertical, 2)
    }

    private var detailText: String {
        switch item.state {
        case .waiting: return "待機中"
        case .processing: return "処理中…"
        case .failed(let message): return message
        case .done:
            let input = Int64(item.inputSize).formatted(.byteCount(style: .file))
            let output = Int64(item.outputSize).formatted(.byteCount(style: .file))
            return "\(input) → \(output)"
        }
    }

    @ViewBuilder private var badge: some View {
        switch item.state {
        case .waiting: Image(systemName: "clock").foregroundStyle(.tertiary)
        case .processing: ProgressView().controlSize(.small)
        case .failed: Image(systemName: "exclamationmark.triangle.fill").foregroundStyle(.red)
        case .done:
            let color: Color = item.outputSize < item.inputSize ? .green : .orange
            Text(item.reductionText)
                .font(.callout.weight(.semibold)).monospacedDigit()
                .foregroundStyle(color)
                .padding(.horizontal, 10).padding(.vertical, 4)
                .background(color.opacity(0.15), in: Capsule())
        }
    }
}
