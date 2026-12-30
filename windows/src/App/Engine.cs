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
    public HashSet<int> Stopping { get; } = [];
    /// Ports whose server ignored Ctrl+C.
    public HashSet<int> Stubborn { get; } = [];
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
            if (!e.SequenceEqual(Entries)) { Entries = e; Stubborn.IntersectWith(e.Select(x => x.Port)); }
            Changed?.Invoke();
        }
        catch (Exception e) { Host.Log($"unhandled: could not look: {e}"); }
        finally { looking = false; }
    }
    public async void Stop(Entry e)
    {
        if (still || !Stopping.Add(e.Port)) return; bool force = Stubborn.Contains(e.Port); Changed?.Invoke();
        try { if (await Task.Run(() => Probe.Stop(e, force)) == Probe.Outcome.Stubborn) Stubborn.Add(e.Port); else Stubborn.Remove(e.Port); }
        catch (Exception x) { Host.Log($"unhandled: could not stop: {x}"); }
        Stopping.Remove(e.Port); Changed?.Invoke(); Look();
    }
}
