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

using Microsoft.UI.Text;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Documents;
using Microsoft.UI.Xaml.Media;
using NetSparkleUpdater;
using static Colopresso.Prototype.AdvancedSettingsDialog;

namespace Colopresso.Prototype;

/// <summary>Shows the contents of the release and leads through the download and the restart.</summary>
internal sealed class UpdateDialog
{
    private readonly ContentDialog _dialog;
    private readonly TextBlock _message = new() { TextWrapping = TextWrapping.Wrap };
    private readonly ProgressBar _progress = new() { Maximum = 100, Visibility = Visibility.Collapsed };
    private readonly Updater _updater;
    private readonly AppCastItem _item;
    private string? _installer;
    private bool _downloading;

    public UpdateDialog(Updater updater, AppCastItem item, XamlRoot root, ElementTheme theme)
    {
        _updater = updater;
        _item = item;
        _message.Text = Strings.Format("updateMessage", ("version", item.Version!));

        var notes = new StackPanel { Spacing = 6, Padding = new Thickness(0, 0, 16, 0) };
        foreach (var block in ReleaseNotes.Parse(item.Description ?? ""))
        {
            notes.Children.Add(CreateBlock(block));
        }

        var scroller = new ScrollViewer { MaxHeight = 320, Content = notes };
        SetId(scroller, "releaseNotes", Strings.Text("releaseNotes"));
        SetId(_message, "updateMessage", null);

        var content = new StackPanel { Spacing = 12, Width = 560 };
        content.Children.Add(_message);
        content.Children.Add(CreateText(Strings.Format("currentVersion", ("version", Updater.CurrentVersion)), "SecondaryTextStyle"));
        content.Children.Add(new Border { Style = FindStyle("CardStyle"), Child = scroller });
        content.Children.Add(_progress);

        _dialog = new ContentDialog
        {
            XamlRoot = root,
            RequestedTheme = theme,
            Style = FindStyle("DefaultContentDialogStyle"),
            Title = Strings.Text("updateTitle"),
            Content = content,
            PrimaryButtonText = Strings.Text("download"),
            CloseButtonText = Strings.Text("later"),
            DefaultButton = ContentDialogButton.Primary,
        };
        _dialog.Resources["ContentDialogMaxWidth"] = 640.0;
        _dialog.PrimaryButtonClick += async (_, args) =>
        {
            // The dialog stays open until the user postpones the update or the app restarts.
            args.Cancel = true;
            await (_installer is null ? DownloadAsync() : _updater.InstallAsync(_item, _installer));
        };
        _dialog.Closed += (_, _) =>
        {
            if (_downloading)
            {
                _updater.CancelDownload();
            }
        };
    }

    public async Task ShowAsync() => await _dialog.ShowAsync();

    private async Task DownloadAsync()
    {
        _downloading = true;
        _dialog.IsPrimaryButtonEnabled = false;
        _message.Text = Strings.Text("downloading");
        _progress.Value = 0;
        _progress.Visibility = Visibility.Visible;
        try
        {
            _installer = await _updater.DownloadAsync(_item, new Progress<double>(value => _progress.Value = value));
            _dialog.Title = Strings.Text("updateReady");
            _dialog.PrimaryButtonText = Strings.Text("restartNow");
            _message.Text = Strings.Format("updateReadyMessage", ("version", _item.Version!));
        }
        catch (Exception error)
        {
            _message.Text = Strings.Format("updateFailed", ("error", error.Message));
        }
        _downloading = false;
        _progress.Visibility = Visibility.Collapsed;
        _dialog.IsPrimaryButtonEnabled = true;
        // The button loses its accent color while it is disabled and gets it back only when this value changes.
        _dialog.DefaultButton = ContentDialogButton.None;
        _dialog.DefaultButton = ContentDialogButton.Primary;
    }

    private static TextBlock CreateBlock(NoteBlock block)
    {
        var text = new TextBlock { TextWrapping = TextWrapping.Wrap, IsTextSelectionEnabled = true };

        if (block.Kind == NoteKind.Heading)
        {
            text.FontSize = block.Level <= 2 ? 18 : 15;
            text.FontWeight = FontWeights.SemiBold;
        }
        if (block.Kind == NoteKind.Item)
        {
            text.Margin = new Thickness(8 + (block.Level * 16), 0, 0, 0);
            text.Inlines.Add(new Run { Text = block.Marker + "  " });
        }

        foreach (var part in block.Texts)
        {
            var run = new Run { Text = part.Text };

            if (part.IsBold)
            {
                run.FontWeight = FontWeights.SemiBold;
            }
            if (part.IsCode)
            {
                run.FontFamily = new FontFamily("Consolas");
            }
            if (part.Link is null)
            {
                text.Inlines.Add(run);
                continue;
            }

            var link = new Hyperlink { NavigateUri = part.Link };
            link.Inlines.Add(run);
            text.Inlines.Add(link);
        }
        return text;
    }
}
