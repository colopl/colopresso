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

using System.Collections.ObjectModel;
using System.Diagnostics;
using System.Globalization;
using Microsoft.UI.Windowing;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Controls.Primitives;
using Microsoft.Windows.Storage.Pickers;
using Windows.ApplicationModel.DataTransfer;
using Windows.Graphics;
using Windows.Storage;

namespace Colopresso.Prototype;

public sealed partial class MainWindow : Window
{
    private const int PngFormat = 2;
    private const string PngModeField = "pngx_lossy_type";

    // Icons are the one part of a format that each platform chooses itself.
    private static readonly string[] FormatGlyphs = ["\uE774", "\uE945", "\uE790"];

    private readonly ObservableCollection<FileItem> _items = [];
    private readonly SettingsStore _store = new();
    private readonly DispatcherTimer _saveTimer = new() { Interval = TimeSpan.FromMilliseconds(300) };
    private readonly DispatcherTimer _updateTimer = new() { Interval = Updater.CheckInterval };
    // Only one dialog can be open at a time.
    private readonly SemaphoreSlim _dialogs = new(1, 1);
    private readonly Updater? _updater;
    private readonly FormatSettings[] _settings;
    private CancellationTokenSource? _cancellation;
    private int _format;
    private bool _refreshing = true;

    public MainWindow()
    {
        _settings = [.. FormatDefinition.All.Select((_, index) => _store.Load((byte)index))];
        InitializeComponent();
        ExtendsContentIntoTitleBar = true;
        SetTitleBar(AppTitleBar);
        AppWindow.Resize(new SizeInt32(980, 740));
        Files.ItemsSource = _items;

        var mode = _settings[PngFormat].Fields.First(field => field.Id == PngModeField);
        PngMode.Header = mode.Label;
        foreach (var option in mode.Options!)
        {
            PngMode.Items.Add(option.Label);
        }

        OptionsSummary.Text = _store.Options.Summary;

        for (var index = 0; index < FormatDefinition.All.Length; ++index)
        {
            var name = FormatDefinition.All[index].Name;
            var item = new NavigationViewItem { Content = name, Tag = index, Icon = new FontIcon { Glyph = FormatGlyphs[index] } };

            AutomationProperties.SetAutomationId(item, "format-" + name);
            Nav.MenuItems.Add(item);
        }
        Nav.SelectedItem = Nav.MenuItems[1 + (_store.SelectedFormat ?? 0)];
        if (_store.Theme is { } theme)
        {
            SetTheme(theme == "dark" ? ElementTheme.Dark : ElementTheme.Light);
        }

        _saveTimer.Tick += (_, _) =>
        {
            _saveTimer.Stop();
            _store.Flush();
        };
        _store.Changed += () =>
        {
            _saveTimer.Stop();
            _saveTimer.Start();
        };
        Closed += (_, _) => _store.Flush();

        ProbeDrop();
        _updater = Updater.Create(_store.Folder, () => DispatcherQueue.TryEnqueue(Close));
        if (_updater is not null)
        {
            CheckForUpdates.Visibility = Visibility.Visible;
            Root.Loaded += async (_, _) => await CheckForUpdatesAsync(false);
            _updateTimer.Tick += async (_, _) => await CheckForUpdatesAsync(false);
            _updateTimer.Start();
        }
    }

    private readonly List<FileDrop> _drops = [];

    /// <summary>Temporary: compares the ways to receive files.</summary>
    private void ProbeDrop()
    {
        var mode = Environment.GetEnvironmentVariable("COLOPRESSO_DROP_PROBE");
        var log = Environment.GetEnvironmentVariable("COLOPRESSO_DROP_LOG");

        if (mode is null || log is null)
        {
            return;
        }
        Root.Loaded += async (_, _) =>
        {
            var window = WinRT.Interop.WindowNative.GetWindowHandle(this);
            void Take(string[] paths)
            {
                File.AppendAllText(log, $"message with {paths.Length} path(s): {string.Join(" | ", paths)}\n");
                DispatcherQueue.TryEnqueue(async () => await ConvertAsync(paths));
            }

            await Task.Delay(1500);
            File.AppendAllText(log, $"mode={mode} elevated={Environment.IsPrivilegedProcess}\n{FileDrop.Describe(window)}");
            if (mode is "unlisted" or "children")
            {
                DropZone.AllowDrop = false;
            }
            if (mode is "children")
            {
                foreach (var child in FileDrop.Children(window).ToList())
                {
                    var revoked = FileDrop.RevokeDragDrop(child);
                    var drop = new FileDrop(child, Take);
                    _drops.Add(drop);
                    File.AppendAllText(log, $"revoke {revoked:x} subclassed={drop.Subclassed}\n");
                }
            }
            if (mode is not "xaml")
            {
                _drops.Add(new FileDrop(window, Take, mode is not "nofilter"));
            }
            await Task.Delay(300);
            File.AppendAllText(log, $"after\n{FileDrop.Describe(window)}");
        };
    }

    private async void OnCheckForUpdatesClick(object sender, RoutedEventArgs args) => await CheckForUpdatesAsync(true);

    /// <summary>Only a check that the user asked for reports that there is no update or that it failed.</summary>
    private async Task CheckForUpdatesAsync(bool isRequested)
    {
        CheckForUpdates.IsEnabled = false;
        try
        {
            if (await _updater!.CheckAsync() is { } item)
            {
                await ShowDialogAsync(() => new UpdateDialog(_updater, item, Root.XamlRoot, Root.ActualTheme).ShowAsync());
            }
            else if (isRequested)
            {
                await ShowDialogAsync(() => ShowMessageAsync(Strings.Text("noUpdate")));
            }
        }
        catch (Exception error)
        {
            if (isRequested)
            {
                await ShowDialogAsync(() => ShowMessageAsync(error.Message));
            }
        }
        CheckForUpdates.IsEnabled = true;
    }

    private async Task ShowMessageAsync(string text)
    {
        await new ContentDialog
        {
            XamlRoot = Root.XamlRoot,
            RequestedTheme = Root.ActualTheme,
            Content = text,
            CloseButtonText = Strings.Text("close"),
        }.ShowAsync();
    }

    private async Task ShowDialogAsync(Func<Task> show)
    {
        await _dialogs.WaitAsync();
        try
        {
            await show();
        }
        finally
        {
            _dialogs.Release();
        }
    }

    private void SaveSettings()
    {
        _store.Save(_settings[_format]);
        ShowSettings();
    }

    private void SetTheme(ElementTheme theme)
    {
        Root.RequestedTheme = theme;
        // The caption buttons belong to the system and do not follow the theme of the content.
        AppWindow.TitleBar.PreferredTheme = theme == ElementTheme.Dark ? TitleBarTheme.Dark : TitleBarTheme.Light;
    }

    private void OnFormatChanged(NavigationView sender, NavigationViewSelectionChangedEventArgs args)
    {
        if (args.SelectedItem is not NavigationViewItem { Tag: int format })
        {
            return;
        }

        if (_format != format)
        {
            _store.SelectedFormat = format;
        }
        _format = format;
        FormatTitle.Text = FormatDefinition.All[_format].Name;
        FormatSummary.Text = FormatDefinition.All[_format].Summary;
        PngMode.Visibility = _format == PngFormat ? Visibility.Visible : Visibility.Collapsed;
        ShowSettings();
    }

    private void ShowSettings()
    {
        var settings = _settings[_format];

        _refreshing = true;
        Quality.Value = settings.Quality;
        Lossless.IsOn = settings.Lossless;
        if (_format == PngFormat)
        {
            PngMode.SelectedIndex = (int)settings[PngModeField];
        }
        Quality.IsEnabled = !Lossless.IsOn;
        ChangedCount.Text = settings.ChangedText;
        _refreshing = false;
    }

    private void OnQualityChanged(object sender, RangeBaseValueChangedEventArgs args)
    {
        if (!_refreshing)
        {
            _settings[_format].Quality = args.NewValue;
            SaveSettings();
        }
    }

    private void OnPngModeChanged(object sender, SelectionChangedEventArgs args)
    {
        if (!_refreshing && PngMode.SelectedIndex >= 0)
        {
            _settings[PngFormat][PngModeField] = PngMode.SelectedIndex;
            SaveSettings();
        }
    }

    private void OnLosslessToggled(object sender, RoutedEventArgs args)
    {
        if (!_refreshing)
        {
            _settings[_format].Lossless = Lossless.IsOn;
            SaveSettings();
        }
    }

    private async void OnAdvancedSettingsClick(object sender, RoutedEventArgs args)
    {
        var format = _format;
        var dialog = new AdvancedSettingsDialog(_settings[format], _store, AppWindow.Id, Root.XamlRoot, Root.ActualTheme);

        await ShowDialogAsync(async () =>
        {
            if (await dialog.ShowAsync() is { } settings)
            {
                _settings[format] = settings;
                SaveSettings();
            }
        });
    }

    private async void OnConversionOptionsClick(object sender, RoutedEventArgs args)
    {
        var dialog = new ConversionOptionsDialog(_store.Options, ChangeOptions, AppWindow.Id, Root.XamlRoot, Root.ActualTheme);

        await ShowDialogAsync(dialog.ShowAsync);
    }

    private void ChangeOptions(ConversionOptions options)
    {
        _store.Options = options;
        OptionsSummary.Text = options.Summary;
    }

    private void OnCopyErrorClick(object sender, RoutedEventArgs args)
    {
        var content = new DataPackage();

        content.SetText((string)((Button)sender).Tag);
        Clipboard.SetContent(content);
        StatusText.Text = Strings.Text("errorCopied");
    }

    private void OnThemeClick(object sender, RoutedEventArgs args)
    {
        SetTheme(Root.ActualTheme == ElementTheme.Dark ? ElementTheme.Light : ElementTheme.Dark);
        _store.Theme = Root.RequestedTheme == ElementTheme.Dark ? "dark" : "light";
    }

    private async void OnSelectFolderClick(object sender, RoutedEventArgs args)
    {
        if (Environment.GetEnvironmentVariable("COLOPRESSO_E2E_DROP") is { } dropped)
        {
            await ConvertDroppedAsync(await SimulateDropAsync(dropped.Split('\n')));
            return;
        }

        var path = Environment.GetEnvironmentVariable("COLOPRESSO_E2E_INPUT");

        if (string.IsNullOrEmpty(path))
        {
            path = (await new FolderPicker(AppWindow.Id).PickSingleFolderAsync())?.Path;
        }

        if (!string.IsNullOrEmpty(path))
        {
            await ConvertAsync(path.Split('\n'));
        }
    }

    private void OnDragOver(object sender, DragEventArgs args)
    {
        args.AcceptedOperation = DataPackageOperation.Copy;
        DropOutline.StrokeThickness = 3;
    }

    private void OnDragLeave(object sender, DragEventArgs args)
    {
        DropOutline.StrokeThickness = 1.5;
    }

    private async void OnDrop(object sender, DragEventArgs args)
    {
        DropOutline.StrokeThickness = 1.5;
        if (Environment.GetEnvironmentVariable("COLOPRESSO_DROP_LOG") is { } log)
        {
            File.AppendAllText(log, "XAML drop\n");
        }

        await ConvertDroppedAsync(args.DataView);
    }

    private async Task ConvertDroppedAsync(DataPackageView data)
    {
        if (data.Contains(StandardDataFormats.StorageItems))
        {
            var items = await data.GetStorageItemsAsync();
            await ConvertAsync(items.Select(item => item.Path));
        }
    }

    private static async Task<DataPackageView> SimulateDropAsync(IEnumerable<string> paths)
    {
        var package = new DataPackage();
        var items = new List<IStorageItem>();

        foreach (var path in paths)
        {
            items.Add(Directory.Exists(path) ? await StorageFolder.GetFolderFromPathAsync(path) : await StorageFile.GetFileFromPathAsync(path));
        }
        package.SetStorageItems(items);
        return package.GetView();
    }

    private void OnCancelClick(object sender, RoutedEventArgs args)
    {
        _cancellation?.Cancel();
    }

    private async Task ConvertAsync(IEnumerable<string> paths)
    {
        if (_cancellation is not null)
        {
            return;
        }

        // Hidden files are included and unreadable folders are skipped, as on macOS.
        var enumeration = new EnumerationOptions { RecurseSubdirectories = true, IgnoreInaccessible = true, AttributesToSkip = 0 };
        var files = paths
            .SelectMany(path => Directory.Exists(path)
                ? Directory.EnumerateFiles(path, "*", enumeration).Select(file => new SourceFile(file, Path.GetRelativePath(path, file), true))
                : [new SourceFile(path, Path.GetFileName(path), false)])
            .Where(file => file.FilePath.EndsWith(".png", StringComparison.OrdinalIgnoreCase))
            .OrderBy(file => file.FilePath, StringComparer.Ordinal)
            .ToList();

        _items.Clear();
        files.ForEach(file => _items.Add(new FileItem(file.FilePath)));
        EmptyHint.Visibility = files.Count == 0 ? Visibility.Visible : Visibility.Collapsed;

        if (files.Count == 0)
        {
            StatusText.Text = Strings.Text("statusNoPng");
            return;
        }

        var settings = _settings[_format].Clone();
        var options = _store.Options;
        var threads = options.Threads(settings.Definition);
        var plan = new OutputPlan(files, settings.Definition, options);
        var failures = 0;
        var completed = 0;

        using var archive = plan.IsArchive ? new NativeCore.ZipArchive() : null;
        using var cancellation = new CancellationTokenSource();
        _cancellation = cancellation;
        SetRunning(true, files.Count);

        foreach (var (item, entry) in _items.Zip(plan.Entries))
        {
            if (cancellation.IsCancellationRequested)
            {
                break;
            }

            item.Begin();
            try
            {
                var (inputSize, outputSize, milliseconds) = await Task.Run(() =>
                {
                    var input = File.ReadAllBytes(item.FilePath);
                    var watch = Stopwatch.StartNew();
                    var output = NativeCore.Convert(settings, threads, input);
                    watch.Stop();

                    if (archive is null)
                    {
                        Write(output, entry);
                    }
                    else
                    {
                        archive.Add(entry.Target, output);
                    }
                    return (input.LongLength, output.LongLength, (long)Math.Round(watch.Elapsed.TotalMilliseconds));
                });
                item.Complete(inputSize, outputSize, milliseconds);
            }
            catch (Exception error) when (error is IOException or UnauthorizedAccessException or InvalidOperationException)
            {
                item.Fail(error.Message);
                ++failures;
            }
            Progress.Value = ++completed;
        }

        StatusText.Text = completed < files.Count ? Strings.Text("statusCanceled")
            : failures > 0 ? Strings.Format("statusDoneWithFailures", ("count", files.Count - failures), ("failures", failures))
            : Strings.Format("statusDone", ("count", files.Count));
        if (archive is not null && completed == files.Count && failures < files.Count)
        {
            await SaveAsync(archive, failures > 0);
        }
        SetRunning(false, files.Count);
        _cancellation = null;
    }

    /// <summary>Deletes the original only after its result is complete on the disk.</summary>
    private static void Write(byte[] content, OutputEntry entry)
    {
        var temporary = entry.Target + ".tmp";

        Directory.CreateDirectory(Path.GetDirectoryName(entry.Target)!);
        try
        {
            File.WriteAllBytes(temporary, content);
            File.Move(temporary, entry.Target, overwrite: true);
        }
        catch
        {
            File.Delete(temporary);
            throw;
        }

        if (entry.DeletesOriginal)
        {
            try
            {
                File.Delete(entry.Source.FilePath);
            }
            catch (Exception error) when (error is IOException or UnauthorizedAccessException)
            {
                throw new IOException(Strings.Format("deleteFailed", ("path", entry.Source.FilePath)), error);
            }
        }
    }

    private async Task SaveAsync(NativeCore.ZipArchive archive, bool hasFailures)
    {
        var path = await ChooseArchiveAsync();

        if (path is null)
        {
            StatusText.Text = Strings.Text("saveCanceled");
            return;
        }

        try
        {
            await Task.Run(() => archive.Write(path));
            // The number of failures is more important than the archive.
            StatusText.Text = hasFailures ? StatusText.Text : Strings.Text("zipCreated");
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException)
        {
            StatusText.Text = Strings.Format("zipFailed", ("path", path));
        }
    }

    private async Task<string?> ChooseArchiveAsync()
    {
        if (Environment.GetEnvironmentVariable("COLOPRESSO_E2E_ZIP") is { } path)
        {
            return path;
        }

        var time = DateTime.Now.ToString("yyyy-MM-dd'T'HH-mm-ss", CultureInfo.InvariantCulture);
        var picker = new FileSavePicker(AppWindow.Id) { SuggestedFileName = $"colopresso-{time}" };
        picker.FileTypeChoices.Add("ZIP", [".zip"]);
        return (await picker.PickSaveFileAsync())?.Path;
    }

    private void SetRunning(bool running, int total)
    {
        var visibility = running ? Visibility.Visible : Visibility.Collapsed;

        Progress.Maximum = total;
        Progress.Value = 0;
        Progress.Visibility = visibility;
        Cancel.Visibility = visibility;
        SelectFolder.IsEnabled = !running;
        AdvancedSettings.IsEnabled = !running;
        OpenOptions.IsEnabled = !running;
        StatusText.Text = running ? Strings.Text("statusRunning") : StatusText.Text;
    }
}
