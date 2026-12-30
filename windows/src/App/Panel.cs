using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using Kit;
using Portineria.Core;

namespace Portineria;

/// What the panel shows. It is made anew when something changed, and keeps its place in the list and the keyboard's.
sealed class Panel(Store<AppState> store, Engine engine)
{
    public const double Width = 400;
    string shown = ""; double scrolled; bool menu; ScrollViewer? list;
    static double Now => DateTimeOffset.UtcNow.ToUnixTimeMilliseconds() / 1000.0;
    static string About(Entry e) => string.Join(", ", new[] { e.Kind, Ports.Age(Now - e.Started) }.Where(x => x != null));
    string Text() => string.Join('\n', engine.Servers.Select(e => $"{e} {About(e)} {engine.Stopping.Contains(e.Port)} {engine.Stubborn.Contains(e.Port)}").Concat(engine.Others.Select(e => $"{e}"))) + store.State;

    public void Refresh(Flyout flyout)
    {
        // Not under a finger: a click ends on the button where it began, and a menu belongs to its row.
        if (!flyout.Open || menu || Mouse.LeftButton == MouseButtonState.Pressed) return;
        if (Text() == shown) { if (list != null && Window.GetWindow(list) is { } open) Settle(open); return; }
        var focus = Keyboard.FocusedElement is DependencyObject f ? AutomationProperties.GetName(f) : ""; scrolled = list?.VerticalOffset ?? 0;
        flyout.Rebuild(); if (list != null && Window.GetWindow(list) is { } w) { w.UpdateLayout(); Settle(w); w.Dispatcher.BeginInvoke(System.Windows.Threading.DispatcherPriority.Loaded, () => Settle(w)); }
        if (focus != "" && list?.Parent is DependencyObject root) Find(root, focus)?.Focus();
    }
    /// Back next to the clock after the panel has grown or shrunk. Flyout does that too, but with the height from before.
    static void Settle(Window w)
    {
        var h = new System.Windows.Interop.WindowInteropHelper(w).Handle; if (h == 0 || !w.IsVisible) return;
        var d = Display.Of(h); Native.GetWindowRect(h, out var r); int gap = (int)(12 * d.Scale), y = d.Work.Top > d.Bounds.Top ? d.Work.Top + gap : Math.Max(d.Work.Top, d.Work.Bottom - r.Height - gap);
        if (y != r.Top) Native.SetWindowPos(h, 0, r.Left, y, 0, 0, Native.SWP_NOSIZE | Native.SWP_NOZORDER | Native.SWP_NOACTIVATE);
    }
    static FrameworkElement? Find(DependencyObject at, string name)
    {
        foreach (var x in LogicalTreeHelper.GetChildren(at).OfType<DependencyObject>()) { if (x is Control c && AutomationProperties.GetName(c) == name) return c; if (Find(x, name) is { } y) return y; }
        return null;
    }

    public UIElement Content()
    {
        shown = Text(); var servers = engine.Servers; var others = engine.Others; var rows = new StackPanel();
        if (servers.Count == 0) { var t = Ui.Text("No dev server is running. Start one and it shows up here.", faint: true); t.Margin = new Thickness(0, 12, 0, 12); rows.Children.Add(t); }
        foreach (var e in servers) rows.Children.Add(Row(e));
        if (others.Count > 0)
        {
            rows.Children.Add(Fold(others.Count));
            if (store.State.Others) foreach (var e in others) rows.Children.Add(Other(e));
        }
        list = new ScrollViewer { Content = rows, VerticalScrollBarVisibility = ScrollBarVisibility.Auto, Focusable = false, Margin = new Thickness(0, 6, -14, 10), Padding = new Thickness(0, 0, 14, 0) };
        var d = Display.UnderPointer(); list.MaxHeight = Math.Clamp(d.Work.Height / d.Scale - 270, 160, 440); double back = scrolled; scrolled = 0; list.Loaded += (s, _) => ((ScrollViewer)s).ScrollToVerticalOffset(back);
        var head = Ui.Between(Ui.Text("Portineria", 20, bold: true), Ui.Text(servers.Count == 0 ? "Nobody in" : servers.Count == 1 ? "1 server" : $"{servers.Count} servers", faint: true)); head.Margin = new Thickness(0, 0, 0, 12);
        var number = Ui.Check("Show the number in the icon", store.State.Count, v => store.Update(s => s with { Count = v })); number.Margin = new Thickness(0, 12, 0, 0);
        var foot = Ui.Between(Ui.Check("Open when I sign in", Startup.On, v => Startup.On = v), Ui.Button("Quit", Host.Quit)); foot.Margin = new Thickness(0, 6, 0, 0);
        return Ui.Column(0, head, Ui.Divider(), list, Ui.Divider(), number, foot);
    }
    static TextBlock Short(TextBlock t, string? tip = null) { t.TextWrapping = TextWrapping.NoWrap; t.TextTrimming = TextTrimming.CharacterEllipsis; t.ToolTip = tip; return t; }

    UIElement Row(Entry e)
    {
        var p = e.Project!; var under = Ui.Line(6, Ui.Text($":{e.Port}", 13), Short(Ui.Text(About(e), 13, faint: true)));
        if (e.Everywhere) { var w = Ui.Glyph("\uE701", 13); w.SetResourceReference(TextBlock.ForegroundProperty, "TextFillColorSecondaryBrush"); w.ToolTip = "Listens on your network too, not only on this PC"; w.Margin = new Thickness(6, 0, 0, 0); AutomationProperties.SetName(w, "Listens on your network too"); under.Children.Add(w); }
        var left = Ui.Column(1, Short(Ui.Text(p.Name, 14, bold: true), p.Path), under); left.Margin = new Thickness(0, 0, 10, 0);
        UIElement[] right;
        if (engine.Stopping.Contains(e.Port)) { var t = Ui.Text("Stopping…", 13, faint: true); AutomationProperties.SetName(t, $"Stopping {p.Name}"); right = [t]; }
        else
        {
            bool hard = engine.Stubborn.Contains(e.Port); var word = hard ? "Force stop" : "Stop";
            var open = Ui.Button("Open", () => Try(e.Address, () => Process.Start(new ProcessStartInfo(e.Address) { UseShellExecute = true })?.Dispose())); AutomationProperties.SetName(open, $"Open {p.Name}, port {e.Port}");
            var stop = Ui.Button(word, () => engine.Stop(e)); AutomationProperties.SetName(stop, $"{word} {p.Name}, port {e.Port}");
            stop.ToolTip = hard ? "It ignored Ctrl+C. Unsaved work in it is lost." : "Presses Ctrl+C for it if it has a console of its own. Otherwise Windows ends it at once.";
            if (hard) stop.SetResourceReference(Control.ForegroundProperty, "SystemFillColorCriticalBrush");
            right = [open, stop];
        }
        var row = new Border { Background = Brushes.Transparent, Padding = new Thickness(0, 8, 0, 8), Child = Ui.Between(left, right), ContextMenu = new ContextMenu() };
        void Item(string s, Action a) { var i = new MenuItem { Header = s }; i.Click += (_, _) => a(); row.ContextMenu.Items.Add(i); }
        Item("Copy address", () => { try { Clipboard.SetText(e.Address); } catch (System.Runtime.InteropServices.COMException x) { Host.Log($"the clipboard is busy: {x.Message}"); } });
        Item("Show folder in Explorer", () => Try(p.Path, () => Host.Reveal(p.Path)));
        row.ContextMenu.Opened += (_, _) => menu = true; row.ContextMenu.Closed += (_, _) => menu = false; return row;
    }
    UIElement Fold(int count)
    {
        bool on = store.State.Others; var arrow = Ui.Glyph(on ? "\uE70D" : "\uE76C", 10); arrow.SetResourceReference(TextBlock.ForegroundProperty, "TextFillColorSecondaryBrush");
        var b = Ui.Button("", () => store.Update(s => s with { Others = !on })); b.Content = Ui.Between(Ui.Line(8, arrow, Ui.Text("Other ports in use", faint: true)), Ui.Text($"{count}", faint: true));
        b.HorizontalAlignment = HorizontalAlignment.Stretch; b.HorizontalContentAlignment = HorizontalAlignment.Stretch; b.Background = Brushes.Transparent; b.BorderThickness = new Thickness(0); b.Padding = new Thickness(8, 7, 8, 7); b.Margin = new Thickness(-8, 2, -8, 2);
        AutomationProperties.SetName(b, $"Other ports in use, {count}, {(on ? "shown" : "hidden")}"); return b;
    }
    static UIElement Other(Entry e)
    {
        var port = Ui.Text($"{e.Port}", 13); port.Width = 58; var name = Short(Ui.Text(e.Program, 13), e.Hint); name.VerticalAlignment = VerticalAlignment.Center; var p = new DockPanel { Margin = new Thickness(0, 4, 0, 4), Background = Brushes.Transparent, ToolTip = e.Hint };
        DockPanel.SetDock(port, Dock.Left); p.Children.Add(port);
        if (e.Note != null) { var n = Ui.Text(e.Note, 13, faint: true); n.Margin = new Thickness(10, 0, 0, 0); DockPanel.SetDock(n, Dock.Right); p.Children.Add(n); }
        p.Children.Add(name); return p;
    }
    static void Try(string what, Action open)
    {
        try { open(); } catch (System.ComponentModel.Win32Exception x) { Host.Log($"could not open {what}: {x.Message}"); }
    }

    /// Invented projects, so that nobody's real ones end up in a picture.
    public static List<Entry> Sample()
    {
        Entry E(int port, string? project, string? kind, double hours, bool network = false, string program = "node", string? note = null) => new(port, port, Now - hours * 3600, network, program, project == null ? null : new Project(project, @"C:\code\" + project), kind, note);
        return [E(3000, "bakery-site", "Next.js", 0.4), E(5173, "tide-clock", "Vite", 5, true), E(6006, "lighthouse / design", "Storybook", 74), E(8000, "photo-map", "Django", 0.01),
            E(445, null, null, 90, true, "System", "File sharing"), E(5432, null, null, 90, false, "postgres"), E(8080, null, null, 90, true, "com.docker.backend", "Docker"), E(9000, null, null, 90, false, "wslrelay", "WSL")];
    }
}
