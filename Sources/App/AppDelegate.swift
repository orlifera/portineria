import AppKit
import SwiftUI

@MainActor final class AppDelegate: NSObject, NSApplicationDelegate {
    private var item: NSStatusItem?
    private lazy var panel = Dropdown(PanelView())

    func applicationDidFinishLaunching(_ n: Notification) {
        if customData == nil, let id = Bundle.main.bundleIdentifier, NSRunningApplication.runningApplications(withBundleIdentifier: id).contains(where: { $0 != .current }) { NSApp.terminate(nil); return }
        #if DEBUG
        if let p = ProcessInfo.processInfo.environment["PORTINERIA_SNAPSHOT"], customData != nil { Engine.shared.show(ProcessInfo.processInfo.environment["PORTINERIA_EMPTY"] == nil ? Snapshot.sample : []); if ProcessInfo.processInfo.environment["PORTINERIA_HELD"] != nil { Snapshot.hold() }; Snapshot.take(to: p); return }
        #endif
        #if DEBUG
        if ProcessInfo.processInfo.environment["PORTINERIA_TRIAL"] != nil, customData != nil { Trial.run(); return }
        #endif
        let i = NSStatusBar.system.statusItem(withLength: NSStatusItem.variableLength); i.button?.target = self; i.button?.action = #selector(toggle); i.button?.imagePosition = .imageLeading; item = i; icon()
        store.onChange.append { [weak self] in self?.icon() }; Engine.shared.onChange = { [weak self] in self?.icon() }
        Engine.shared.inUse = { [weak self] in self?.panel.isInUse == true }
        Engine.shared.look(); every(10) { Engine.shared.look() }
        every(2) { [weak self] in if self?.panel.isShown == true { Engine.shared.look() } }
    }
    private func icon() {
        let n = Engine.shared.servers.count
        item?.button?.image = NSImage(systemSymbolName: n > 0 ? "door.left.hand.open" : "door.left.hand.closed", accessibilityDescription: "Portineria, \(n) dev servers running")
        item?.button?.title = store.state.count && n > 0 ? "\(n)" : ""
    }
    func applicationShouldHandleReopen(_ s: NSApplication, hasVisibleWindows: Bool) -> Bool { toggle(); return false }
    @objc private func toggle() {
        if !panel.isShown { Engine.shared.arrange() }; Engine.shared.look(); panel.toggle(from: item?.button)
    }
}
