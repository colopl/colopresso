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

using System.Diagnostics;
using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.Json.Nodes;

namespace Colopresso.Prototype;

/// <summary>
/// Keeps the settings in a JSON file with the layout of the exported-settings.json of the Electron app, so the first
/// start can take over the settings of an Electron version. Parts that this app does not use yet are kept as they are.
/// </summary>
public sealed class SettingsStore
{
    public const int Version = 2;

    internal static readonly JsonSerializerOptions WriteOptions = new() { WriteIndented = true, Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping };

    private readonly string _file;
    private readonly JsonObject _document;
    private bool _changed;

    public SettingsStore()
    {
        var environment = Environment.GetEnvironmentVariable("COLOPRESSO_E2E_DATA_DIR");
        var support = Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData);
        var directory = environment ?? Path.Combine(support, "jp.colopl.colopresso.prototype");
        var electron = environment ?? Path.Combine(support, "colopresso");

        Folder = directory;
        _file = Path.Combine(directory, "settings.json");
        _document = Read(_file) ?? Read(Path.Combine(electron, "exported-settings.json")) ?? new JsonObject { ["version"] = Version };
    }

    public string Folder { get; }

    /// <summary>Raised after every change. The app calls Flush a little later, so a slider does not write on every step.</summary>
    public event Action? Changed;

    public string? Theme
    {
        get => Text(_document["theme"]);
        set => Update("theme", value);
    }

    public Language? Language
    {
        get => Language.All.FirstOrDefault(language => language.Code == Text(_document["language"]));
        set => Update("language", value?.Code);
    }

    /// <summary>The position of the format in shared/formats.json, or null when none is stored.</summary>
    public int? SelectedFormat
    {
        get => Array.FindIndex(FormatDefinition.All, format => format.Id == Text(_document["selectedFormat"])) is >= 0 and var index ? index : null;
        set => Update("selectedFormat", value is { } index ? FormatDefinition.All[index].Id : null);
    }

    public ConversionOptions Options
    {
        get => new(_document["settings"] as JsonObject ?? []);
        set
        {
            if (_document["settings"] is not JsonObject settings)
            {
                _document["settings"] = settings = [];
            }
            value.MergeInto(settings);
            MarkChanged();
        }
    }

    public FormatSettings Load(byte format) =>
        (_document["formats"] as JsonObject)?[FormatDefinition.All[format].Id] is JsonObject entry && entry["config"] is JsonObject config
            ? new FormatSettings(format, config)
            : new FormatSettings(format);

    public void Save(FormatSettings settings)
    {
        Entry(settings.Format)["config"] = settings.ToConfig();
        MarkChanged();
    }

    /// <summary>The profiles of a format in the order of their names.</summary>
    public IReadOnlyList<Profile> Profiles(byte format) =>
        Entry(format)["profiles"] is JsonObject profiles
            ? [.. profiles.Where(entry => entry.Value is JsonObject)
                .Select(entry => new Profile(entry.Key, new FormatSettings(format, entry.Value!.AsObject())))
                .OrderBy(profile => profile.Name, StringComparer.Ordinal)]
            : [];

    /// <summary>Adds or replaces a profile. null removes it.</summary>
    public void SetProfile(string name, FormatSettings? settings, byte format)
    {
        var entry = Entry(format);

        if (entry["profiles"] is not JsonObject profiles)
        {
            entry["profiles"] = profiles = [];
        }
        profiles.Remove(name);
        if (settings is not null)
        {
            profiles[name] = settings.ToConfig();
        }
        MarkChanged();
    }

    /// <summary>Forgets everything. The file stays, because the next start would take over the settings of the Electron app again.</summary>
    public void Reset()
    {
        _document.Clear();
        _document["version"] = Version;
        MarkChanged();
    }

    /// <summary>Writes the changes since the last call.</summary>
    public void Flush()
    {
        if (!_changed)
        {
            return;
        }

        _changed = false;
        try
        {
            var temporary = _file + ".tmp";

            Directory.CreateDirectory(Path.GetDirectoryName(_file)!);
            File.WriteAllText(temporary, _document.ToJsonString(WriteOptions));
            File.Move(temporary, _file, overwrite: true);
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException)
        {
            Trace.TraceWarning($"The settings could not be saved: {error.Message}");
        }
    }

    private static string? Text(JsonNode? node) => node?.GetValueKind() == JsonValueKind.String ? node.GetValue<string>() : null;

    private static JsonObject? Read(string path)
    {
        try
        {
            return JsonNode.Parse(File.ReadAllText(path)) is JsonObject document
                && document["version"] is JsonValue version && version.TryGetValue(out int number) && number == Version
                ? document
                : null;
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException or JsonException)
        {
            return null;
        }
    }

    private JsonObject Entry(byte format)
    {
        var id = FormatDefinition.All[format].Id;

        if (_document["formats"] is not JsonObject formats)
        {
            _document["formats"] = formats = [];
        }
        if (formats[id] is not JsonObject entry)
        {
            formats[id] = entry = [];
        }
        return entry;
    }

    private void Update(string key, string? value)
    {
        _document[key] = value;
        MarkChanged();
    }

    private void MarkChanged()
    {
        _changed = true;
        Changed?.Invoke();
    }
}

public sealed record Profile(string Name, FormatSettings Settings);

public sealed class ProfileException(string key, params (string Name, object Value)[] arguments) : Exception(Strings.Format(key, arguments));

/// <summary>The profile files that the Electron app exports and imports.</summary>
public static class ProfileFile
{
    public static string Encode(FormatSettings settings) =>
        new JsonObject { ["version"] = SettingsStore.Version, ["format"] = settings.Definition.Id, ["config"] = settings.ToConfig() }
            .ToJsonString(SettingsStore.WriteOptions);

    public static FormatSettings Decode(string text, byte format)
    {
        JsonObject document;

        try
        {
            document = JsonNode.Parse(text) as JsonObject ?? throw new ProfileException("profileInvalid");
        }
        catch (JsonException)
        {
            throw new ProfileException("profileInvalid");
        }

        // Files of the first versions hold the settings without the outer object.
        var isCurrent = document["version"]?.GetValueKind() == JsonValueKind.Number;
        if (isCurrent && document["version"]!.GetValue<double>() != SettingsStore.Version)
        {
            throw new ProfileException("profileOtherVersion");
        }

        var stored = document[isCurrent ? "format" : "_formatId"];
        if (stored?.GetValueKind() != JsonValueKind.String)
        {
            throw new ProfileException("profileNoFormat");
        }

        var id = stored.GetValue<string>();
        var current = FormatDefinition.All[format];
        if (id != current.Id)
        {
            var name = FormatDefinition.All.FirstOrDefault(item => item.Id == id)?.Name ?? id;
            throw new ProfileException("profileOtherFormat", ("profileFormat", name), ("currentFormat", current.Name));
        }
        return new FormatSettings(format, (isCurrent ? document["config"] as JsonObject : document) ?? throw new ProfileException("profileInvalid"));
    }
}
