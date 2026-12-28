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
    private string _detail = "待機中";
    private string _badge = "";
    private bool _isProcessing;
    private SolidColorBrush _badgeForeground = new(Color.FromArgb(255, 16, 137, 62));
    private SolidColorBrush _badgeBackground = new(Color.FromArgb(38, 16, 137, 62));

    public FileItem(string path)
    {
        FilePath = path;
        Name = Path.GetFileName(path);
        Thumbnail = new BitmapImage { DecodePixelWidth = 80, UriSource = new Uri(path) };
    }

    public event PropertyChangedEventHandler? PropertyChanged;

    public string FilePath { get; }

    public string Name { get; }

    public BitmapImage Thumbnail { get; }

    public string Detail { get => _detail; private set => Set(ref _detail, value); }

    public string Badge { get => _badge; private set => Set(ref _badge, value); }

    public bool IsProcessing { get => _isProcessing; private set => Set(ref _isProcessing, value); }

    public SolidColorBrush BadgeForeground { get => _badgeForeground; private set => Set(ref _badgeForeground, value); }

    public SolidColorBrush BadgeBackground { get => _badgeBackground; private set => Set(ref _badgeBackground, value); }

    public static Visibility VisibleWhenSet(string text) => string.IsNullOrEmpty(text) ? Visibility.Collapsed : Visibility.Visible;

    public void Begin()
    {
        Detail = "処理中…";
        IsProcessing = true;
    }

    public void Complete(long inputSize, long outputSize)
    {
        var smaller = outputSize < inputSize;

        IsProcessing = false;
        Detail = $"{FormatSize(inputSize)} → {FormatSize(outputSize)}";
        SetBadge($"{((double)outputSize / inputSize - 1) * 100:+0;-0;0}%", smaller ? Color.FromArgb(255, 16, 137, 62) : Color.FromArgb(255, 202, 80, 16));
    }

    public void Fail(string message)
    {
        IsProcessing = false;
        Detail = message;
        SetBadge("エラー", Color.FromArgb(255, 196, 43, 28));
    }

    private void SetBadge(string text, Color color)
    {
        BadgeForeground = new SolidColorBrush(color);
        BadgeBackground = new SolidColorBrush(Color.FromArgb(38, color.R, color.G, color.B));
        Badge = text;
    }

    private static string FormatSize(long bytes) => bytes >= 1_000_000 ? $"{bytes / 1_000_000.0:0.0} MB" : $"{bytes / 1000.0:0.0} KB";

    private void Set<T>(ref T field, T value, [CallerMemberName] string? name = null)
    {
        field = value;
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(name));
    }
}
