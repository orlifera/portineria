import Foundation

/// `Portineria list [--json]` and `Portineria stop <port>`, for scripts.
enum Command {
    private struct Line: Encodable { var port: Int, project, path: String, kind: String?, started: Double, network: Bool }
    static func run(_ a: [String]) -> Int32? {
        switch a.first {
        case "list":
            let s = Probe.look().entries.filter { $0.project != nil }
            if a.contains("--json") {
                let e = JSONEncoder(); e.outputFormatting = [.prettyPrinted, .sortedKeys, .withoutEscapingSlashes]
                print(String(decoding: (try? e.encode(s.map { Line(port: $0.port, project: $0.project!.name, path: $0.project!.path, kind: $0.kind, started: $0.started, network: $0.everywhere) })) ?? Data("[]".utf8), as: UTF8.self))
            } else { for e in s { print("\(e.port)\t\(e.project!.name)\t\(e.kind ?? "-")\t\(Ports.age(Date.now.timeIntervalSince1970 - e.started))") } }
            return 0
        case "stop":
            guard a.count == 2, let port = Int(a[1]) else { return fail("Use: Portineria stop <port>") }
            guard let e = Probe.look().entries.first(where: { $0.port == port }) else { return fail("Nothing of yours listens on \(port)") }
            guard let p = e.project else { return fail("\(port) belongs to \(e.program), which is no dev server. Portineria leaves it alone.") }
            switch Probe.stop(e) { case .stopped: print("Stopped \(p.name), \(port) is free"); return 0; case .gone: return fail("It changed in the meantime. Try again."); case .stubborn: return fail("\(p.name) did not stop. The app offers Force stop.") }
        default: return nil
        }
    }
    private static func fail(_ s: String) -> Int32 { FileHandle.standardError.write(Data((s + "\n").utf8)); return 1 }
}
