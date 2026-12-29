// Draws the app icon: swift scripts/icon.swift   (writes Resources/icon.icns and site/icon.png)
import AppKit

func draw(_ px: Int) -> Data {
    let r = NSBitmapImageRep(bitmapDataPlanes: nil, pixelsWide: px, pixelsHigh: px, bitsPerSample: 8, samplesPerPixel: 4, hasAlpha: true, isPlanar: false, colorSpaceName: .deviceRGB, bytesPerRow: 0, bitsPerPixel: 0)!
    NSGraphicsContext.saveGraphicsState(); NSGraphicsContext.current = NSGraphicsContext(bitmapImageRep: r)
    let t = NSAffineTransform(); t.scale(by: CGFloat(px) / 1024); t.concat()
    func c(_ v: Int, _ a: CGFloat = 1) -> NSColor { NSColor(srgbRed: CGFloat(v >> 16) / 255, green: CGFloat(v >> 8 & 255) / 255, blue: CGFloat(v & 255) / 255, alpha: a) }
    func box(_ x: CGFloat, _ y: CGFloat, _ w: CGFloat, _ h: CGFloat, _ q: CGFloat) -> NSBezierPath { NSBezierPath(roundedRect: NSRect(x: x, y: y, width: w, height: h), xRadius: q, yRadius: q) }
    box(100, 100, 824, 824, 186).addClip()
    NSGradient(colors: [c(0xf7c948), c(0xe0a21b)])!.draw(in: NSRect(x: 100, y: 100, width: 824, height: 824), angle: -90)
    // The bell panel at the front door, with one light on.
    NSGraphicsContext.saveGraphicsState()
    let shade = NSShadow(); shade.shadowColor = c(0x4a2a00, 0.45); shade.shadowBlurRadius = 40; shade.shadowOffset = NSSize(width: 0, height: -16); shade.set()
    c(0x4b1a22).setFill(); box(262, 196, 500, 632, 60).fill(); NSGraphicsContext.restoreGraphicsState()
    for i in 0..<4 {
        let y = 672 - CGFloat(i) * 142, on = i == 1
        c(on ? 0xfff6d6 : 0xd9c7b4).setFill(); box(312, y, 262, 92, 18).fill()
        c(0x4b1a22, on ? 0.85 : 0.5).setFill(); box(340, y + 38, [150, 190, 120, 170][i], 16, 8).fill()
        c(on ? 0xffd23f : 0xb08a5a).setFill(); NSBezierPath(ovalIn: NSRect(x: 618, y: y, width: 92, height: 92)).fill()
        if on { c(0xffffff, 0.75).setFill(); NSBezierPath(ovalIn: NSRect(x: 644, y: y + 26, width: 40, height: 40)).fill() }
    }
    NSGraphicsContext.restoreGraphicsState(); return r.representation(using: .png, properties: [:])!
}
let set = FileManager.default.temporaryDirectory.appendingPathComponent("portineria.iconset"); try? FileManager.default.removeItem(at: set); try! FileManager.default.createDirectory(at: set, withIntermediateDirectories: true)
for s in [16, 32, 128, 256, 512] { try! draw(s).write(to: set.appendingPathComponent("icon_\(s)x\(s).png")); try! draw(s * 2).write(to: set.appendingPathComponent("icon_\(s)x\(s)@2x.png")) }
let p = Process(); p.executableURL = URL(fileURLWithPath: "/usr/bin/iconutil"); p.arguments = ["-c", "icns", set.path, "-o", "Resources/icon.icns"]; try! p.run(); p.waitUntilExit()
try! draw(256).write(to: URL(fileURLWithPath: "site/icon.png"))
