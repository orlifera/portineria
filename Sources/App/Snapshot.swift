#if DEBUG
import AppKit
import SwiftUI

/// Draws the panel into a file without showing it, for the pictures in the README. Not part of release builds.
@MainActor enum Snapshot {
    /// Invented projects, so that nobody's real ones end up in a picture.
    static var sample: [Entry] {
        let now = Date.now.timeIntervalSince1970
        func e(_ port: Int, _ n: String?, _ k: String?, _ hours: Double, _ net: Bool = false, _ prog: String = "node") -> Entry { Entry(port: port, pid: 1, started: now - hours * 3600, everywhere: net, program: prog, project: n.map { Project(name: $0, path: "/tmp/" + $0) }, kind: k) }
        return [e(3000, "bakery-site", "Next.js", 0.4), e(5173, "tide-clock", "Vite", 5, true), e(6006, "lighthouse / design", "Storybook", 74), e(8000, "photo-map", "Django", 0.01), e(5000, nil, nil, 90, true, "ControlCenter"), e(7000, nil, nil, 90, true, "ControlCenter"), e(5432, nil, nil, 90, false, "postgres")]
    }
    /// The list after a change that came while the pointer was over it.
    static func hold() { let e = Engine.shared; e.inUse = { true }; var l = e.entries; l.remove(at: 1); l.insert(Entry(port: 1313, pid: 2, started: Date.now.timeIntervalSince1970, everywhere: false, program: "node", project: Project(name: "field-notes", path: "/tmp/field-notes"), kind: "Astro"), at: 0); e.show(l) }
    static func take(to path: String) {
        let v = NSHostingView(rootView: PanelView().background(Color(nsColor: .windowBackgroundColor))), w = NSWindow(contentRect: CGRect(origin: .zero, size: v.fittingSize), styleMask: .borderless, backing: .buffered, defer: false)
        w.contentView = v; Shot.save(w, to: path, fit: true)
    }
}
#endif
