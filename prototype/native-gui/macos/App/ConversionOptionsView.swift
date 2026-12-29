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
import SwiftUI

/// Edits the settings that do not belong to a format. Changes apply at once.
struct ConversionOptionsView: View {
    @Binding var options: ConversionOptions
    @Environment(\.dismiss) private var dismiss

    private let maxThreads = Int(cgui_max_thread_count())

    var body: some View {
        VStack(spacing: 0) {
            Text(Strings.text("conversionOptions")).font(.headline)
                .frame(maxWidth: .infinity, alignment: .leading)
                .padding(.horizontal, 20)
                .padding(.vertical, 14)
            Divider()
            Form {
                Section(Strings.text("outputSection")) {
                    Toggle(isOn: Binding(get: { options.outputFolder != nil }, set: { $0 ? chooseFolder() : (options.outputFolder = nil) })) {
                        label("outputFolder", note: "outputFolderNote")
                    }
                    .accessibilityLabel(Strings.text("outputFolder"))
                    .accessibilityIdentifier("outputFolder")
                    if let folder = options.outputFolder {
                        LabeledContent {
                            Button(Strings.text("outputFolderChange"), action: chooseFolder).accessibilityIdentifier("outputFolderChange")
                        } label: {
                            Text(folder).lineLimit(1).truncationMode(.middle).foregroundStyle(.secondary)
                                .accessibilityIdentifier("outputFolderPath")
                        }
                    }
                    Toggle(isOn: $options.deletesOriginals) { label("deleteOriginals", note: "deleteOriginalsNote") }
                        .disabled(options.outputFolder != nil)
                        .accessibilityLabel(Strings.text("deleteOriginals"))
                        .accessibilityIdentifier("deleteOriginals")
                    Toggle(isOn: $options.createsZip) { label("createZip", note: "createZipNote") }
                        .disabled(options.outputFolder != nil)
                        .accessibilityLabel(Strings.text("createZip"))
                        .accessibilityIdentifier("createZip")
                }
                Section(Strings.text("threadsSection")) {
                    Toggle(isOn: Binding(get: { options.threadCount > 0 }, set: { options.threadCount = $0 ? Int(cgui_thread_count()) : 0 })) {
                        label("specifyThreads", note: "specifyThreadsNote")
                    }
                    .accessibilityLabel(Strings.text("specifyThreads"))
                    .accessibilityIdentifier("specifyThreads")
                    if options.threadCount > 0 {
                        LabeledContent(Strings.text("range", ["min": 1, "max": maxThreads])) {
                            HStack {
                                TextField(Strings.text("threadsSection"), value: threadCount, format: .number).labelsHidden().frame(width: 60)
                                    .accessibilityIdentifier("threadCount")
                                Stepper(Strings.text("threadsSection"), value: threadCount, in: 1...maxThreads).labelsHidden()
                            }
                        }
                    }
                    Toggle(isOn: $options.disablesWebpThreads) { label("disableWebpThreads", note: "disableWebpThreadsNote") }
                        .accessibilityLabel(Strings.text("disableWebpThreads"))
                        .accessibilityIdentifier("disableWebpThreads")
                }
            }
            .formStyle(.grouped)
            Divider()
            HStack {
                Spacer()
                Button(Strings.text("close")) { dismiss() }
                    .keyboardShortcut(.defaultAction)
                    .accessibilityIdentifier("optionsClose")
            }
            .padding(.horizontal, 20)
            .padding(.vertical, 12)
        }
        .frame(width: 560, height: 560)
    }

    private var threadCount: Binding<Int> {
        Binding(get: { min(options.threadCount, maxThreads) }, set: { options.threadCount = min(max($0, 1), maxThreads) })
    }

    private func label(_ key: String, note: String) -> some View {
        VStack(alignment: .leading, spacing: 2) {
            Text(Strings.text(key))
            Text(Strings.text(note)).font(.caption).foregroundStyle(.secondary)
        }
    }

    private func chooseFolder() {
        let panel = NSOpenPanel()
        panel.canChooseDirectories = true
        panel.canChooseFiles = false
        panel.canCreateDirectories = true
        Task {
            if await panel.isConfirmed(), let url = panel.url {
                options.outputFolder = url.path
            }
        }
    }
}
