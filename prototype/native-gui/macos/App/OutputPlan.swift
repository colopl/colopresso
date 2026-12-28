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

/// The settings that do not belong to a format. They are stored with the names of the Electron app.
struct ConversionOptions: Equatable {
    /// 0 lets the core choose.
    var threadCount = 0
    var disablesWebpThreads = false
    var usesOutputFolder = false
    var outputFolderPath = ""
    var deletesOriginals = false
    var createsZip = false

    init(_ stored: [String: Any]) {
        /// Only a real true counts, because one of the settings deletes files. Swift reads the number 1 as true.
        func flag(_ key: String) -> Bool {
            stored[key].map { CFGetTypeID($0 as CFTypeRef) == CFBooleanGetTypeID() && $0 as? Bool == true } ?? false
        }

        threadCount = Int(max(min(FormatSettings.number(stored["conversionThreads"]) ?? 0, 1024), 0))
        disablesWebpThreads = flag("disableWebpMultithread")
        usesOutputFolder = flag("useOriginalOutput")
        outputFolderPath = (stored["outputDirectoryPath"] as? String ?? "").trimmingCharacters(in: .whitespacesAndNewlines)
        deletesOriginals = flag("deletePng")
        createsZip = flag("createZip")
    }

    /// Changes the known settings and keeps the others.
    func merged(into stored: [String: Any]) -> [String: Any] {
        let known: [String: Any] = [
            "conversionThreads": threadCount,
            "disableWebpMultithread": disablesWebpThreads,
            "useOriginalOutput": usesOutputFolder,
            "outputDirectoryPath": outputFolderPath.isEmpty ? NSNull() : outputFolderPath,
            "deletePng": deletesOriginals,
            "createZip": createsZip,
        ]
        return stored.merging(known) { $1 }
    }

    /// nil writes next to the originals. The folder turns off the settings for the originals and the archive.
    var outputFolder: String? {
        get { usesOutputFolder && !outputFolderPath.isEmpty ? outputFolderPath : nil }
        set {
            usesOutputFolder = newValue != nil
            outputFolderPath = newValue ?? ""
            if newValue != nil {
                deletesOriginals = false
                createsZip = false
            }
        }
    }

    /// WebP only knows one thread or as many as it wants.
    func threads(_ format: FormatDefinition) -> Int {
        format.hasThreadCount ? threadCount : disablesWebpThreads ? 1 : 0
    }

    var summary: String {
        if let outputFolder {
            return Strings.text("outputToFolder", ["folder": outputFolder])
        }

        var parts = [Strings.text("outputBeside")]
        if deletesOriginals {
            parts.append(Strings.text("deleteOriginalsShort"))
        }
        if createsZip {
            parts.append(Strings.text("createZipShort"))
        }
        return parts.joined(separator: " / ")
    }
}

struct SourceFile: Equatable, Sendable {
    let path: String
    /// The path below the folder that the user chose, or the name of a single file.
    let relativePath: String
    let isFromFolder: Bool
}

/// Decides where the results of a conversion go, before the first file is written.
struct OutputPlan: Sendable {
    struct Entry: Sendable {
        let source: SourceFile
        /// A path, or a name in the archive.
        let target: String
        let deletesOriginal: Bool
    }

    let entries: [Entry]
    let isArchive: Bool

    init(_ files: [SourceFile], _ format: FormatDefinition, _ options: ConversionOptions) {
        let folder = options.outputFolder
        let sources = Set(files.map { Self.identity($0.path) })
        let isArchive = folder == nil && options.createsZip && files.count > 1 && !files.contains(where: \.isFromFolder)
        var used = Set<String>()

        /// Files with the same name can come from different folders.
        func unique(_ stem: String, _ fileExtension: String) -> String {
            var target = stem + fileExtension
            var number = 2

            while !used.insert(target.lowercased()).inserted {
                target = "\(stem) (\(number))\(fileExtension)"
                number += 1
            }
            return target
        }

        entries = files.map { file in
            let stem = (file.path as NSString).deletingPathExtension
            let relativeStem = (file.relativePath as NSString).deletingPathExtension

            if isArchive {
                let name = (relativeStem as NSString).lastPathComponent.precomposedStringWithCanonicalMapping
                return Entry(source: file, target: unique(name, format.fileExtension), deletesOriginal: false)
            }
            if let folder {
                let target = (folder as NSString).appendingPathComponent(relativeStem)
                // The folder can be the one with the originals, which must not be overwritten.
                let isOriginal = sources.contains(Self.identity(target + format.fileExtension))
                return Entry(
                    source: file, target: unique(target, isOriginal ? format.suffix : format.fileExtension), deletesOriginal: false)
            }
            // An optimized PNG takes the place of its original if the original is to be deleted.
            let deletesOriginal = options.deletesOriginals && file.isFromFolder
            let target = stem + (deletesOriginal ? format.fileExtension : format.suffix)
            // Both can be the same file although one ends with .PNG, and deleting the original would delete the result.
            let isOriginal = Self.identity(target) == Self.identity(file.path)
            return Entry(source: file, target: isOriginal ? file.path : target, deletesOriginal: deletesOriginal && !isOriginal)
        }
        self.isArchive = isArchive
    }

    /// The same file can be written with parts such as "..", or in capital letters.
    private static func identity(_ path: String) -> String {
        (path as NSString).standardizingPath.lowercased()
    }
}
