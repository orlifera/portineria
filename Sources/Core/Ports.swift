import Foundation

/// A process, as far as this app cares.
struct Proc: Equatable {
    var pid, parent, group: Int32
    /// Seconds and microseconds since 1970. With the pid, this tells a process from a later one that got the same number.
    var started: Double
    /// The full path of the program.
    var program: String
    var folder: String
    var arguments: [String]
    var name: String { (program as NSString).lastPathComponent }
}
/// One socket that waits for connections.
struct Listener: Equatable { var pid: Int32, port: Int, everywhere: Bool }

/// A port that is taken.
struct Entry: Identifiable, Equatable {
    var port: Int
    var pid: Int32
    var started: Double
    /// Reachable from other devices, as far as the socket goes. The firewall may still say no.
    var everywhere: Bool
    /// The program, for ports that are no dev server.
    var program: String
    /// nil if this is no dev server.
    var project: Project?
    var kind: String?
    var id: Int { port }
    /// Tells this server from a later one on the same port.
    struct Mark: Hashable { var port: Int, pid: Int32, started: Double }
    var mark: Mark { Mark(port: port, pid: pid, started: started) }
    var address: URL { URL(string: "http://localhost:\(port)")! } // by name, because some servers only listen on IPv6
}
struct Project: Equatable { var name, path: String }

enum Ports {
    static let runtimes: Set<String> = ["node", "bun", "deno", "python", "ruby", "php", "java", "beam.smp", "workerd", "hugo", "caddy", "air"]
    static let shells: Set<String> = ["sh", "bash", "zsh", "fish", "dash"]
    static let markers = ["package.json", "deno.json", "pyproject.toml", "requirements.txt", "manage.py", "Cargo.toml", "go.mod", "Gemfile", "composer.json", "pom.xml", "build.gradle", "mix.exs", ".git"]

    /// "Python" and "python3.13" are both python.
    static func isRuntime(_ p: Proc) -> Bool {
        let n = p.name.lowercased(); if runtimes.contains(n) { return true }
        return ["python", "ruby", "php", "node"].contains { n.hasPrefix($0) && n.dropFirst($0.count).allSatisfy { $0.isNumber || $0 == "." } }
    }
    /// The nearest folder upwards that looks like a project. The home folder and everything above it never do.
    static func project(at folder: String, home: String, exists: (String) -> Bool) -> Project? {
        var at = folder, found: String?, repo: String?
        while at.count > 1, at != home, !home.hasPrefix(at + "/") {
            if found == nil, markers.contains(where: { exists(at + "/" + $0) }) { found = at }
            if exists(at + "/.git") { repo = at; break }
            at = (at as NSString).deletingLastPathComponent
        }
        let own = folder.hasPrefix(home + "/") && !folder.hasPrefix(home + "/Library/") && !folder.dropFirst(home.count + 1).hasPrefix(".")
        guard let path = found ?? (own ? folder : nil) else { return nil }
        let name = (path as NSString).lastPathComponent
        return Project(name: repo.map { $0 == path ? name : ($0 as NSString).lastPathComponent + " / " + name } ?? name, path: path)
    }
    /// A dev server is a known runtime, or a program built inside the project, that was started from a project's folder.
    /// Editors and agents that merely work in a project are neither.
    static func isServer(_ p: Proc, in project: Project) -> Bool { isRuntime(p) || p.program.hasPrefix(project.path + "/") && !p.program.contains(".app/") || p.program.contains("/go-build") }

    static let kinds: [(word: String, name: String)] = [("next", "Next.js"), ("nuxt", "Nuxt"), ("astro", "Astro"), ("expo", "Expo"), ("metro", "Metro"), ("storybook", "Storybook"), ("remix", "Remix"), ("react-router", "React Router"), ("svelte", "SvelteKit"), ("vite", "Vite"), ("webpack", "webpack"), ("wrangler", "Wrangler"), ("firebase", "Firebase"), ("netlify", "Netlify"), ("rails", "Rails"), ("manage.py", "Django"), ("uvicorn", "Uvicorn"), ("flask", "Flask"), ("http.server", "Python"), ("serve", "serve")]
    /// Looks for a whole word in the last part of each argument, so a folder called "next-trip" does not count.
    static func kind(_ chain: [Proc]) -> String? {
        for p in chain {
            let words = p.arguments.prefix(5).filter { !$0.hasPrefix("--") }.map { a -> String in
                let last = (a.split(separator: " ").first.map(String.init) ?? a) as NSString
                return ["js", "mjs", "cjs", "ts"].contains(last.pathExtension) ? (last.deletingPathExtension as NSString).lastPathComponent : last.lastPathComponent
            }
            for k in kinds where words.contains(where: { $0 == k.word || $0 == k.word + "-server" }) { return k.name }
        }
        return nil
    }
    /// One entry per port, dev servers first.
    static func entries(_ all: [Listener], _ procs: [Int32: Proc], home: String, exists: (String) -> Bool) -> [Entry] {
        let made = Dictionary(grouping: all, by: \.port).compactMap { port, l -> Entry? in
            // With several processes on one port, the one that started first is the parent of the others.
            guard let p = l.compactMap({ procs[$0.pid] }).min(by: { ($0.started, $0.pid) < ($1.started, $1.pid) }) else { return nil }
            let project = project(at: p.folder, home: home, exists: exists).flatMap { isServer(p, in: $0) ? $0 : nil }
            return Entry(port: port, pid: p.pid, started: p.started, everywhere: l.contains(where: \.everywhere), program: p.name, project: project, kind: project == nil ? nil : kind([p] + parents(of: p, procs)))
        }
        return made.sorted { ($0.project == nil ? 1 : 0, $0.port) < ($1.project == nil ? 1 : 0, $1.port) }
    }
    static func parents(of p: Proc, _ procs: [Int32: Proc]) -> [Proc] {
        var out: [Proc] = [], at = p
        while out.count < 4, let up = procs[at.parent], up.pid > 1, isRuntime(up) || shells.contains(up.name) { out.append(up); at = up }
        return out
    }

    enum Aim: Equatable { case group(Int32), these([Int32]) }
    /// What to signal so that the server stops and nothing starts it again.
    /// The whole group, if the command that leads it is a runtime in the same project: that is what ⌃C in the terminal does.
    /// Otherwise the server and the runtimes right above it. Never a terminal's shell, an editor or an agent.
    static func aim(at p: Proc, _ procs: [Int32: Proc]) -> Aim {
        if p.group > 1, let lead = procs[p.group], isRuntime(lead), lead.folder == p.folder || p.folder.hasPrefix(lead.folder + "/") && lead.folder.count > 1 { return .group(p.group) }
        var pids = [p.pid], at = p
        while let up = procs[at.parent], up.pid > 1, up.folder == p.folder {
            if isRuntime(up) { pids.append(up.pid); at = up; continue }
            // npm runs a script through "sh -c". Only pass through such a shell, to the npm above it.
            guard shells.contains(up.name), up.arguments.dropFirst().first == "-c", let top = procs[up.parent], isRuntime(top), top.folder == p.folder else { break }
            pids += [up.pid, top.pid]; at = top
        }
        return .these(pids)
    }
    static func age(_ seconds: Double) -> String {
        let m = Int(max(0, seconds) / 60)
        return m < 1 ? "just started" : m < 60 ? "\(m) min" : m < 1440 ? "\(m / 60) h" : m < 2880 ? "1 day" : "\(m / 1440) days"
    }
}
