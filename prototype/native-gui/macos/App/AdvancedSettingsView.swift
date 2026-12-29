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

/// Edits a copy of the settings and hands it back when the user applies it.
struct AdvancedSettingsView: View {
    let store: SettingsStore
    let onApply: (FormatSettings) -> Void

    @Environment(\.dismiss) private var dismiss
    @State private var draft: FormatSettings
    @State private var expanded: Set<String> = []
    @State private var invalid: Set<String> = []
    /// Recreates the fields on reset, because an invalid text does not change the value it belongs to.
    @State private var resetCount = 0
    @State private var profiles: [Profile]
    @State private var message = ""
    @State private var isNaming = false
    /// Kept after the question closes, because SwiftUI may close it before it runs the action of the button.
    @State private var settingsToSave: FormatSettings?
    @State private var newName = ""
    @State private var isDeleting = false

    /// The settings when the dialog opened, which "(current settings)" brings back.
    private let original: FormatSettings

    init(settings: FormatSettings, store: SettingsStore, onApply: @escaping (FormatSettings) -> Void) {
        self.store = store
        self.onApply = onApply
        original = settings
        _draft = State(initialValue: settings)
        _profiles = State(initialValue: store.profiles(settings.format))
    }

    var body: some View {
        VStack(spacing: 0) {
            header
            profileBar
            Divider()
            Form {
                ForEach(FormatSettings.sections(draft.format)) { section in
                    if draft.holds(section.visibleWhen) {
                        sectionView(section)
                    }
                }
            }
            .formStyle(.grouped)
            .id(resetCount)
            Divider()
            footer
        }
        .frame(width: 640, height: FormatSettings.fields(draft.format).count > 8 ? 580 : 420)
        .tint(draft.format.tint)
    }

    private var header: some View {
        HStack(spacing: 10) {
            FormatIcon(format: draft.format)
            Text(Strings.text("advancedSettings", ["format": draft.format.definition.name])).font(.headline)
            Spacer()
            Text(draft.changedText)
                .font(.callout).foregroundStyle(.secondary)
                .accessibilityIdentifier("settingsChanged")
        }
        .padding(.horizontal, 20)
        .padding(.vertical, 12)
    }

    /// The profile with the settings on screen. There is at most one, because equal profiles cannot be saved.
    private var selectedProfile: Profile? {
        profiles.first { $0.settings.isEquivalent(to: draft) }
    }

    private var profileBar: some View {
        VStack(alignment: .leading, spacing: 6) {
            HStack(spacing: 8) {
                Picker(
                    Strings.text("profile"),
                    selection: Binding(
                        get: { selectedProfile?.name },
                        set: { name in show(profiles.first { $0.name == name }?.settings ?? original) })
                ) {
                    Text(Strings.text("currentSettings")).tag(String?.none)
                    ForEach(profiles) { profile in
                        Text(profile.name).tag(String?.some(profile.name))
                    }
                }
                .accessibilityIdentifier("profiles")
                Button(Strings.text("profileSave")) { askName(for: draft, suggestion: "") }
                    .disabled(!invalid.isEmpty)
                    .accessibilityIdentifier("profileSave")
                Button(Strings.text("profileDelete")) { isDeleting = true }
                    .disabled(selectedProfile == nil)
                    .accessibilityIdentifier("profileDelete")
                Button(Strings.text("profileExport")) { Task { await exportProfile() } }
                    .disabled(!invalid.isEmpty)
                    .accessibilityIdentifier("profileExport")
                Button(Strings.text("profileImport")) { Task { await importProfile() } }
                    .accessibilityIdentifier("profileImport")
            }
            if !message.isEmpty {
                Text(message).font(.callout).foregroundStyle(.secondary).accessibilityIdentifier("settingsMessage")
            }
        }
        .padding(.horizontal, 20)
        .padding(.bottom, 12)
        .alert(Strings.text("profileName"), isPresented: $isNaming) {
            TextField(Strings.text("profileName"), text: $newName).accessibilityIdentifier("profileNameInput")
            Button(Strings.text("save"), action: saveProfile).accessibilityIdentifier("profileNameSave")
            Button(Strings.text("cancel"), role: .cancel) {}
        }
        .alert(Strings.text("profileDeleteConfirm", ["name": selectedProfile?.name ?? ""]), isPresented: $isDeleting) {
            Button(Strings.text("profileDelete"), role: .destructive, action: deleteProfile)
                .accessibilityIdentifier("profileDeleteConfirm")
            Button(Strings.text("cancel"), role: .cancel) {}
        }
    }

    private func show(_ settings: FormatSettings) {
        draft = settings
        invalid = []
        message = ""
        resetCount += 1
    }

    /// Asks for a name unless another profile already has these settings.
    private func askName(for settings: FormatSettings, suggestion: String) {
        if let duplicate = profiles.first(where: { $0.settings.isEquivalent(to: settings) }) {
            message = Strings.text("profileDuplicate", ["name": duplicate.name])
            return
        }
        newName = suggestion
        settingsToSave = settings
        isNaming = true
    }

    private func saveProfile() {
        let name = newName.trimmingCharacters(in: .whitespacesAndNewlines)
        guard let settings = settingsToSave, !name.isEmpty else { return }

        let isImported = !settings.isEquivalent(to: draft)
        store.setProfile(name, settings, for: draft.format)
        profiles = store.profiles(draft.format)
        show(settings)
        message = Strings.text(isImported ? "profileImported" : "profileSaved", ["name": name])
    }

    private func deleteProfile() {
        guard let name = selectedProfile?.name else { return }

        store.setProfile(name, nil, for: draft.format)
        profiles = store.profiles(draft.format)
        message = Strings.text("profileDeleted", ["name": name])
    }

    private func exportProfile() async {
        let name = selectedProfile?.name ?? "current"
        let panel = NSSavePanel()
        panel.nameFieldStringValue = "colopresso-\(draft.format.rawValue)-profile-\(name).json"
        panel.allowedContentTypes = [.json]
        guard await panel.isConfirmed(), let url = panel.url else { return }

        do {
            try ProfileFile.encode(draft).write(to: url, options: .atomic)
            message = Strings.text("profileExported", ["name": name])
        } catch {
            message = Strings.text("profileExportFailed", ["error": error.localizedDescription])
        }
    }

    private func importProfile() async {
        let panel = NSOpenPanel()
        panel.allowedContentTypes = [.json]
        guard await panel.isConfirmed(), let url = panel.url else { return }

        do {
            let settings = try ProfileFile.decode(Data(contentsOf: url), for: draft.format)
            askName(for: settings, suggestion: Strings.text("importedProfile"))
        } catch {
            message = Strings.text("profileImportFailed", ["error": error.localizedDescription])
        }
    }

    private var footer: some View {
        HStack {
            Button(Strings.text("resetAll")) {
                show(FormatSettings(format: draft.format))
            }
            .disabled(draft.changedCount == 0 && invalid.isEmpty)
            .accessibilityIdentifier("settingsReset")
            Spacer()
            Button(Strings.text("cancel"), role: .cancel) { dismiss() }
                .keyboardShortcut(.cancelAction)
                .accessibilityIdentifier("settingsCancel")
            Button(Strings.text("apply")) {
                onApply(draft)
                dismiss()
            }
            .keyboardShortcut(.defaultAction)
            .disabled(!invalid.isEmpty)
            .accessibilityIdentifier("settingsApply")
        }
        .padding(.horizontal, 20)
        .padding(.vertical, 12)
    }

    @ViewBuilder private func sectionView(_ section: SettingSection) -> some View {
        if section.collapsed == true {
            Section {
                expandButton(section)
                if expanded.contains(section.id) {
                    rows(section)
                }
            }
        } else {
            Section {
                rows(section)
            } header: {
                LabelWithNote(label: section.label, note: section.note)
            }
        }
    }

    private func rows(_ section: SettingSection) -> some View {
        ForEach(section.fields.filter(draft.isVisible)) { field in
            SettingRow(field: field, settings: $draft, invalid: $invalid)
                .disabled(!draft.isEnabled(field))
        }
    }

    /// The whole row toggles the section. DisclosureGroup only reacts to its small triangle.
    private func expandButton(_ section: SettingSection) -> some View {
        let isExpanded = expanded.contains(section.id)

        return Button {
            withAnimation(.easeOut(duration: 0.15)) {
                if isExpanded {
                    expanded.remove(section.id)
                } else {
                    expanded.insert(section.id)
                }
            }
        } label: {
            HStack(spacing: 8) {
                Image(systemName: "chevron.right")
                    .font(.caption.weight(.semibold))
                    .foregroundStyle(.secondary)
                    .rotationEffect(.degrees(isExpanded ? 90 : 0))
                LabelWithNote(label: section.label, note: section.note).fontWeight(.medium)
                Spacer()
                Text(Strings.text("fieldCount", ["count": section.fields.count])).font(.caption).foregroundStyle(.secondary)
            }
            .contentShape(Rectangle())
        }
        .buttonStyle(.plain)
        .accessibilityValue(Strings.text(isExpanded ? "expanded" : "collapsed"))
        .accessibilityIdentifier("section-\(section.id)")
    }
}

private struct LabelWithNote: View {
    let label: String
    let note: String?

    var body: some View {
        VStack(alignment: .leading, spacing: 2) {
            Text(label)
            if let note {
                Text(note).font(.caption).fontWeight(.regular).foregroundStyle(.secondary)
            }
        }
    }
}

private struct SettingRow: View {
    let field: SettingField
    @Binding var settings: FormatSettings
    @Binding var invalid: Set<String>

    private var value: Binding<Double> {
        Binding(get: { settings[field.id] }, set: { settings[field.id] = $0 })
    }

    var body: some View {
        if field.type == .colors {
            ProtectedColorsRow(field: field, colors: $settings.protectedColors)
        } else {
            LabeledContent {
                HStack(spacing: 8) {
                    control
                    resetButton
                }
            } label: {
                LabelWithNote(label: field.label, note: settings.note(field))
            }
        }
    }

    @ViewBuilder private var control: some View {
        let range = settings.range(field)

        switch field.type {
        case .toggle:
            Toggle(field.label, isOn: Binding(get: { value.wrappedValue != 0 }, set: { value.wrappedValue = $0 ? 1 : 0 }))
                .labelsHidden()
                .toggleStyle(.switch)
                .accessibilityIdentifier("setting-\(field.id)")
        case .select:
            Picker(field.label, selection: value) {
                ForEach(field.options ?? [], id: \.value) { option in
                    Text(option.label).tag(option.value)
                }
            }
            .labelsHidden()
            .fixedSize()
            .accessibilityIdentifier("setting-\(field.id)")
        case .slider:
            Slider(value: Binding(get: { value.wrappedValue }, set: { value.wrappedValue = $0.rounded() }), in: range)
                .frame(width: 180)
                .accessibilityLabel(field.label)
                .accessibilityIdentifier("slider-\(field.id)")
            NumberField(field: field, value: value, range: range, invalid: $invalid)
        case .number:
            if field.max != nil {
                Text(field.text("range", range))
                    .font(.caption).foregroundStyle(.tertiary)
            }
            NumberField(field: field, value: value, range: range, invalid: $invalid)
            Stepper(field.label, value: value, in: range, step: field.step ?? 1)
                .labelsHidden()
        case .colors:
            EmptyView()
        }
    }

    private var resetButton: some View {
        Button {
            settings.reset(field)
        } label: {
            Image(systemName: "arrow.uturn.backward")
        }
        .buttonStyle(.borderless)
        .help(Strings.text("resetTo", ["value": baselineText]))
        .accessibilityLabel(Strings.text("resetField", ["label": field.label]))
        .accessibilityIdentifier("reset-\(field.id)")
        .opacity(settings.isChanged(field) ? 1 : 0)
        .disabled(!settings.isChanged(field))
    }

    private var baselineText: String {
        let baseline = settings.baseline(field)

        switch field.type {
        case .toggle: return Strings.text(baseline == 0 ? "off" : "on")
        case .select: return field.options?.first { $0.value == baseline }?.label ?? ""
        default: return field.text(baseline)
        }
    }
}

/// Keeps the typed text until it is a valid number, so a click on Apply never drops an edit.
private struct NumberField: View {
    let field: SettingField
    @Binding var value: Double
    let range: ClosedRange<Double>
    @Binding var invalid: Set<String>

    @State private var text = ""

    private var isInvalid: Bool { invalid.contains(field.id) }

    var body: some View {
        TextField(field.label, text: $text)
            .labelsHidden()
            .textFieldStyle(.roundedBorder)
            .multilineTextAlignment(.trailing)
            .monospacedDigit()
            .frame(width: field.max == nil ? 100 : 60)
            .foregroundStyle(isInvalid ? Color.red : Color.primary)
            .help(isInvalid ? field.text("rangeError", range) : "")
            .accessibilityIdentifier("setting-\(field.id)")
            .onAppear { text = field.text(value) }
            .onDisappear { invalid.remove(field.id) }
            .onChange(of: text) { validate() }
            .onChange(of: range) {
                // Another setting changed the range and maybe the value, so the old text is stale.
                text = field.text(value)
                if range.contains(value) {
                    invalid.remove(field.id)
                } else {
                    invalid.insert(field.id)
                }
            }
            .onChange(of: value) {
                if parsed != value {
                    text = field.text(value)
                }
            }
    }

    private var parsed: Double? {
        let trimmed = text.trimmingCharacters(in: .whitespaces)
        let number = field.fractionDigits == 0 ? Int(trimmed).map(Double.init) : Double(trimmed)

        return number.flatMap { range.contains($0) ? $0 : nil }
    }

    private func validate() {
        if let parsed {
            invalid.remove(field.id)
            if parsed != value {
                value = parsed
            }
        } else {
            invalid.insert(field.id)
        }
    }
}

private struct ProtectedColorsRow: View {
    let field: SettingField
    @Binding var colors: [ProtectedColor]

    var body: some View {
        VStack(alignment: .leading, spacing: 8) {
            HStack {
                LabelWithNote(label: field.label, note: field.note)
                Spacer()
                Button(Strings.text("addColor"), systemImage: "plus") { colors.append(ProtectedColor()) }
                    .disabled(colors.count >= FormatSettings.maxProtectedColors)
                    .accessibilityIdentifier("setting-\(field.id)")
            }
            ForEach(Array($colors.enumerated()), id: \.element.id) { index, $color in
                HStack(spacing: 10) {
                    ColorPicker(Strings.text("editColor"), selection: $color.color, supportsOpacity: true)
                        .labelsHidden()
                        .accessibilityIdentifier("color-\(index)")
                    Text(color.hex).monospaced()
                    Text("A \(color.alpha)").font(.caption).monospacedDigit().foregroundStyle(.secondary)
                    Spacer()
                    Button(Strings.text("removeColor"), systemImage: "minus.circle") { colors.removeAll { $0.id == color.id } }
                        .labelStyle(.iconOnly)
                        .buttonStyle(.borderless)
                        .accessibilityIdentifier("remove-color-\(index)")
                }
            }
        }
    }
}

private extension SettingField {
    func text(_ key: String, _ range: ClosedRange<Double>) -> String {
        Strings.text(key, ["min": text(range.lowerBound), "max": text(range.upperBound)])
    }
}
