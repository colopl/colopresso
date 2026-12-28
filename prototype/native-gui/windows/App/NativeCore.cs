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

    public static byte[] Convert(byte format, byte quality, bool lossless, byte pngMode, byte[] input)
    {
        byte* output = null;
        nuint outputSize = 0;

        fixed (byte* source = input)
        {
            var result = cgui_convert(format, quality, lossless ? (byte)1 : (byte)0, pngMode, source, (nuint)input.Length, &output, &outputSize);

            if (result != 0)
            {
                throw new InvalidOperationException(Marshal.PtrToStringUTF8(cgui_error_string(result)) ?? $"error {result}");
            }
        }

        try
        {
            return new ReadOnlySpan<byte>(output, checked((int)outputSize)).ToArray();
        }
        finally
        {
            cgui_free(output);
        }
    }

    [LibraryImport(Library)]
    private static partial int cgui_convert(byte format, byte quality, byte lossless, byte pngMode, byte* input, nuint inputSize, byte** output, nuint* outputSize);

    [LibraryImport(Library)]
    private static partial void cgui_free(byte* data);

    [LibraryImport(Library)]
    private static partial nint cgui_error_string(int error);
}
