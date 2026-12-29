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
// screen, so other windows on top, the mouse and the focus do not matter. Real clicks and drags are not covered. Usage: ColopressoE2E <app.exe> <input root> <screenshot dir>
// The input root holds one prepared folder per scenario; e2e/check_outputs.py validates the results.
// E2E_FEED is the address of the appcast that e2e/prepare_update.mjs wrote.

using System.Diagnostics;
using System.Drawing;
using System.Runtime.InteropServices;
using FlaUI.Core;
using FlaUI.Core.AutomationElements;
using FlaUI.Core.Capturing;
using FlaUI.Core.Tools;
using FlaUI.UIA3;

// The boxes for the path in the dialogs of the system.
const string FolderBox = "1152";
const string OpenBox = "1148";
const string SaveBox = "1001";

var (exe, root, shots) = (Path.GetFullPath(args[0]), Path.GetFullPath(args[1]), Path.GetFullPath(args[2]));
var failures = 0;
var current = "";

Console.OutputEncoding = System.Text.Encoding.UTF8;
Directory.CreateDirectory(shots);

Run("webp", () => ConvertFolder("webp", "WebP", null));
Run("avif", () => ConvertFolder("avif", "AVIF", null));
Run("pngx-palette256", () => ConvertFolder("pngx-palette256", "PNG", 0));
Run("pngx-limited", () => ConvertFolder("pngx-limited", "PNG", 1));
Run("pngx-reduced", () => ConvertFolder("pngx-reduced", "PNG", 2));
Run("cancel", CancelConversion);
Run("real-folder-dialog", RealFolderDialog);
Run("files-dialog", FilesDialog);
Run("output-folder-dialog", OutputFolderDialog);
Run("zip-dialog", ZipDialog);
Run("profile-dialogs", ProfileDialogs);
Run("theme-switch", ThemeSwitch);
Run("app-settings", AppSettings);
Run("reset-everything", ResetEverything);
Run("advanced-settings", AdvancedSettings);
Run("profiles", Profiles);
Run("settings-persistence", SettingsPersistence);
Run("electron-settings", ElectronSettings);
Run("update-notes", UpdateNotes);
Run("output-folder", OutputFolder);
Run("delete-originals", DeleteOriginals);
Run("zip", Zip);
Run("copy-error", CopyError);
Run("drop", Drop);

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

// The scenarios expect Japanese texts, whatever the language of the PC is.
string NewDataFolder()
{
    var folder = Path.Combine(root, "data-" + Guid.NewGuid());

    Directory.CreateDirectory(folder);
    File.WriteAllText(Path.Combine(folder, "exported-settings.json"), """{"version": 2, "language": "ja-jp"}""");
    return folder;
}

// Every start gets settings of its own, unless a scenario passes a folder.
void WithApp(string? input, Action<UIA3Automation, Window> action, string? data = null, string? feed = null, string? archive = null, string? drop = null)
{
    var start = new ProcessStartInfo(exe) { UseShellExecute = false };

    start.Environment["COLOPRESSO_E2E_DATA_DIR"] = data ?? NewDataFolder();
    start.Environment[feed is null ? "COLOPRESSO_DISABLE_UPDATER" : "COLOPRESSO_E2E_FEED"] = feed ?? "1";
    if (input is not null)
    {
        start.Environment["COLOPRESSO_E2E_INPUT"] = input;
    }
    if (archive is not null)
    {
        start.Environment["COLOPRESSO_E2E_ZIP"] = archive;
    }
    if (drop is not null)
    {
        start.Environment["COLOPRESSO_E2E_DROP"] = drop;
    }

    // The default is too short for the first start on a busy runner.
    var timeout = TimeSpan.FromSeconds(60);
    using var automation = new UIA3Automation { ConnectionTimeout = timeout, TransactionTimeout = timeout };
    using var app = Application.Launch(start);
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

// Windows can show dialogs of its own, so the right one is the one with the box for the name.
Tuple<AutomationElement, AutomationElement>? FindDialog(UIA3Automation automation, Window window, string box)
{
    foreach (var dialog in FindDialogs(automation, window))
    {
        if (dialog.FindAllDescendants(cf => cf.ByAutomationId(box)).FirstOrDefault(element => element.Patterns.Value.IsSupported) is { } edit)
        {
            return Tuple.Create(dialog, edit);
        }
    }
    return null;
}

// Types the path into the real dialog of the system. Every kind of dialog has another box for it.
void ConfirmDialog(UIA3Automation automation, Window window, string box, string path, string? picture = null)
{
    var (dialog, edit) = Retry.WhileNull(
        () => FindDialog(automation, window, box), TimeSpan.FromSeconds(90), TimeSpan.FromMilliseconds(250), ignoreException: true).Result
        ?? throw new InvalidOperationException("no dialog among: " + string.Join(", ", FindDialogs(automation, window).Select(Describe)));

    edit.AsTextBox().Text = path;
    Thread.Sleep(500);
    if (picture is not null)
    {
        using var screen = Capture.Screen();
        screen.ToFile(Path.Combine(shots, picture + ".png"));
    }
    (dialog.FindFirstChild(cf => cf.ByAutomationId("1")) ?? throw new InvalidOperationException("no confirm button")).AsButton().Invoke();
}

void RealFolderDialog() => WithApp(null, (automation, window) =>
{
    Press(window, "selectFolder");
    ConfirmDialog(automation, window, FolderBox, Path.Combine(root, "dialog"), "dialog");
    WaitForStatus(window, "完了: 1 件", TimeSpan.FromMinutes(2));
});

void FilesDialog() => WithApp(null, (automation, window) =>
{
    Press(window, "selectFiles");
    ConfirmDialog(automation, window, OpenBox, Path.Combine(root, "files-dialog", "chosen.png"));
    WaitForStatus(window, "完了: 1 件", TimeSpan.FromMinutes(2));
});

void OutputFolderDialog() => WithApp(Path.Combine(root, "output-dialog"), (automation, window) =>
{
    var results = Path.Combine(root, "output-dialog-results");

    Press(window, "conversionOptions");
    Find(window, "outputFolder").Patterns.Toggle.Pattern.Toggle();
    ConfirmDialog(automation, window, FolderBox, results);
    WaitForText(window, "outputFolderPath", results);
    Press(window, "CloseButton");
    Press(window, "selectFolder");
    WaitForStatus(window, "完了: 1 件", TimeSpan.FromMinutes(2));
});

void ZipDialog() => WithApp($"{Path.Combine(root, "zip", "128x128.png")}\n{Path.Combine(root, "zip", "example.png")}", (automation, window) =>
{
    Press(window, "conversionOptions");
    Find(window, "createZip").Patterns.Toggle.Pattern.Toggle();
    Press(window, "CloseButton");
    Press(window, "selectFolder");
    ConfirmDialog(automation, window, SaveBox, Path.Combine(root, "zip-dialog", "chosen.zip"));
    WaitForStatus(window, "ZIP ファイルを作成しました", TimeSpan.FromMinutes(2));
});

// Writes a profile to a file and reads it again.
void ProfileDialogs() => WithApp(null, (automation, window) =>
{
    var file = Path.Combine(root, "profile-dialogs", "profile.json");

    Press(window, "format-PNG");
    Press(window, "advancedSettings");
    Find(window, "setting-pngx_level").Patterns.RangeValue.Pattern.SetValue(3);
    WaitForText(window, "settingsChanged", "1 項目を変更");
    Press(window, "profileExport");
    ConfirmDialog(automation, window, SaveBox, file);
    WaitForText(window, "settingsMessage", "プロファイル \"current\" をエクスポートしました");

    Press(window, "SecondaryButton");
    WaitForText(window, "settingsChanged", "すべて既定値");
    Press(window, "profileImport");
    ConfirmDialog(automation, window, OpenBox, file);
    Press(window, "profileNameSave");
    WaitForText(window, "settingsMessage", "プロファイル \"imported\" をインポートしました");
    WaitForText(window, "settingsChanged", "1 項目を変更");
});

// The files take long enough that the conversion cannot end by itself before.
void CancelConversion()
{
    var folder = Path.Combine(root, "cancel");

    WithApp(folder, (_, window) =>
    {
        Press(window, "selectFolder");
        Press(window, "cancel");
        WaitForStatus(window, "キャンセルしました", TimeSpan.FromMinutes(2));
        if (!Retry.WhileFalse(() => Find(window, "selectFolder").IsEnabled, TimeSpan.FromSeconds(30)).Success)
        {
            throw new InvalidOperationException("no other conversion can start");
        }
        Shoot(window, "cancel");
    });

    var (sources, results) = (Directory.GetFiles(folder, "*.png").Length, Directory.GetFiles(folder, "*.webp").Length);
    if (results >= sources)
    {
        throw new InvalidOperationException($"all {results} files were converted");
    }
}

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
    var data = NewDataFolder();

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

// The app gets the data that Windows passes to it with a drop. A real drag needs the mouse, and WinUI refuses it if the
// app or the source runs as an administrator, as everything does on the runners.
void Drop()
{
    var folder = Path.Combine(root, "drop");
    string[] results = [Path.Combine(folder, "128x128.webp"), Path.Combine(folder, "folder", "128x128.webp")];

    WithApp(null, (_, window) =>
    {
        Press(window, "selectFolder");
        WaitForStatus(window, "完了: 2 件", TimeSpan.FromMinutes(1));
        Shoot(window, "drop");
    }, drop: $"{Path.Combine(folder, "128x128.png")}\n{Path.Combine(folder, "folder")}");
    if (results.FirstOrDefault(path => !File.Exists(path)) is { } missing)
    {
        throw new InvalidOperationException($"{missing} is missing");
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

// Expects one of the texts, such as the same one in every language of the app.
void WaitForText(Window window, string id, params string[] expected)
{
    var element = Find(window, id);

    if (!Retry.WhileFalse(() => expected.Contains(element.Name), TimeSpan.FromSeconds(30)).Success)
    {
        throw new InvalidOperationException($"{id} is \"{element.Name}\", expected \"{string.Join("\" or \"", expected)}\"");
    }
}

// The texts change at once, and the language is still there after the next start.
void AppSettings()
{
    var data = NewDataFolder();

    WithApp(null, (_, window) =>
    {
        WaitForText(window, "changedCount", "すべて既定値");
        Press(window, "openSettings");
        var details = Find(window, "buildInfo").Name;
        if (!details.Contains("libcolopresso: ") || !details.Contains("Build time: "))
        {
            throw new InvalidOperationException($"the build information is: {details}");
        }
        Find(window, "language").AsComboBox().Select(1);
        WaitForText(window, "changedCount", "All defaults");
        WaitForText(window, "statusText", "Ready");
        Shoot(window, "app-settings");
        Press(window, "CloseButton");
        WaitForText(window, "selectFolder", "Choose folder…");
        Shoot(window, "english");
        Thread.Sleep(2000);
    }, data);
    WithApp(null, (_, window) =>
    {
        WaitForText(window, "changedCount", "All defaults");
        Press(window, "format-PNG");
        Press(window, "advancedSettings");
        WaitForText(window, "settingsChanged", "All defaults");
        Shoot(window, "english-settings");
    }, data);
}

// The settings of the Electron app must not come back with the next start. The language is the one of the PC again.
void ResetEverything()
{
    var data = Path.Combine(root, "data-reset");
    string[] defaults = ["すべて既定値", "All defaults"];

    WithApp(null, (_, window) =>
    {
        WaitForText(window, "changedCount", "2 項目を変更");
        Press(window, "openSettings");
        Press(window, "resetEverything");
        Press(window, "resetEverythingConfirm");
        WaitForText(window, "statusText", "すべての設定をリセットしました", "All settings were reset");
        WaitForText(window, "changedCount", defaults);
        Shoot(window, "reset-everything");
        Thread.Sleep(2000);
    }, data);
    WithApp(null, (_, window) => WaitForText(window, "changedCount", defaults), data);

    var stored = File.ReadAllText(Path.Combine(data, "settings.json"));
    if (stored.Contains("My profile"))
    {
        throw new InvalidOperationException($"the profile was not deleted: {stored}");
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
    [LibraryImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool PrintWindow(nint window, nint context, uint flags);
}
