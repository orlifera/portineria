import Darwin
import Foundation

/// Asks macOS which of your processes wait for connections. No other program is started for it.
enum Probe {
    static func pids() -> [Int32] {
        var ids = [Int32](repeating: 0, count: 8192)
        let n = proc_listpids(UInt32(PROC_UID_ONLY), getuid(), &ids, Int32(ids.count * 4)); return n > 0 ? ids.prefix(Int(n) / 4).filter { $0 > 0 } : []
    }
    static func listeners(of pid: Int32) -> [Listener] {
        let size = proc_pidinfo(pid, PROC_PIDLISTFDS, 0, nil, 0); guard size > 0 else { return [] }
        let step = MemoryLayout<proc_fdinfo>.stride; var fds = [proc_fdinfo](repeating: proc_fdinfo(), count: Int(size) / step + 16)
        let got = proc_pidinfo(pid, PROC_PIDLISTFDS, 0, &fds, Int32(fds.count * step)); guard got > 0 else { return [] }
        return fds.prefix(Int(got) / step).filter { $0.proc_fdtype == UInt32(PROX_FDTYPE_SOCKET) }.compactMap { fd in
            var s = socket_fdinfo(); let n = Int32(MemoryLayout<socket_fdinfo>.size)
            guard proc_pidfdinfo(pid, fd.proc_fd, PROC_PIDFDSOCKETINFO, &s, n) == n, s.psi.soi_kind == Int32(SOCKINFO_TCP), s.psi.soi_proto.pri_tcp.tcpsi_state == Int32(TSI_S_LISTEN) else { return nil }
            let i = s.psi.soi_proto.pri_tcp.tcpsi_ini, port = Int(UInt16(bigEndian: UInt16(truncatingIfNeeded: i.insi_lport)))
            let any = i.insi_vflag & UInt8(INI_IPV4) != 0 && i.insi_vflag & UInt8(INI_IPV6) == 0 ? i.insi_laddr.ina_46.i46a_addr4.s_addr == 0 : withUnsafeBytes(of: i.insi_laddr.ina_6) { $0.allSatisfy { $0 == 0 } }
            return port > 0 ? Listener(pid: pid, port: port, everywhere: any) : nil
        }
    }
    static func proc(_ pid: Int32) -> Proc? {
        var b = proc_bsdinfo(); let n = Int32(MemoryLayout<proc_bsdinfo>.size); guard proc_pidinfo(pid, PROC_PIDTBSDINFO, 0, &b, n) == n else { return nil }
        var path = [CChar](repeating: 0, count: 4096); proc_pidpath(pid, &path, 4096)
        var v = proc_vnodepathinfo(); let m = Int32(MemoryLayout<proc_vnodepathinfo>.size)
        let folder = proc_pidinfo(pid, PROC_PIDVNODEPATHINFO, 0, &v, m) == m ? withUnsafeBytes(of: &v.pvi_cdir.vip_path) { String(cString: $0.bindMemory(to: CChar.self).baseAddress!) } : ""
        return Proc(pid: pid, parent: Int32(b.pbi_ppid), group: Int32(b.pbi_pgid), started: Double(b.pbi_start_tvsec) + Double(b.pbi_start_tvusec) / 1e6, program: String(cString: path), folder: folder, arguments: arguments(pid))
    }
    private static func arguments(_ pid: Int32) -> [String] {
        var mib = [CTL_KERN, KERN_PROCARGS2, pid], size = 0
        guard sysctl(&mib, 3, nil, &size, nil, 0) == 0, size > 4 else { return [] }
        var raw = [UInt8](repeating: 0, count: size); guard sysctl(&mib, 3, &raw, &size, nil, 0) == 0, size > 4 else { return [] }
        let count = raw.withUnsafeBytes { Int($0.loadUnaligned(as: Int32.self)) } // then the path, zeros, the arguments and, not read here, the environment
        var i = 4; while i < size, raw[i] != 0 { i += 1 }; while i < size, raw[i] == 0 { i += 1 }
        var out: [String] = []
        while out.count < count, i < size { let from = i; while i < size, raw[i] != 0 { i += 1 }; out.append(String(decoding: raw[from..<i], as: UTF8.self)); i += 1 }
        return out
    }
    static func look() -> (entries: [Entry], procs: [Int32: Proc]) {
        let l = pids().flatMap(listeners); var procs: [Int32: Proc] = [:]
        for id in Set(l.map(\.pid)) {
            var next = id; for _ in 0..<8 { guard next > 1, procs[next] == nil, let p = proc(next) else { break }; procs[next] = p; if p.group > 1, procs[p.group] == nil { procs[p.group] = proc(p.group) }; next = p.parent }
        }
        return (Ports.entries(l, procs, home: NSHomeDirectory(), exists: { FileManager.default.fileExists(atPath: $0) }), procs)
    }

    enum Outcome: Equatable { case stopped, gone, stubborn }
    /// Signals the server if it still is the one on screen, then waits for the port.
    static func stop(_ e: Entry, force: Bool = false, wait: TimeInterval = 6) -> Outcome {
        let (now, procs) = look()
        guard let same = now.first(where: { $0.port == e.port }), same.project != nil, same.pid == e.pid, same.started == e.started, let p = procs[e.pid] else { return .gone }
        let sig = force ? SIGKILL : SIGTERM
        switch Ports.aim(at: p, procs) { case .group(let g): kill(-g, sig); case .these(let ids): for i in ids { kill(i, sig) } }
        let end = Date.now.addingTimeInterval(wait)
        while Date.now < end { Thread.sleep(forTimeInterval: 0.2); if !pids().contains(where: { listeners(of: $0).contains { $0.port == e.port } }) { return .stopped } }
        return .stubborn
    }
}
