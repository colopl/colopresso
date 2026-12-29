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
using Microsoft.Windows.Globalization;

namespace Colopresso.Prototype;

public partial class App : Application
{
    private readonly SettingsStore _store = new();
    private Window? _window;

    public App()
    {
        Language.Current = _store.Language ?? Language.Preferred;
        // For the texts that the controls bring along. They follow a change from the next start on.
        ApplicationLanguages.PrimaryLanguageOverride = Language.Current.Key;
        InitializeComponent();
    }

    protected override void OnLaunched(LaunchActivatedEventArgs args)
    {
        _window = new MainWindow(_store);
        _window.Activate();
    }
}
