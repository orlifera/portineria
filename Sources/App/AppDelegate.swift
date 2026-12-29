import AppKit
import SwiftUI

@MainActor final class AppDelegate: NSObject, NSApplicationDelegate, NSPopoverDelegate {
    private var item: NSStatusItem?
    private let popover = NSPopover()

    func applicationDidFinishLaunching(_ n: Notification) {
        if customData == nil, let id = Bundle.main.bundleIdentifier, NSRunningApplication.runningApplications(withBundleIdentifier: id).contains(where: { $0 != .current }) { NSApp.terminate(nil); return }
        #if DEBUG
        if let p = ProcessInfo.processInfo.environment["PORTINERIA_SNAPSHOT"], customData != nil { Engine.shared.show(Snapshot.sample); Snapshot.take(to: p); return }
        #endif
        let i = NSStatusBar.system.statusItem(withLength: NSStatusItem.variableLength); i.button?.target = self; i.button?.action = #selector(toggle); i.button?.imagePosition = .imageLeading; item = i; icon()
        store.onChange.append { [weak self] in self?.icon() }; Engine.shared.onChange = { [weak self] in self?.icon() }
        popover.behavior = .transient; popover.contentViewController = NSHostingController(rootView: PanelView())
        Engine.shared.look(); every(10) { Engine.shared.look() }
        every(2) { [weak self] in if self?.popover.isShown == true { Engine.shared.look() } }
    }
    private func icon() {
        let n = Engine.shared.servers.count
        item?.button?.image = NSImage(systemSymbolName: n > 0 ? "door.left.hand.open" : "door.left.hand.closed", accessibilityDescription: "Portineria, \(n) dev servers running")
        item?.button?.title = store.state.count && n > 0 ? "\(n)" : ""
    }
    func applicationShouldHandleReopen(_ s: NSApplication, hasVisibleWindows: Bool) -> Bool { toggle(); return false }
    @objc private func toggle() {
        if popover.isShown { popover.performClose(nil) } else if let b = item?.button { Engine.shared.look(); NSApp.activate(); popover.show(relativeTo: b.bounds, of: b, preferredEdge: .minY) }
    }
}
