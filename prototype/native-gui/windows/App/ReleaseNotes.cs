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

using System.Text.RegularExpressions;

namespace Colopresso.Prototype;

public enum NoteKind : byte
{
    Paragraph,
    Heading,
    Item,
}

public sealed record NoteText(string Text, bool IsBold, bool IsCode, Uri? Link);

/// <summary>Level counts the # of a heading and the nesting of a list item.</summary>
public sealed record NoteBlock(NoteKind Kind, int Level, string Marker, IReadOnlyList<NoteText> Texts);

/// <summary>Reads the Markdown that the text of a GitHub release uses: headings, lists, bold text, code and links.</summary>
public static partial class ReleaseNotes
{
    public static IReadOnlyList<NoteBlock> Parse(string markdown)
    {
        var blocks = new List<(NoteKind Kind, int Level, string Marker, string Text)>();
        var continues = false;
        var isCode = false;

        foreach (var line in markdown.ReplaceLineEndings("\n").Split('\n'))
        {
            if (line.TrimStart().StartsWith("```", StringComparison.Ordinal))
            {
                isCode = !isCode;
                continues = false;
            }
            else if (isCode)
            {
                blocks.Add((NoteKind.Paragraph, 0, "", $"`{line}`"));
            }
            else if (string.IsNullOrWhiteSpace(line) || Rule().IsMatch(line))
            {
                continues = false;
            }
            else if (Heading().Match(line) is { Success: true } heading)
            {
                blocks.Add((NoteKind.Heading, heading.Groups[1].Length, "", heading.Groups[2].Value));
                continues = false;
            }
            else if (Item().Match(line) is { Success: true } item)
            {
                var marker = char.IsAsciiDigit(item.Groups[2].Value[0]) ? item.Groups[2].Value : "•";
                blocks.Add((NoteKind.Item, item.Groups[1].Length / 2, marker, item.Groups[3].Value));
                continues = true;
            }
            else if (continues)
            {
                blocks[^1] = blocks[^1] with { Text = blocks[^1].Text + " " + line.Trim() };
            }
            else
            {
                blocks.Add((NoteKind.Paragraph, 0, "", line.Trim()));
                continues = true;
            }
        }
        return [.. blocks.Select(block => new NoteBlock(block.Kind, block.Level, block.Marker, [.. ParseTexts(block.Text, false, null)]))];
    }

    private static IEnumerable<NoteText> ParseTexts(string text, bool isBold, Uri? link)
    {
        var position = 0;

        foreach (Match match in Markup().Matches(text))
        {
            if (match.Index > position)
            {
                yield return new NoteText(text[position..match.Index], isBold, false, link);
            }
            position = match.Index + match.Length;

            if (match.Groups["code"].Success)
            {
                yield return new NoteText(match.Groups["code"].Value, isBold, true, link);
            }
            else if (match.Groups["escaped"].Success)
            {
                yield return new NoteText(match.Groups["escaped"].Value, isBold, false, link);
            }
            else if (match.Groups["bold"].Success)
            {
                foreach (var inner in ParseTexts(match.Groups["bold"].Value, true, link))
                {
                    yield return inner;
                }
            }
            else
            {
                var target = new Uri(match.Groups["url"].Value);
                var label = match.Groups["label"];

                foreach (var inner in label.Success ? ParseTexts(label.Value, isBold, target) : [new NoteText(target.OriginalString, isBold, false, target)])
                {
                    yield return inner;
                }
            }
        }

        if (position < text.Length)
        {
            yield return new NoteText(text[position..], isBold, false, link);
        }
    }

    [GeneratedRegex(@"^ {0,3}(#{1,6})\s+(.*?)\s*#*\s*$")]
    private static partial Regex Heading();

    [GeneratedRegex(@"^(\s*)([*+-]|\d+[.)])\s+(.*)$")]
    private static partial Regex Item();

    [GeneratedRegex(@"^\s*([-*_])(\s*\1){2,}\s*$")]
    private static partial Regex Rule();

    // Only web addresses become links, whatever the text of a release contains.
    [GeneratedRegex(@"`(?<code>[^`]+)`|\*\*(?<bold>.+?)\*\*|\[(?<label>[^\]]+)\]\((?<url>https?://[^\s)]+)\)|(?<url>https?://[^\s<>)]*[^\s<>).,])|\\(?<escaped>[!-/:-@\[-`{-~])")]
    private static partial Regex Markup();
}
