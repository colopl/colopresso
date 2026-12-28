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
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.Windows.Storage.Pickers;
using Windows.ApplicationModel.DataTransfer;
using Windows.Graphics;

namespace Colopresso.Prototype;

public sealed partial class MainWindow : Window
{
    private static readonly (string Name, string Summary, string Suffix, double Quality)[] Formats =
    [
        ("WebP", "広い互換性", ".webp", 80),
        ("AVIF", "最高の圧縮率", ".avif", 50),
        ("PNG", "減色で最適化", "_optimized.png", 95),
    ];

    private readonly ObservableCollection<FileItem> _items = [];
    private CancellationTokenSource? _cancellation;
    private int _format;

    public MainWindow()
    {
        InitializeComponent();
        ExtendsContentIntoTitleBar = true;
        SetTitleBar(AppTitleBar);
        AppWindow.Resize(new SizeInt32(980, 740));
        Files.ItemsSource = _items;
        Nav.SelectedItem = Nav.MenuItems[1];
    }

    private void OnFormatChanged(NavigationView sender, NavigationViewSelectionChangedEventArgs args)
    {
        if (args.SelectedItem is not NavigationViewItem { Tag: string tag })
        {
            return;
        }

        _format = int.Parse(tag);
        FormatTitle.Text = Formats[_format].Name;
        FormatSummary.Text = Formats[_format].Summary;
        Quality.Value = Formats[_format].Quality;
        PngMode.Visibility = _format == 2 ? Visibility.Visible : Visibility.Collapsed;
    }

    private void OnThemeClick(object sender, RoutedEventArgs args)
    {
        Root.RequestedTheme = Root.ActualTheme == ElementTheme.Dark ? ElementTheme.Light : ElementTheme.Dark;
    }

    private async void OnSelectFolderClick(object sender, RoutedEventArgs args)
    {
        var path = Environment.GetEnvironmentVariable("COLOPRESSO_E2E_INPUT");

        if (string.IsNullOrEmpty(path))
        {
            path = (await new FolderPicker(AppWindow.Id).PickSingleFolderAsync())?.Path;
        }

        if (!string.IsNullOrEmpty(path))
        {
            await ConvertAsync([path]);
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

        if (args.DataView.Contains(StandardDataFormats.StorageItems))
        {
            var items = await args.DataView.GetStorageItemsAsync();
            await ConvertAsync(items.Select(item => item.Path));
        }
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

        var files = paths
            .SelectMany(path => Directory.Exists(path) ? Directory.EnumerateFiles(path, "*", SearchOption.AllDirectories) : [path])
            .Where(path => path.EndsWith(".png", StringComparison.OrdinalIgnoreCase))
            .Order(StringComparer.OrdinalIgnoreCase)
            .ToList();

        _items.Clear();
        files.ForEach(path => _items.Add(new FileItem(path)));
        EmptyHint.Visibility = files.Count == 0 ? Visibility.Visible : Visibility.Collapsed;

        if (files.Count == 0)
        {
            StatusText.Text = "PNG ファイルが見つかりませんでした";
            return;
        }

        var format = (byte)_format;
        var quality = (byte)Math.Round(Quality.Value);
        var lossless = Lossless.IsOn;
        var mode = (byte)Math.Max(PngMode.SelectedIndex, 0);
        var suffix = Formats[_format].Suffix;
        var failures = 0;
        var completed = 0;

        using var cancellation = new CancellationTokenSource();
        _cancellation = cancellation;
        SetRunning(true, files.Count);

        foreach (var item in _items)
        {
            if (cancellation.IsCancellationRequested)
            {
                break;
            }

            item.Begin();
            try
            {
                var (inputSize, outputSize) = await Task.Run(() =>
                {
                    var input = File.ReadAllBytes(item.FilePath);
                    var output = NativeCore.Convert(format, quality, lossless, mode, input);
                    var target = Path.Combine(Path.GetDirectoryName(item.FilePath)!, Path.GetFileNameWithoutExtension(item.FilePath) + suffix);

                    File.WriteAllBytes(target, output);
                    return (input.LongLength, output.LongLength);
                });
                item.Complete(inputSize, outputSize);
            }
            catch (Exception error) when (error is IOException or UnauthorizedAccessException or InvalidOperationException)
            {
                item.Fail(error.Message);
                ++failures;
            }
            Progress.Value = ++completed;
        }

        SetRunning(false, files.Count);
        _cancellation = null;
        StatusText.Text = completed < files.Count ? "キャンセルしました"
            : failures > 0 ? $"完了: {files.Count - failures} 件 / 失敗: {failures} 件"
            : $"完了: {files.Count} 件";
    }

    private void SetRunning(bool running, int total)
    {
        var visibility = running ? Visibility.Visible : Visibility.Collapsed;

        Progress.Maximum = total;
        Progress.Value = 0;
        Progress.Visibility = visibility;
        Cancel.Visibility = visibility;
        SelectFolder.IsEnabled = !running;
        StatusText.Text = running ? "変換中" : StatusText.Text;
    }
}
