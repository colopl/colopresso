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
// E2E_FEED is the address of the appcast that e2e/prepare_update.mjs wrote for the installer of version 99.0.0.
// E2E_OLD_INSTALLER and E2E_INSTALLER are the installers of the last Electron version and of the app. The scenarios
// migration and install-update install them for the current user, so they belong on a runner only.

using System.Diagnostics;
using System.Drawing;
using System.Runtime.InteropServices;
using FlaUI.Core;
using FlaUI.Core.AutomationElements;
using FlaUI.Core.Capturing;
using FlaUI.Core.Definitions;
using FlaUI.Core.Tools;
using FlaUI.UIA3;
using Microsoft.Win32;

// The boxes for the path in the dialogs of the system.
const string FolderBox = "1152";
const string OpenBox = "1148";
const string SaveBox = "1001";

var (exe, root, shots) = (Path.GetFullPath(args[0]), Path.GetFullPath(args[1]), Path.GetFullPath(args[2]));
var failures = 0;
var current = "";

Console.OutputEncoding = System.Text.Encoding.UTF8;
Directory.CreateDirectory(shots);

foreach (var folder in new[] { "SysWOW64", "System32" })
{
    var shell = $@"C:\Windows\{folder}\WindowsPowerShell\v1.0\powershell.exe";
    foreach (var command in new[] { "exit 0", "exit 0", "Get-CimInstance -ClassName Win32_Process | Out-Null", "Get-CimInstance -ClassName Win32_Process | Out-Null" })
    {
        var watch = Stopwatch.StartNew();
        using var process = Process.Start(shell, ["-NoProfile", "-NonInteractive", "-C", command]);
        process.WaitForExit();
        Console.WriteLine($"  {folder} \"{command}\" took {watch.Elapsed.TotalSeconds:0.0}s");
    }
}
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
Run("migration", Migration);
Run("install-update", InstallUpdate);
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
void WithApp(string? input, Action<UIA3Automation, Window> action, string? data = null, string? feed = null, string? archive = null, string? drop = null, string? path = null)
{
    var start = new ProcessStartInfo(path ?? exe) { UseShellExecute = false };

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

    using var app = Application.Launch(start);
    Drive(app, action);
}

void Drive(Application app, Action<UIA3Automation, Window> action)
{
    // The default is too short for the first start on a busy runner.
    var timeout = TimeSpan.FromSeconds(60);
    using var automation = new UIA3Automation { ConnectionTimeout = timeout, TransactionTimeout = timeout };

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
        // Other parts of the dialog have the same id.
        if (dialog.FindFirstDescendant(cf => cf.ByAutomationId(box).And(cf.ByControlType(ControlType.Edit))) is { } edit)
        {
            return Tuple.Create(dialog, edit);
        }
    }
    return null;
}

// The dialog for saving ignores a text that did not come from the keyboard. The messages for it go to the box alone, so
// neither the keyboard nor the focus matters.
void SendText(AutomationElement edit, string text)
{
    const uint SetSelection = 0xB1;
    const uint Character = 0x102;
    var box = edit.Properties.NativeWindowHandle.Value;

    SendMessage(box, SetSelection, 0, -1);
    foreach (var character in text)
    {
        SendMessage(box, Character, character, 1);
    }
}

// Types the path into the real dialog of the system. Every kind of dialog has another box for it.
void ConfirmDialog(UIA3Automation automation, Window window, string box, string path, string? picture = null)
{
    var (dialog, edit) = Retry.WhileNull(
        () => FindDialog(automation, window, box), TimeSpan.FromSeconds(90), TimeSpan.FromMilliseconds(250), ignoreException: true).Result
        ?? throw new InvalidOperationException("no dialog among: " + string.Join(", ", FindDialogs(automation, window).Select(Describe)));

    if (box == SaveBox)
    {
        SendText(edit, path);
    }
    else
    {
        edit.AsTextBox().Text = path;
    }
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

    DownloadUpdate(window);
    Shoot(window, "update-ready");
}, feed: Required("E2E_FEED"));

void DownloadUpdate(Window window)
{
    Find(window, "releaseNotes");
    Press(window, "PrimaryButton");
    WaitForText(window, "updateMessage", "バージョン 99.0.0 のインストールを完了するために再起動します。続行しますか？");
}

string Required(string name) => Environment.GetEnvironmentVariable(name) ?? throw new InvalidOperationException($"{name} is not set");

void Expect(bool condition, string message)
{
    if (!condition)
    {
        throw new InvalidOperationException(message);
    }
}

string Known(Environment.SpecialFolder folder, params string[] parts) => Path.Combine([Environment.GetFolderPath(folder), .. parts]);

string Installed(params string[] parts) => Known(Environment.SpecialFolder.LocalApplicationData, ["Programs", "colopresso", .. parts]);

string[] Shortcuts() =>
[
    Known(Environment.SpecialFolder.Programs, "colopresso.lnk"),
    Known(Environment.SpecialFolder.DesktopDirectory, "colopresso.lnk"),
];

// The versions in the list of installed apps.
List<string> InstalledVersions()
{
    using var entries = Registry.CurrentUser.OpenSubKey(@"Software\Microsoft\Windows\CurrentVersion\Uninstall")!;
    var versions = new List<string>();

    foreach (var name in entries.GetSubKeyNames())
    {
        using var entry = entries.OpenSubKey(name);
        if (entry?.GetValue("DisplayName") is string title && title.StartsWith("colopresso"))
        {
            versions.Add(entry.GetValue("DisplayVersion") as string ?? "");
        }
    }
    return versions;
}

void RunInstaller(string installer, params string[] arguments)
{
    var watch = Stopwatch.StartNew();
    using var process = Process.Start(installer, arguments);

    var line = "";
    while (watch.Elapsed < TimeSpan.FromMinutes(12) && !process.WaitForExit(1000))
    {
        string[] names = ["powershell", "cmd", "tasklist", "old-uninstaller", "MsMpEng", "WmiPrvSE", "colopresso"];
        var now = string.Join(' ', names.Where(name => Process.GetProcessesByName(name).Length > 0));
        var size = Directory.Exists(Installed()) ? Directory.EnumerateFiles(Installed(), "*", SearchOption.AllDirectories).Count() : 0;
        if ($"{now} {size}" != line)
        {
            line = $"{now} {size}";
            Console.WriteLine($"    took {watch.Elapsed.TotalSeconds:0}s: {line}");
        }
    }
    if (!process.HasExited)
    {
        ShootFailure();
        throw new InvalidOperationException($"{installer} does not end. Running: {string.Join(", ", Process.GetProcesses().Select(item => item.ProcessName).Order())}");
    }
    Console.WriteLine($"  {Path.GetFileName(installer)} took {watch.Elapsed.TotalSeconds:0.0}s");
    Expect(process.ExitCode == 0, $"{installer} ended with {process.ExitCode}");
}

// Drives the app that the installer started. It uses the settings of the current user.
void WithInstalledApp(Action<UIA3Automation, Window> action)
{
    // A process that just started does not know its file yet.
    var process = Retry.WhileNull(
        () => Process.GetProcessesByName("colopresso").FirstOrDefault(item => item.MainModule?.FileName == Installed("colopresso.exe")),
        TimeSpan.FromSeconds(60), ignoreException: true).Result ?? throw new InvalidOperationException("the installer did not start the app");

    using var app = Application.Attach(process);
    Drive(app, action);
}

// Replaces the released Electron version with the arguments that its updater uses.
void Migration()
{
    var exported = Known(Environment.SpecialFolder.ApplicationData, "colopresso", "exported-settings.json");

    RunInstaller(Required("E2E_OLD_INSTALLER"), "/S");
    Expect(File.Exists(Installed("resources", "app.asar")), "the Electron version is not installed");
    Expect(InstalledVersions().Count == 1, "the Electron version is not in the list of apps");
    Directory.CreateDirectory(Path.GetDirectoryName(exported)!);
    File.Copy(Path.Combine(root, "data-electron", "exported-settings.json"), exported, overwrite: true);

    RunInstaller(Required("E2E_INSTALLER"), "--updated", "--force-run");
    WithInstalledApp((_, window) =>
    {
        WaitForText(window, "changedCount", "2 項目を変更");
        Shoot(window, "migration");
    });

    var left = new[] { "resources", "locales", "ffmpeg.dll", "icudtl.dat" }.Where(name => Path.Exists(Installed(name))).ToList();
    Expect(left.Count == 0, $"the Electron version left {string.Join(", ", left)}");
    Expect(InstalledVersions() is ["0.0.0"], $"the list of apps has the versions {string.Join(", ", InstalledVersions())}");

    dynamic shell = Activator.CreateInstance(Type.GetTypeFromProgID("WScript.Shell")!)!;
    foreach (var shortcut in Shortcuts())
    {
        Expect(File.Exists(shortcut), $"{shortcut} is missing");
        string target = shell.CreateShortcut(shortcut).TargetPath;
        Expect(target == Installed("colopresso.exe"), $"{shortcut} leads to {target}");
    }
}

// The app that the migration installed replaces itself. In the end nothing of it is left.
void InstallUpdate()
{
    WithApp(null, (_, window) =>
    {
        DownloadUpdate(window);
        Press(window, "PrimaryButton");
        Expect(Retry.WhileTrue(() => Process.GetProcessesByName("colopresso").Length > 0, TimeSpan.FromSeconds(60)).Success, "the app does not close");
    }, feed: Required("E2E_FEED"), path: Installed("colopresso.exe"));

    WithInstalledApp((_, window) => Shoot(window, "install-update"));
    Expect(InstalledVersions() is ["99.0.0"], $"the list of apps has the versions {string.Join(", ", InstalledVersions())}");

    RunInstaller(Installed("Uninstall colopresso.exe"), "/S");
    // The uninstaller goes on in a copy of itself.
    Expect(Retry.WhileTrue(() => Directory.Exists(Installed()) || InstalledVersions().Count > 0, TimeSpan.FromSeconds(60)).Success, "the app is still installed");
    Expect(!Shortcuts().Any(File.Exists), "a shortcut is left");
}

// Expects one of the texts, such as the same one in every language of the app.
void WaitForText(Window window, string id, params string[] expected)
{
    // An empty text has no name.
    var name = Find(window, id).Properties.Name;

    if (!Retry.WhileFalse(() => expected.Contains(name.ValueOrDefault), TimeSpan.FromSeconds(30)).Success)
    {
        throw new InvalidOperationException($"{id} is \"{name.ValueOrDefault}\", expected \"{string.Join("\" or \"", expected)}\"");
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
    [LibraryImport("user32.dll", EntryPoint = "SendMessageW")]
    private static partial nint SendMessage(nint window, uint message, nint first, nint second);

    [LibraryImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool PrintWindow(nint window, nint context, uint flags);
}
