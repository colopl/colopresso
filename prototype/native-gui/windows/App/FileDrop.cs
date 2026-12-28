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
using System.Text;

namespace Colopresso.Prototype;

/// <summary>Receives dropped files as a window message, which also works where WinUI refuses every drag.</summary>
internal sealed partial class FileDrop
{
    private const uint DropFilesMessage = 0x233;
    private const uint CopyDataMessage = 0x4A;
    private const uint CopyGlobalDataMessage = 0x49;
    private const uint AllowMessage = 1;
    private const uint CountFiles = uint.MaxValue;

    private delegate nint SubclassProcedure(nint window, uint message, nint wordParameter, nint longParameter, nuint id, nint data);

    private readonly Action<string[]> _onDrop;
    // Windows calls it, so it must not be collected.
    private readonly SubclassProcedure _procedure;

    public FileDrop(nint window, Action<string[]> onDrop, bool isFiltered = true)
    {
        _onDrop = onDrop;
        _procedure = OnMessage;
        // Explorer has fewer rights than an elevated app, so its messages are blocked unless the window asks for them.
        foreach (var message in isFiltered ? new[] { DropFilesMessage, CopyDataMessage, CopyGlobalDataMessage } : [])
        {
            ChangeWindowMessageFilterEx(window, message, AllowMessage, 0);
        }
        Subclassed = SetWindowSubclass(window, Marshal.GetFunctionPointerForDelegate(_procedure), 1, 0);
        DragAcceptFiles(window, true);
    }

    public bool Subclassed { get; }

    private nint OnMessage(nint window, uint message, nint wordParameter, nint longParameter, nuint id, nint data)
    {
        if (message != DropFilesMessage)
        {
            return DefSubclassProc(window, message, wordParameter, longParameter);
        }

        var paths = new string[DragQueryFile(wordParameter, CountFiles, null, 0)];
        for (var index = 0u; index < paths.Length; ++index)
        {
            var buffer = new char[DragQueryFile(wordParameter, index, null, 0) + 1];
            var length = DragQueryFile(wordParameter, index, buffer, (uint)buffer.Length);

            paths[index] = new string(buffer, 0, (int)length);
        }
        DragFinish(wordParameter);
        _onDrop(paths);
        return 0;
    }

    /// <summary>Temporary: lists the windows and who takes a drop on them.</summary>
    public static string Describe(nint window, int depth = 0)
    {
        var name = new char[256];
        var length = GetClassName(window, name, name.Length);
        var thread = GetWindowThreadProcessId(window, out var process);
        var text = new StringBuilder().Append(' ', depth * 2).Append(new string(name, 0, length))
            .Append($" ole={GetProp(window, "OleDropTargetInterface") != 0} files={(GetWindowLongPtr(window, -20) & 0x10) != 0}")
            .Append($" sameThread={thread == GetCurrentThreadId()} sameProcess={process == Environment.ProcessId}\n").ToString();

        for (var child = GetWindow(window, 5); child != 0; child = GetWindow(child, 2))
        {
            text += Describe(child, depth + 1);
        }
        return text;
    }

    public static IEnumerable<nint> Children(nint window)
    {
        for (var child = GetWindow(window, 5); child != 0; child = GetWindow(child, 2))
        {
            yield return child;
            foreach (var inner in Children(child))
            {
                yield return inner;
            }
        }
    }

    [LibraryImport("ole32.dll")]
    public static partial int RevokeDragDrop(nint window);

    [LibraryImport("user32.dll")]
    private static partial nint GetWindow(nint window, uint relation);

    [LibraryImport("user32.dll", EntryPoint = "GetClassNameW", StringMarshalling = StringMarshalling.Utf16)]
    private static partial int GetClassName(nint window, [Out] char[] name, int size);

    [LibraryImport("user32.dll")]
    private static partial uint GetWindowThreadProcessId(nint window, out int process);

    [LibraryImport("kernel32.dll")]
    private static partial uint GetCurrentThreadId();

    [LibraryImport("user32.dll", EntryPoint = "GetPropW", StringMarshalling = StringMarshalling.Utf16)]
    private static partial nint GetProp(nint window, string name);

    [LibraryImport("user32.dll", EntryPoint = "GetWindowLongPtrW")]
    private static partial nint GetWindowLongPtr(nint window, int index);

    [LibraryImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool ChangeWindowMessageFilterEx(nint window, uint message, uint action, nint status);

    [LibraryImport("comctl32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool SetWindowSubclass(nint window, nint procedure, nuint id, nint data);

    [LibraryImport("comctl32.dll")]
    private static partial nint DefSubclassProc(nint window, uint message, nint wordParameter, nint longParameter);

    [LibraryImport("shell32.dll")]
    private static partial void DragAcceptFiles(nint window, [MarshalAs(UnmanagedType.Bool)] bool accept);

    [LibraryImport("shell32.dll", EntryPoint = "DragQueryFileW", StringMarshalling = StringMarshalling.Utf16)]
    private static partial uint DragQueryFile(nint drop, uint index, [Out] char[]? path, uint size);

    [LibraryImport("shell32.dll")]
    private static partial void DragFinish(nint drop);
}
