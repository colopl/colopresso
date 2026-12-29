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

// Prints the state of the settings after each step of tests/settings_cases.txt, and how the configs of
// tests/config_cases.json and the files of tests/profile_cases.json are read and written, and where the results of
// tests/options_cases.json go. The texts are Japanese, and the English ones of the settings follow at the end.

func flag(_ value: Bool) -> Int { value ? 1 : 0 }

func dump(_ step: String, _ settings: FormatSettings) {
    print("# \(step) | \(settings.changedText) | quality=\(Int(settings.quality)) lossless=\(flag(settings.lossless))")
    for field in FormatSettings.fields(settings.format) {
        let range = settings.range(field)
        let isColors = field.type == .colors
        let value = isColors ? "-" : field.text(settings[field.id])
        let baseline = isColors ? "-" : field.text(settings.baseline(field))

        print(
            "\(field.id) value=\(value) baseline=\(baseline) visible=\(flag(settings.isVisible(field)))",
            "enabled=\(flag(settings.isEnabled(field))) changed=\(flag(settings.isChanged(field)))",
            "range=\(field.text(range.lowerBound))..\(field.text(range.upperBound)) note=\(settings.note(field) ?? "-")")
    }
}

Language.current = .ja
var all = Dictionary(uniqueKeysWithValues: OutputFormat.allCases.map { ($0.rawValue, FormatSettings(format: $0)) })
for format in FormatDefinition.all {
    print("## \(format.id) \(format.name) \(format.summary) \(format.suffix)")
    dump("initial", all[format.id]!)
}

let cases = try String(contentsOfFile: CommandLine.arguments[1], encoding: .utf8)
for line in cases.split(whereSeparator: \.isNewline) where !line.hasPrefix("#") {
    let parts = line.split(separator: " ").map(String.init)
    var settings = all[parts[0]]!

    switch parts[1] {
    case "@quality": settings.quality = Double(parts[2])!
    case "@lossless": settings.lossless = parts[2] == "1"
    case let id where id.hasPrefix("!"):
        settings.reset(FormatSettings.fields(settings.format).first { $0.id == id.dropFirst() }!)
    default: settings[parts[1]] = Double(parts[2])!
    }
    all[parts[0]] = settings
    dump(String(line), settings)
}

let configCases = try JSONSerialization.jsonObject(with: Data(contentsOf: URL(fileURLWithPath: CommandLine.arguments[2])))
for entry in configCases as! [[String: Any]] {
    let settings = FormatSettings(format: OutputFormat(rawValue: entry["format"] as! String)!, config: entry["config"] as! [String: Any])
    let config = settings.config

    dump("config: \(entry["name"]!)", settings)
    for field in FormatSettings.fields(settings.format) {
        switch config[field.id] {
        case let value as Bool where field.type == .toggle: print("\(field.id) => \(value)")
        case let value as [[String: Int]]:
            print("\(field.id) => \(value.map { "\($0["r"]!),\($0["g"]!),\($0["b"]!),\($0["a"]!)" }.joined(separator: " "))")
        case let value as Double: print("\(field.id) => \(String(format: "%g", value))")
        case let value: print("\(field.id) => ? \(String(describing: value))")
        }
    }
    let again = FormatSettings(format: settings.format, config: config)
    print("reads its own output: \(flag(again.values == settings.values && again.protectedColors == settings.protectedColors))")
}

let profileCases = try JSONSerialization.jsonObject(with: Data(contentsOf: URL(fileURLWithPath: CommandLine.arguments[3])))
for entry in profileCases as! [[String: String]] {
    do {
        let settings = try ProfileFile.decode(Data(entry["text"]!.utf8), for: OutputFormat(rawValue: entry["format"]!)!)
        let again = try ProfileFile.decode(ProfileFile.encode(settings), for: settings.format)
        print("profile: \(entry["name"]!) | \(settings.changedText) | reads its own output: \(flag(again.isEquivalent(to: settings)))")
    } catch {
        print("profile: \(entry["name"]!) | \(error.localizedDescription)")
    }
}

let optionsCases = try JSONSerialization.jsonObject(with: Data(contentsOf: URL(fileURLWithPath: CommandLine.arguments[4]))) as! [String: [[String: Any]]]
for entry in optionsCases["settings"]! {
    let stored = entry["settings"] as! [String: Any]
    var options = ConversionOptions(stored)
    let threads = FormatDefinition.all.map { String(options.threads($0)) }.joined(separator: ",")
    let merged = options.merged(into: stored)

    print("options: \(entry["name"]!) | \(options.summary) | threads=\(threads)")
    print(
        "stored: threads=\(options.threadCount) webpOff=\(flag(options.disablesWebpThreads)) delete=\(flag(options.deletesOriginals))",
        "zip=\(flag(options.createsZip)) keys=\(merged.keys.sorted().joined(separator: ","))",
        "reads its own output: \(flag(ConversionOptions(merged) == options))")
    for input in optionsCases["inputs"]! {
        let files = (input["files"] as! [[Any]]).map { SourceFile(path: $0[0] as! String, relativePath: $0[1] as! String, isFromFolder: $0[2] as! Bool) }
        for format in FormatDefinition.all {
            let plan = OutputPlan(files, format, options)
            let targets = plan.entries.map { $0.target + ($0.deletesOriginal ? "!" : "") }.joined(separator: " | ")
            print("  \(input["name"]!) \(format.id)\(plan.isArchive ? " zip" : ""): \(targets)")
        }
    }
    options.outputFolder = "/new"
    print("  with a folder: \(options.summary) delete=\(flag(options.deletesOriginals)) zip=\(flag(options.createsZip))")
    options.outputFolder = nil
    print("  without it: \(options.summary)")
}

for bytes in [0, 1, 1023, 1024, 18313, 1_217_261, 12_967_788, 5_000_000_000] {
    print("size \(bytes) = \(Strings.size(bytes))")
}
for (input, output) in [(18313, 4888), (56616, 231611), (1000, 1000), (1000, 999), (1000, 1004)] {
    print("change \(input) \(output) = \(Strings.change(from: input, to: output))")
}

Language.current = .en
for format in OutputFormat.allCases {
    print("## \(format.rawValue) \(format.definition.summary) | \(FormatSettings(format: format).changedText)")
    for section in FormatSettings.sections(format) {
        print("\(section.id): \(section.label) | \(section.note ?? "-")")
        for field in section.fields {
            print("\(field.id): \(field.label) | \(field.note ?? "-") | \(field.options?.map(\.label).joined(separator: ", ") ?? "-")")
        }
    }
}
