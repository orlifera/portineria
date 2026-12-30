#if DEBUG
import AppKit
import SwiftUI

/// Clicks on the real panel with invented servers, while they come and go: PORTINERIA_TRIAL=1. No real server is looked at or stopped.
/// The panel is off the screen and the clicks go to it alone, so the pointer stays where it is. Not part of release builds.
@MainActor enum Trial {
    private final class World: @unchecked Sendable {
        private let lock = NSLock(); private var list: [Entry] = [], ended: [Entry] = []
        var now: [Entry] { lock.withLock { list } }; var stopped: [String] { lock.withLock { ended.map { $0.project!.name } } }
        func set(_ l: [Entry]) { lock.withLock { list = l } }
        func stop(_ e: Entry) -> Probe.Outcome { lock.withLock { guard list.contains(where: { $0.mark == e.mark }) else { return .gone }; list.removeAll { $0.mark == e.mark }; ended.append(e); return .stopped } }
    }
    private static var bad = 0
    private static func check(_ what: String, _ ok: Bool, _ more: String = "") { print(ok ? "  ok    \(what)" : "  FAIL  \(what) \(more)"); if !ok { bad += 1 } }
    private static func entry(_ port: Int, _ name: String, pid: Int32? = nil) -> Entry { Entry(port: port, pid: pid ?? Int32(port), started: Double(pid ?? 1), everywhere: false, program: "node", project: Project(name: name, path: "/tmp/" + name), kind: nil) }

    static func run() {
        let world = World(), e = Engine.shared; var over = false
        e.find = { world.now }; e.end = { x, _ in world.stop(x) }; e.inUse = { over }
        let w = NSPanel(contentRect: CGRect(x: -5000, y: -5000, width: 390, height: 600), styleMask: [.borderless, .nonactivatingPanel], backing: .buffered, defer: false); w.isReleasedWhenClosed = false
        let host = NSHostingView(rootView: PanelView().frame(maxHeight: .infinity, alignment: .top)); host.sizingOptions = []; w.contentView = host; w.orderFrontRegardless(); w.setFrameOrigin(CGPoint(x: -5000, y: -5000))
        func rest(_ s: Double) async { try? await Task.sleep(for: .seconds(s)) }
        func look() async { e.look(); await rest(0.3) }
        /// The Stop button of a line, counted from the top. Measured in the pictures: the first line starts below the title.
        func press(_ line: Int, between: () async -> Void = {}) async {
            let at = CGPoint(x: 390 - 45, y: host.bounds.height - (57 + 10 + 27 + CGFloat(line) * 54))
            func event(_ t: NSEvent.EventType) -> NSEvent { NSEvent.mouseEvent(with: t, location: at, modifierFlags: [], timestamp: ProcessInfo.processInfo.systemUptime, windowNumber: w.windowNumber, context: nil, eventNumber: 0, clickCount: 1, pressure: 1)! }
            w.sendEvent(event(.leftMouseDown)); await rest(0.1); await between(); w.sendEvent(event(.leftMouseUp)); await rest(0.4)
        }
        Task {
            let a = entry(3000, "pier"), b = entry(3001, "lake"), c = entry(3002, "mill"), d = entry(3003, "barn")
            world.set([a, b, c, d]); await look(); await rest(0.8)
            await press(1); check("a click stops the server of its line", world.stopped == ["lake"], "\(world.stopped)")
            world.set([a, b, c, d]); await look(); await rest(0.8); over = true
            world.set([entry(2999, "tower"), b, c, d]); await look()
            check("the line of a server that ended stays", e.rows.map(\.entry.project!.name) == ["pier", "lake", "mill", "barn"] && e.rows.map(\.gone) == [true, false, false, false]); check("a new one goes to the end", e.late.map(\.entry.project!.name) == ["tower"])
            await rest(0.6); await press(1); check("the click still stops the server that was under it", world.stopped == ["lake", "lake"], "\(world.stopped)")
            await rest(0.6); await press(1); await press(0); check("a line that says Stopped does nothing", world.stopped.count == 2, "\(world.stopped)")
            await press(2) { world.set([entry(2999, "tower"), entry(3002, "mill", pid: 77), d]); await look() }
            check("a server that took the place during the click is left alone", world.stopped.count == 2, "\(world.stopped)")
            over = false; e.arrange(); await press(0); check("right after the list moved a click does nothing", world.stopped.count == 2, "\(world.stopped)")
            check("the list is tidy again", e.rows.map(\.entry.project!.name) == ["tower", "mill", "barn"] && e.late.isEmpty && e.frozen == nil)
            await rest(0.6); await press(0); check("and then it works again", world.stopped.last == "tower" && world.stopped.count == 3, "\(world.stopped)")
            print(bad == 0 ? "Everything passed" : "\(bad) failed"); exit(bad == 0 ? 0 : 1)
        }
    }
}
#endif
