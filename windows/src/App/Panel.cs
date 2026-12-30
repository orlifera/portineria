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

/// What the panel shows. It is made anew when something changed. While the pointer is over it, or the keyboard on one of its buttons,
/// nothing in the list moves: otherwise a server that ends would put the next one under the pointer, and the click would stop the wrong one.
sealed class Panel(Store<AppState> store, Engine engine)
{
    public const double Width = 400;
    string shown = ""; double scrolled; bool menu; ScrollViewer? list; Window? window;
    /// On show, in this order: servers, other ports, and servers that came while nothing may move.
    List<Row> rows = [], late = []; List<Entry> others = [];
    /// Just opened, still with what was known before. Held: nothing may move. Again: made anew by Refresh and not by opening.
    bool fresh, held, again, folded; string frame = ""; HashSet<string> places = []; DateTime moved;
    static double Now => DateTimeOffset.UtcNow.ToUnixTimeMilliseconds() / 1000.0;
    static string About(Entry e) => string.Join(", ", new[] { e.Kind, Ports.Age(Now - e.Started) }.Where(x => x != null));
    string Text() => string.Join('\n', rows.Concat(late).Select(r => $"{r} {About(r.Entry)} {engine.Stopping.Contains(r.Entry.Id)} {engine.Stubborn.Contains(r.Entry.Id)}").Concat(others.Select(e => $"{e}"))) + $"{rows.Count} {engine.Servers.Count} {store.State}";
    void Arrange(bool hold)
    {
        held = hold;
        if (hold) { int n = rows.Count; var all = Roster.Keep([.. rows, .. late], engine.Servers); rows = all[..n]; late = all[n..]; }
        else { rows = [.. engine.Servers.Select(e => new Row(e))]; late = []; others = engine.Others; }
    }
    bool InUse()
    {
        if (window is not { IsVisible: true }) return false;
        Native.GetWindowRect(new System.Windows.Interop.WindowInteropHelper(window).Handle, out var r); Native.GetCursorPos(out var p);
        return p.X >= r.Left && p.X < r.Right && p.Y >= r.Top && p.Y < r.Bottom || InputManager.Current.MostRecentInputDevice is KeyboardDevice && window.IsActive && Keyboard.FocusedElement is System.Windows.Controls.Primitives.ButtonBase;
    }
    /// A click in the first moment after something moved was meant for what was there before.
    bool Rested => (DateTime.UtcNow - moved).TotalMilliseconds > 500;
    /// Where each button is that can do something, and what decides how high it is.
    void Notice(bool still)
    {
        string Place(Row r, string at) => r.Gone || engine.Stopping.Contains(r.Entry.Id) ? "" : $"{at} {r.Entry.Id} {engine.Stubborn.Contains(r.Entry.Id)}";
        var now = rows.Select((r, i) => Place(r, $"{i}")).Concat(late.Select((r, i) => Place(r, $"late {i}"))).Where(x => x != "").ToHashSet();
        var size = still ? frame : $"{rows.Count} {late.Count} {others.Count > 0} {(folded ? 0 : others.Count)}";
        if (size != frame || !now.IsSubsetOf(places)) moved = DateTime.UtcNow; frame = size; places = now;
    }

    public void Refresh(Flyout flyout)
    {
        // Not under a finger: a click ends on the button where it began, and a menu belongs to its row.
        if (!flyout.Open || menu || Mouse.LeftButton == MouseButtonState.Pressed) return;
        if (window == null && list != null && (window = Window.GetWindow(list)) != null) window.MouseLeave += (_, _) => Refresh(flyout);
        Arrange(!fresh && InUse()); fresh = false;
        if (Text() == shown) { if (list != null && Window.GetWindow(list) is { } open) Settle(open); return; }
        var focus = Keyboard.FocusedElement is DependencyObject f ? AutomationProperties.GetName(f) : ""; scrolled = list?.VerticalOffset ?? 0; double back = scrolled;
        again = true; flyout.Rebuild(); again = false; if (list == null || Window.GetWindow(list) is not { } w) return;
        w.UpdateLayout(); if (focus != "" && list.Parent is DependencyObject root) Find(root, focus)?.Focus();
        list.ScrollToVerticalOffset(back); w.UpdateLayout(); Settle(w); w.Dispatcher.BeginInvoke(System.Windows.Threading.DispatcherPriority.Loaded, () => Settle(w));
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

    /// For the pictures: the list after a change that came while the pointer was over it.
    public UIElement Held(Action change) { Arrange(false); change(); Arrange(true); again = true; return Content(); }
    public UIElement Content()
    {
        if (!again) { Arrange(false); fresh = true; }
        bool still = held && list != null && folded == !store.State.Others; folded = !store.State.Others; Notice(still);
        shown = Text(); var servers = engine.Servers; var all = new StackPanel(); double tall = still ? list!.ActualHeight : 0;
        if (rows.Count == 0) { var t = Ui.Text(late.Count == 0 ? "No dev server is running. Start one and it shows up here." : "A dev server has just started. It is below.", faint: true); t.Margin = new Thickness(0, 12, 0, 12); all.Children.Add(t); }
        foreach (var r in rows) all.Children.Add(Line(r));
        if (others.Count > 0)
        {
            all.Children.Add(Fold(others.Count));
            if (!folded) foreach (var e in others) all.Children.Add(Other(e));
        }
        foreach (var r in late) all.Children.Add(Line(r));
        list = new ScrollViewer { Content = all, VerticalScrollBarVisibility = ScrollBarVisibility.Auto, Focusable = false, Margin = new Thickness(0, 6, -14, 10), Padding = new Thickness(0, 0, 14, 0) };
        var d = Display.UnderPointer(); list.MaxHeight = Math.Clamp(d.Work.Height / d.Scale - 270, 160, 440); if (tall > 0) list.Height = tall; double back = scrolled; scrolled = 0; list.Loaded += (s, _) => ((ScrollViewer)s).ScrollToVerticalOffset(back);
        var head = Ui.Between(Ui.Text("Portineria", 20, bold: true), Ui.Text(servers.Count == 0 ? "Nobody in" : servers.Count == 1 ? "1 server" : $"{servers.Count} servers", faint: true)); head.Margin = new Thickness(0, 0, 0, 12);
        var number = Ui.Check("Show the number in the icon", store.State.Count, v => store.Update(s => s with { Count = v })); number.Margin = new Thickness(0, 12, 0, 0);
        var foot = Ui.Between(Ui.Check("Open when I sign in", Startup.On, v => Startup.On = v), Ui.Button("Quit", Host.Quit)); foot.Margin = new Thickness(0, 6, 0, 0);
        return Ui.Column(0, head, Ui.Divider(), list, Ui.Divider(), number, foot);
    }
    static TextBlock Short(TextBlock t, string? tip = null) { t.TextWrapping = TextWrapping.NoWrap; t.TextTrimming = TextTrimming.CharacterEllipsis; t.ToolTip = tip; return t; }

    UIElement Line(Row line)
    {
        var e = line.Entry; var p = e.Project!;
        if (line.Gone)
        {
            var gone = Ui.Text("Stopped", 13, faint: true); AutomationProperties.SetName(gone, $"Stopped {p.Name}, port {e.Port}");
            return new Border { Padding = new Thickness(0, 8, 0, 8), Child = Ui.Between(Ui.Column(1, Short(Ui.Text(p.Name, 14, bold: true, faint: true), p.Path), Ui.Text($":{e.Port}", 13, faint: true)), gone) };
        } var under = Ui.Line(6, Ui.Text($":{e.Port}", 13), Short(Ui.Text(About(e), 13, faint: true)));
        if (e.Everywhere) { var w = Ui.Glyph("\uE701", 13); w.SetResourceReference(TextBlock.ForegroundProperty, "TextFillColorSecondaryBrush"); w.ToolTip = "Listens on your network too, not only on this PC"; w.Margin = new Thickness(6, 0, 0, 0); AutomationProperties.SetName(w, "Listens on your network too"); under.Children.Add(w); }
        var left = Ui.Column(1, Short(Ui.Text(p.Name, 14, bold: true), p.Path), under); left.Margin = new Thickness(0, 0, 10, 0);
        UIElement[] right;
        if (engine.Stopping.Contains(e.Id)) { var t = Ui.Text("Stopping…", 13, faint: true); AutomationProperties.SetName(t, $"Stopping {p.Name}"); right = [t]; }
        else
        {
            bool hard = engine.Stubborn.Contains(e.Id); var word = hard ? "Force stop" : "Stop";
            var open = Act("Open", () => Try(e.Address, () => Process.Start(new ProcessStartInfo(e.Address) { UseShellExecute = true })?.Dispose())); AutomationProperties.SetName(open, $"Open {p.Name}, port {e.Port}");
            var stop = Act(word, () => engine.Stop(e)); AutomationProperties.SetName(stop, $"{word} {p.Name}, port {e.Port}");
            stop.ToolTip = hard ? "It ignored Ctrl+C. Unsaved work in it is lost." : "Presses Ctrl+C for it if it has a console of its own. Otherwise Windows ends it at once.";
            if (hard) stop.SetResourceReference(Control.ForegroundProperty, "SystemFillColorCriticalBrush");
            right = [open, stop];
        }
        // Only a click that began when the list was at rest counts, and only for the server that this line shows.
        Button Act(string word, Action a)
        {
            bool? pressed = null; var b = Ui.Button(word, () => { bool ok = pressed ?? Rested; pressed = null; if (ok) a(); });
            b.PreviewMouseLeftButtonDown += (_, _) => pressed = Rested; b.LostMouseCapture += (_, _) => b.Dispatcher.BeginInvoke(() => pressed = null); return b;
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
    public static List<Entry> Sample(bool later = false)
    {
        Entry E(int port, string? project, string? kind, double hours, bool network = false, string program = "node", string? note = null) => new(port, port, Now - hours * 3600, network, program, project == null ? null : new Project(project, @"C:\code\" + project), kind, note);
        List<Entry> all = [E(3000, "bakery-site", "Next.js", 0.4), E(5173, "tide-clock", "Vite", 5, true), E(6006, "lighthouse / design", "Storybook", 74), E(8000, "photo-map", "Django", 0.01),
            E(445, null, null, 90, true, "System", "File sharing"), E(5432, null, null, 90, false, "postgres"), E(8080, null, null, 90, true, "com.docker.backend", "Docker"), E(9000, null, null, 90, false, "wslrelay", "WSL")];
        if (later) { all.RemoveAt(1); all.Insert(0, E(1313, "field-notes", "Astro", 0)); }
        return all;
    }
}
