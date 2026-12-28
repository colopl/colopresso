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

// Drives the real app through UI Automation. Every action addresses an element of the app instead of a place on the
// screen, so other windows on top, the mouse and the focus do not matter. Only the drop needs the mouse. Usage: ColopressoE2E <app.exe> <input root> <screenshot dir>
// The input root holds one prepared folder per scenario; e2e/check_outputs.py validates the results.
// E2E_FEED is the address of the appcast that e2e/prepare_update.mjs wrote.

using System.Diagnostics;
using System.Drawing;
using System.Runtime.InteropServices;
using FlaUI.Core;
using FlaUI.Core.AutomationElements;
using FlaUI.Core.Capturing;
using FlaUI.Core.Input;
using FlaUI.Core.Tools;
using FlaUI.UIA3;

if (args[0] == "--source")
{
    DragSource.Run(args[1], int.Parse(args[2]), int.Parse(args[3]), args[4..]);
    return 0;
}

var (exe, root, shots) = (Path.GetFullPath(args[0]), Path.GetFullPath(args[1]), Path.GetFullPath(args[2]));
var failures = 0;
var current = "";

Console.OutputEncoding = System.Text.Encoding.UTF8;
Directory.CreateDirectory(shots);

Console.WriteLine("EnableLUA = " + Microsoft.Win32.Registry.GetValue(@"HKEY_LOCAL_MACHINE\SOFTWARE\Microsoft\Windows\CurrentVersion\Policies\System", "EnableLUA", "?"));
// The shell of the runner has administrator rights, unlike that of a normal PC.
Microsoft.Win32.Registry.SetValue(@"HKEY_LOCAL_MACHINE\SOFTWARE\Microsoft\Windows NT\CurrentVersion\Winlogon", "AutoRestartShell", 0);
foreach (var shell in Process.GetProcessesByName("explorer"))
{
    shell.Kill();
    shell.WaitForExit(5000);
}
NormalUser.Start(new ProcessStartInfo(@"C:\Windows\explorer.exe") { UseShellExecute = false });
Thread.Sleep(8000);
Run("explorer-to-user-xaml", () => FromExplorer("xaml", true));
Run("explorer-to-admin-xaml", () => FromExplorer("xaml", false));
Run("explorer-to-admin-top", () => FromExplorer("top", false));
Run("explorer-to-user-xaml-2", () => FromExplorer("xaml", true));

Console.WriteLine(failures == 0 ? "ALL PASSED" : $"{failures} scenario(s) failed");
return failures == 0 ? 0 : 1;

void Run(string name, Action scenario)
{
    var watch = Stopwatch.StartNew();

    current = name;
    try
    {
        scenario();
        Console.WriteLine($"PASS {name} ({watch.Elapsed.TotalSeconds:0.0}s)");
    }
    catch (Exception error)
    {
        ++failures;
        Console.WriteLine($"FAIL {name} ({watch.Elapsed.TotalSeconds:0.0}s): {error}");
    }
}

void ShootFailure()
{
    try
    {
        using var screen = Capture.Screen();
        screen.ToFile(Path.Combine(shots, $"FAILED-{current}.png"));
    }
    catch (Exception error)
    {
        Console.WriteLine($"  screenshot failed: {error.Message}");
    }
}

string Describe(AutomationElement element) => string.Join(' ',
    element.Properties.ControlType.ValueOrDefault, element.Properties.ClassName.ValueOrDefault,
    $"id={element.Properties.AutomationId.ValueOrDefault}", $"\"{element.Properties.Name.ValueOrDefault}\"");

// Every start gets settings of its own, unless a scenario passes a folder.
void WithApp(string? input, Action<UIA3Automation, Window> action, string? data = null, string? feed = null, string? archive = null, string? probe = null, bool isUser = false)
{
    var start = new ProcessStartInfo(exe) { UseShellExecute = false };

    start.Environment["COLOPRESSO_E2E_DATA_DIR"] = data ?? Path.Combine(root, "data-" + Guid.NewGuid());
    start.Environment[feed is null ? "COLOPRESSO_DISABLE_UPDATER" : "COLOPRESSO_E2E_FEED"] = feed ?? "1";
    if (probe is not null)
    {
        start.Environment["COLOPRESSO_DROP_PROBE"] = probe;
        start.Environment["COLOPRESSO_DROP_LOG"] = Path.Combine(shots, current + ".log");
    }
    if (input is not null)
    {
        start.Environment["COLOPRESSO_E2E_INPUT"] = input;
    }
    if (archive is not null)
    {
        start.Environment["COLOPRESSO_E2E_ZIP"] = archive;
    }

    using var automation = new UIA3Automation { ConnectionTimeout = TimeSpan.FromSeconds(60), TransactionTimeout = TimeSpan.FromSeconds(60) };
    using var app = isUser ? Application.Attach(NormalUser.Start(start)) : Application.Launch(start);
    try
    {
        var window = app.GetMainWindow(automation, TimeSpan.FromSeconds(60)) ?? throw new InvalidOperationException("no main window");
        Find(window, "selectFolder");
        action(automation, window);
    }
    catch
    {
        // Taken before the app closes, so it shows what the scenario saw.
        ShootFailure();
        throw;
    }
    finally
    {
        app.Kill();
    }
}

void ConvertFolder(string scenario, string format, int? mode) => WithApp(Path.Combine(root, scenario), (_, window) =>
{
    Press(window, "format-" + format);
    if (mode is { } index)
    {
        Find(window, "pngMode").AsComboBox().Select(index);
    }
    Press(window, "selectFolder");
    WaitForStatus(window, "完了: 4 件", TimeSpan.FromMinutes(10));
    Shoot(window, scenario);
});

IEnumerable<AutomationElement> FindDialogs(UIA3Automation automation, Window window) =>
    window.FindAllDescendants(cf => cf.ByClassName("#32770")).Concat(automation.GetDesktop().FindAllChildren(cf => cf.ByClassName("#32770")));

// Windows can show dialogs of its own, so the folder dialog is the one with the folder name box.
Tuple<AutomationElement, AutomationElement>? FindFolderDialog(UIA3Automation automation, Window window)
{
    foreach (var dialog in FindDialogs(automation, window))
    {
        if (dialog.FindFirstDescendant(cf => cf.ByAutomationId("1152")) is { } edit)
        {
            return Tuple.Create(dialog, edit);
        }
    }
    return null;
}

// Types the path into the real system folder dialog instead of using the test hook.
void RealFolderDialog() => WithApp(null, (automation, window) =>
{
    Press(window, "selectFolder");
    var (dialog, edit) = Retry.WhileNull(
        () => FindFolderDialog(automation, window), TimeSpan.FromSeconds(90), TimeSpan.FromMilliseconds(250), ignoreException: true).Result
        ?? throw new InvalidOperationException("no folder dialog among: " + string.Join(", ", FindDialogs(automation, window).Select(Describe)));

    edit.AsTextBox().Text = Path.Combine(root, "dialog");
    Thread.Sleep(500);
    using (var screen = Capture.Screen())
    {
        screen.ToFile(Path.Combine(shots, "dialog.png"));
    }
    (dialog.FindFirstChild(cf => cf.ByAutomationId("1")) ?? throw new InvalidOperationException("no confirm button")).AsButton().Invoke();
    WaitForStatus(window, "完了: 1 件", TimeSpan.FromMinutes(2));
});

void ThemeSwitch() => WithApp(null, (_, window) =>
{
    var before = Brightness(window);

    Press(window, "themeButton");
    Thread.Sleep(1000);
    var after = Brightness(window);
    Shoot(window, "theme-switched");
    if (Math.Abs(before - after) < 0.3)
    {
        throw new InvalidOperationException($"brightness {before:0.00} -> {after:0.00}");
    }
});

void Profiles() => WithApp(null, (_, window) =>
{
    Press(window, "format-PNG");
    Press(window, "advancedSettings");
    Find(window, "setting-pngx_level").Patterns.RangeValue.Pattern.SetValue(3);
    Press(window, "profileSave");
    Find(window, "profileNameInput").AsTextBox().Text = "fast";
    Press(window, "profileNameSave");
    WaitForText(window, "settingsMessage", "プロファイル \"fast\" を保存しました");

    Press(window, "SecondaryButton");
    WaitForText(window, "settingsChanged", "すべて既定値");
    Find(window, "profiles").AsComboBox().Select(1);
    WaitForText(window, "settingsChanged", "1 項目を変更");
    Shoot(window, "profiles");

    Press(window, "profileDelete");
    Press(window, "profileDeleteConfirm");
    WaitForText(window, "settingsMessage", "プロファイル \"fast\" を削除しました");
});

void SettingsPersistence()
{
    var data = Path.Combine(root, "data-" + Guid.NewGuid());

    WithApp(null, (_, window) =>
    {
        Press(window, "format-PNG");
        Find(window, "lossless").Patterns.Toggle.Pattern.Toggle();
        WaitForText(window, "changedCount", "1 項目を変更");
        // The app saves a moment after the last change.
        Thread.Sleep(2000);
    }, data);
    WithApp(null, (_, window) =>
    {
        Find(window, "pngMode");
        WaitForText(window, "changedCount", "1 項目を変更");
    }, data);
}

// The first start takes over the settings that the Electron app exported.
void ElectronSettings() => WithApp(null, (_, window) =>
{
    WaitForText(window, "changedCount", "2 項目を変更");
    Shoot(window, "electron-settings");

    var brightness = Brightness(window);
    if (brightness >= 0.5)
    {
        throw new InvalidOperationException($"the dark theme was not taken over: {brightness:0.00}");
    }
}, Path.Combine(root, "data-electron"));

// The settings of the Electron app name the folder. They also ask for the originals to be deleted, which the folder turns off.
void OutputFolder() => WithApp(Path.Combine(root, "output-folder"), (_, window) =>
{
    WaitForText(window, "optionsSummary", $"出力先: {root.Replace('\\', '/')}/output-folder-results");
    Press(window, "selectFolder");
    WaitForStatus(window, "完了: 2 件", TimeSpan.FromMinutes(2));
}, Path.Combine(root, "data-output-folder"));

void DeleteOriginals() => WithApp(Path.Combine(root, "delete-originals"), (_, window) =>
{
    Press(window, "format-PNG");
    Press(window, "conversionOptions");
    Find(window, "deleteOriginals").Patterns.Toggle.Pattern.Toggle();
    Find(window, "specifyThreads").Patterns.Toggle.Pattern.Toggle();
    Find(window, "threadCount");
    Shoot(window, "conversion-options");
    Press(window, "CloseButton");
    WaitForText(window, "optionsSummary", "元のファイルと同じ場所に出力 / 元の PNG を削除");
    Press(window, "selectFolder");
    WaitForStatus(window, "完了: 2 件", TimeSpan.FromMinutes(2));
    Shoot(window, "delete-originals");
});

void Zip() => WithApp($"{Path.Combine(root, "zip", "128x128.png")}\n{Path.Combine(root, "zip", "example.png")}", (_, window) =>
{
    Press(window, "conversionOptions");
    Find(window, "createZip").Patterns.Toggle.Pattern.Toggle();
    Press(window, "CloseButton");
    Press(window, "selectFolder");
    WaitForStatus(window, "ZIP ファイルを作成しました", TimeSpan.FromMinutes(2));
}, archive: Path.Combine(root, "results.zip"));

void CopyError() => WithApp(Path.Combine(root, "copy-error"), (_, window) =>
{
    Press(window, "selectFolder");
    WaitForStatus(window, "完了: 0 件 / 失敗: 1 件", TimeSpan.FromMinutes(1));
    Shoot(window, "copy-error");
    Press(window, "copyError");
    WaitForStatus(window, "エラーメッセージをクリップボードにコピーしました", TimeSpan.FromSeconds(10));
});

// Windows has no way to hand files to the drop handling of another process, so this is a real drag from a small window
// of the driver. Both windows stay on top of all others meanwhile.
void Drop(string mode, bool isPosted, bool isUserSource, bool isUserApp) => WithApp(null, (_, window) =>
{
    var folder = Path.Combine(root, "drop");
    foreach (var old in Directory.GetFiles(folder, "*.webp", SearchOption.AllDirectories))
    {
        File.Delete(old);
    }
    Thread.Sleep(3000);
    string[] results = [Path.Combine(folder, "128x128.webp"), Path.Combine(folder, "folder", "128x128.webp")];

    if (isPosted)
    {
        PostFiles(window.Properties.NativeWindowHandle.Value, [Path.Combine(folder, "128x128.png"), Path.Combine(folder, "folder")]);
        WaitForStatus(window, "完了: 2 件", TimeSpan.FromSeconds(10));
        return;
    }
    window.Move(0, 0);

    // The point is in the drop zone, above its button.
    var button = Find(window, "selectFolder").BoundingRectangle;
    var target = new Point(button.Left + (button.Width / 2), button.Top - 50);
    var start = new Point(window.BoundingRectangle.Left + 60, window.BoundingRectangle.Bottom - 160);
    var log = Path.Combine(shots, current + "-source.log");
    var source = new ProcessStartInfo(Environment.ProcessPath!) { UseShellExecute = false };
    foreach (var argument in new[] { "--source", log, $"{start.X}", $"{start.Y}", Path.Combine(folder, "128x128.png"), Path.Combine(folder, "folder") })
    {
        source.ArgumentList.Add(argument);
    }
    using var sender = isUserSource ? NormalUser.Start(source) : Process.Start(source)!;
    string Log() => File.Exists(log) ? File.ReadAllText(log).ReplaceLineEndings(", ") : "no log";
    if (!Retry.WhileFalse(() => Log().Contains("shown"), TimeSpan.FromSeconds(20)).Success)
    {
        throw new InvalidOperationException("the source did not appear: " + Log());
    }
    Thread.Sleep(500);

    Mouse.Position = start;
    Mouse.Down(MouseButton.Left);
    try
    {
        // The target decides while the mouse moves, and answers from another process.
        for (var step = 1; step <= 20; ++step)
        {
            Mouse.Position = new Point(start.X + ((target.X - start.X) * step / 20), start.Y + ((target.Y - start.Y) * step / 20));
            Thread.Sleep(50);
        }
        for (var step = 0; step < 10; ++step)
        {
            Mouse.Position = new Point(target.X + (step % 2), target.Y);
            Thread.Sleep(50);
        }
        using var over = Capture.Screen();
        over.ToFile(Path.Combine(shots, current + "-over.png"));
    }
    finally
    {
        Mouse.Up(MouseButton.Left);
        Thread.Sleep(1500);
        sender.Kill();
    }

    try
    {
        WaitForStatus(window, "完了: 2 件", TimeSpan.FromSeconds(10));
    }
    catch (TimeoutException error)
    {
        throw new TimeoutException($"{error.Message}; {Log()}", error);
    }
    Console.WriteLine("  " + Log());
    Shoot(window, current);
    if (results.FirstOrDefault(path => !File.Exists(path)) is { } missing)
    {
        throw new InvalidOperationException($"{missing} is missing");
    }
}, probe: mode, isUser: isUserApp);

// Drags a folder from a real window of Explorer that covers the lower part of the app.
void FromExplorer(string mode, bool isUserApp) => WithApp(null, (automation, window) =>
{
    var folder = Path.Combine(root, "drop");
    foreach (var old in Directory.GetFiles(folder, "*.webp", SearchOption.AllDirectories))
    {
        File.Delete(old);
    }
    Thread.Sleep(3000);
    window.Move(0, 0);

    NormalUser.Start(new ProcessStartInfo(@"C:\Windows\explorer.exe") { UseShellExecute = false, ArgumentList = { folder } });
    Console.WriteLine("  shells: " + string.Join(", ", Process.GetProcessesByName("explorer").Select(shell => $"{shell.Id} elevated={NormalUser.IsElevated(shell.Id)}")));
    var explorer = Retry.WhileNull(() => automation.GetDesktop().FindFirstChild(cf => cf.ByClassName("CabinetWClass")), TimeSpan.FromSeconds(40), TimeSpan.FromMilliseconds(500)).Result
        ?? throw new InvalidOperationException("Explorer did not open");
    try
    {
        var handle = explorer.Properties.NativeWindowHandle.Value;
        Thread.Sleep(3000);
        SetWindowPos(handle, -1, 0, 330, 980, 410, 0x10);
        Thread.Sleep(1500);
        var item = Retry.WhileNull(() => explorer.FindFirstDescendant(cf => cf.ByName("folder").And(cf.ByControlType(FlaUI.Core.Definitions.ControlType.ListItem))), TimeSpan.FromSeconds(20)).Result
            ?? throw new InvalidOperationException("the folder is not listed");
        var bounds = item.BoundingRectangle;
        Console.WriteLine($"  Explorer is elevated: {NormalUser.IsElevated(explorer.Properties.ProcessId.Value)}, item at {bounds}");
        var start = new Point(bounds.Left + Math.Min(40, bounds.Width / 2), bounds.Top + (bounds.Height / 2));
        var button = Find(window, "selectFolder").BoundingRectangle;
        var target = new Point(button.Left + (button.Width / 2), button.Top - 50);

        Mouse.Position = start;
        Thread.Sleep(300);
        Mouse.Down(MouseButton.Left);
        try
        {
            for (var step = 1; step <= 30; ++step)
            {
                Mouse.Position = new Point(start.X + ((target.X - start.X) * step / 30), start.Y + ((target.Y - start.Y) * step / 30));
                Thread.Sleep(50);
            }
            for (var step = 0; step < 20; ++step)
            {
                Mouse.Position = new Point(target.X + (step % 2), target.Y);
                Thread.Sleep(50);
            }
            using var over = Capture.Screen();
            over.ToFile(Path.Combine(shots, current + "-over.png"));
        }
        finally
        {
            Mouse.Up(MouseButton.Left);
        }
        WaitForStatus(window, "完了: 1 件", TimeSpan.FromSeconds(10));
        Shoot(window, current);
    }
    finally
    {
        explorer.AsWindow().Close();
    }
}, probe: mode, isUser: isUserApp);

// Hands files to the window as Explorer does for old programs. Windows copies the memory to the other process.
void PostFiles(nint window, string[] paths)
{
    // DROPFILES: the offset of the names, a point, whether the point is outside the client area, and Unicode names
    var names = System.Text.Encoding.Unicode.GetBytes(string.Concat(paths.Select(path => path + "\0")) + "\0");
    var memory = GlobalAlloc(0x42, (nuint)(20 + names.Length));
    var pointer = GlobalLock(memory);

    Marshal.WriteInt32(pointer, 20);
    Marshal.WriteInt32(pointer, 16, 1);
    Marshal.Copy(names, 0, pointer + 20, names.Length);
    GlobalUnlock(memory);
    if (!PostMessage(window, 0x233, memory, 0))
    {
        throw new System.ComponentModel.Win32Exception(Marshal.GetLastPInvokeError());
    }
}

// The dialog appears by itself and shows the text of the GitHub release.
void UpdateNotes() => WithApp(null, (_, window) =>
{
    var notes = Find(window, "releaseNotes");
    var texts = notes.FindAllDescendants().Select(element => element.Properties.Name.ValueOrDefault ?? "").ToList();

    Shoot(window, "update-notes");
    foreach (var expected in new[] { "What's Changed", "Add Electron GUI E2E smoke test", "#352", "v14.2.2...v15.0.0" })
    {
        if (!texts.Any(text => text.Contains(expected)))
        {
            throw new InvalidOperationException($"\"{expected}\" is not among: {string.Join(" | ", texts)}");
        }
    }

    // The archive is not an installer, but its signature is valid, so the app offers the restart.
    Press(window, "PrimaryButton");
    WaitForText(window, "updateMessage", "バージョン 99.0.0 のインストールを完了するために再起動します。続行しますか？");
    Shoot(window, "update-ready");
}, feed: Environment.GetEnvironmentVariable("E2E_FEED") ?? throw new InvalidOperationException("E2E_FEED is not set"));

void WaitForText(Window window, string id, string expected)
{
    var element = Find(window, id);

    if (!Retry.WhileFalse(() => element.Name == expected, TimeSpan.FromSeconds(30)).Success)
    {
        throw new InvalidOperationException($"{id} is \"{element.Name}\", expected \"{expected}\"");
    }
}

void AdvancedSettings() => WithApp(null, (_, window) =>
{
    Press(window, "format-PNG");
    Press(window, "advancedSettings");
    var level = Find(window, "setting-pngx_level").Patterns.RangeValue.Pattern;
    Shoot(window, "advanced-settings");
    if (level.Minimum.Value != 0 || level.Maximum.Value != 6)
    {
        throw new InvalidOperationException($"the level range is {level.Minimum.Value} to {level.Maximum.Value}");
    }
    level.SetValue(3);
    Press(window, "PrimaryButton");

    WaitForText(window, "changedCount", "1 項目を変更");
});

// Selects an entry of the navigation or presses a button, as assistive technology does.
void Press(Window window, string id)
{
    var element = Find(window, id);

    if (!Retry.WhileFalse(() => element.IsEnabled, TimeSpan.FromSeconds(30)).Success)
    {
        throw new InvalidOperationException($"{id} is disabled");
    }

    if (element.Patterns.SelectionItem.TryGetPattern(out var selection))
    {
        selection.Select();
    }
    else
    {
        element.Patterns.Invoke.Pattern.Invoke();
    }
}

AutomationElement Find(Window window, string id) =>
    Retry.WhileNull(() => window.FindFirstDescendant(cf => cf.ByAutomationId(id)), TimeSpan.FromSeconds(30), TimeSpan.FromMilliseconds(200)).Result
        ?? throw new InvalidOperationException($"element {id} not found");

void WaitForStatus(Window window, string expected, TimeSpan timeout)
{
    var status = Find(window, "statusText");
    var watch = Stopwatch.StartNew();

    while (watch.Elapsed < timeout)
    {
        if (status.Name == expected)
        {
            return;
        }
        Thread.Sleep(300);
    }
    throw new TimeoutException($"status is \"{status.Name}\", expected \"{expected}\"");
}

void Shoot(Window window, string name)
{
    Thread.Sleep(500);
    using var image = CaptureWindow(window);
    image.Save(Path.Combine(shots, name + ".png"));
}

// Asks the window to draw itself, so the picture is complete although other windows cover it.
Bitmap CaptureWindow(Window window)
{
    const uint RenderFullContent = 2;
    var bounds = window.BoundingRectangle;
    var image = new Bitmap(bounds.Width, bounds.Height);
    using var graphics = Graphics.FromImage(image);
    var context = graphics.GetHdc();

    try
    {
        if (!PrintWindow(window.Properties.NativeWindowHandle.Value, context, RenderFullContent))
        {
            throw new InvalidOperationException("the window could not be captured");
        }
    }
    finally
    {
        graphics.ReleaseHdc(context);
    }
    return image;
}

double Brightness(Window window)
{
    using var image = CaptureWindow(window);
    var (total, count) = (0.0, 0);

    for (var y = 0; y < image.Height; y += 20)
    {
        for (var x = 0; x < image.Width; x += 20)
        {
            total += image.GetPixel(x, y).GetBrightness();
            ++count;
        }
    }
    return total / count;
}

internal static partial class Program
{
    [LibraryImport("kernel32.dll")]
    private static partial nint GlobalAlloc(uint flags, nuint size);

    [LibraryImport("kernel32.dll")]
    private static partial nint GlobalLock(nint memory);

    [LibraryImport("kernel32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool GlobalUnlock(nint memory);

    [LibraryImport("user32.dll", EntryPoint = "PostMessageW", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool PostMessage(nint window, uint message, nint wordParameter, nint longParameter);

    [LibraryImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool PrintWindow(nint window, nint context, uint flags);

    [LibraryImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool SetWindowPos(nint window, nint insertAfter, int x, int y, int width, int height, uint flags);

    private const nint HwndTopmost = -1;
    // SWP_NOSIZE, SWP_NOMOVE and SWP_NOACTIVATE
    private const uint KeepPositionAndSize = 0x13;
}

/// <summary>A small window that starts a drag with files, like Explorer, when the mouse is pressed on it.</summary>
internal static class DragSource
{
    public static void Run(string log, int x, int y, string[] paths)
    {
        var last = "";
        void Add(string text)
        {
            if (text != last)
            {
                last = text;
                File.AppendAllText(log, text + "\n");
            }
        }

        var thread = new Thread(() =>
        {
            var form = new System.Windows.Forms.Form
            {
                FormBorderStyle = System.Windows.Forms.FormBorderStyle.None,
                StartPosition = System.Windows.Forms.FormStartPosition.Manual,
                ShowInTaskbar = false,
                TopMost = true,
                BackColor = Color.Orange,
                Bounds = new Rectangle(x - 30, y - 30, 60, 60),
            };
            form.Shown += (_, _) => Add($"shown elevated={Environment.IsPrivilegedProcess}");
            form.GiveFeedback += (_, args) => Add($"target answers {args.Effect}");
            form.MouseDown += (_, _) =>
            {
                Add("pressed");
                Add($"ended with {form.DoDragDrop(new System.Windows.Forms.DataObject(System.Windows.Forms.DataFormats.FileDrop, paths), System.Windows.Forms.DragDropEffects.Copy)}");
            };
            System.Windows.Forms.Application.Run(form);
        });
        thread.SetApartmentState(ApartmentState.STA);
        thread.Start();
        thread.Join();
    }
}
