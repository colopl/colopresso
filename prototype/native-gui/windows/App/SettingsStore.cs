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
    private const int Version = 2;

    private static readonly JsonSerializerOptions WriteOptions = new() { WriteIndented = true, Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping };

    private readonly string _file;
    private readonly JsonObject _document;
    private bool _changed;

    public SettingsStore()
    {
        var environment = Environment.GetEnvironmentVariable("COLOPRESSO_E2E_DATA_DIR");
        var support = Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData);
        var directory = environment ?? Path.Combine(support, "jp.colopl.colopresso.prototype");
        var electron = environment ?? Path.Combine(support, "colopresso");

        _file = Path.Combine(directory, "settings.json");
        _document = Read(_file) ?? Read(Path.Combine(electron, "exported-settings.json")) ?? new JsonObject { ["version"] = Version };
    }

    /// <summary>Raised after every change. The app calls Flush a little later, so a slider does not write on every step.</summary>
    public event Action? Changed;

    public string? Theme
    {
        get => Text(_document["theme"]);
        set => Update("theme", value);
    }

    /// <summary>The position of the format in shared/formats.json, or null when none is stored.</summary>
    public int? SelectedFormat
    {
        get => Array.FindIndex(FormatDefinition.All, format => format.Id == Text(_document["selectedFormat"])) is >= 0 and var index ? index : null;
        set => Update("selectedFormat", value is { } index ? FormatDefinition.All[index].Id : null);
    }

    public FormatSettings Load(byte format) =>
        (_document["formats"] as JsonObject)?[FormatDefinition.All[format].Id] is JsonObject entry && entry["config"] is JsonObject config
            ? new FormatSettings(format, config)
            : new FormatSettings(format);

    public void Save(FormatSettings settings)
    {
        if (_document["formats"] is not JsonObject formats)
        {
            _document["formats"] = formats = [];
        }
        if (formats[settings.Definition.Id] is not JsonObject entry)
        {
            formats[settings.Definition.Id] = entry = new JsonObject { ["profiles"] = new JsonObject() };
        }
        entry["config"] = settings.ToConfig();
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
