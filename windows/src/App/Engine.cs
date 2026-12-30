using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Kit;
using Portineria.Core;

namespace Portineria;

/// What is on show. Looks and stops in the background, and tells the interface on its own thread.
sealed class Engine
{
    public List<Entry> Entries { get; private set; } = [];
    public HashSet<(int, int, double)> Stopping { get; } = [];
    /// Servers that ignored Ctrl+C.
    public HashSet<(int, int, double)> Stubborn { get; } = [];
    public event Action? Changed;
    bool looking, still;
    public List<Entry> Servers => Entries.FindAll(e => e.Project != null);
    public List<Entry> Others => Entries.FindAll(e => e.Project == null && !Ports.IsNoise(e));

    public void Show(List<Entry> e) { still = true; Entries = e; }
    public async void Look()
    {
        if (still || looking) return; looking = true;
        try
        {
            var e = await Task.Run(() => Probe.Look().Entries);
            if (!e.SequenceEqual(Entries)) { Entries = e; Stubborn.IntersectWith(e.Select(x => x.Id)); }
            Changed?.Invoke();
        }
        catch (Exception e) { Host.Log($"unhandled: could not look: {e}"); }
        finally { looking = false; }
    }
    public async void Stop(Entry e)
    {
        if (still || !Stopping.Add(e.Id)) return; bool force = Stubborn.Contains(e.Id); Changed?.Invoke();
        try { if (await Task.Run(() => Probe.Stop(e, force)) == Probe.Outcome.Stubborn) Stubborn.Add(e.Id); else Stubborn.Remove(e.Id); }
        catch (Exception x) { Host.Log($"unhandled: could not stop: {x}"); }
        Stopping.Remove(e.Id); Changed?.Invoke(); Look();
    }
}
