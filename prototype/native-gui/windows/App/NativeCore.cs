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

using System.Runtime.InteropServices;

namespace Colopresso.Prototype;

internal static unsafe partial class NativeCore
{
    private const string Library = "colopresso_gui_core";

    public static byte[] Convert(FormatSettings settings, byte[] input)
    {
        var colors = settings.ProtectedColors.SelectMany(color => new[] { color.Red, color.Green, color.Blue, color.Alpha }).ToArray();
        var options = settings.Values.Select(entry => new Option { Id = Marshal.StringToCoTaskMemUTF8(entry.Key), Value = entry.Value }).ToArray();
        byte* output = null;
        nuint outputSize = 0;

        try
        {
            fixed (Option* optionsPointer = options)
            fixed (byte* colorsPointer = colors)
            fixed (byte* source = input)
            {
                var result = cgui_convert(
                    settings.Format, optionsPointer, (nuint)options.Length, colorsPointer, (nuint)colors.Length / 4,
                    source, (nuint)input.Length, &output, &outputSize);

                if (result != 0)
                {
                    throw new InvalidOperationException(Marshal.PtrToStringUTF8(cgui_error_string(result)) ?? $"error {result}");
                }
            }
            return new ReadOnlySpan<byte>(output, checked((int)outputSize)).ToArray();
        }
        finally
        {
            foreach (var option in options)
            {
                Marshal.FreeCoTaskMem(option.Id);
            }
            cgui_free(output);
        }
    }

    public static string FormatSize(long bytes)
    {
        const int Capacity = 32;
        var text = stackalloc byte[Capacity];

        cgui_format_size((ulong)bytes, text, Capacity);
        return Marshal.PtrToStringUTF8((nint)text)!;
    }

    public static string FormatChange(long inputSize, long outputSize)
    {
        const int Capacity = 32;
        var text = stackalloc byte[Capacity];

        cgui_format_change((ulong)inputSize, (ulong)outputSize, text, Capacity);
        return Marshal.PtrToStringUTF8((nint)text)!;
    }

    public static double OptionDefault(byte format, string id)
    {
        double value;

        return cgui_option_default(format, id, &value) ? value : throw new ArgumentException($"the core does not know {id}", nameof(id));
    }

    [LibraryImport(Library)]
    private static partial int cgui_convert(
        byte format, Option* options, nuint optionCount, byte* protectedColors, nuint protectedColorCount,
        byte* input, nuint inputSize, byte** output, nuint* outputSize);

    [LibraryImport(Library, StringMarshalling = StringMarshalling.Utf8)]
    [return: MarshalAs(UnmanagedType.U1)]
    private static partial bool cgui_option_default(byte format, string id, double* value);

    [LibraryImport(Library)]
    private static partial void cgui_format_size(ulong bytes, byte* text, nuint textSize);

    [LibraryImport(Library)]
    private static partial void cgui_format_change(ulong inputSize, ulong outputSize, byte* text, nuint textSize);

    [LibraryImport(Library)]
    private static partial void cgui_free(byte* data);

    [LibraryImport(Library)]
    private static partial nint cgui_error_string(int error);

    private struct Option
    {
        public nint Id;
        public double Value;
    }
}
