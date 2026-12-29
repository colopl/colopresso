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

import SwiftUI

@main
struct ColopressoPrototypeApp: App {
    @StateObject private var model = ConversionModel()
    @StateObject private var updater = Updater()

    var body: some Scene {
        Window("colopresso", id: "main") {
            ContentView(model: model)
                .frame(minWidth: 820, minHeight: 600)
        }
        .defaultSize(width: 900, height: 680)
        .commands {
            CommandGroup(after: .appInfo) {
                Button(Strings.text("checkForUpdates"), action: updater.check).disabled(!updater.canCheck)
            }
        }
        Settings {
            AppSettingsView(model: model)
        }
    }
}
