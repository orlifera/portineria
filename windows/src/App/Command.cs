using System;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.Json;
using Kit;
using Portineria.Core;

namespace Portineria;

/// `Portineria list [--json]` and `Portineria stop <port>`, for scripts.
static class Command
{
    sealed record Line(int Port, string Project, string Path, string? Kind, double Started, bool Network);
    public static int? Run(string[] a)
    {
        switch (a.FirstOrDefault())
        {
            case "list":
                var s = Probe.Look().Entries.Where(e => e.Project != null);
                if (a.Contains("--json")) Say(JsonSerializer.Serialize(s.Select(e => new Line(e.Port, e.Project!.Name, e.Project.Path, e.Kind, e.Started, e.Everywhere)), Store<AppState>.Json));
                else foreach (var e in s) Say($"{e.Port}\t{e.Project!.Name}\t{e.Kind ?? "-"}\t{Ports.Age(DateTimeOffset.UtcNow.ToUnixTimeSeconds() - e.Started)}");
                return 0;
            case "stop":
                if (a.Length != 2 || !int.TryParse(a[1], out int port)) return Fail("Use: portineria stop <port>");
                if (Probe.Look().Entries.Find(e => e.Port == port) is not { } found) return Fail($"Nothing listens on {port}");
                if (found.Project is not { } p) return Fail($"{port} belongs to {found.Program}, which is no dev server. Portineria leaves it alone.");
                switch (Probe.Stop(found))
                {
                    case Probe.Outcome.Gone: return Fail("It changed in the meantime. Try again.");
                    case Probe.Outcome.Stubborn: return Fail($"{p.Name} did not stop. The app offers Force stop.");
                }
                Say(Probe.Look().Entries.Find(e => e.Port == port) is { } next ? $"Stopped {p.Name}. {next.Program} has {port} now" : $"Stopped {p.Name}, {port} is free"); return 0;
            default: return null;
        }
    }
    static int Fail(string s) { Write(s, -12); return 1; }
    static void Say(string s) => Write(s, -11);
    /// A program with windows gets no console of its own: into a file or a pipe it writes as usual, otherwise into the console it was started from.
    static void Write(string s, int where)
    {
        s += Environment.NewLine; var h = Native.GetStdHandle(where);
        if (h != 0 && h != -1 && Native.GetFileType(h) is 1 or 3)
        {
            using var f = new FileStream(new Microsoft.Win32.SafeHandles.SafeFileHandle(h, false), FileAccess.Write, 0); f.Write(Encoding.UTF8.GetBytes(s)); return;
        }
        Native.AttachConsole(uint.MaxValue); // that of the parent
        var screen = Native.CreateFile("CONOUT$", 0xC0000000, 3, 0, 3, 0, 0); if (screen is 0 or -1) return;
        Native.WriteConsole(screen, s, s.Length, out _, 0); Native.Close(screen);
    }
}
