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

using System.ComponentModel;
using System.Runtime.CompilerServices;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Media;
using Microsoft.UI.Xaml.Media.Imaging;
using Windows.UI;

namespace Colopresso.Prototype;

public sealed partial class FileItem : INotifyPropertyChanged
{
    private Func<string> _describe = () => Strings.Text("fileWaiting");
    private Func<string> _label = () => "";
    private string _detail = "";
    private string _badge = "";
    private string _copyHint = "";
    private bool _isProcessing;
    private string? _error;
    private SolidColorBrush _badgeForeground = new(Color.FromArgb(255, 16, 137, 62));
    private SolidColorBrush _badgeBackground = new(Color.FromArgb(38, 16, 137, 62));

    public FileItem(string path)
    {
        FilePath = path;
        Name = Path.GetFileName(path);
        Thumbnail = new BitmapImage { DecodePixelWidth = 80, UriSource = new Uri(path) };
        ShowTexts();
    }

    public event PropertyChangedEventHandler? PropertyChanged;

    public string FilePath { get; }

    public string Name { get; }

    public BitmapImage Thumbnail { get; }

    public string Detail { get => _detail; private set => Set(ref _detail, value); }

    public string Badge { get => _badge; private set => Set(ref _badge, value); }

    public string CopyHint { get => _copyHint; private set => Set(ref _copyHint, value); }

    /// <summary>The message that a click on the badge copies.</summary>
    public string? Error { get => _error; private set => Set(ref _error, value); }

    public bool IsProcessing { get => _isProcessing; private set => Set(ref _isProcessing, value); }

    public SolidColorBrush BadgeForeground { get => _badgeForeground; private set => Set(ref _badgeForeground, value); }

    public SolidColorBrush BadgeBackground { get => _badgeBackground; private set => Set(ref _badgeBackground, value); }

    public static Visibility VisibleWhenSet(string? text) => string.IsNullOrEmpty(text) ? Visibility.Collapsed : Visibility.Visible;

    public static Visibility VisibleWhenDone(string badge, string? error) => badge.Length > 0 && error is null ? Visibility.Visible : Visibility.Collapsed;

    /// <summary>Also called after the language changed.</summary>
    public void ShowTexts()
    {
        Detail = _describe();
        Badge = _label();
        CopyHint = Strings.Text("copyErrorHint");
    }

    public void Begin()
    {
        _describe = () => Strings.Text("fileProcessing");
        IsProcessing = true;
        ShowTexts();
    }

    public void Complete(long inputSize, long outputSize, long milliseconds)
    {
        var smaller = outputSize < inputSize;

        IsProcessing = false;
        var (input, output) = (NativeCore.FormatSize(inputSize), NativeCore.FormatSize(outputSize));
        _describe = () => Strings.Format("sizeAndTime", ("inputSize", input), ("outputSize", output), ("timeMs", milliseconds));
        SetBadge(() => NativeCore.FormatChange(inputSize, outputSize), smaller ? Color.FromArgb(255, 16, 137, 62) : Color.FromArgb(255, 202, 80, 16));
    }

    public void Fail(string message)
    {
        IsProcessing = false;
        _describe = () => message;
        Error = message;
        SetBadge(() => Strings.Text("fileFailed"), Color.FromArgb(255, 196, 43, 28));
    }

    private void SetBadge(Func<string> label, Color color)
    {
        BadgeForeground = new SolidColorBrush(color);
        BadgeBackground = new SolidColorBrush(Color.FromArgb(38, color.R, color.G, color.B));
        _label = label;
        ShowTexts();
    }

    private void Set<T>(ref T field, T value, [CallerMemberName] string? name = null)
    {
        field = value;
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(name));
    }
}
