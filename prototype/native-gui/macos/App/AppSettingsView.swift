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
import SwiftUI

/// The settings of the app itself, which have nothing to do with a conversion.
struct AppSettingsView: View {
    @ObservedObject var model: ConversionModel
    @State private var isResetting = false

    var body: some View {
        Form {
            Section {
                Picker(Strings.text("language"), selection: Binding(get: { model.language }, set: model.choose)) {
                    ForEach(Language.allCases) { language in
                        Text(language.name).tag(language)
                    }
                }
                .accessibilityIdentifier("language")
            }
            Section(Strings.text("buildInfo")) {
                VStack(alignment: .leading, spacing: 6) {
                    Text(Strings.text("version", ["version": version]))
                    Text(Strings.buildInfo).font(.callout).foregroundStyle(.secondary).accessibilityIdentifier("buildInfo")
                    if let emulated {
                        Text(emulated).foregroundStyle(.orange)
                    }
                }
                .textSelection(.enabled)
            }
            Section(Strings.text("resetSection")) {
                LabeledContent {
                    Button(Strings.text("resetEverything"), role: .destructive) { isResetting = true }
                        .accessibilityIdentifier("resetEverything")
                } label: {
                    Text(Strings.text("resetEverythingNote")).foregroundStyle(.secondary)
                }
            }
        }
        .formStyle(.grouped)
        .disabled(model.isRunning || model.isEditing)
        .frame(width: 560, height: 520)
        .navigationTitle(Strings.text("settings"))
        .preferredColorScheme(model.isDark ? .dark : .light)
        .alert(Strings.text("resetEverythingConfirm"), isPresented: $isResetting) {
            Button(Strings.text("resetEverythingAction"), role: .destructive, action: model.resetEverything)
                .accessibilityIdentifier("resetEverythingConfirm")
            Button(Strings.text("cancel"), role: .cancel) {}
        }
    }

    private var version: String {
        Bundle.main.object(forInfoDictionaryKey: "CFBundleShortVersionString") as? String ?? ""
    }

    private var emulated: String? {
        let (architecture, native) = (String(cString: cgui_architecture()), String(cString: cgui_native_architecture()))
        return architecture == native ? nil : Strings.text("emulated", ["architecture": architecture, "nativeArchitecture": native])
    }
}
