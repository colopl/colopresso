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
    @StateObject private var updater = Updater()

    var body: some Scene {
        Window("colopresso", id: "main") {
            ContentView()
                .frame(minWidth: 820, minHeight: 600)
        }
        .defaultSize(width: 900, height: 680)
        .commands {
            CommandGroup(after: .appInfo) {
                Button(Strings.text("checkForUpdates"), action: updater.check).disabled(!updater.canCheck)
            }
        }
    }
}

struct ContentView: View {
    @StateObject private var model = ConversionModel()
    @State private var isDark = false
    @State private var isTargeted = false
    @State private var showsAdvancedSettings = false
    @State private var showsOptions = false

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
        .onAppear {
            let isSystemDark = NSApplication.shared.effectiveAppearance.bestMatch(from: [.darkAqua, .aqua]) == .darkAqua
            isDark = model.store.theme.map { $0 == "dark" } ?? isSystemDark
        }
        .onReceive(NotificationCenter.default.publisher(for: NSApplication.willTerminateNotification)) { _ in
            model.store.flush()
        }
        .sheet(isPresented: $showsAdvancedSettings) {
            AdvancedSettingsView(settings: model.current, store: model.store) { model.current = $0 }
        }
        .sheet(isPresented: $showsOptions) {
            ConversionOptionsView(options: $model.options)
        }
    }

    private var sidebar: some View {
        List(selection: selection) {
            Section(Strings.text("outputFormat")) {
                ForEach(OutputFormat.allCases) { format in
                    HStack(spacing: 10) {
                        FormatIcon(format: format)
                        VStack(alignment: .leading, spacing: 1) {
                            Text(format.definition.name).fontWeight(.medium)
                                .accessibilityIdentifier("format-\(format.definition.name)")
                            Text(format.definition.summary).font(.caption).foregroundStyle(.secondary)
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
                    Text(Strings.text("prototype")).font(.caption).foregroundStyle(.secondary)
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
        .navigationTitle(model.format.definition.name)
        .navigationSubtitle(model.format.definition.summary)
        .toolbar {
            ToolbarItem(placement: .primaryAction) {
                Button {
                    isDark.toggle()
                    model.store.theme = isDark ? "dark" : "light"
                } label: {
                    Label(Strings.text("toggleTheme"), systemImage: isDark ? "sun.max" : "moon")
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
            Text(Strings.text("dropHint")).font(.title3.weight(.medium))
            Button(Strings.text("selectFolder"), action: pickFolder)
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
        Section(Strings.text("settingsSection")) {
            if model.format == .png, let field = FormatSettings.fields(.png).first(where: { $0.id == "pngx_lossy_type" }) {
                Picker(field.label, selection: $model.current["pngx_lossy_type"]) {
                    ForEach(field.options ?? [], id: \.value) { option in
                        Text(option.label).tag(option.value)
                    }
                }
                .accessibilityIdentifier("pngMode")
            }
            LabeledContent(Strings.text("quality")) {
                HStack {
                    Slider(value: $model.current.quality, in: 0...100)
                        .accessibilityIdentifier("quality")
                    Text("\(Int(model.current.quality))").monospacedDigit().frame(width: 32, alignment: .trailing)
                }
            }
            .disabled(model.current.lossless)
            Toggle(Strings.text("lossless"), isOn: $model.current.lossless)
                .accessibilityIdentifier("lossless")
            LabeledContent {
                Button(Strings.text("openAdvancedSettings")) { showsAdvancedSettings = true }
                    .accessibilityIdentifier("advancedSettings")
            } label: {
                Text(model.current.changedText)
                    .foregroundStyle(.secondary)
                    .accessibilityIdentifier("changedCount")
            }
            LabeledContent {
                Button(Strings.text("openConversionOptions")) { showsOptions = true }
                    .accessibilityIdentifier("conversionOptions")
            } label: {
                Text(model.options.summary)
                    .lineLimit(1)
                    .truncationMode(.middle)
                    .foregroundStyle(.secondary)
                    .accessibilityIdentifier("optionsSummary")
            }
        }
        .disabled(model.isRunning)
    }

    @ViewBuilder private var files: some View {
        // The rows cannot have an identifier, because it would replace those of their buttons.
        Section {
            if model.items.isEmpty {
                Text(Strings.text("noFiles"))
                    .foregroundStyle(.secondary)
                    .frame(maxWidth: .infinity, minHeight: 60)
            } else {
                ForEach(model.items) { item in
                    FileRow(item: item, onCopyError: model.copyError)
                }
            }
        } header: {
            Text(Strings.text("filesSection")).accessibilityIdentifier("files")
        }
    }

    private var statusBar: some View {
        HStack(spacing: 12) {
            Text(model.status).foregroundStyle(.secondary).accessibilityIdentifier("statusText")
            if model.isRunning {
                ProgressView(value: Double(model.completed), total: Double(max(model.items.count, 1)))
                Button(Strings.text("cancel"), action: model.cancel)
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
            model.start(path.split(separator: "\n").map { URL(fileURLWithPath: String($0)) })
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

struct FormatIcon: View {
    let format: OutputFormat

    var body: some View {
        Image(systemName: format.symbol)
            .font(.system(size: 14, weight: .semibold))
            .foregroundStyle(.white)
            .frame(width: 28, height: 28)
            .background(format.tint.gradient, in: RoundedRectangle(cornerRadius: 7))
    }
}

struct FileRow: View {
    let item: FileItem
    let onCopyError: (String) -> Void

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
        case .waiting: return Strings.text("fileWaiting")
        case .processing: return Strings.text("fileProcessing")
        case .failed(let message): return message
        case .done:
            let sizes = (Strings.size(item.inputSize), Strings.size(item.outputSize))
            return Strings.text("sizeAndTime", ["inputSize": sizes.0, "outputSize": sizes.1, "timeMs": item.milliseconds])
        }
    }

    @ViewBuilder private var badge: some View {
        switch item.state {
        case .waiting: Image(systemName: "clock").foregroundStyle(.tertiary)
        case .processing: ProgressView().controlSize(.small)
        case .failed(let message):
            Button {
                onCopyError(message)
            } label: {
                Label(Strings.text("fileFailed"), systemImage: "doc.on.doc").font(.callout.weight(.semibold)).foregroundStyle(.red)
            }
            .buttonStyle(.plain)
            .help(Strings.text("copyErrorHint"))
            .accessibilityIdentifier("copyError")
        case .done:
            let color: Color = item.outputSize < item.inputSize ? .green : .orange
            Text(Strings.change(from: item.inputSize, to: item.outputSize))
                .font(.callout.weight(.semibold)).monospacedDigit()
                .foregroundStyle(color)
                .padding(.horizontal, 10).padding(.vertical, 4)
                .background(color.opacity(0.15), in: Capsule())
        }
    }
}
