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
using System.Text.Json.Nodes;
using Colopresso.Prototype;

// Prints the state of the settings after each step of tests/settings_cases.txt, and how the configs of
// tests/config_cases.json and the files of tests/profile_cases.json are read and written, and where the results of
// tests/options_cases.json go. The texts are Japanese, and the English ones of the settings follow at the end.

Console.OutputEncoding = new System.Text.UTF8Encoding(false);
Console.Out.NewLine = "\n";

Language.Current = Language.Ja;
var all = FormatDefinition.All.Select((format, index) => (format.Id, Settings: new FormatSettings((byte)index))).ToDictionary(entry => entry.Id, entry => entry.Settings);

foreach (var format in FormatDefinition.All)
{
    Console.WriteLine($"## {format.Id} {format.Name} {format.Summary} {format.Suffix}");
    Dump("initial", all[format.Id]);
}

foreach (var line in File.ReadLines(args[0]).Where(line => line.Length > 0 && line[0] != '#'))
{
    var parts = line.Split(' ');
    var settings = all[parts[0]];

    switch (parts[1])
    {
        case "@quality":
            settings.Quality = Parse(parts[2]);
            break;
        case "@lossless":
            settings.Lossless = parts[2] == "1";
            break;
        case ['!', .. var id]:
            settings.Reset(settings.Fields.First(field => field.Id == id));
            break;
        default:
            settings[parts[1]] = Parse(parts[2]);
            break;
    }
    Dump(line, settings);
}

foreach (var entry in JsonNode.Parse(File.ReadAllText(args[1]))!.AsArray())
{
    var format = (byte)Array.FindIndex(FormatDefinition.All, item => item.Id == entry!["format"]!.GetValue<string>());
    var settings = new FormatSettings(format, entry!["config"]!.AsObject());
    var config = settings.ToConfig();

    Dump($"config: {entry["name"]}", settings);
    foreach (var field in settings.Fields)
    {
        var value = config[field.Id]!;
        var text = field.Type switch
        {
            SettingKind.Toggle => value.GetValue<bool>() ? "true" : "false",
            SettingKind.Colors => string.Join(' ', value.AsArray().Select(color => $"{color!["r"]},{color["g"]},{color["b"]},{color["a"]}")),
            _ => value.GetValue<double>().ToString("G6", CultureInfo.InvariantCulture),
        };
        Console.WriteLine($"{field.Id} => {text}");
    }
    var again = new FormatSettings(format, config);
    var same = again.Values.All(item => settings.Values[item.Key] == item.Value) && again.ProtectedColors.SequenceEqual(settings.ProtectedColors);
    Console.WriteLine($"reads its own output: {Flag(same)}");
}

foreach (var entry in JsonNode.Parse(File.ReadAllText(args[2]))!.AsArray())
{
    try
    {
        var format = (byte)Array.FindIndex(FormatDefinition.All, item => item.Id == entry!["format"]!.GetValue<string>());
        var settings = ProfileFile.Decode(entry!["text"]!.GetValue<string>(), format);
        var again = ProfileFile.Decode(ProfileFile.Encode(settings), format);
        Console.WriteLine($"profile: {entry["name"]} | {settings.ChangedText} | reads its own output: {Flag(again.IsEquivalentTo(settings))}");
    }
    catch (ProfileException error)
    {
        Console.WriteLine($"profile: {entry!["name"]} | {error.Message}");
    }
}

var optionsCases = JsonNode.Parse(File.ReadAllText(args[3]))!;
foreach (var entry in optionsCases["settings"]!.AsArray())
{
    var stored = entry!["settings"]!.AsObject();
    var options = new ConversionOptions(stored);
    var merged = stored.DeepClone().AsObject();
    options.MergeInto(merged);

    Console.WriteLine($"options: {entry["name"]} | {options.Summary} | threads={string.Join(',', FormatDefinition.All.Select(options.Threads))}");
    Console.WriteLine(string.Join(' ',
        $"stored: threads={options.ThreadCount} webpOff={Flag(options.DisablesWebpThreads)} delete={Flag(options.DeletesOriginals)}",
        $"zip={Flag(options.CreatesZip)} keys={string.Join(',', merged.Select(item => item.Key).Order(StringComparer.Ordinal))}",
        $"reads its own output: {Flag(new ConversionOptions(merged) == options)}"));
    foreach (var input in optionsCases["inputs"]!.AsArray())
    {
        var files = input!["files"]!.AsArray()
            .Select(file => new SourceFile(file![0]!.GetValue<string>(), file[1]!.GetValue<string>(), file[2]!.GetValue<bool>())).ToList();
        foreach (var format in FormatDefinition.All)
        {
            var plan = new OutputPlan(files, format, options);
            // Windows joins the folders with a backslash.
            var targets = string.Join(" | ", plan.Entries.Select(item => item.Target.Replace('\\', '/') + (item.DeletesOriginal ? "!" : "")));
            Console.WriteLine($"  {input["name"]} {format.Id}{(plan.IsArchive ? " zip" : "")}: {targets}");
        }
    }
    options = options.WithOutputFolder("/new");
    Console.WriteLine($"  with a folder: {options.Summary} delete={Flag(options.DeletesOriginals)} zip={Flag(options.CreatesZip)}");
    Console.WriteLine($"  without it: {options.WithOutputFolder(null).Summary}");
}

foreach (var bytes in new[] { 0, 1, 1023, 1024, 18313, 1_217_261, 12_967_788, 5_000_000_000 })
{
    Console.WriteLine($"size {bytes} = {NativeCore.FormatSize(bytes)}");
}
foreach (var (input, output) in new[] { (18313, 4888), (56616, 231611), (1000, 1000), (1000, 999), (1000, 1004) })
{
    Console.WriteLine($"change {input} {output} = {NativeCore.FormatChange(input, output)}");
}

Language.Current = Language.En;
for (var index = 0; index < FormatDefinition.All.Length; ++index)
{
    var settings = new FormatSettings((byte)index);

    Console.WriteLine($"## {settings.Definition.Id} {settings.Definition.Summary} | {settings.ChangedText}");
    foreach (var section in settings.Sections)
    {
        Console.WriteLine($"{section.Id}: {section.Label} | {section.Note ?? "-"}");
        foreach (var field in section.Fields)
        {
            var options = field.Options is null ? "-" : string.Join(", ", field.Options.Select(option => option.Label));
            Console.WriteLine($"{field.Id}: {field.Label} | {field.Note ?? "-"} | {options}");
        }
    }
}

static double Parse(string text) => double.Parse(text, CultureInfo.InvariantCulture);

static int Flag(bool value) => value ? 1 : 0;

static void Dump(string step, FormatSettings settings)
{
    Console.WriteLine($"# {step} | {settings.ChangedText} | quality={(int)settings.Quality} lossless={Flag(settings.Lossless)}");
    foreach (var field in settings.Fields)
    {
        var (min, max) = settings.Range(field);
        var isColors = field.Type == SettingKind.Colors;
        var value = isColors ? "-" : field.Text(settings[field.Id]);
        var baseline = isColors ? "-" : field.Text(settings.Baseline(field));

        Console.WriteLine(
            $"{field.Id} value={value} baseline={baseline} visible={Flag(settings.IsVisible(field))} "
            + $"enabled={Flag(settings.IsEnabled(field))} changed={Flag(settings.IsChanged(field))} "
            + $"range={field.Text(min)}..{field.Text(max)} note={settings.Note(field) ?? "-"}");
    }
}
