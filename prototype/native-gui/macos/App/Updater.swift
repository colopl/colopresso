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

import Combine
import Foundation
import Sparkle

/// Finds and installs updates with Sparkle. Its window shows the contents of the GitHub release, which
/// utils/create_appcast.mjs puts into the appcast.
@MainActor
final class Updater: NSObject, ObservableObject {
    @Published private(set) var canCheck = false

    /// nil if the build has no public key, as local builds do, or if updates are turned off.
    private var controller: SPUStandardUpdaterController?

    override init() {
        super.init()

        let key = Bundle.main.object(forInfoDictionaryKey: "SUPublicEDKey") as? String ?? ""
        let isDisabled = ProcessInfo.processInfo.environment["COLOPRESSO_DISABLE_UPDATER"] == "1"
        if key.isEmpty || isDisabled {
            return
        }

        let controller = SPUStandardUpdaterController(startingUpdater: true, updaterDelegate: self, userDriverDelegate: nil)
        controller.updater.publisher(for: \.canCheckForUpdates).assign(to: &$canCheck)
        self.controller = controller
        // Sparkle repeats the check by SUScheduledCheckInterval but does not check at every start.
        controller.updater.checkForUpdatesInBackground()
    }

    func check() {
        controller?.checkForUpdates(nil)
    }

    /// The architecture of the Mac, also when the x64 build runs under Rosetta.
    nonisolated private static var architecture: String {
        #if arch(arm64)
            return "arm64"
        #else
            var isTranslated: Int32 = 0
            var size = MemoryLayout<Int32>.size
            sysctlbyname("sysctl.proc_translated", &isTranslated, &size, nil, 0)
            return isTranslated == 1 ? "arm64" : "x64"
        #endif
    }
}

extension Updater: SPUUpdaterDelegate {
    nonisolated func feedURLString(for updater: SPUUpdater) -> String? {
        if let feed = ProcessInfo.processInfo.environment["COLOPRESSO_E2E_FEED"] {
            return feed
        }

        let feed = Bundle.main.object(forInfoDictionaryKey: "UpdateFeed") as? String
        return feed?.replacingOccurrences(of: "{arch}", with: Self.architecture)
    }
}
