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

using System.Reflection;
using System.Runtime.InteropServices;
using NetSparkleUpdater;
using NetSparkleUpdater.AssemblyAccessors;
using NetSparkleUpdater.Configurations;
using NetSparkleUpdater.Enums;
using NetSparkleUpdater.SignatureVerifiers;

namespace Colopresso.Prototype;

/// <summary>Finds, downloads and installs updates with NetSparkle. The windows of this app show the progress.</summary>
public sealed class Updater
{
    public static readonly TimeSpan CheckInterval = TimeSpan.FromHours(6);

    private readonly SparkleUpdater _sparkle;

    private Updater(string feed, string key, string directory, Action closeApplication)
    {
        // The app starts the installer only after the signature of the download was checked.
        _sparkle = new SparkleUpdater(feed, new Ed25519Checker(SecurityMode.OnlyVerifySoftwareDownloads, key, null))
        {
            Configuration = new JSONConfiguration(new AssemblyDiagnosticsAccessor(typeof(Updater).Assembly.Location), Path.Combine(directory, "updates.json")),
        };
        _sparkle.CloseApplication += () => closeApplication();
    }

    public static string CurrentVersion => Assembly.GetExecutingAssembly().GetName().Version!.ToString(3);

    /// <summary>Returns null if the build has no public key, as local builds do, or if updates are turned off.</summary>
    public static Updater? Create(string directory, Action closeApplication)
    {
        var metadata = Assembly.GetExecutingAssembly().GetCustomAttributes<AssemblyMetadataAttribute>().ToDictionary(item => item.Key, item => item.Value);
        var key = metadata.GetValueOrDefault("UpdatePublicKey");

        if (string.IsNullOrEmpty(key) || Environment.GetEnvironmentVariable("COLOPRESSO_DISABLE_UPDATER") == "1")
        {
            return null;
        }

        // This is the architecture of the PC, also when the x64 build runs on arm64.
        var architecture = RuntimeInformation.OSArchitecture == Architecture.Arm64 ? "arm64" : "x64";
        var feed = Environment.GetEnvironmentVariable("COLOPRESSO_E2E_FEED") ?? metadata["UpdateFeed"]!.Replace("{arch}", architecture);
        return new Updater(feed, key, directory, closeApplication);
    }

    /// <summary>Returns null if there is no newer version.</summary>
    public async Task<AppCastItem?> CheckAsync()
    {
        var result = await _sparkle.CheckForUpdatesQuietly();

        return result.Status switch
        {
            UpdateStatus.UpdateAvailable => result.Updates[0],
            UpdateStatus.CouldNotDetermine => throw new IOException(Strings.Text("updateCheckFailed")),
            _ => null,
        };
    }

    /// <summary>Returns the path of the installer after its signature was checked.</summary>
    public async Task<string> DownloadAsync(AppCastItem item, IProgress<double> progress)
    {
        var result = new TaskCompletionSource<string>(TaskCreationOptions.RunContinuationsAsynchronously);

        void OnProgress(object sender, AppCastItem source, NetSparkleUpdater.Events.ItemDownloadProgressEventArgs args) => progress.Report(args.ProgressPercentage);
        void OnFinished(AppCastItem source, string path) => result.TrySetResult(path);
        void OnCanceled(AppCastItem source, string path) => result.TrySetCanceled();
        void OnCorrupt(AppCastItem source, string path) => result.TrySetException(new IOException(Strings.Text("updateInvalid")));
        void OnError(AppCastItem source, string? path, Exception error) => result.TrySetException(error);

        _sparkle.DownloadMadeProgress += OnProgress;
        _sparkle.DownloadFinished += OnFinished;
        _sparkle.DownloadCanceled += OnCanceled;
        _sparkle.DownloadedFileIsCorrupt += OnCorrupt;
        _sparkle.DownloadHadError += OnError;
        try
        {
            await _sparkle.InitAndBeginDownload(item);
            return await result.Task;
        }
        finally
        {
            _sparkle.DownloadMadeProgress -= OnProgress;
            _sparkle.DownloadFinished -= OnFinished;
            _sparkle.DownloadCanceled -= OnCanceled;
            _sparkle.DownloadedFileIsCorrupt -= OnCorrupt;
            _sparkle.DownloadHadError -= OnError;
        }
    }

    public void CancelDownload() => _sparkle.CancelFileDownload();

    /// <summary>Starts the installer and closes the app.</summary>
    public Task InstallAsync(AppCastItem item, string installer) => _sparkle.InstallUpdate(item, installer);
}
