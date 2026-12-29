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
using System.Text.Json.Nodes;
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

/// <param name="Sets">Other settings to change while this option is selected. The values before come back afterwards.</param>
public sealed record SettingOption(double Value, string Label, Dictionary<string, double>? Sets);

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
/// <param name="Suffix">The end of the name for a result next to its original.</param>
/// <param name="HasThreadCount">Whether the number of threads can be chosen.</param>
public sealed record FormatDefinition(string Id, string Name, string Summary, string Suffix, string FileExtension, bool HasThreadCount, QualityDefinition Quality, LosslessDefinition Lossless)
{
    private static readonly Dictionary<Language, FormatDefinition[]> Definitions = SharedResource.Load("formats", SharedJson.Default.FormatDefinitionArray);

    public static FormatDefinition[] All => Definitions[Language.Current];
}

[JsonSourceGenerationOptions(PropertyNamingPolicy = JsonKnownNamingPolicy.CamelCase)]
[JsonSerializable(typeof(Dictionary<string, SettingSection[]>))]
[JsonSerializable(typeof(Dictionary<string, Dictionary<string, string>>))]
[JsonSerializable(typeof(FormatDefinition[]))]
internal sealed partial class SharedJson : JsonSerializerContext;

/// <summary>The languages of the texts in shared/.</summary>
/// <param name="Key">The name in shared/ and for Windows.</param>
/// <param name="Code">The name that the Electron app stores.</param>
public sealed record Language(string Key, string Code)
{
    public static readonly Language Ja = new("ja", "ja-jp");
    public static readonly Language En = new("en", "en-us");
    public static readonly Language[] All = [Ja, En];

    /// <summary>The language of the texts on screen.</summary>
    public static Language Current { get; set; } = Preferred;

    /// <summary>The language of Windows, or English if there are no texts in it.</summary>
    public static Language Preferred => CultureInfo.CurrentUICulture.TwoLetterISOLanguageName == Ja.Key ? Ja : En;

    public string Name => Strings.Text(this == Ja ? "languageJa" : "languageEn");
}

internal static class SharedResource
{
    public static Dictionary<Language, T> Load<T>(string name, JsonTypeInfo<T> type)
    {
        var document = JsonNode.Parse(File.ReadAllText(Path.Combine(AppContext.BaseDirectory, name + ".json")));

        return Language.All.ToDictionary(
            language => language,
            language => Translate(document, language).Deserialize(type) ?? throw new InvalidDataException($"{name}.json is empty"));
    }

    // A text is an object with one entry per language, unless it is the same in all of them.
    private static JsonNode? Translate(JsonNode? node, Language language) => node switch
    {
        JsonObject entries when entries[language.Key] is { } text => text.DeepClone(),
        JsonObject entries => new JsonObject(entries.Select(entry => KeyValuePair.Create(entry.Key, Translate(entry.Value, language)))),
        JsonArray entries => new JsonArray([.. entries.Select(entry => Translate(entry, language))]),
        _ => node?.DeepClone(),
    };
}

public static class Strings
{
    private static readonly Dictionary<Language, Dictionary<string, string>> Tables =
        SharedResource.Load("strings", SharedJson.Default.DictionaryStringDictionaryStringString)
            .ToDictionary(entry => entry.Key, entry => entry.Value["common"].Concat(entry.Value["windows"]).ToDictionary());

    // XAML binds to this one, so it has no overloads.
    public static string Text(string key) => Tables[Language.Current].GetValueOrDefault(key, key);

    public static string Format(string key, params (string Name, object Value)[] arguments) =>
        arguments.Aggregate(Text(key), (text, argument) => text.Replace("{" + argument.Name + "}", argument.Value.ToString()));
}

public sealed class FormatSettings
{
    public const int MaxProtectedColors = 256;

    private static readonly Dictionary<Language, Dictionary<string, SettingSection[]>> Catalog = SharedResource.Load("settings", SharedJson.Default.DictionaryStringSettingSectionArray);

    private const string ReductionType = "pngx_lossy_type";
    private const double LimitedType = 1;
    private const string DitherLevel = "pngx_lossy_dither_level";
    private const string DitherAuto = "pngx_lossy_dither_auto";

    private readonly Dictionary<string, double> _values;
    // The values that the selected options replaced.
    private readonly Dictionary<string, double> _replaced = [];

    public FormatSettings(byte format)
    {
        Format = format;
        _values = Fields.Where(field => field.Type != SettingKind.Colors).ToDictionary(field => field.Id, LibraryDefault);
    }

    /// <summary>Reads the `config` of a stored setting or profile. Fields that are missing or invalid keep the default.</summary>
    public FormatSettings(byte format, JsonObject config)
        : this(format)
    {
        // The reduction type comes first, because the ranges of other fields depend on it.
        foreach (var field in Fields.OrderBy(field => field.Type != SettingKind.Select))
        {
            switch (field.Type)
            {
                case SettingKind.Toggle when config[field.Id]?.GetValueKind() is JsonValueKind.True or JsonValueKind.False:
                    _values[field.Id] = config[field.Id]!.GetValue<bool>() ? 1 : 0;
                    break;
                case SettingKind.Select when Number(config[field.Id]) is { } value && field.Options!.Any(option => option.Value == value):
                    _values[field.Id] = value;
                    break;
                case SettingKind.Colors:
                    ProtectedColors.AddRange(Colors(config[field.Id]));
                    break;
                case SettingKind.Slider or SettingKind.Number when field.Id == DitherLevel:
                    ReadDither(config);
                    break;
                case SettingKind.Slider or SettingKind.Number when Number(config[field.Id]) is { } value:
                    var (min, max) = Range(field);
                    _values[field.Id] = Math.Clamp(value, min, max);
                    break;
            }
        }
    }

    private FormatSettings(FormatSettings other)
    {
        Format = other.Format;
        _values = new(other._values);
        _replaced = new(other._replaced);
        ProtectedColors = [.. other.ProtectedColors];
    }

    public byte Format { get; }

    public List<ProtectedColor> ProtectedColors { get; } = [];

    public IReadOnlyDictionary<string, double> Values => _values;

    public FormatDefinition Definition => FormatDefinition.All[Format];

    public SettingSection[] Sections => Catalog[Language.Current][Definition.Id];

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
            var previous = _values[id];
            if (previous == value)
            {
                return;
            }

            _values[id] = value;
            ApplySideEffects(id, previous, value);
        }
    }

    public FormatSettings Clone() => new(this);

    /// <summary>The form in which the Electron app stores and exports the settings of a format.</summary>
    public JsonObject ToConfig()
    {
        var config = new JsonObject();

        foreach (var field in Fields)
        {
            config[field.Id] = field.Type switch
            {
                SettingKind.Toggle => _values[field.Id] != 0,
                SettingKind.Colors => new JsonArray([.. ProtectedColors.Select(color =>
                    new JsonObject { ["r"] = (double)color.Red, ["g"] = (double)color.Green, ["b"] = (double)color.Blue, ["a"] = (double)color.Alpha })]),
                _ => _values[field.Id],
            };
        }
        if (_values.TryGetValue(DitherLevel, out var level))
        {
            var isAutomatic = _values[ReductionType] == LimitedType && _values[DitherAuto] != 0;

            // A stored 1 means 100%, because values up to 1 are fractions.
            config[DitherLevel] = isAutomatic ? -1.0 : level == 1 ? 0.01 : level;
            config[DitherAuto] = isAutomatic;
        }
        return config;
    }

    /// <summary>The library default, or the value that the selected option of another setting implies.</summary>
    public double Baseline(SettingField field)
    {
        foreach (var other in Fields)
        {
            var selected = other.Options?.FirstOrDefault(option => option.Value == _values[other.Id]);

            if (selected?.Sets is { } sets && sets.TryGetValue(field.Id, out var implied))
            {
                return implied;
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

    /// <summary>Whether both are stored in the same way. Values without an effect, such as the level of an automatic dither, may differ.</summary>
    public bool IsEquivalentTo(FormatSettings other) => JsonNode.DeepEquals(ToConfig(), other.ToConfig());

    internal static double? Number(JsonNode? node) => node?.GetValueKind() == JsonValueKind.Number ? node.GetValue<double>() : null;

    private static IEnumerable<ProtectedColor> Colors(JsonNode? node)
    {
        static byte Component(JsonNode? value, byte fallback) => Number(value) is { } number ? (byte)Math.Clamp(number, 0, 255) : fallback;

        return node is JsonArray entries
            ? entries.OfType<JsonObject>().Take(MaxProtectedColors).Select(entry =>
                new ProtectedColor(Component(entry["r"], 0), Component(entry["g"], 0), Component(entry["b"], 0), Component(entry["a"], 255)))
            : [];
    }

    private void ReadDither(JsonObject config)
    {
        if (Number(config[DitherLevel]) is not { } level)
        {
            return;
        }

        var isLimited = _values[ReductionType] == LimitedType;
        _values[DitherAuto] = isLimited && (level < 0 || config[DitherAuto]?.GetValueKind() == JsonValueKind.True) ? 1 : 0;
        if (level >= 0)
        {
            _values[DitherLevel] = Math.Min(Math.Round(level <= 1 ? level * 100 : level, MidpointRounding.AwayFromZero), 100);
        }
    }

    // Rounds away the float error, such as 0.78 stored as 0.7799999713897705.
    private double LibraryDefault(SettingField field) => Math.Round(NativeCore.OptionDefault(Format, field.Id), field.FractionDigits);

    private SettingSection SectionOf(SettingField field) => Sections.First(section => section.Fields.Contains(field));

    private SettingVariant? Variant(SettingField field) => field.Variants?.FirstOrDefault(variant => Holds(variant.When));

    private void ApplySideEffects(string id, double previous, double value)
    {
        var options = Fields.First(field => field.Id == id).Options;
        var left = options?.FirstOrDefault(option => option.Value == previous)?.Sets;
        var sets = options?.FirstOrDefault(option => option.Value == value)?.Sets;

        foreach (var target in Fields)
        {
            var wasSet = left?.ContainsKey(target.Id) == true;

            if (sets is not null && sets.TryGetValue(target.Id, out var implied))
            {
                if (!wasSet)
                {
                    _replaced[target.Id] = _values[target.Id];
                }
                this[target.Id] = implied;
            }
            else if (wasSet)
            {
                // Settings that were stored with the option do not contain the earlier value.
                this[target.Id] = _replaced.Remove(target.Id, out var earlier) ? earlier : LibraryDefault(target);
            }
        }
    }
}
