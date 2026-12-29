import AppKit
import Observation

@MainActor @Observable final class Engine {
    static let shared = Engine()
    private(set) var entries: [Entry] = []
    private(set) var stopping: Set<Int> = []
    /// Ports whose server ignored the polite signal.
    private(set) var stubborn: Set<Int> = []
    @ObservationIgnored private var looking = false
    @ObservationIgnored var onChange: () -> Void = {}
    @ObservationIgnored var fixed = false
    var servers: [Entry] { entries.filter { $0.project != nil } }
    var others: [Entry] { entries.filter { $0.project == nil } }

    func show(_ e: [Entry]) { fixed = true; entries = e }
    func look() {
        guard !fixed, !looking else { return }; looking = true
        Task {
            let e = await Task.detached(priority: .utility) { Probe.look().entries }.value
            looking = false; if e != entries { entries = e; stubborn.formIntersection(e.map(\.port)); onChange() }
        }
    }
    func stop(_ e: Entry) {
        guard !fixed, stopping.insert(e.port).inserted else { return }; let force = stubborn.contains(e.port)
        Task {
            let r = await Task.detached(priority: .userInitiated) { Probe.stop(e, force: force) }.value
            stopping.remove(e.port); if r == .stubborn { stubborn.insert(e.port) } else { stubborn.remove(e.port) }; look()
        }
    }
}
