import Foundation

/// What the app remembers. A key that is missing from the file keeps its default.
struct AppState: Codable, Equatable {
    /// Show the number of servers next to the icon.
    var count = true
    /// Show the ports that are not dev servers.
    var others = false

    init() {}
    init(from d: Decoder) throws {
        let c = try d.container(keyedBy: CodingKeys.self)
        count = try c.decodeIfPresent(Bool.self, forKey: .count) ?? true
        others = try c.decodeIfPresent(Bool.self, forKey: .others) ?? false
    }
}
