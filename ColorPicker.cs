using System.Windows.Shapes;
using System.Globalization;
namespace Orbit;

// RGB and hex fields, hue/saturation wheel and value strip share a single colour.
internal sealed class ColorPicker : Border
{
    const int D = 248;
    readonly Ellipse thumb = new()
    {
        Width = 16,
        Height = 16,
        Stroke = Brushes.White,
        StrokeThickness = 2,
        IsHitTestVisible = false,
        Effect = new System.Windows.Media.Effects.DropShadowEffect { BlurRadius = 3, ShadowDepth = 1, Opacity = .9 }
    };
    readonly Canvas disk = new() { Width = D, Height = D, Cursor = Cursors.Cross };
    readonly Canvas value = new() { Width = D, Height = 20, Cursor = Cursors.Hand };
    readonly Border tick = new()
    {
        Width = 6,
        Height = 22,
        BorderBrush = Brushes.White,
        BorderThickness = new Thickness(2),
        CornerRadius = new CornerRadius(2),
        IsHitTestVisible = false,
        Effect = new System.Windows.Media.Effects.DropShadowEffect { BlurRadius = 2, ShadowDepth = 0 }
    };
    internal readonly TextBox[] fields = new TextBox[4];
    readonly Action<SKColor> changed;
    float hue, saturation, brightness;
    bool updating;
    static readonly BitmapSource Spectrum = MakeDisk();
    public ColorPicker(SKColor initial, Action<SKColor> select)
    {
        changed = select;
        Background = Ink("313235"); BorderBrush = Ink("515255"); BorderThickness = new Thickness(1);
        Padding = new Thickness(16); CornerRadius = new CornerRadius(10);
        var col = new StackPanel { Width = D }; Child = col;
        disk.Background = new ImageBrush(Spectrum);
        disk.Children.Add(thumb); col.Children.Add(disk);
        value.Margin = new Thickness(0, 14, 0, 14); value.Children.Add(tick); col.Children.Add(value);
        Connect(disk, Pick); Connect(value, p => { brightness = (float)Clamp(p.X / D * 100, 0, 100); Update(); });
        var row = new StackPanel { Orientation = Orientation.Horizontal }; col.Children.Add(row);
        int i = 0;
        foreach (var label in new[] { "R", "G", "B", "HEX" })
        {
            int index = i;
            var pair = new StackPanel { Width = i == 3 ? 87 : 47, Margin = new Thickness(0, 0, i == 3 ? 0 : 6, 0) };
            pair.Children.Add(new TextBlock { Text = label, FontSize = 12, Foreground = Ink("D8D9DD"), Margin = new Thickness(0, 0, 0, 4) });
            var input = new TextBox
            {
                MaxLength = i == 3 ? 7 : 3,
                FontSize = 14,
                Height = 31,
                Foreground = Brushes.White,
                Background = Ink("212225"),
                CaretBrush = Brushes.White,
                BorderThickness = new Thickness(),
                TextAlignment = TextAlignment.Center,
                VerticalContentAlignment = VerticalAlignment.Center
            };
            input.TextChanged += (_, _) => Read(index);
            input.LostKeyboardFocus += (_, _) => Sync();
            input.PreviewKeyDown += (_, e) => { if (e.Key == Key.Enter) { Sync(); e.Handled = true; } };
            input.GotKeyboardFocus += (_, _) => input.SelectAll();
            System.Windows.Automation.AutomationProperties.SetName(input, label);
            fields[i++] = input; pair.Children.Add(input); row.Children.Add(pair);
        }
        LoadColor(initial, false);
    }
    static BitmapSource MakeDisk()
    {
        const int n = D * 2;
        var pixels = new byte[n * n * 4];
        for (int y = 0; y < n; y++) for (int x = 0; x < n; x++)
        {
            double dx = x + .5 - n / 2, dy = y + .5 - n / 2;
            var r = Math.Sqrt(dx * dx + dy * dy);
            if (r > n / 2) continue;
            var c = SKColor.FromHsv(Angle(dx, dy), (float)(r * 200 / n), 100);
            int k = (y * n + x) * 4;
            pixels[k] = c.Blue; pixels[k + 1] = c.Green; pixels[k + 2] = c.Red; pixels[k + 3] = (byte)(255 * Clamp(n / 2 - r, 0, 1));
        }
        var image = BitmapSource.Create(n, n, 192, 192, PixelFormats.Bgra32, null, pixels, n * 4); image.Freeze(); return image;
    }
    static float Angle(double x, double y) => (float)((Math.Atan2(-y, x) * 180 / Math.PI + 360) % 360);
    static void Connect(Canvas control, Action<Point> select)
    {
        control.MouseLeftButtonDown += (_, e) => { control.CaptureMouse(); select(e.GetPosition(control)); e.Handled = true; };
        control.MouseMove += (_, e) => { if (control.IsMouseCaptured) select(e.GetPosition(control)); };
        control.MouseLeftButtonUp += (_, _) => control.ReleaseMouseCapture();
    }
    internal void Pick(Point point)
    {
        var v = point - new Point(D / 2, D / 2);
        hue = Angle(v.X, v.Y); saturation = (float)Math.Min(100, v.Length * 200 / D);
        if (brightness == 0) brightness = 100;
        Update();
    }
    internal void LoadColor(SKColor color, bool notify = true, int skip = -1)
    {
        color.ToHsv(out float h, out float s, out float b);
        if (s > 0) hue = h;
        saturation = s; brightness = b;
        Update(notify, skip, color);
    }
    internal void Read(int i)
    {
        if (updating) return;
        if (i == 3)
        {
            var s = fields[3].Text.Trim().TrimStart('#');
            if (s.Length == 6 && uint.TryParse(s, NumberStyles.HexNumber, CultureInfo.InvariantCulture, out uint rgb))
                LoadColor(new SKColor((byte)(rgb >> 16), (byte)(rgb >> 8), (byte)rgb), true, i);
        }
        else if (byte.TryParse(fields[0].Text, out byte r) && byte.TryParse(fields[1].Text, out byte g) && byte.TryParse(fields[2].Text, out byte b))
            LoadColor(new SKColor(r, g, b), true, i);
    }
    internal SKColor Current { get; private set; }
    void Sync(int skip = -1)
    {
        updating = true;
        var c = Current;
        string[] data = { c.Red.ToString(), c.Green.ToString(), c.Blue.ToString(), $"#{c.Red:X2}{c.Green:X2}{c.Blue:X2}" };
        for (int i = 0; i < 4; i++) if (i != skip) fields[i].Text = data[i];
        updating = false;
    }
    static Color RGB(SKColor c) => Color.FromRgb(c.Red, c.Green, c.Blue);
    void Update(bool notify = true, int skip = -1, SKColor? precise = null)
    {
        Current = precise ?? SKColor.FromHsv(hue, saturation, brightness);
        double r = saturation * D / 200, a = hue * Math.PI / 180;
        Canvas.SetLeft(thumb, D / 2 + r * Math.Cos(a) - 8); Canvas.SetTop(thumb, D / 2 - r * Math.Sin(a) - 8);
        thumb.Fill = new SolidColorBrush(RGB(Current));
        Canvas.SetTop(tick, -1); Canvas.SetLeft(tick, brightness * (D - 6) / 100);
        value.Background = new LinearGradientBrush(Colors.Black, RGB(SKColor.FromHsv(hue, saturation, 100)), 0);
        Sync(skip); if (notify) changed(Current);
    }
}
