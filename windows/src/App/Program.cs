using System;
using Kit;
using Portineria.Core;

namespace Portineria;

static class Program
{
    static Flyout flyout = null!; static string? picture;

    [STAThread]
    static int Main(string[] a)
    {
        if ((Asker.Run(a) ?? Command.Run(a)) is { } code) return code;
        if (Environment.GetEnvironmentVariable("PORTINERIA_SNAPSHOT") is { Length: > 0 } p) picture = System.IO.Path.GetFullPath(p); // before Host leaves the current folder
        return Host.Run("Portineria", Start, () => flyout.Show());
    }

    static void Start()
    {
        var store = new Store<AppState>(Host.DataFolder) { Problem = m => Host.Log("could not save: " + m) }; var engine = new Engine(); var panel = new Panel(store, engine);
        if (picture is { } path)
        {
            engine.Show(Host.Env("SHOW") == "empty" ? [] : Panel.Sample()); if (Host.Env("SHOW") == "stubborn") { engine.Stubborn.Add(engine.Servers[0].Id); engine.Stopping.Add(engine.Servers[1].Id); }
            Shot.Save(Host.Env("SHOW") == "stopped" ? panel.Held(() => engine.Show(Panel.Sample(later: true))) : panel.Content(), Panel.Width, path); return;
        }
        flyout = new Flyout(Panel.Width, panel.Content);
        var icon = new DoorIcon(store.State.Count, () => { engine.Look(); flyout.Toggle(); });
        engine.Changed += () => { icon.Set(engine.Servers.Count, store.State.Count); panel.Refresh(flyout); };
        store.Changed += () => { icon.Set(engine.Servers.Count, store.State.Count); Defer(() => panel.Refresh(flyout)); };
        engine.Look(); Host.Every(10, engine.Look); Host.Every(2, () => { if (flyout.Open) engine.Look(); });
        if (Host.Env("PANEL") != null) flyout.Show();
    }
    /// After the click that asked for it is over.
    static void Defer(Action a) => System.Windows.Application.Current.Dispatcher.BeginInvoke(System.Windows.Threading.DispatcherPriority.Input, a);
}
