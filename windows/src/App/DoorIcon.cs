using System;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using Kit;
using Microsoft.Win32;
using Drawing = System.Drawing;
using Forms = System.Windows.Forms;

namespace Portineria;

/// The icon next to the clock: a door, open when a server is running, and how many there are. Like Kit.Tray, which can only draw symbols
/// from a font. Windows has no door among them, and no room for a number next to an icon.
sealed class DoorIcon : IDisposable
{
    readonly Forms.NotifyIcon icon = new();
    readonly System.Windows.Threading.Dispatcher dispatcher = System.Windows.Threading.Dispatcher.CurrentDispatcher;
    IntPtr handle; int servers; bool count;

    public DoorIcon(bool count, Action click)
    {
        this.count = count; Draw(); icon.Visible = true; icon.MouseUp += (_, e) => { if (e.Button is Forms.MouseButtons.Left or Forms.MouseButtons.Right) click(); };
        SystemEvents.UserPreferenceChanged += Look; Application.Current.Exit += (_, _) => Dispose();
    }
    void Look(object s, UserPreferenceChangedEventArgs e) => dispatcher.BeginInvoke(Draw);
    public void Set(int servers, bool count) { if (servers == this.servers && count == this.count) return; this.servers = servers; this.count = count; Draw(); }

    void Draw()
    {
        int size = Math.Max(16, Forms.SystemInformation.SmallIconSize.Width) * 2; var visual = new DrawingVisual();
        using (var c = visual.RenderOpen())
        {
            c.PushTransform(new ScaleTransform(size / 32.0, size / 32.0));
            var ink = new SolidColorBrush(Theme.DarkTaskbar ? Colors.White : Color.FromRgb(20, 20, 20)); bool number = count && servers > 0;
            Door(c, ink, number ? 0 : 6, number ? 13 : 20, servers > 0); if (number) Number(c, ink, servers > 99 ? "99" : $"{servers}");
        }
        var png = new RenderTargetBitmap(size, size, 96, 96, PixelFormats.Pbgra32); png.Render(visual);
        using var s = new System.IO.MemoryStream(); var e = new PngBitmapEncoder(); e.Frames.Add(BitmapFrame.Create(png)); e.Save(s); s.Position = 0;
        if (Host.CustomData is { } d) System.IO.File.WriteAllBytes(System.IO.Path.Combine(d, "tray.png"), s.ToArray()); // for the tests
        using var b = new Drawing.Bitmap(s); var old = handle; handle = b.GetHicon();
        icon.Icon = Drawing.Icon.FromHandle(handle); icon.Text = servers == 0 ? "Portineria, nobody in" : servers == 1 ? "Portineria, 1 server" : $"Portineria, {servers} servers"; if (old != IntPtr.Zero) Native.DestroyIcon(old);
    }
    /// In a square of 32: the frame, and in it the door, closed with a knob or swung open.
    static void Door(DrawingContext c, Brush ink, double x, double w, bool open)
    {
        c.DrawRectangle(null, new Pen(ink, 2.4) { LineJoin = PenLineJoin.Round }, new Rect(x + 1.2, 2.2, w - 2.4, 26.6));
        if (!open) { c.DrawEllipse(ink, null, new Point(x + w - 6, 16.5), 1.9, 1.9); return; }
        var leaf = new StreamGeometry();
        using (var g = leaf.Open()) { g.BeginFigure(new Point(x + 1, 2.2), true, true); g.PolyLineTo([new Point(x + w * 0.62, 7), new Point(x + w * 0.62, 32), new Point(x + 1, 28.8)], true, true); }
        c.DrawGeometry(ink, null, leaf);
    }
    static void Number(DrawingContext c, Brush ink, string n)
    {
        var shape = new FormattedText(n, System.Globalization.CultureInfo.InvariantCulture, FlowDirection.LeftToRight, new Typeface(Ui.Font, FontStyles.Normal, FontWeights.Bold, FontStretches.Normal), 100, ink, 1).BuildGeometry(default);
        var r = shape.Bounds; double k = Math.Min(15.5 / r.Width, 22 / r.Height);
        c.PushTransform(new MatrixTransform(k, 0, 0, k, 24 - k * (r.X + r.Width / 2), 16 - k * (r.Y + r.Height / 2))); c.DrawGeometry(ink, null, shape); c.Pop();
    }
    public void Dispose() { SystemEvents.UserPreferenceChanged -= Look; icon.Visible = false; icon.Dispose(); if (handle != IntPtr.Zero) Native.DestroyIcon(handle); handle = IntPtr.Zero; }
}
