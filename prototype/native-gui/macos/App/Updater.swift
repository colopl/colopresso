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

import ColopressoCore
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
}

extension Updater: SPUUpdaterDelegate {
    nonisolated func feedURLString(for updater: SPUUpdater) -> String? {
        if let feed = ProcessInfo.processInfo.environment["COLOPRESSO_E2E_FEED"] {
            return feed
        }

        let feed = Bundle.main.object(forInfoDictionaryKey: "UpdateFeed") as? String
        return feed?.replacingOccurrences(of: "{arch}", with: String(cString: cgui_native_architecture()))
    }
}
