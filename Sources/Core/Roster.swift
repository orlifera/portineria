import Foundation

/// A line of the list. Gone: the server has ended, and its line only keeps the others in their place.
struct Seat: Identifiable, Equatable {
    var entry: Entry, gone = false
    var id: Entry.Mark { entry.mark }
}
enum Roster {
    /// The same lines in the same order while somebody is about to click, so that no other server slides under the pointer. New servers go to the end.
    /// A server that was started again, in the same project on the same port, takes its old line.
    static func keep(_ before: [Seat], _ servers: [Entry]) -> [Seat] {
        let old = before.map { b in servers.first { $0.port == b.entry.port && $0.project?.path == b.entry.project?.path }.map { Seat(entry: $0) } ?? Seat(entry: b.entry, gone: true) }
        return old + servers.filter { s in !old.contains { !$0.gone && $0.entry.mark == s.mark } }.map { Seat(entry: $0) }
    }
}
