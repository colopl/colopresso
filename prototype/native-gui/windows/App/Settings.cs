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

using System.Globalization;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Text.Json.Serialization.Metadata;

namespace Colopresso.Prototype;

// The JSON files in shared/ hold everything that must be the same on every platform. The default values come from the
// library through the core.

[JsonConverter(typeof(JsonStringEnumConverter<SettingKind>))]
public enum SettingKind
{
    Slider,
    Number,
    Toggle,
    Select,
    Colors,
}

public sealed record SettingCondition(string Id, [property: JsonPropertyName("in")] double[] Values);

public sealed record SettingVariant(SettingCondition When, double? Min, double? Max, string? Note, SettingCondition? EnabledWhen);

/// <param name="Sets">Other settings to change when the user selects this option. null means the library default.</param>
public sealed record SettingOption(double Value, string Label, Dictionary<string, double?>? Sets);

public sealed record SettingField(
    string Id,
    SettingKind Type,
    string Label,
    double? Min,
    double? Max,
    double? Step,
    string? Note,
    SettingOption[]? Options,
    SettingCondition? VisibleWhen,
    SettingCondition? EnabledWhen,
    SettingVariant[]? Variants)
{
    [JsonIgnore]
    public int FractionDigits => Step switch
    {
        null or >= 1 => 0,
        < 0.1 => 2,
        _ => 1,
    };

    public string Text(double value) => value.ToString("F" + FractionDigits, CultureInfo.InvariantCulture);
}

public sealed record SettingSection(
    string Id,
    string Label,
    string? Note,
    bool Collapsed,
    SettingCondition? VisibleWhen,
    SettingCondition? EnabledWhen,
    SettingField[] Fields);

public readonly record struct ProtectedColor(byte Red, byte Green, byte Blue, byte Alpha)
{
    public string Hex => $"#{Red:X2}{Green:X2}{Blue:X2}";
}

public sealed record QualityFollower(string Field, double Offset);

public sealed record QualityDefinition(string Field, QualityFollower? Follower);

public sealed record LosslessDefinition(string Field, double Value);

/// <summary>One entry of shared/formats.json. The position in the file is the CGUI_FORMAT value.</summary>
public sealed record FormatDefinition(string Id, string Name, string Summary, string Suffix, QualityDefinition Quality, LosslessDefinition Lossless)
{
    public static FormatDefinition[] All { get; } = SharedResource.Load("formats", SharedJson.Default.FormatDefinitionArray);
}

[JsonSourceGenerationOptions(PropertyNamingPolicy = JsonKnownNamingPolicy.CamelCase)]
[JsonSerializable(typeof(Dictionary<string, SettingSection[]>))]
[JsonSerializable(typeof(Dictionary<string, Dictionary<string, string>>))]
[JsonSerializable(typeof(FormatDefinition[]))]
internal sealed partial class SharedJson : JsonSerializerContext;

internal static class SharedResource
{
    public static T Load<T>(string name, JsonTypeInfo<T> type)
    {
        using var stream = File.OpenRead(Path.Combine(AppContext.BaseDirectory, name + ".json"));

        return JsonSerializer.Deserialize(stream, type) ?? throw new InvalidDataException($"{name}.json is empty");
    }
}

public static class Strings
{
    private static readonly Dictionary<string, string> Table = LoadTable();

    // XAML binds to this one, so it has no overloads.
    public static string Text(string key) => Table.GetValueOrDefault(key, key);

    public static string Format(string key, params (string Name, object Value)[] arguments) =>
        arguments.Aggregate(Text(key), (text, argument) => text.Replace("{" + argument.Name + "}", argument.Value.ToString()));

    private static Dictionary<string, string> LoadTable()
    {
        var groups = SharedResource.Load("strings", SharedJson.Default.DictionaryStringDictionaryStringString);

        return groups["common"].Concat(groups["windows"]).ToDictionary(entry => entry.Key, entry => entry.Value);
    }
}

public sealed class FormatSettings
{
    public const int MaxProtectedColors = 256;

    private static readonly Dictionary<string, SettingSection[]> Catalog = SharedResource.Load("settings", SharedJson.Default.DictionaryStringSettingSectionArray);

    private readonly Dictionary<string, double> _values;

    public FormatSettings(byte format)
    {
        Format = format;
        _values = Fields.Where(field => field.Type != SettingKind.Colors).ToDictionary(field => field.Id, LibraryDefault);
    }

    private FormatSettings(FormatSettings other)
    {
        Format = other.Format;
        _values = new(other._values);
        ProtectedColors = [.. other.ProtectedColors];
    }

    public byte Format { get; }

    public List<ProtectedColor> ProtectedColors { get; } = [];

    public IReadOnlyDictionary<string, double> Values => _values;

    public FormatDefinition Definition => FormatDefinition.All[Format];

    public SettingSection[] Sections => Catalog[Definition.Id];

    public IEnumerable<SettingField> Fields => Sections.SelectMany(section => section.Fields);

    public int ChangedCount => Fields.Count(item => IsVisible(item) && IsChanged(item));

    public string ChangedText => ChangedCount == 0 ? Strings.Text("allDefaults") : Strings.Format("changedCount", ("count", ChangedCount));

    /// <summary>The quality slider of the main window.</summary>
    public double Quality
    {
        get => this[Definition.Quality.Field];
        set
        {
            var rounded = Math.Round(value, MidpointRounding.AwayFromZero);

            this[Definition.Quality.Field] = rounded;
            if (Definition.Quality.Follower is { } follower)
            {
                this[follower.Field] = Math.Max(rounded + follower.Offset, 0);
            }
        }
    }

    /// <summary>The lossless switch of the main window.</summary>
    public bool Lossless
    {
        get => this[Definition.Lossless.Field] == Definition.Lossless.Value;
        set => this[Definition.Lossless.Field] = value ? Definition.Lossless.Value : 1 - Definition.Lossless.Value;
    }

    public double this[string id]
    {
        get => _values[id];
        set
        {
            if (_values[id] == value)
            {
                return;
            }

            _values[id] = value;
            ApplySideEffects(id, value);
        }
    }

    public FormatSettings Clone() => new(this);

    /// <summary>The library default, or the value that the selected option of another setting implies.</summary>
    public double Baseline(SettingField field)
    {
        foreach (var other in Fields)
        {
            var selected = other.Options?.FirstOrDefault(option => option.Value == _values[other.Id]);

            if (selected?.Sets is { } sets && sets.TryGetValue(field.Id, out var implied) && implied is { } value)
            {
                return value;
            }
        }
        return LibraryDefault(field);
    }

    public bool IsChanged(SettingField field) =>
        field.Type == SettingKind.Colors ? ProtectedColors.Count > 0 : _values[field.Id] != Baseline(field);

    public void Reset(SettingField field)
    {
        if (field.Type == SettingKind.Colors)
        {
            ProtectedColors.Clear();
        }
        else
        {
            this[field.Id] = Baseline(field);
        }
    }

    public bool IsVisible(SettingField field) => Holds(SectionOf(field).VisibleWhen) && Holds(field.VisibleWhen);

    public bool IsEnabled(SettingField field) =>
        Holds(SectionOf(field).EnabledWhen) && Holds(field.EnabledWhen) && Holds(Variant(field)?.EnabledWhen);

    public bool Holds(SettingCondition? condition) => condition is null || condition.Values.Contains(_values[condition.Id]);

    public string? Note(SettingField field) => Variant(field)?.Note ?? field.Note;

    public (double Min, double Max) Range(SettingField field)
    {
        var variant = Variant(field);

        return (variant?.Min ?? field.Min ?? 0, variant?.Max ?? field.Max ?? int.MaxValue);
    }

    // Rounds away the float error, such as 0.78 stored as 0.7799999713897705.
    private double LibraryDefault(SettingField field) => Math.Round(NativeCore.OptionDefault(Format, field.Id), field.FractionDigits);

    private SettingSection SectionOf(SettingField field) => Sections.First(section => section.Fields.Contains(field));

    private SettingVariant? Variant(SettingField field) => field.Variants?.FirstOrDefault(variant => Holds(variant.When));

    private void ApplySideEffects(string id, double value)
    {
        var sets = Fields.First(field => field.Id == id).Options?.FirstOrDefault(option => option.Value == value)?.Sets;

        if (sets is null)
        {
            return;
        }

        foreach (var target in Fields.Where(field => sets.ContainsKey(field.Id)))
        {
            this[target.Id] = sets[target.Id] ?? LibraryDefault(target);
        }
    }
}
