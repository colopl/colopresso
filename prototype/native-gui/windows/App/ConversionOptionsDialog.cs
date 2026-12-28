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

using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.Windows.Storage.Pickers;
using static Colopresso.Prototype.AdvancedSettingsDialog;
using WindowId = Microsoft.UI.WindowId;

namespace Colopresso.Prototype;

/// <summary>Edits the settings that do not belong to a format. Changes apply at once.</summary>
internal sealed class ConversionOptionsDialog
{
    private readonly ContentDialog _dialog;
    private readonly WindowId _window;
    private readonly Action<ConversionOptions> _onChange;
    private readonly ToggleSwitch _outputFolder = CreateSwitch();
    private readonly TextBlock _outputFolderPath = CreateText("", "SecondaryTextStyle");
    private readonly StackPanel _outputFolderRow = new() { Orientation = Orientation.Horizontal, Spacing = 12 };
    private readonly ToggleSwitch _deleteOriginals = CreateSwitch();
    private readonly ToggleSwitch _createZip = CreateSwitch();
    private readonly ToggleSwitch _specifyThreads = CreateSwitch();
    private readonly NumberBox _threadCount = new() { Minimum = 1, Maximum = NativeCore.MaxThreadCount, SpinButtonPlacementMode = NumberBoxSpinButtonPlacementMode.Inline, Width = 170, HorizontalAlignment = HorizontalAlignment.Left };
    private readonly ToggleSwitch _disableWebpThreads = CreateSwitch();
    private ConversionOptions _options;
    private bool _refreshing;

    public ConversionOptionsDialog(ConversionOptions options, Action<ConversionOptions> onChange, WindowId window, XamlRoot root, ElementTheme theme)
    {
        _options = options;
        _onChange = onChange;
        _window = window;

        var change = new Button { Content = Strings.Text("outputFolderChange") };
        SetId(_outputFolder, "outputFolder", Strings.Text("outputFolder"));
        SetId(_outputFolderPath, "outputFolderPath", null);
        SetId(change, "outputFolderChange", null);
        SetId(_deleteOriginals, "deleteOriginals", Strings.Text("deleteOriginals"));
        SetId(_createZip, "createZip", Strings.Text("createZip"));
        SetId(_specifyThreads, "specifyThreads", Strings.Text("specifyThreads"));
        SetId(_threadCount, "threadCount", Strings.Text("threadsSection"));
        SetId(_disableWebpThreads, "disableWebpThreads", Strings.Text("disableWebpThreads"));

        _outputFolderPath.VerticalAlignment = VerticalAlignment.Center;
        _outputFolderPath.TextTrimming = TextTrimming.CharacterEllipsis;
        _outputFolderPath.MaxWidth = 300;
        _outputFolderRow.Children.Add(change);
        _outputFolderRow.Children.Add(_outputFolderPath);
        _threadCount.Header = Strings.Format("range", ("min", 1), ("max", NativeCore.MaxThreadCount));

        _outputFolder.Toggled += async (_, _) =>
        {
            if (!_refreshing)
            {
                await ChangeOutputFolderAsync(_outputFolder.IsOn);
            }
        };
        change.Click += async (_, _) => await ChangeOutputFolderAsync(true);
        _deleteOriginals.Toggled += (_, _) => Change(_options with { DeletesOriginals = _deleteOriginals.IsOn });
        _createZip.Toggled += (_, _) => Change(_options with { CreatesZip = _createZip.IsOn });
        _specifyThreads.Toggled += (_, _) => Change(_options with { ThreadCount = _specifyThreads.IsOn ? NativeCore.ThreadCount : 0 });
        _threadCount.ValueChanged += (_, args) =>
        {
            // An empty box has no number.
            Change(double.IsNaN(args.NewValue) ? _options : _options with { ThreadCount = (int)args.NewValue });
        };
        _disableWebpThreads.Toggled += (_, _) => Change(_options with { DisablesWebpThreads = _disableWebpThreads.IsOn });

        var content = new StackPanel { Spacing = 16, Padding = new Thickness(0, 0, 16, 0) };
        content.Children.Add(CreateSection("outputSection",
            CreateRow("outputFolder", "outputFolderNote", _outputFolder), _outputFolderRow,
            CreateRow("deleteOriginals", "deleteOriginalsNote", _deleteOriginals),
            CreateRow("createZip", "createZipNote", _createZip)));
        content.Children.Add(CreateSection("threadsSection",
            CreateRow("specifyThreads", "specifyThreadsNote", _specifyThreads), _threadCount,
            CreateRow("disableWebpThreads", "disableWebpThreadsNote", _disableWebpThreads)));

        _dialog = new ContentDialog
        {
            XamlRoot = root,
            RequestedTheme = theme,
            Style = FindStyle("DefaultContentDialogStyle"),
            Title = Strings.Text("conversionOptions"),
            Content = new ScrollViewer { Content = content, MaxHeight = 460, Width = 560 },
            CloseButtonText = Strings.Text("close"),
            DefaultButton = ContentDialogButton.Close,
        };
        _dialog.Resources["ContentDialogMaxWidth"] = 640.0;
        Refresh();
    }

    public async Task ShowAsync() => await _dialog.ShowAsync();

    private static ToggleSwitch CreateSwitch() => new() { OnContent = "", OffContent = "", MinWidth = 0, VerticalAlignment = VerticalAlignment.Center };

    private static Grid CreateRow(string label, string note, FrameworkElement control)
    {
        var row = new Grid { ColumnSpacing = 16 };
        var texts = new StackPanel { Spacing = 2 };
        var noteText = CreateText(Strings.Text(note), "SecondaryTextStyle");

        noteText.TextWrapping = TextWrapping.Wrap;
        texts.Children.Add(new TextBlock { Text = Strings.Text(label), TextWrapping = TextWrapping.Wrap });
        texts.Children.Add(noteText);
        row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        row.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        Grid.SetColumn(control, 1);
        row.Children.Add(texts);
        row.Children.Add(control);
        return row;
    }

    private static StackPanel CreateSection(string title, params FrameworkElement[] rows)
    {
        var section = new StackPanel { Spacing = 8 };
        var card = new StackPanel { Spacing = 16 };

        foreach (var row in rows)
        {
            card.Children.Add(row);
        }
        section.Children.Add(new TextBlock { Text = Strings.Text(title), Style = FindStyle("BodyStrongTextBlockStyle") });
        section.Children.Add(new Border { Style = FindStyle("CardStyle"), Child = card });
        return section;
    }

    private async Task ChangeOutputFolderAsync(bool isOn)
    {
        var folder = isOn ? (await new FolderPicker(_window).PickSingleFolderAsync())?.Path ?? _options.OutputFolder : null;

        Change(_options.WithOutputFolder(folder));
    }

    private void Change(ConversionOptions options)
    {
        if (_refreshing)
        {
            return;
        }

        _options = options;
        _onChange(options);
        Refresh();
    }

    private void Refresh()
    {
        var folder = _options.OutputFolder;

        _refreshing = true;
        _outputFolder.IsOn = folder is not null;
        _outputFolderPath.Text = folder ?? "";
        _outputFolderRow.Visibility = folder is null ? Visibility.Collapsed : Visibility.Visible;
        _deleteOriginals.IsOn = _options.DeletesOriginals;
        _deleteOriginals.IsEnabled = folder is null;
        _createZip.IsOn = _options.CreatesZip;
        _createZip.IsEnabled = folder is null;
        _specifyThreads.IsOn = _options.ThreadCount > 0;
        _threadCount.Value = Math.Clamp(_options.ThreadCount, 1, NativeCore.MaxThreadCount);
        _threadCount.Visibility = _options.ThreadCount > 0 ? Visibility.Visible : Visibility.Collapsed;
        _disableWebpThreads.IsOn = _options.DisablesWebpThreads;
        _refreshing = false;
    }
}
