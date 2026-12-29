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
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;
using Microsoft.Windows.Storage.Pickers;
using Windows.UI;
using WindowId = Microsoft.UI.WindowId;

namespace Colopresso.Prototype;

/// <summary>Edits a copy of the settings and hands it back when the user applies it.</summary>
internal sealed class AdvancedSettingsDialog
{
    private readonly ContentDialog _dialog;
    private readonly TextBlock _changedCount = CreateText("", "SecondaryTextStyle");
    private readonly List<Action> _refreshers = [];
    private readonly FormatSettings _original;
    private readonly SettingsStore _store;
    private readonly WindowId _window;
    private readonly ComboBox _profileList = new() { MinWidth = 170 };
    private readonly TextBlock _message = CreateText("", "SecondaryTextStyle");
    private readonly Button _saveProfile = CreateButton("profileSave");
    private readonly Button _deleteProfile = CreateButton("profileDelete");
    private IReadOnlyList<Profile> _profiles;
    private FormatSettings _draft;
    private bool _refreshing;

    public AdvancedSettingsDialog(FormatSettings settings, SettingsStore store, WindowId window, XamlRoot root, ElementTheme theme)
    {
        _original = settings;
        _store = store;
        _window = window;
        _profiles = store.Profiles(settings.Format);
        _draft = settings.Clone();

        var sections = new StackPanel { Spacing = 16, Padding = new Thickness(0, 0, 16, 0) };
        foreach (var section in _draft.Sections)
        {
            sections.Children.Add(CreateSection(section));
        }

        var content = new StackPanel { Spacing = 12 };
        content.Children.Add(CreateProfileBar());
        content.Children.Add(new ScrollViewer { MaxHeight = 400, Content = sections });

        var title = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 12 };
        title.Children.Add(new TextBlock { Text = Strings.Format("advancedSettings", ("format", settings.Definition.Name)) });
        _changedCount.VerticalAlignment = VerticalAlignment.Bottom;
        SetId(_changedCount, "settingsChanged", null);
        title.Children.Add(_changedCount);

        _dialog = new ContentDialog
        {
            XamlRoot = root,
            RequestedTheme = theme,
            Style = FindStyle("DefaultContentDialogStyle"),
            Title = title,
            Content = content,
            PrimaryButtonText = Strings.Text("apply"),
            SecondaryButtonText = Strings.Text("resetAll"),
            CloseButtonText = Strings.Text("cancel"),
            DefaultButton = ContentDialogButton.Primary,
        };
        _dialog.Resources["ContentDialogMaxWidth"] = 720.0;
        _dialog.SecondaryButtonClick += (_, args) =>
        {
            args.Cancel = true;
            Show(new FormatSettings(_draft.Format));
        };
        Refresh();
    }

    /// <summary>The profile with the settings on screen. There is at most one, because equal profiles cannot be saved.</summary>
    private Profile? SelectedProfile => _profiles.FirstOrDefault(profile => profile.Settings.IsEquivalentTo(_draft));

    /// <summary>Returns the edited settings, or null when the user cancelled.</summary>
    public async Task<FormatSettings?> ShowAsync() => await _dialog.ShowAsync() == ContentDialogResult.Primary ? _draft : null;

    internal static Style FindStyle(string key) => (Style)Application.Current.Resources[key];

    internal static TextBlock CreateText(string text, string style) =>
        new() { Text = text, Style = FindStyle(style), TextWrapping = TextWrapping.Wrap };

    internal static Button CreateButton(string key) => new() { Content = Strings.Text(key) };

    internal static void SetId(FrameworkElement element, string id, string? name)
    {
        AutomationProperties.SetAutomationId(element, id);
        if (name is not null)
        {
            AutomationProperties.SetName(element, name);
        }
    }

    private static Visibility ToVisibility(bool visible) => visible ? Visibility.Visible : Visibility.Collapsed;

    private static StackPanel CreateLabel(string label, string? note)
    {
        var panel = new StackPanel { VerticalAlignment = VerticalAlignment.Center };

        panel.Children.Add(new TextBlock { Text = label, TextWrapping = TextWrapping.Wrap });
        if (note is not null)
        {
            panel.Children.Add(CreateText(note, "SecondaryTextStyle"));
        }
        return panel;
    }

    private StackPanel CreateProfileBar()
    {
        var bar = new StackPanel { Spacing = 6, Width = 620 };
        var row = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8 };
        var export = CreateButton("profileExport");
        var import = CreateButton("profileImport");

        SetId(_profileList, "profiles", Strings.Text("profile"));
        SetId(_saveProfile, "profileSave", null);
        SetId(_deleteProfile, "profileDelete", null);
        SetId(export, "profileExport", null);
        SetId(import, "profileImport", null);
        SetId(_message, "settingsMessage", null);

        _profileList.SelectionChanged += (_, _) =>
        {
            if (!_refreshing && _profileList.SelectedIndex >= 0)
            {
                Show(_profileList.SelectedIndex == 0 ? _original : _profiles[_profileList.SelectedIndex - 1].Settings);
            }
        };
        _saveProfile.Click += (_, _) => AskName(_draft, "");
        _deleteProfile.Click += (_, _) => AskDelete();
        export.Click += async (_, _) => await ExportProfileAsync();
        import.Click += async (_, _) => await ImportProfileAsync();

        foreach (var element in new FrameworkElement[] { _profileList, _saveProfile, _deleteProfile, export, import })
        {
            row.Children.Add(element);
        }
        bar.Children.Add(row);
        bar.Children.Add(_message);
        _refreshers.Add(() =>
        {
            var selected = SelectedProfile;

            _profileList.Items.Clear();
            _profileList.Items.Add(Strings.Text("currentSettings"));
            foreach (var profile in _profiles)
            {
                _profileList.Items.Add(profile.Name);
            }
            _profileList.SelectedIndex = selected is null ? 0 : _profiles.TakeWhile(profile => profile != selected).Count() + 1;
            _deleteProfile.IsEnabled = selected is not null;
        });
        return bar;
    }

    private void Show(FormatSettings settings)
    {
        _draft = settings.Clone();
        ShowMessage("");
        Refresh();
    }

    private void ShowMessage(string text)
    {
        _message.Text = text;
        _message.Visibility = ToVisibility(text.Length > 0);
    }

    // A dialog cannot open another dialog, so the questions use flyouts.
    internal static Flyout Ask(FrameworkElement target, params FrameworkElement[] elements)
    {
        var panel = new StackPanel { Spacing = 8, MinWidth = 240 };
        var flyout = new Flyout { Content = panel };

        foreach (var element in elements)
        {
            panel.Children.Add(element);
        }
        flyout.ShowAt(target);
        return flyout;
    }

    /// <summary>Asks for a name unless another profile already has these settings.</summary>
    private void AskName(FormatSettings settings, string suggestion)
    {
        if (_profiles.FirstOrDefault(profile => profile.Settings.IsEquivalentTo(settings)) is { } duplicate)
        {
            ShowMessage(Strings.Format("profileDuplicate", ("name", duplicate.Name)));
            return;
        }

        var name = new TextBox { Header = Strings.Text("profileName"), Text = suggestion };
        var save = CreateButton("save");

        SetId(name, "profileNameInput", null);
        SetId(save, "profileNameSave", null);
        save.Style = FindStyle("AccentButtonStyle");
        var flyout = Ask(_saveProfile, name, save);
        save.Click += (_, _) =>
        {
            if (name.Text.Trim() is { Length: > 0 } text)
            {
                flyout.Hide();
                SaveProfile(text, settings);
            }
        };
    }

    private void SaveProfile(string name, FormatSettings settings)
    {
        var isImported = !settings.IsEquivalentTo(_draft);

        _store.SetProfile(name, settings, _draft.Format);
        _profiles = _store.Profiles(_draft.Format);
        Show(settings);
        ShowMessage(Strings.Format(isImported ? "profileImported" : "profileSaved", ("name", name)));
    }

    private void AskDelete()
    {
        if (SelectedProfile is not { } profile)
        {
            return;
        }

        var confirm = CreateButton("profileDelete");

        SetId(confirm, "profileDeleteConfirm", null);
        var flyout = Ask(_deleteProfile, new TextBlock { Text = Strings.Format("profileDeleteConfirm", ("name", profile.Name)) }, confirm);
        confirm.Click += (_, _) =>
        {
            flyout.Hide();
            _store.SetProfile(profile.Name, null, _draft.Format);
            _profiles = _store.Profiles(_draft.Format);
            ShowMessage(Strings.Format("profileDeleted", ("name", profile.Name)));
            Refresh();
        };
    }

    private async Task ExportProfileAsync()
    {
        var name = SelectedProfile?.Name ?? "current";
        var picker = new FileSavePicker(_window) { SuggestedFileName = $"colopresso-{_draft.Definition.Id}-profile-{name}" };

        picker.FileTypeChoices.Add("JSON", [".json"]);
        try
        {
            if (await picker.PickSaveFileAsync() is { } file)
            {
                await File.WriteAllTextAsync(file.Path, ProfileFile.Encode(_draft));
                ShowMessage(Strings.Format("profileExported", ("name", name)));
            }
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException)
        {
            ShowMessage(Strings.Format("profileExportFailed", ("error", error.Message)));
        }
    }

    private async Task ImportProfileAsync()
    {
        var picker = new FileOpenPicker(_window);

        picker.FileTypeFilter.Add(".json");
        try
        {
            if (await picker.PickSingleFileAsync() is { } file)
            {
                AskName(ProfileFile.Decode(await File.ReadAllTextAsync(file.Path), _draft.Format), Strings.Text("importedProfile"));
            }
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException or ProfileException)
        {
            ShowMessage(Strings.Format("profileImportFailed", ("error", error.Message)));
        }
    }

    private void Refresh()
    {
        _refreshing = true;
        _refreshers.ForEach(refresh => refresh());
        _refreshing = false;
        _changedCount.Text = _draft.ChangedText;
    }

    private void Update(SettingField field, double value)
    {
        // NumberBox reports NaN while it is empty.
        if (_refreshing || double.IsNaN(value))
        {
            return;
        }

        _draft[field.Id] = Math.Round(value, field.FractionDigits);
        Refresh();
    }

    private FrameworkElement CreateSection(SettingSection section)
    {
        var rows = new StackPanel();
        FrameworkElement element;

        foreach (var field in section.Fields)
        {
            rows.Children.Add(CreateRow(field));
        }

        if (section.Collapsed)
        {
            var header = new Grid { Padding = new Thickness(0, 10, 0, 10), ColumnSpacing = 12 };
            var count = CreateText(Strings.Format("fieldCount", ("count", section.Fields.Length)), "SecondaryTextStyle");

            header.ColumnDefinitions.Add(new ColumnDefinition());
            header.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            header.Children.Add(CreateLabel(section.Label, section.Note));
            count.VerticalAlignment = VerticalAlignment.Center;
            Grid.SetColumn(count, 1);
            header.Children.Add(count);
            element = new Expander
            {
                Header = header,
                Content = rows,
                HorizontalAlignment = HorizontalAlignment.Stretch,
                HorizontalContentAlignment = HorizontalAlignment.Stretch,
            };
        }
        else
        {
            var panel = new StackPanel { Spacing = 6 };

            panel.Children.Add(CreateText(section.Label, "BodyStrongTextBlockStyle"));
            if (section.Note is not null)
            {
                panel.Children.Add(CreateText(section.Note, "SecondaryTextStyle"));
            }
            panel.Children.Add(new Border { Style = FindStyle("CardStyle"), Child = rows });
            element = panel;
        }

        SetId(element, "section-" + section.Id, section.Label);
        _refreshers.Add(() => element.Visibility = ToVisibility(_draft.Holds(section.VisibleWhen)));
        return element;
    }

    private Grid CreateRow(SettingField field)
    {
        var row = new Grid { MinHeight = 44, Padding = new Thickness(0, 6, 0, 6), ColumnSpacing = 8 };
        var note = CreateText("", "SecondaryTextStyle");
        var label = CreateLabel(field.Label, null);
        FrameworkElement control = field.Type switch
        {
            SettingKind.Toggle => CreateToggle(field),
            SettingKind.Select => CreateSelect(field),
            SettingKind.Colors => CreateColors(field),
            _ => CreateNumber(field),
        };
        var reset = new Button
        {
            Content = new FontIcon { Glyph = "\uE7A7", FontSize = 12 },
            Padding = new Thickness(6),
            VerticalAlignment = VerticalAlignment.Center,
        };

        label.Children.Add(note);
        row.ColumnDefinitions.Add(new ColumnDefinition());
        row.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(28) });
        Grid.SetColumn(control, 1);
        Grid.SetColumn(reset, 2);
        row.Children.Add(label);
        row.Children.Add(control);
        row.Children.Add(reset);

        SetId(reset, "reset-" + field.Id, Strings.Format("resetField", ("label", field.Label)));
        reset.Click += (_, _) =>
        {
            _draft.Reset(field);
            Refresh();
        };
        _refreshers.Add(() =>
        {
            var text = _draft.Note(field);

            note.Text = text ?? "";
            note.Visibility = ToVisibility(text is not null);
            row.Visibility = ToVisibility(_draft.IsVisible(field));
            SetEnabled(control, _draft.IsEnabled(field));
            reset.IsEnabled = _draft.IsEnabled(field);
            ToolTipService.SetToolTip(reset, Strings.Format("resetTo", ("value", BaselineText(field))));
            // Keeps its place, so the controls do not move when a value changes.
            reset.Opacity = _draft.IsChanged(field) ? 1 : 0;
            reset.IsHitTestVisible = _draft.IsChanged(field);
            reset.IsTabStop = _draft.IsChanged(field);
        });
        return row;
    }

    private string BaselineText(SettingField field)
    {
        if (field.Type == SettingKind.Colors)
        {
            return "";
        }

        var baseline = _draft.Baseline(field);
        return field.Type switch
        {
            SettingKind.Toggle => Strings.Text(baseline == 0 ? "off" : "on"),
            SettingKind.Select => field.Options?.FirstOrDefault(option => option.Value == baseline)?.Label ?? "",
            _ => field.Text(baseline),
        };
    }

    private static void SetEnabled(FrameworkElement element, bool enabled)
    {
        if (element is Control control)
        {
            control.IsEnabled = enabled;
        }
        else if (element is Panel panel)
        {
            foreach (var child in panel.Children.OfType<FrameworkElement>())
            {
                SetEnabled(child, enabled);
            }
        }
    }

    private ToggleSwitch CreateToggle(SettingField field)
    {
        // The default minimum width leaves a gap at the right edge.
        var toggle = new ToggleSwitch { OnContent = "", OffContent = "", MinWidth = 0, VerticalAlignment = VerticalAlignment.Center };

        SetId(toggle, "setting-" + field.Id, field.Label);
        toggle.Toggled += (_, _) => Update(field, toggle.IsOn ? 1 : 0);
        _refreshers.Add(() => toggle.IsOn = _draft[field.Id] != 0);
        return toggle;
    }

    private ComboBox CreateSelect(SettingField field)
    {
        var options = field.Options ?? [];
        var select = new ComboBox { MinWidth = 190, VerticalAlignment = VerticalAlignment.Center };

        foreach (var option in options)
        {
            select.Items.Add(option.Label);
        }
        SetId(select, "setting-" + field.Id, field.Label);
        select.SelectionChanged += (_, _) =>
        {
            if (select.SelectedIndex >= 0)
            {
                Update(field, options[select.SelectedIndex].Value);
            }
        };
        _refreshers.Add(() => select.SelectedIndex = Array.FindIndex(options, option => option.Value == _draft[field.Id]));
        return select;
    }

    private StackPanel CreateNumber(SettingField field)
    {
        var panel = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 12, VerticalAlignment = VerticalAlignment.Center };
        var number = new NumberBox
        {
            // Leaves room for the clear button, which appears next to the spin buttons while the box has the focus.
            Width = field.Type == SettingKind.Slider ? 100 : 170,
            SmallChange = field.Step ?? 1,
            SpinButtonPlacementMode = field.Type == SettingKind.Slider ? NumberBoxSpinButtonPlacementMode.Hidden : NumberBoxSpinButtonPlacementMode.Inline,
            // Out-of-range input is replaced with the nearest allowed value.
            ValidationMode = NumberBoxValidationMode.InvalidInputOverwritten,
        };

        if (field.Type == SettingKind.Slider)
        {
            var slider = new Slider { Width = 180, VerticalAlignment = VerticalAlignment.Center };

            SetId(slider, "slider-" + field.Id, field.Label);
            slider.ValueChanged += (_, args) => Update(field, args.NewValue);
            _refreshers.Add(() =>
            {
                (slider.Minimum, slider.Maximum) = _draft.Range(field);
                slider.Value = _draft[field.Id];
            });
            panel.Children.Add(slider);
        }
        else if (field.Max is not null)
        {
            var hint = CreateText("", "SecondaryTextStyle");

            hint.VerticalAlignment = VerticalAlignment.Center;
            _refreshers.Add(() =>
            {
                var (min, max) = _draft.Range(field);
                hint.Text = Strings.Format("range", ("min", field.Text(min)), ("max", field.Text(max)));
            });
            panel.Children.Add(hint);
        }

        SetId(number, "setting-" + field.Id, field.Label);
        number.ValueChanged += (_, args) =>
        {
            Update(field, args.NewValue);
            if (double.IsNaN(args.NewValue))
            {
                number.Value = _draft[field.Id];
            }
        };
        _refreshers.Add(() =>
        {
            (number.Minimum, number.Maximum) = _draft.Range(field);
            number.Value = _draft[field.Id];
        });
        panel.Children.Add(number);
        return panel;
    }

    private StackPanel CreateColors(SettingField field)
    {
        var panel = new StackPanel { Spacing = 6, VerticalAlignment = VerticalAlignment.Center };
        var add = new Button { Content = Strings.Text("addColor"), HorizontalAlignment = HorizontalAlignment.Right };
        var list = new StackPanel { Spacing = 6 };

        SetId(add, "setting-" + field.Id, field.Label);
        add.Click += (_, _) =>
        {
            _draft.ProtectedColors.Add(new ProtectedColor(0, 0, 0, 255));
            Refresh();
        };
        panel.Children.Add(add);
        panel.Children.Add(list);
        _refreshers.Add(() =>
        {
            list.Children.Clear();
            for (var index = 0; index < _draft.ProtectedColors.Count; ++index)
            {
                list.Children.Add(CreateColor(index));
            }
            add.Visibility = ToVisibility(_draft.ProtectedColors.Count < FormatSettings.MaxProtectedColors);
        });
        return panel;
    }

    private StackPanel CreateColor(int index)
    {
        var color = _draft.ProtectedColors[index];
        var row = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8, HorizontalAlignment = HorizontalAlignment.Right };
        var picker = new ColorPicker { IsAlphaEnabled = true, Color = Color.FromArgb(color.Alpha, color.Red, color.Green, color.Blue) };
        var swatch = new Border { Width = 28, Height = 18, CornerRadius = new CornerRadius(4), Background = new SolidColorBrush(picker.Color) };
        var text = new TextBlock { Text = $"{color.Hex}  A {color.Alpha}", VerticalAlignment = VerticalAlignment.Center };
        var flyout = new Flyout { Content = picker };
        var edit = new Button { Content = swatch, Padding = new Thickness(4), Flyout = flyout };
        var remove = new Button { Content = new FontIcon { Glyph = "\uE74D", FontSize = 12 }, Padding = new Thickness(6) };

        SetId(edit, $"color-{index}", Strings.Text("editColor"));
        SetId(remove, $"remove-color-{index}", Strings.Text("removeColor"));
        // Applied when the picker closes, because a refresh replaces this row.
        flyout.Closed += (_, _) =>
        {
            var picked = picker.Color;

            _draft.ProtectedColors[index] = new ProtectedColor(picked.R, picked.G, picked.B, picked.A);
            Refresh();
        };
        remove.Click += (_, _) =>
        {
            _draft.ProtectedColors.RemoveAt(index);
            Refresh();
        };
        row.Children.Add(edit);
        row.Children.Add(text);
        row.Children.Add(remove);
        return row;
    }
}
