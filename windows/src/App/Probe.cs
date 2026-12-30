using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Net;
using System.Runtime.InteropServices;
using System.Security.Principal;
using System.Text;
using System.Threading;
using Kit;
using Portineria.Core;

namespace Portineria;

/// Asks Windows which processes wait for connections, and ends the ones you choose.
static class Probe
{
    static string Special(Environment.SpecialFolder f) => Environment.GetFolderPath(f);
    static readonly Places places = new(Special(Environment.SpecialFolder.UserProfile), [.. new[] { Special(Environment.SpecialFolder.Windows), Environment.GetEnvironmentVariable("ProgramW6432") ?? "", Special(Environment.SpecialFolder.ProgramFiles), Special(Environment.SpecialFolder.ProgramFilesX86), Special(Environment.SpecialFolder.CommonApplicationData) }.Where(p => p != "")]);
    static readonly SecurityIdentifier? me = WindowsIdentity.GetCurrent().User;

    static List<Listener> Listeners()
    {
        var all = new List<Listener>();
        foreach (var (family, step, address, port, pid) in new[] { (Native.AF_INET, 24, 4, 8, 20), (Native.AF_INET6, 56, 0, 20, 52) })
        {
            int size = 0; byte[]? t = null; int error;
            while ((error = Native.GetExtendedTcpTable(t, ref size, false, family, Native.TCP_TABLE_OWNER_PID_LISTENER, 0)) == 122 /* too small */) t = new byte[size += 1024];
            if (error != 0 || t == null) continue;
            for (int i = 0, at = 4; i < BitConverter.ToInt32(t, 0) && at + step <= t.Length; i++, at += step)
                all.Add(new(BitConverter.ToInt32(t, at + pid), t[at + port] << 8 | t[at + port + 1], !IPAddress.IsLoopback(new IPAddress(t.AsSpan(at + address, family == Native.AF_INET ? 4 : 16)))));
        }
        return all;
    }

    /// Every process: its parent and the name of its program. Windows tells this about all of them.
    static Dictionary<int, (int Parent, string Name)> Processes()
    {
        var all = new Dictionary<int, (int, string)>(); var s = Native.CreateToolhelp32Snapshot(2, 0); if (s == -1) return all;
        try
        {
            var e = new Native.PROCESSENTRY32 { dwSize = (uint)Marshal.SizeOf<Native.PROCESSENTRY32>() };
            for (bool ok = Native.Process32First(s, ref e); ok; ok = Native.Process32Next(s, ref e)) all[(int)e.pid] = ((int)e.parent, e.name);
        }
        finally { Native.Close(s); }
        return all;
    }
    static Proc Read(int pid, int parent, string name)
    {
        var p = new Proc { Pid = pid, Parent = parent, Program = name }; if (pid <= 4) return p;
        var h = Native.Open(pid, Native.PROCESS_QUERY_LIMITED_INFORMATION); if (h == 0) return p;
        try
        {
            var program = Native.ProgramOf((uint)pid) ?? name; p = p with { Program = program, Started = Started(h), Mine = IsMine(h) };
            return p.Mine ? p with { Arguments = Arguments(h), Folder = Folder(pid), Windowed = Windowed(program) } : p;
        }
        finally { Native.Close(h); }
    }
    static double Started(IntPtr h) => Native.GetProcessTimes(h, out var created, out _, out _, out _) ? (created - 116444736000000000) / 1e7 : 0;
    static bool IsMine(IntPtr h)
    {
        if (!Native.OpenProcessToken(h, 8 /* query */, out var token)) return false;
        try { using var who = new WindowsIdentity(token); return me != null && me.Equals(who.User!); }
        catch (Exception e) when (e is System.Security.SecurityException or ArgumentException or UnauthorizedAccessException) { return false; }
        finally { Native.Close(token); }
    }
    static string[] Arguments(IntPtr h)
    {
        Native.NtQueryInformationProcess(h, Native.ProcessCommandLineInformation, 0, 0, out int size); if (size is < 16 or > 200_000) return [];
        var data = Marshal.AllocHGlobal(size);
        try
        {
            // A UNICODE_STRING: the length in bytes, then a pointer to the text behind it.
            if (Native.NtQueryInformationProcess(h, Native.ProcessCommandLineInformation, data, size, out _) != 0) return [];
            int bytes = (ushort)Marshal.ReadInt16(data); var text = Marshal.ReadIntPtr(data, 8); if (bytes == 0 || text < data || text + bytes > data + size) return [];
            var argv = Native.CommandLineToArgvW(Marshal.PtrToStringUni(text, bytes / 2), out int n); if (argv == 0) return [];
            try { return [.. Enumerable.Range(0, n).Select(i => Marshal.PtrToStringUni(Marshal.ReadIntPtr(argv, i * IntPtr.Size)) ?? "")]; } finally { Native.LocalFree(argv); }
        }
        finally { Marshal.FreeHGlobal(data); }
    }
    /// The folder a process works in is only written in its own memory: in the PEB, which points to its parameters.
    /// The places are the same on x64 and Arm64. A 32-bit process has a second PEB, with 32-bit pointers, that is kept up to date.
    static string Folder(int pid)
    {
        var h = Native.Open(pid, Native.PROCESS_QUERY_INFORMATION | Native.PROCESS_VM_READ); if (h == 0) return "";
        var info = Marshal.AllocHGlobal(48);
        try
        {
            byte[]? Get(ulong at, int size) { var b = new byte[size]; return at > 0xFFFF && Native.ReadProcessMemory(h, at, b, size, out var got) && got == size ? b : null; }
            ulong text; int bytes;
            if (Native.NtQueryInformationProcess(h, Native.ProcessWow64Information, info, 8, out _) != 0) return "";
            if (Marshal.ReadInt64(info) is var peb32 && peb32 != 0)
            {
                if (Get((ulong)peb32 + 0x10, 4) is not { } at || Get(BitConverter.ToUInt32(at) + 0x24UL, 8) is not { } s) return "";
                bytes = BitConverter.ToUInt16(s); text = BitConverter.ToUInt32(s, 4);
            }
            else
            {
                if (Native.NtQueryInformationProcess(h, Native.ProcessBasicInformation, info, 48, out _) != 0) return "";
                if (Get((ulong)Marshal.ReadInt64(info, 8) + 0x20, 8) is not { } at || Get(BitConverter.ToUInt64(at) + 0x38, 16) is not { } s) return "";
                bytes = BitConverter.ToUInt16(s); text = BitConverter.ToUInt64(s, 8);
            }
            if (bytes is 0 or > 65534 || Get(text, bytes) is not { } raw) return "";
            var folder = Encoding.Unicode.GetString(raw, 0, bytes & ~1); if (folder.Contains('\0')) return "";
            if (folder.StartsWith(@"\\?\")) folder = folder[4..];
            if (folder.Contains('~')) { var full = new StringBuilder(1024); if (Native.GetLongPathName(folder, full, 1024) is > 0 and < 1024) folder = full.ToString(); }
            return folder.TrimEnd('\\');
        }
        finally { Marshal.FreeHGlobal(info); Native.Close(h); }
    }
    static readonly ConcurrentDictionary<string, bool> windowed = new(StringComparer.OrdinalIgnoreCase);
    /// The program file says whether it is made for windows or for a console.
    static bool Windowed(string program) => windowed.GetOrAdd(program, static p =>
    {
        try
        {
            using var f = new BinaryReader(new FileStream(p, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete));
            f.BaseStream.Position = 0x3C; f.BaseStream.Position = f.ReadInt32() + 24 + 68; return f.ReadUInt16() == 2;
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException or ArgumentException or NotSupportedException) { return false; }
    });

    static bool Exists(string p) => File.Exists(p) || Directory.Exists(p);
    /// All is for stopping: then the processes below a server count too, not only those above it.
    public static (List<Entry> Entries, Dictionary<int, Proc> Procs) Look(bool all = false)
    {
        var listeners = Listeners(); var names = Processes(); var procs = new Dictionary<int, Proc>();
        void Add(int pid) { if (!procs.ContainsKey(pid) && names.TryGetValue(pid, out var n)) procs[pid] = Read(pid, n.Parent, n.Name); }
        foreach (int id in listeners.Select(l => l.Pid).Distinct()) for (int i = 0, at = id; i < 8; i++) { Add(at); if (at <= 4 || !names.TryGetValue(at, out var n)) break; at = n.Parent; }
        if (all) foreach (int id in names.Keys) Add(id);
        return (Ports.Entries(listeners, procs, places, Exists), procs);
    }

    public enum Outcome { Stopped, Gone, Stubborn }
    /// Ends the server if it still is the one on screen, then waits for the port.
    public static Outcome Stop(Entry e, bool force = false, double wait = 6)
    {
        var (now, procs) = Look(all: true);
        if (now.Find(x => x.Port == e.Port) is not { Project: not null } same || same.Pid != e.Pid || same.Started != e.Started || !procs.TryGetValue(e.Pid, out var server)) return Outcome.Gone;
        var open = new Dictionary<int, (Proc Proc, IntPtr Handle)>();
        // While a process is open its number can't go to another one.
        void Open(IEnumerable<Proc> aim)
        {
            foreach (var p in aim)
            {
                if (open.ContainsKey(p.Pid) || p.Pid == Environment.ProcessId) continue;
                var h = Native.Open(p.Pid, Native.PROCESS_TERMINATE | Native.SYNCHRONIZE | Native.PROCESS_QUERY_LIMITED_INFORMATION); if (h == 0) continue;
                if (Started(h) == p.Started) open[p.Pid] = (p, h); else Native.Close(h);
            }
        }
        bool Free(double seconds)
        {
            for (var end = DateTime.UtcNow.AddSeconds(seconds); ;) { if (!Listeners().Exists(l => l.Port == e.Port && open.ContainsKey(l.Pid))) return true; if (DateTime.UtcNow > end) return false; Thread.Sleep(200); }
        }
        try
        {
            Open(Ports.Aim(server, procs)); if (!open.ContainsKey(e.Pid)) return Outcome.Stubborn;
            if (!force && Asker.Ask(e.Pid, open.Keys))
            {
                if (!Free(wait)) return Outcome.Stubborn;
                // After Ctrl+C a batch file waits for "Terminate batch job (Y/N)?" in a window that may be hidden.
                foreach (var (p, h) in open.Values) if (!Ports.IsRuntime(p) && Ports.IsCarrier(p) && Native.WaitForSingleObject(h, 1500) != 0) Native.TerminateProcess(h, 1);
                return Outcome.Stopped;
            }
            var done = new HashSet<int>();
            for (int round = 0; round < 2; round++)
            {
                foreach (var (pid, x) in open) if (done.Add(pid)) Native.TerminateProcess(x.Handle, 1);
                foreach (var x in open.Values) Native.WaitForSingleObject(x.Handle, 1000);
                // Something may have been started in the moment before the end.
                foreach (var (pid, p) in Look(all: true).Procs) procs.TryAdd(pid, p);
                Open(Ports.Aim(server, procs)); if (open.Keys.All(done.Contains)) break;
            }
            return Free(wait) ? Outcome.Stopped : Outcome.Stubborn;
        }
        finally { foreach (var x in open.Values) Native.Close(x.Handle); }
    }
}

/// Ctrl+C for a server. Windows can only send it to everything in a console at once, and only from inside that console. So another copy of
/// this program goes in, looks who is there, and presses it only if all of them belong to the server. The app itself never enters a console.
static class Asker
{
    const string Flag = "--ask";
    public static bool Ask(int server, IEnumerable<int> allowed)
    {
        try
        {
            using var p = Process.Start(new ProcessStartInfo(Environment.ProcessPath!, [Flag, $"{server}", .. allowed.Select(a => $"{a}")]) { UseShellExecute = false, CreateNoWindow = true })!;
            if (p.WaitForExit(8000)) return p.ExitCode == 0;
            p.Kill(); return false;
        }
        catch (Exception e) when (e is System.ComponentModel.Win32Exception or InvalidOperationException) { return false; }
    }
    /// The other copy: 0 when Ctrl+C was sent.
    public static int? Run(string[] a)
    {
        if (a.Length < 3 || a[0] != Flag) return null;
        var allowed = a.Skip(1).Select(uint.Parse).Append((uint)Environment.ProcessId).ToHashSet();
        Native.FreeConsole(); if (!Native.AttachConsole(uint.Parse(a[1]))) return 3;
        Native.SetConsoleCtrlHandler(0, true); // so that it doesn't end this copy
        var there = new uint[256]; uint n = Native.GetConsoleProcessList(there, 256);
        if (n is 0 or > 256 || !there.Take((int)n).All(allowed.Contains)) { Native.FreeConsole(); return 2; }
        bool sent = Native.GenerateConsoleCtrlEvent(0, 0); Thread.Sleep(200); Native.FreeConsole(); return sent ? 0 : 4;
    }
}
