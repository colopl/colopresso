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

using System.ComponentModel;
using System.Diagnostics;
using System.Runtime.InteropServices;

/// <summary>
/// Starts the app with the rights of a normal user. The runners do everything as an administrator, but WinUI does not
/// support drag and drop in elevated apps (https://github.com/microsoft/microsoft-ui-xaml/issues/7690).
/// </summary>
internal static partial class NormalUser
{
    private const uint TokenAllAccess = 0xF01FF;
    // The kind of token that UAC gives to an administrator who did not ask for elevation.
    private const uint LuaToken = 4;
    private const int TokenElevation = 20;
    private const int TokenIntegrityLevel = 25;
    private const uint GroupIntegrity = 0x20;
    private const uint UnicodeEnvironment = 0x400;

    public static Process Start(ProcessStartInfo start)
    {
        nint own = 0, token = 0, sid = 0, environment = 0, command = 0;

        try
        {
            Check(OpenProcessToken(Process.GetCurrentProcess().Handle, TokenAllAccess, out own));
            Check(CreateRestrictedToken(own, LuaToken, 0, 0, 0, 0, 0, 0, out token));
            // The administrators group is off now, but the integrity level is still the one of an administrator.
            Check(ConvertStringSidToSid("S-1-16-8192", out sid));
            var label = new MandatoryLabel { Sid = sid, Attributes = GroupIntegrity };
            Check(SetTokenInformation(token, TokenIntegrityLevel, ref label, Marshal.SizeOf<MandatoryLabel>() + GetLengthSid(sid)));

            var variables = start.Environment.OrderBy(entry => entry.Key, StringComparer.OrdinalIgnoreCase).Select(entry => $"{entry.Key}={entry.Value}\0");
            environment = Marshal.StringToHGlobalUni(string.Concat(variables) + "\0");
            command = Marshal.StringToHGlobalUni(string.Join(' ', new[] { start.FileName }.Concat(start.ArgumentList).Select(text => $"\"{text}\"")));
            var startup = new StartupInfo { Size = Marshal.SizeOf<StartupInfo>() };
            Check(CreateProcessAsUser(
                token, start.FileName, command, 0, 0, false, UnicodeEnvironment | 0x08000000, environment, Path.GetDirectoryName(start.FileName)!, ref startup, out var created));
            CloseHandle(created.Thread);

            if (GetTokenInformation(token, TokenElevation, out var isElevated, sizeof(int), out _))
            {
                Console.WriteLine($"  the app is elevated: {isElevated != 0}, this driver: {Environment.IsPrivilegedProcess}");
            }

            var process = Process.GetProcessById(created.ProcessId);
            CloseHandle(created.Process);
            return process;
        }
        finally
        {
            Marshal.FreeHGlobal(environment);
            Marshal.FreeHGlobal(command);
            LocalFree(sid);
            CloseHandle(token);
            CloseHandle(own);
        }
    }

    public static bool IsElevated(int process)
    {
        using var target = Process.GetProcessById(process);

        Check(OpenProcessToken(target.Handle, 8, out var token));
        Check(GetTokenInformation(token, TokenElevation, out var isElevated, sizeof(int), out _));
        CloseHandle(token);
        return isElevated != 0;
    }

    private static void Check(bool succeeded)
    {
        if (!succeeded)
        {
            throw new Win32Exception(Marshal.GetLastPInvokeError());
        }
    }

    [LibraryImport("advapi32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool OpenProcessToken(nint process, uint access, out nint token);

    [LibraryImport("advapi32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool CreateRestrictedToken(
        nint token, uint flags, uint disabledCount, nint disabled, uint deletedCount, nint deleted, uint restrictedCount, nint restricted, out nint result);

    [LibraryImport("advapi32.dll", EntryPoint = "ConvertStringSidToSidW", SetLastError = true, StringMarshalling = StringMarshalling.Utf16)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool ConvertStringSidToSid(string text, out nint sid);

    [LibraryImport("advapi32.dll")]
    private static partial int GetLengthSid(nint sid);

    [LibraryImport("advapi32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool SetTokenInformation(nint token, int kind, ref MandatoryLabel value, int size);

    [LibraryImport("advapi32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool GetTokenInformation(nint token, int kind, out int value, int size, out int needed);

    [LibraryImport("advapi32.dll", EntryPoint = "CreateProcessAsUserW", SetLastError = true, StringMarshalling = StringMarshalling.Utf16)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool CreateProcessAsUser(
        nint token, string application, nint commandLine, nint processAttributes, nint threadAttributes, [MarshalAs(UnmanagedType.Bool)] bool inheritHandles,
        uint flags, nint environment, string directory, ref StartupInfo startup, out ProcessInformation created);

    [LibraryImport("kernel32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool CloseHandle(nint handle);

    [LibraryImport("kernel32.dll")]
    private static partial nint LocalFree(nint memory);

    [StructLayout(LayoutKind.Sequential)]
    private struct MandatoryLabel
    {
        public nint Sid;
        public uint Attributes;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct ProcessInformation
    {
        public nint Process;
        public nint Thread;
        public int ProcessId;
        public int ThreadId;
    }

    // STARTUPINFOW. Only the size is set.
    [StructLayout(LayoutKind.Sequential)]
    private struct StartupInfo
    {
        public int Size;
        public nint Reserved, Desktop, Title;
        public int X, Y, Width, Height, WidthInCharacters, HeightInCharacters, FillAttribute, Flags;
        public short ShowWindow, ReservedSize;
        public nint ReservedData, Input, Output, Error;
    }
}
