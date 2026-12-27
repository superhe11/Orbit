using System.Runtime.InteropServices;
using System.Windows.Interop;

namespace Orbit;

internal static class Native
{
    [DllImport("user32.dll")] static extern short GetAsyncKeyState(int key);
    public static bool Down(int key) => GetAsyncKeyState(key) < 0;
    [DllImport("user32.dll")] static extern IntPtr MonitorFromPoint(G.Point pt, int flags);
    [DllImport("shcore.dll")] static extern int GetDpiForMonitor(IntPtr h, int type, out uint x, out uint y);
    public static double Scale(G.Point pt)
    {
        return GetDpiForMonitor(MonitorFromPoint(pt, 2), 0, out uint dpi, out _) == 0 ? dpi / 96d : 1;
    }
    [DllImport("user32.dll")] public static extern bool SetWindowPos(IntPtr hwnd, IntPtr after, int x, int y, int w, int h, uint flags);
    [DllImport("user32.dll")] public static extern bool SetForegroundWindow(IntPtr hwnd);
}

internal sealed class RingWindow : Window
{
    public readonly Wheel Wheel = new();
    readonly bool drag;
    readonly string? selected;
    readonly Action<string?, int, int> done;
    readonly DispatcherTimer watch = new() { Interval = TimeSpan.FromMilliseconds(20) };
    string? incoming;
    int sx, sy, side;
    bool revealing;
    bool closed, entered;
    int released;
    Point Origin => new(Wheel.Half, Wheel.Half);
    Point Local(Point p) => new(p.X - Origin.X, p.Y - Origin.Y);
    public RingWindow(string? file, bool dark, bool dragging, Action<string?, int, int> onDone)
    {
        selected = file; drag = dragging; done = onDone;
        WindowStyle = WindowStyle.None; ResizeMode = ResizeMode.NoResize; AllowsTransparency = true;
        ShowInTaskbar = false; ShowActivated = !drag; Topmost = true; Title = "Orbit";
        Width = Height = 2 * Wheel.Half;
        Background = Ink("01000000"); AllowDrop = true;
        // Keep the drop target stable while the wheel fades in and its hit regions change.
        Content = Wheel; Wheel.Dark = dark; Wheel.IsHitTestVisible = false;
        SetFile(file);
        if (drag) Wheel.Visibility = Visibility.Hidden;
        DragEnter += Over; DragOver += Over;
        DragLeave += (_, _) => { incoming = null; Wheel.Move(default); };
        Drop += (_, e) =>
        {
            Over(this, e);
            var (i, k) = Wheel.Hit(Local(e.GetPosition(Wheel)));
            if (incoming == null || i < 0 || e.Effects != DragDropEffects.Copy) { e.Effects = DragDropEffects.None; End(); return; }
            End(incoming, i, k);
        };
        MouseMove += (_, e) => { if (!drag) Wheel.Move(Local(e.GetPosition(Wheel))); };
        MouseLeftButtonUp += (_, e) =>
        {
            if (drag) return;
            var p = Local(e.GetPosition(Wheel)); var (i, k) = Wheel.Hit(p);
            if (i < 0) { End(); return; }
            End(selected, i, k);
        };
        MouseRightButtonUp += (_, _) => End();
        Deactivated += (_, _) => { if (!drag) End(); };
        PreviewKeyDown += (_, e) => { if (e.Key == Key.Escape) End(); };
        watch.Tick += (_, _) =>
        {
            if (Native.Down(27)) { End(); return; }
            if (drag)
            {
                if (!Native.Down(1))
                {
                    if (++released > 4) End();
                }
                else if (!entered && !Native.Down(0xA4) && !IsMouseOver) End();
            }
            else if (Native.Down(1) && !IsMouseOver && incoming == null) End();
        };
        Closed += (_, _) => { watch.Stop(); Wheel.Behind = null; };
    }
    void SetFile(string? path)
    {
        Wheel.Caption = path == null ? L.Photo : Images.SizeOf(path);
        Wheel.Format = path == null ? "" : System.IO.Path.GetExtension(path).TrimStart('.').ToUpperInvariant();
    }
    string? ReadFile(IDataObject data)
    {
        try
        {
            if (data.GetDataPresent(DataFormats.FileDrop) && data.GetData(DataFormats.FileDrop) is string[] files && files.Length == 1 && Images.Accept(files[0]))
                return files[0];
        }
        catch { }
        return null;
    }
    void Over(object sender, DragEventArgs e)
    {
        if (!entered || incoming == null)
        {
            incoming = ReadFile(e.Data); entered = true; SetFile(incoming);
            if (drag && incoming != null && !revealing) Reveal();
        }
        var p = Local(e.GetPosition(Wheel));
        Wheel.Move(p);
        e.Handled = true;
        e.Effects = incoming != null && (e.AllowedEffects & DragDropEffects.Copy) != 0 ? DragDropEffects.Copy : DragDropEffects.None;
    }
    public void Open(G.Point at)
    {
        var rect = Forms.Screen.FromPoint(at).WorkingArea;
        double scale = Native.Scale(at);
        double zoom = Math.Min(Wheel.Magnification, Math.Min(rect.Width, rect.Height) / (524d * scale));
        Width = Height = 2 * Wheel.Half * zoom;
        Wheel.LayoutTransform = new ScaleTransform(zoom, zoom);
        int half = (int)Math.Round(Wheel.Half * scale * zoom);
        int margin = (int)Math.Round(261 * scale * zoom);
        int x = (int)Clamp(at.X, rect.Left + margin, rect.Right - margin) - half;
        int y = (int)Clamp(at.Y, rect.Top + margin, rect.Bottom - margin) - half;
        var handle = new WindowInteropHelper(this).EnsureHandle();
        Native.SetWindowPos(handle, new IntPtr(-1), x, y, half * 2, half * 2, 0x10);
        sx = x; sy = y; side = half * 2;
        Wheel.Begin();
        if (!drag) Reveal();
        Show();
        Native.SetWindowPos(handle, new IntPtr(-1), x, y, half * 2, half * 2, 0x10);
        if (!drag) { Native.SetForegroundWindow(handle); Activate(); Focus(); }
        watch.Start();
    }
    async void Reveal()
    {
        revealing = true;
        if (!Wheel.Dark)
        {
            // Wait for Explorer to retire its drag thumbnail after the OLE target changes.
            if (drag) await Task.Delay(45);
            if (closed) return;
            try { (Wheel.Behind, Wheel.Bright) = Backdrop(sx, sy, side); }
            catch { Wheel.Dark = true; }
        }
        Wheel.Visibility = Visibility.Visible;
    }
    // A small transient desktop sample for the frosted material. Never persisted.
    public static (BitmapSource, bool) Backdrop(int x, int y, int length)
    {
        using var sample = new G.Bitmap(length, length, G.Imaging.PixelFormat.Format32bppRgb);
        using (var g = G.Graphics.FromImage(sample)) g.CopyFromScreen(x, y, 0, 0, sample.Size);
        return Frost(sample);
    }
    public static (BitmapSource, bool) Frost(G.Bitmap sample)
    {
        const int n = 144;
        using var small = new G.Bitmap(n, n, G.Imaging.PixelFormat.Format32bppRgb);
        using (var g = G.Graphics.FromImage(small))
        {
            g.InterpolationMode = G.Drawing2D.InterpolationMode.HighQualityBicubic;
            g.DrawImage(sample, 0, 0, n, n);
        }
        var bits = small.LockBits(new G.Rectangle(0, 0, n, n), G.Imaging.ImageLockMode.ReadOnly, small.PixelFormat);
        byte[] raw = new byte[bits.Stride * n]; Marshal.Copy(bits.Scan0, raw, 0, raw.Length); small.UnlockBits(bits);
        double total = 0; int count = 0;
        for (int i = 0; i < raw.Length; i += 4)
        {
            double lum = raw[i] * .0722 + raw[i + 1] * .7152 + raw[i + 2] * .2126;
            if (Math.Abs(i / 4 % n - n / 2) < 34 && Math.Abs(i / (4 * n) - n / 2) < 34) { total += lum; count++; }
            for (int j = 0; j < 3; j++) raw[i + j] = (byte)Clamp(lum + 1.6 * (raw[i + j] - lum), 0, 255);
        }
        var result = BitmapSource.Create(n, n, 96, 96, PixelFormats.Bgr32, null, raw, n * 4); result.Freeze();
        return (result, total / count > 161);
    }
    public void End(string? file = null, int i = -1, int k = -1)
    {
        if (closed) return;
        closed = true; watch.Stop(); Hide();
        Dispatcher.BeginInvoke(DispatcherPriority.Background, new Action(() => { Close(); done(file, i, k); }));
    }
}
