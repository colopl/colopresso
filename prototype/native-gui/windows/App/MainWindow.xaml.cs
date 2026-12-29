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
    private readonly SettingsStore _store;
    private readonly DispatcherTimer _saveTimer = new() { Interval = TimeSpan.FromMilliseconds(300) };
    private readonly DispatcherTimer _updateTimer = new() { Interval = Updater.CheckInterval };
    // Only one dialog can be open at a time.
    private readonly SemaphoreSlim _dialogs = new(1, 1);
    private readonly Updater? _updater;
    private readonly FormatSettings[] _settings;
    private CancellationTokenSource? _cancellation;
    private (string Key, (string Name, object Value)[] Arguments) _status = ("", []);
    private int _format;
    private bool _refreshing = true;

    public MainWindow(SettingsStore store)
    {
        _store = store;
        _settings = [.. FormatDefinition.All.Select((_, index) => _store.Load((byte)index))];
        InitializeComponent();
        ExtendsContentIntoTitleBar = true;
        SetTitleBar(AppTitleBar);
        AppWindow.Resize(new SizeInt32(980, 740));
        Files.ItemsSource = _items;
        SetStatus("statusReady");
        ShowTexts();

        for (var index = 0; index < FormatDefinition.All.Length; ++index)
        {
            var name = FormatDefinition.All[index].Name;
            var item = new NavigationViewItem { Content = name, Tag = index, Icon = new FontIcon { Glyph = FormatGlyphs[index] } };

            AutomationProperties.SetAutomationId(item, "format-" + name);
            Nav.MenuItems.Add(item);
        }
        Nav.SelectedItem = Nav.MenuItems[1 + (_store.SelectedFormat ?? 0)];
        ApplyTheme();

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

        _updater = Updater.Create(_store.Folder, () => DispatcherQueue.TryEnqueue(Close));
        if (_updater is not null)
        {
            CheckForUpdates.Visibility = Visibility.Visible;
            Root.Loaded += async (_, _) => await CheckForUpdatesAsync(false);
            _updateTimer.Tick += async (_, _) => await CheckForUpdatesAsync(false);
            _updateTimer.Start();
        }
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

    /// <summary>Uses the stored theme, or the one of Windows.</summary>
    private void ApplyTheme()
    {
        // The caption buttons belong to the system and do not follow the theme of the content.
        (Root.RequestedTheme, AppWindow.TitleBar.PreferredTheme) = _store.Theme switch
        {
            null => (ElementTheme.Default, TitleBarTheme.UseDefaultAppMode),
            "dark" => (ElementTheme.Dark, TitleBarTheme.Dark),
            _ => (ElementTheme.Light, TitleBarTheme.Light),
        };
    }

    /// <summary>Sets the texts that are not bound in XAML.</summary>
    private void ShowTexts()
    {
        var mode = _settings[PngFormat].Fields.First(field => field.Id == PngModeField);

        _refreshing = true;
        PngMode.Header = mode.Label;
        PngMode.Items.Clear();
        foreach (var option in mode.Options!)
        {
            PngMode.Items.Add(option.Label);
        }
        FormatSummary.Text = FormatDefinition.All[_format].Summary;
        OptionsSummary.Text = _store.Options.Summary;
        StatusText.Text = Strings.Format(_status.Key, _status.Arguments);
        foreach (var item in _items)
        {
            item.ShowTexts();
        }
        ShowSettings();
    }

    private void SetStatus(string key, params (string Name, object Value)[] arguments)
    {
        _status = (key, arguments);
        StatusText.Text = Strings.Format(key, arguments);
    }

    private void ShowLanguage(Language language)
    {
        Language.Current = language;
        Bindings.Update();
        ShowTexts();
    }

    private async void OnOpenSettingsClick(object sender, RoutedEventArgs args)
    {
        var dialog = new AppSettingsDialog(ChooseLanguage, ResetEverything, Root.XamlRoot, Root.ActualTheme);

        await ShowDialogAsync(dialog.ShowAsync);
    }

    private void ChooseLanguage(Language language)
    {
        _store.Language = language;
        ShowLanguage(language);
    }

    /// <summary>Brings the app back to the state of its first start.</summary>
    private void ResetEverything()
    {
        _store.Reset();
        for (var index = 0; index < _settings.Length; ++index)
        {
            _settings[index] = _store.Load((byte)index);
        }
        _items.Clear();
        EmptyHint.Visibility = Visibility.Visible;
        ApplyTheme();
        Nav.SelectedItem = Nav.MenuItems[1];
        ShowLanguage(Language.Preferred);
        SetStatus("resetEverythingDone");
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
        SetStatus("errorCopied");
    }

    private void OnThemeClick(object sender, RoutedEventArgs args)
    {
        _store.Theme = Root.ActualTheme == ElementTheme.Dark ? "light" : "dark";
        ApplyTheme();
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

    // No dialog of Windows takes both files and folders.
    private async void OnSelectFilesClick(object sender, RoutedEventArgs args)
    {
        var picker = new FileOpenPicker(AppWindow.Id);

        picker.FileTypeFilter.Add(".png");
        if (await picker.PickMultipleFilesAsync() is { Count: > 0 } files)
        {
            await ConvertAsync(files.Select(file => file.Path));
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
            SetStatus("statusNoPng");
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

        if (completed < files.Count)
        {
            SetStatus("statusCanceled");
        }
        else if (failures > 0)
        {
            SetStatus("statusDoneWithFailures", ("count", files.Count - failures), ("failures", failures));
        }
        else
        {
            SetStatus("statusDone", ("count", files.Count));
        }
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
            SetStatus("saveCanceled");
            return;
        }

        try
        {
            await Task.Run(() => archive.Write(path));
            // The number of failures is more important than the archive.
            if (!hasFailures)
            {
                SetStatus("zipCreated");
            }
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException)
        {
            SetStatus("zipFailed", ("path", path));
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
        foreach (var control in new Control[] { SelectFolder, SelectFiles, PngMode, Lossless, AdvancedSettings, OpenOptions, OpenSettings })
        {
            control.IsEnabled = !running;
        }
        foreach (var item in Nav.MenuItems.OfType<NavigationViewItem>())
        {
            item.IsEnabled = !running;
        }
        Quality.IsEnabled = !running && !Lossless.IsOn;
        if (running)
        {
            SetStatus("statusRunning");
        }
    }
}
