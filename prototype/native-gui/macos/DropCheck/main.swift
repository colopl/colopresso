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

import AppKit
import SwiftUI

// Drops files on the main window in the way AppKit does after a drag, but without the mouse and the screen. SwiftUI
// receives the drop, and the app converts the files. Usage: DropCheck <file or folder>...

/// What AppKit tells a view about a drag.
final class SimulatedDrag: NSObject, NSDraggingInfo {
    let draggingPasteboard = NSPasteboard.withUniqueName()
    let draggingDestinationWindow: NSWindow?
    let draggingLocation: NSPoint
    var draggingFormation = NSDraggingFormation.default
    var animatesToDestination = false
    var numberOfValidItemsForDrop = 1

    init(_ urls: [URL], in window: NSWindow, at location: NSPoint) {
        draggingDestinationWindow = window
        draggingLocation = location
        super.init()
        draggingPasteboard.clearContents()
        draggingPasteboard.writeObjects(urls as [NSURL])
    }

    var draggingSourceOperationMask: NSDragOperation { .copy }
    var draggedImageLocation: NSPoint { draggingLocation }
    var draggedImage: NSImage? { nil }
    var draggingSource: Any? { nil }
    var draggingSequenceNumber: Int { 1 }
    var springLoadingHighlight: NSSpringLoadingHighlight { .none }

    func slideDraggedImage(to screenPoint: NSPoint) {}
    func resetSpringLoading() {}
    func enumerateDraggingItems(
        options: NSDraggingItemEnumerationOptions, for view: NSView?, classes: [AnyClass],
        searchOptions: [NSPasteboard.ReadingOptionKey: Any],
        using block: @escaping (NSDraggingItem, Int, UnsafeMutablePointer<ObjCBool>) -> Void
    ) {}
}

func wait(_ seconds: Double) {
    RunLoop.main.run(until: Date().addingTimeInterval(seconds))
}

func subviews(_ view: NSView) -> [NSView] {
    [view] + view.subviews.flatMap(subviews)
}

/// Returns whether a view at the location took the files.
func drop(_ urls: [URL], in window: NSWindow, at location: NSPoint) -> Bool {
    let targets = subviews(window.contentView!).filter {
        !$0.registeredDraggedTypes.isEmpty && $0.convert($0.bounds, to: nil).contains(location)
    }

    // The innermost view comes last and is asked first.
    for target in targets.reversed() {
        let drag = SimulatedDrag(urls, in: window, at: location)

        if target.draggingEntered(drag).isEmpty || !target.prepareForDragOperation(drag) {
            target.draggingExited(drag)
            continue
        }

        let isAccepted = target.performDragOperation(drag)
        target.concludeDragOperation(drag)
        return isAccepted
    }
    return false
}

let size = NSSize(width: 900, height: 680)
let urls = CommandLine.arguments.dropFirst().map { URL(fileURLWithPath: $0) }

NSApplication.shared.setActivationPolicy(.prohibited)
let window = NSWindow(contentRect: NSRect(origin: NSPoint(x: -5000, y: -5000), size: size), styleMask: .titled, backing: .buffered, defer: false)
window.contentView = NSHostingView(rootView: ContentView(model: MainActor.assumeIsolated { ConversionModel() }).frame(width: size.width, height: size.height))
window.orderBack(nil)
wait(1)

guard !drop(urls, in: window, at: NSPoint(x: 80, y: 300)) else { fatalError("the sidebar took the files") }
guard drop(urls, in: window, at: NSPoint(x: 560, y: 520)) else { fatalError("the drop zone did not take the files") }
print("The drop zone took \(urls.count) item(s)")

// The script stops this program after the results are there.
wait(120)
