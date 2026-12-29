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
    static func take(to path: String) {
        let v = NSHostingView(rootView: PanelView().background(Color(nsColor: .windowBackgroundColor))), w = NSWindow(contentRect: CGRect(origin: .zero, size: v.fittingSize), styleMask: .borderless, backing: .buffered, defer: false)
        w.contentView = v
        DispatchQueue.main.asyncAfter(deadline: .now() + 1) {
            let v = w.contentView!; v.layoutSubtreeIfNeeded()
            let r = NSBitmapImageRep(bitmapDataPlanes: nil, pixelsWide: Int(v.bounds.width * 2), pixelsHigh: Int(v.bounds.height * 2), bitsPerSample: 8, samplesPerPixel: 4, hasAlpha: true, isPlanar: false, colorSpaceName: .deviceRGB, bytesPerRow: 0, bitsPerPixel: 0)!
            r.size = v.bounds.size; v.cacheDisplay(in: v.bounds, to: r)
            try? r.representation(using: .png, properties: [:])?.write(to: URL(fileURLWithPath: path)); exit(0)
        }
    }
}
#endif
