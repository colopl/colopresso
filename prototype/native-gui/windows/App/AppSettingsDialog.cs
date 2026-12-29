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
using static Colopresso.Prototype.AdvancedSettingsDialog;

namespace Colopresso.Prototype;

/// <summary>The settings of the app itself, which have nothing to do with a conversion.</summary>
internal sealed class AppSettingsDialog
{
    private readonly ContentDialog _dialog;
    private readonly Action<Language> _onChoose;
    private readonly Action _onReset;

    public AppSettingsDialog(Action<Language> onChoose, Action onReset, XamlRoot root, ElementTheme theme)
    {
        _onChoose = onChoose;
        _onReset = onReset;
        _dialog = new ContentDialog
        {
            XamlRoot = root,
            RequestedTheme = theme,
            Style = FindStyle("DefaultContentDialogStyle"),
            DefaultButton = ContentDialogButton.Close,
        };
        _dialog.Resources["ContentDialogMaxWidth"] = 640.0;
        ShowContent();
    }

    public async Task ShowAsync() => await _dialog.ShowAsync();

    private static StackPanel CreateSection(string title, FrameworkElement element)
    {
        var section = new StackPanel { Spacing = 8 };

        section.Children.Add(CreateText(Strings.Text(title), "BodyStrongTextBlockStyle"));
        section.Children.Add(new Border { Style = FindStyle("CardStyle"), Child = element });
        return section;
    }

    /// <summary>Also called after the language changed.</summary>
    private void ShowContent()
    {
        var content = new StackPanel { Spacing = 16, Padding = new Thickness(0, 0, 16, 0) };

        content.Children.Add(CreateSection("language", CreateLanguages()));
        content.Children.Add(CreateSection("buildInfo", CreateBuildInfo()));
        content.Children.Add(CreateSection("resetSection", CreateReset()));
        _dialog.Title = Strings.Text("settings");
        _dialog.CloseButtonText = Strings.Text("close");
        _dialog.Content = new ScrollViewer { Content = content, MaxHeight = 460, Width = 560 };
    }

    private ComboBox CreateLanguages()
    {
        var list = new ComboBox { MinWidth = 190 };

        SetId(list, "language", Strings.Text("language"));
        foreach (var language in Language.All)
        {
            list.Items.Add(language.Name);
        }
        list.SelectedIndex = Array.IndexOf(Language.All, Language.Current);
        list.SelectionChanged += (_, _) =>
        {
            if (list.SelectedIndex >= 0)
            {
                _onChoose(Language.All[list.SelectedIndex]);
                // The list cannot be replaced while it reports the change.
                _dialog.DispatcherQueue.TryEnqueue(ShowContent);
            }
        };
        return list;
    }

    private static StackPanel CreateBuildInfo()
    {
        var panel = new StackPanel { Spacing = 6 };
        var details = CreateText(NativeCore.BuildInfo, "SecondaryTextStyle");
        var (architecture, native) = (NativeCore.Architecture, NativeCore.NativeArchitecture);

        SetId(details, "buildInfo", null);
        details.IsTextSelectionEnabled = true;
        panel.Children.Add(new TextBlock { Text = Strings.Format("version", ("version", Updater.CurrentVersion)) });
        panel.Children.Add(details);
        if (architecture != native)
        {
            panel.Children.Add(new InfoBar
            {
                IsOpen = true,
                IsClosable = false,
                Severity = InfoBarSeverity.Warning,
                Message = Strings.Format("emulated", ("architecture", architecture), ("nativeArchitecture", native)),
            });
        }
        return panel;
    }

    private StackPanel CreateReset()
    {
        var panel = new StackPanel { Spacing = 12 };
        var reset = CreateButton("resetEverything");

        SetId(reset, "resetEverything", null);
        reset.Click += (_, _) =>
        {
            var confirm = CreateButton("resetEverythingAction");

            SetId(confirm, "resetEverythingConfirm", null);
            var flyout = Ask(reset, new TextBlock { Text = Strings.Text("resetEverythingConfirm"), TextWrapping = TextWrapping.Wrap }, confirm);
            confirm.Click += (_, _) =>
            {
                flyout.Hide();
                _dialog.Hide();
                _onReset();
            };
        };
        panel.Children.Add(CreateText(Strings.Text("resetEverythingNote"), "SecondaryTextStyle"));
        panel.Children.Add(reset);
        return panel;
    }
}
