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

using System.Text.Json;
using System.Text.Json.Nodes;

namespace Colopresso.Prototype;

/// <summary>The settings that do not belong to a format. They are stored with the names of the Electron app.</summary>
public sealed record ConversionOptions
{
    public ConversionOptions(JsonObject stored)
    {
        bool Flag(string key) => stored[key]?.GetValueKind() == JsonValueKind.True;

        ThreadCount = (int)Math.Clamp(FormatSettings.Number(stored["conversionThreads"]) ?? 0, 0, 1024);
        DisablesWebpThreads = Flag("disableWebpMultithread");
        UsesOutputFolder = Flag("useOriginalOutput");
        OutputFolderPath = stored["outputDirectoryPath"] is JsonValue path && path.TryGetValue(out string? text) ? text.Trim() : "";
        DeletesOriginals = Flag("deletePng");
        CreatesZip = Flag("createZip");
    }

    /// <summary>0 lets the core choose.</summary>
    public int ThreadCount { get; init; }

    public bool DisablesWebpThreads { get; init; }

    public bool UsesOutputFolder { get; private init; }

    public string OutputFolderPath { get; private init; }

    public bool DeletesOriginals { get; init; }

    public bool CreatesZip { get; init; }

    /// <summary>null writes next to the originals.</summary>
    public string? OutputFolder => UsesOutputFolder && OutputFolderPath.Length > 0 ? OutputFolderPath : null;

    public string Summary
    {
        get
        {
            if (OutputFolder is { } folder)
            {
                return Strings.Format("outputToFolder", ("folder", folder));
            }

            var parts = new List<string> { Strings.Text("outputBeside") };
            if (DeletesOriginals)
            {
                parts.Add(Strings.Text("deleteOriginalsShort"));
            }
            if (CreatesZip)
            {
                parts.Add(Strings.Text("createZipShort"));
            }
            return string.Join(" / ", parts);
        }
    }

    /// <summary>The folder turns off the settings for the originals and the archive.</summary>
    public ConversionOptions WithOutputFolder(string? folder) => this with
    {
        UsesOutputFolder = folder is not null,
        OutputFolderPath = folder ?? "",
        DeletesOriginals = folder is null && DeletesOriginals,
        CreatesZip = folder is null && CreatesZip,
    };

    /// <summary>WebP only knows one thread or as many as it wants.</summary>
    public int Threads(FormatDefinition format) => format.HasThreadCount ? ThreadCount : DisablesWebpThreads ? 1 : 0;

    /// <summary>Changes the known settings and keeps the others.</summary>
    public void MergeInto(JsonObject stored)
    {
        // Every number is a double, because a JsonValue of an int cannot be read as one.
        stored["conversionThreads"] = (double)ThreadCount;
        stored["disableWebpMultithread"] = DisablesWebpThreads;
        stored["useOriginalOutput"] = UsesOutputFolder;
        stored["outputDirectoryPath"] = OutputFolderPath.Length == 0 ? null : OutputFolderPath;
        stored["deletePng"] = DeletesOriginals;
        stored["createZip"] = CreatesZip;
    }
}

/// <param name="RelativePath">The path below the folder that the user chose, or the name of a single file.</param>
public sealed record SourceFile(string FilePath, string RelativePath, bool IsFromFolder);

/// <param name="Target">A path, or a name in the archive.</param>
public sealed record OutputEntry(SourceFile Source, string Target, bool DeletesOriginal);

/// <summary>Decides where the results of a conversion go, before the first file is written.</summary>
public sealed class OutputPlan
{
    private readonly HashSet<string> _used = [];

    public OutputPlan(IReadOnlyList<SourceFile> files, FormatDefinition format, ConversionOptions options)
    {
        var folder = options.OutputFolder;
        var sources = files.Select(file => Identity(file.FilePath)).ToHashSet();

        IsArchive = folder is null && options.CreatesZip && files.Count > 1 && !files.Any(file => file.IsFromFolder);
        Entries = [.. files.Select(file =>
        {
            var stem = Path.ChangeExtension(file.FilePath, null);
            var relativeStem = Path.ChangeExtension(file.RelativePath, null);

            if (IsArchive)
            {
                return new OutputEntry(file, Unique(Path.GetFileName(relativeStem).Normalize(), format.FileExtension), false);
            }
            if (folder is not null)
            {
                var path = Path.Combine(folder, relativeStem);
                // The folder can be the one with the originals, which must not be overwritten.
                var isSource = sources.Contains(Identity(path + format.FileExtension));
                return new OutputEntry(file, Unique(path, isSource ? format.Suffix : format.FileExtension), false);
            }

            // An optimized PNG takes the place of its original if the original is to be deleted.
            var deletesOriginal = options.DeletesOriginals && file.IsFromFolder;
            var target = stem + (deletesOriginal ? format.FileExtension : format.Suffix);
            // Both can be the same file although one ends with .PNG, and deleting the original would delete the result.
            var isOriginal = Identity(target) == Identity(file.FilePath);
            return new OutputEntry(file, isOriginal ? file.FilePath : target, deletesOriginal && !isOriginal);
        })];
    }

    public IReadOnlyList<OutputEntry> Entries { get; }

    public bool IsArchive { get; }

    /// <summary>The same file can be written with other separators, or in capital letters.</summary>
    private static string Identity(string path) => Path.GetFullPath(path).ToLowerInvariant();

    /// <summary>Files with the same name can come from different folders.</summary>
    private string Unique(string stem, string extension)
    {
        var target = stem + extension;

        for (var number = 2; !_used.Add(target.ToLowerInvariant()); ++number)
        {
            target = $"{stem} ({number}){extension}";
        }
        return target;
    }
}
