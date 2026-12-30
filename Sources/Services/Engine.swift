import AppKit
import Observation

@MainActor @Observable final class Engine {
    static let shared = Engine()
    private(set) var entries: [Entry] = []
    /// On show, in this order: servers, other ports, and servers that came while nothing may move.
    private(set) var rows: [Seat] = []
    private(set) var ports: [Entry] = []
    private(set) var late: [Seat] = []
    /// The height the list keeps while nothing may move.
    private(set) var frozen: CGFloat?
    private(set) var stopping: Set<Entry.Mark> = []
    /// Servers that ignored the polite signal.
    private(set) var stubborn: Set<Entry.Mark> = []
    @ObservationIgnored private var looking = false
    @ObservationIgnored private var moved = Date.distantPast
    @ObservationIgnored var onChange: () -> Void = {}
    @ObservationIgnored var fixed = false
    /// Whether somebody may be about to click: the pointer is over the panel, or the keyboard is in use there.
    @ObservationIgnored var inUse: () -> Bool = { false }
    @ObservationIgnored var height: CGFloat = 0
    /// Stand-ins for these two are for tests.
    @ObservationIgnored var find: @Sendable () -> [Entry] = { Probe.look().entries }
    @ObservationIgnored var end: @Sendable (Entry, Bool) -> Probe.Outcome = { Probe.stop($0, force: $1) }
    var servers: [Entry] { entries.filter { $0.project != nil } }
    /// A click in the first moment after something moved was meant for what was there before.
    var rested: Bool { Date.now.timeIntervalSince(moved) > 0.5 }

    func show(_ e: [Entry]) { fixed = true; entries = e; arrange() }
    func look() {
        guard !fixed, !looking else { return }; looking = true; let find = find
        Task {
            let e = await Task.detached(priority: .utility) { find() }.value
            looking = false; if e != entries { entries = e; stubborn.formIntersection(e.map(\.mark)); onChange() }; arrange()
        }
    }
    /// While the panel is in use, nothing in the list moves: otherwise a server that ends would put the next one under the pointer, and the click would stop the wrong one.
    func arrange() {
        let hold = !rows.isEmpty && inUse(), all = hold ? Roster.keep(rows + late, servers) : servers.map { Seat(entry: $0) }, n = hold ? rows.count : all.count
        let r = Array(all.prefix(n)), l = Array(all.dropFirst(n)), p = hold ? ports : entries.filter { $0.project == nil }
        if r != rows || l != late || p != ports {
            if !Self.places(r, l).isSubset(of: Self.places(rows, late)) { moved = .now }
            if hold, frozen == nil, height > 0 { frozen = height }
            rows = r; late = l; ports = p
        }
        if !hold, frozen != nil { frozen = nil }
    }
    /// The person opens or folds the other ports, so the list may change its height.
    func unfreeze() { frozen = nil }
    private static func places(_ rows: [Seat], _ late: [Seat]) -> Set<[AnyHashable]> { Set((rows.enumerated().map { ($0, false, $1) } + late.enumerated().map { ($0, true, $1) }).filter { !$0.2.gone }.map { [$0.0, $0.1, $0.2.id] }) }

    func stop(_ e: Entry) {
        guard !fixed, rested, stopping.insert(e.mark).inserted else { return }; let force = stubborn.contains(e.mark), end = end
        Task {
            let r = await Task.detached(priority: .userInitiated) { end(e, force) }.value
            stopping.remove(e.mark); if r == .stubborn { stubborn.insert(e.mark) } else { stubborn.remove(e.mark) }; look()
        }
    }
}
