import XCTest

final class CoreTests: XCTestCase {
    private let home = "/Users/me"
    private let files: Set<String> = ["/Users/me/code/shop/package.json", "/Users/me/code/shop/.git", "/Users/me/code/mono/.git", "/Users/me/code/mono/package.json", "/Users/me/code/mono/apps/web/package.json", "/tmp/demo/package.json", "/Users/me/.git", "/Users/me/package.json"]
    private func has(_ p: String) -> Bool { files.contains(p) }
    private func proc(_ pid: Int32, _ parent: Int32 = 1, group: Int32? = nil, _ program: String = "/opt/bin/node", _ folder: String = "/Users/me/code/shop", _ args: [String] = [], at: Double = 100) -> Proc { Proc(pid: pid, parent: parent, group: group ?? pid, started: at, program: program, folder: folder, arguments: args) }
    private func table(_ p: [Proc]) -> [Int32: Proc] { Dictionary(uniqueKeysWithValues: p.map { ($0.pid, $0) }) }
    private func entries(_ l: [Listener], _ p: [Proc]) -> [Entry] { Ports.entries(l, table(p), home: home, exists: has) }

    func testProjects() {
        func name(_ f: String) -> String? { Ports.project(at: f, home: home, exists: has)?.name }
        XCTAssertEqual(name("/Users/me/code/shop"), "shop"); XCTAssertEqual(name("/Users/me/code/shop/src/deep"), "shop")
        XCTAssertEqual(name("/Users/me/code/mono/apps/web"), "mono / web"); XCTAssertEqual(name("/tmp/demo"), "demo")
        XCTAssertEqual(name("/Users/me/notes"), "notes", "a plain folder of yours is fine")
        for no in ["/", "/Users/me", "/Users", "", "/usr/local", "/Users/me/Library/Application Support/Thing", "/Users/me/.cache/x"] { XCTAssertNil(name(no), no) }
    }
    func testOnlyDevServersCount() {
        let dev = proc(10, 9, "/opt/bin/node", "/Users/me/code/shop", ["node", "/Users/me/code/shop/node_modules/.bin/vite"])
        let all = [dev, proc(20, 1, "/Users/me/.local/share/agent/versions/2.1"), proc(21, 1, "/Applications/Code.app/Contents/MacOS/Code Helper"), proc(22, 1, "/opt/bin/node", "/"),
                   proc(23, 1, "/System/Library/CoreServices/ControlCenter.app/Contents/MacOS/ControlCenter", "/"), proc(24, 1, "/opt/bin/node", "/Users/me/Library/Application Support/Browser/Agent"), proc(25, 1, "/Users/me/code/shop/target/debug/api"), proc(26, 1, "/Users/me/code/shop/dist/Shop.app/Contents/MacOS/Shop")]
        let e = entries(all.enumerated().map { Listener(pid: $1.pid, port: 3000 + $0, everywhere: false) }, all)
        XCTAssertEqual(e.filter { $0.project != nil }.map(\.pid), [10, 25], "agents, editors and apps are never dev servers"); XCTAssertEqual(e.count, 8)
        XCTAssertEqual(e[0].kind, "Vite"); XCTAssertEqual(e[0].address.absoluteString, "http://localhost:3000")
    }
    func testOnePortIsOneEntry() {
        let e = entries([Listener(pid: 11, port: 3000, everywhere: false), Listener(pid: 10, port: 3000, everywhere: true), Listener(pid: 10, port: 3000, everywhere: false)], [proc(10, at: 5), proc(11, 10, group: 10, at: 6)])
        XCTAssertEqual(e.count, 1); XCTAssertEqual(e[0].pid, 10); XCTAssertTrue(e[0].everywhere)
    }
    func testKinds() {
        func k(_ a: [String]) -> String? { Ports.kind([proc(1, 1, "/opt/bin/node", "/x", a)]) }
        XCTAssertEqual(k(["next-server (v16.3.8)"]), "Next.js"); XCTAssertEqual(k(["node", "/x/node_modules/vite/bin/vite.js"]), "Vite"); XCTAssertEqual(k(["python3", "-m", "http.server"]), "Python"); XCTAssertEqual(k(["python", "manage.py", "runserver"]), "Django")
        XCTAssertNil(k(["node", "/Users/me/next/index.js"])); XCTAssertNil(k([]))
        XCTAssertTrue(["python3.13", "Python", "node", "node22", "php8.4", "bun"].allSatisfy { Ports.isRuntime(proc(1, 1, "/x/" + $0)) }); XCTAssertFalse(["nodemon-app", "claude", "zsh", "pythonista"].contains { Ports.isRuntime(proc(1, 1, "/x/" + $0)) })
    }
    func testStopAimsLikeControlC() {
        let npm = proc(50, 40, group: 50), web = proc(52, 50, group: 50)
        XCTAssertEqual(Ports.aim(at: web, table([npm, web, proc(40, 1, "/bin/zsh")])), .group(50))
    }
    func testStopNeverReachesShellsEditorsOrAgents() {
        let shop = "/Users/me/code/shop", zsh = proc(40, 30, group: 40, "/bin/zsh", shop, ["-zsh"]), agent = proc(30, 1, group: 30, "/x/claude", shop)
        let npm = proc(50, 40, group: 40), sh = proc(51, 50, group: 40, "/bin/sh", shop, ["sh", "-c", "vite"]), web = proc(52, 51, group: 40)
        XCTAssertEqual(Ports.aim(at: web, table([agent, zsh, npm, sh, web])), .these([52, 51, 50]))
        XCTAssertEqual(Ports.aim(at: proc(60, 40, group: 40), table([agent, zsh])), .these([60]))
        let script = proc(41, 30, group: 41, "/bin/zsh", shop, ["zsh", "-c", "npm run dev"]); XCTAssertEqual(Ports.aim(at: proc(61, 41, group: 41), table([agent, script])), .these([61]))
        XCTAssertEqual(Ports.aim(at: proc(62, 30, group: 30), table([agent])), .these([62]))
        XCTAssertEqual(Ports.aim(at: proc(63, 1, group: 0), [:]), .these([63])); XCTAssertEqual(Ports.aim(at: proc(64, 1, group: 1), table([proc(1, 0)])), .these([64]))
    }
    /// A server that ends must not put the next one under the pointer.
    func testTheListKeepsStill() {
        func e(_ port: Int, _ name: String = "shop", pid: Int32 = 1) -> Entry { Entry(port: port, pid: pid, started: 5, everywhere: false, program: "node", project: Project(name: name, path: "/x/" + name), kind: nil) }
        let seats = [e(3000), e(3001), e(3002)].map { Seat(entry: $0) }
        XCTAssertEqual(Roster.keep(seats, [e(2000), e(3001), e(3002)]), [Seat(entry: e(3000), gone: true), Seat(entry: e(3001)), Seat(entry: e(3002)), Seat(entry: e(2000))])
        XCTAssertEqual(Roster.keep(seats, [e(3000, pid: 9), e(3001, "other"), e(3002)]), [Seat(entry: e(3000, pid: 9)), Seat(entry: e(3001), gone: true), Seat(entry: e(3002)), Seat(entry: e(3001, "other"))], "the same project comes back to its line, another one does not")
        XCTAssertNotEqual(Seat(entry: e(3000)).id, Seat(entry: e(3000, pid: 9)).id, "a click that began on one does not end on the other")
        XCTAssertEqual(Roster.keep(Roster.keep(seats, []), [e(3000)]).map(\.gone), [false, true, true]); XCTAssertEqual(Roster.keep([], [e(1)]).count, 1)
    }
    func testAges() { XCTAssertEqual([-5, 30, 60, 3599, 3600, 86400, 200000].map(Ports.age), ["just started", "just started", "1 min", "59 min", "1 h", "1 day", "2 days"]) }
    func testStoreKeepsDefaultsForMissingKeys() throws {
        let dir = FileManager.default.temporaryDirectory.appendingPathComponent(UUID().uuidString); defer { try? FileManager.default.removeItem(at: dir) }
        Store(folder: dir).update { $0.others = true }; XCTAssertTrue(Store(folder: dir).state.others); XCTAssertTrue(Store(folder: dir).state.count)
        try Data("oops".utf8).write(to: dir.appendingPathComponent("state.json")); XCTAssertEqual(Store(folder: dir).state, AppState())
    }
    func testADamagedFileIsKept() throws {
        let d = FileManager.default.temporaryDirectory.appendingPathComponent(UUID().uuidString); defer { try? FileManager.default.removeItem(at: d) }
        try FileManager.default.createDirectory(at: d, withIntermediateDirectories: true)
        let file = d.appendingPathComponent("state.json"); try Data("oops".utf8).write(to: file)
        let s = Store(folder: d); XCTAssertEqual(s.state, AppState())
        var told = 0; s.onChange.append { told += 1 }
        s.update { $0.count = false }; s.update { $0.count = false }; XCTAssertEqual(told, 1, "the same value again is not a change")
        XCTAssertEqual(try String(contentsOf: file.appendingPathExtension("damaged"), encoding: .utf8), "oops"); XCTAssertFalse(Store(folder: d).state.count)
        XCTAssertEqual(try FileManager.default.attributesOfItem(atPath: file.path)[.posixPermissions] as? Int, 0o600)
    }
    func testAnEmptySettingsFileKeepsEveryDefault() throws { XCTAssertEqual(try JSONDecoder().decode(AppState.self, from: Data("{}".utf8)), AppState()) }
    func testTheKindComesFromTheCommandAbove() {
        let shop = "/Users/me/code/shop", vite = proc(50, 40, "/opt/bin/node", shop, ["node", shop + "/node_modules/.bin/vite"]), sh = proc(51, 50, "/bin/sh", shop, ["sh", "-c", "node worker.js"]), web = proc(52, 51, "/opt/bin/node", shop, ["node", "worker.js"])
        let e = entries([Listener(pid: 52, port: 3000, everywhere: false), Listener(pid: 50, port: 3001, everywhere: false)], [vite, sh, web, proc(40, 1, "/x/claude", shop, ["astro"])])
        XCTAssertEqual(e.map(\.kind), ["Vite", "Vite"], "through the shell, but not up to an agent"); XCTAssertEqual(e.map(\.id), [3000, 3001])
        XCTAssertEqual(Ports.kind([proc(1, 1, "/opt/bin/node", "/x", ["", "vite"])]), "Vite", "an empty argument is skipped")
    }
    func testStopReachesTheWholeWorkspace() {
        let mono = "/Users/me/code/mono", web = proc(52, 50, group: 50, "/opt/bin/node", mono + "/apps/web")
        XCTAssertEqual(Ports.aim(at: web, table([proc(50, 40, group: 50, "/opt/bin/node", mono), web])), .group(50))
        for other in ["/", "/Users/me/code/mono2", "/Users/me/code/mono/apps/web2"] { XCTAssertEqual(Ports.aim(at: web, table([proc(50, 40, group: 50, "/opt/bin/node", other), web])), .these([52]), other) }
    }
}
