using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Globalization;
namespace Orbit;

internal static class ColorsUI
{
    public static Color Hex(string hex) => (Color)ColorConverter.ConvertFromString("#" + hex);
    public static SolidColorBrush Ink(string hex) => new(Hex(hex));
    public static LinearGradientBrush Grad(string a, string b) => new(Hex(a), Hex(b), 90);
    public static double Clamp(double x, double lo, double hi) => Math.Clamp(x, lo, Math.Max(lo, hi));
}

// The drawing and hit tests share one local coordinate system in DIPs.
internal sealed class Wheel : FrameworkElement
{
    public const int Half = 280;
    public const double Magnification = 1.25;
    public static readonly string[] Formats = { "PNG", "JPG", "WebP", "SVG" };
    internal string[] Titles = ImageTitles();
    internal string[][] choices = ImageChoices();
    static string[] ImageTitles() => new[] { L.Format, L.Compress, L.Background, L.Crop, L.Draw, L.FileLabel, L.Hide, L.More };
    static string[][] ImageChoices() => new[] {
        Formats,QuickCompression.Reductions.Select(p=>$"−{p}%").Append(L.Custom).ToArray(),new[]{L.White,L.Black,L.Color,L.Remove},
        Array.Empty<string>(),Array.Empty<string>(),new[]{L.PathLabel,L.Copy,L.Folder,"ZIP"},Array.Empty<string>(),new[]{L.Resize,"↻ 90°",L.Flip}
    };
    // Lucide icons, adapted for WPF geometry. See Lucide-LICENSE.txt.
    static readonly string[] glyphs ={
        "M8,3 L4,7 8,11 M4,7 H20 M16,21 L20,17 16,13 M20,17 H4",
        "M22,12 A10,10 0 1 1 2,12 A10,10 0 1 1 22,12 Z M12,8 V16 M8,12 L12,16 16,12",
        "M18,21 A6,6 0 0 0 6,21 M16,11 A4,4 0 1 1 8,11 A4,4 0 1 1 16,11 M5,3 H19 Q21,3 21,5 V19 Q21,21 19,21 H5 Q3,21 3,19 V5 Q3,3 5,3 Z",
        "M6,2 V16 Q6,18 8,18 H22 M18,22 V8 Q18,6 16,6 H2",
        "M18,13 L17.35,8.26 Q17,5.9 14.6,5 L5.4,2.1 Q4.25,1.8 3.4,2.6 L2.6,3.4 Q1.8,4.2 2.1,5.4 L5,14.6 Q5.9,17 8.26,17.35 L13,18 M18,12.9 Q19.5,11.5 20.5,12.9 L22,14.4 Q22.5,15 21.6,16 L16,21.6 Q15,22.5 14,21.6 L12.4,20 Q11.7,19 12.6,18.3 Z M3,3 L9.59,9.59 M13,11 A2,2 0 1 1 9,11 A2,2 0 1 1 13,11",
        "M5,3 H19 Q21,3 21,5 V19 Q21,21 19,21 H5 Q3,21 3,19 V5 Q3,3 5,3 Z M11,9 A2,2 0 1 1 7,9 A2,2 0 1 1 11,9 M21,15 L18,12 Q16.5,10.5 15,12 L6,21",
        "M18,11 V6 A2,2 0 0 0 14,6 M14,10 V4 A2,2 0 0 0 10,4 V6 M10,10.5 V6 A2,2 0 0 0 6,6 V14 M18,8 A2,2 0 1 1 22,8 V14 A8,8 0 0 1 14,22 H12 Q8,22 6,19.65 L2.4,16 A2,2 0 0 1 5.2,13.2 L7,15",
        "M22,12 A10,10 0 1 1 2,12 A10,10 0 1 1 22,12 Z M7,12 h0.01 M12,12 h0.01 M17,12 h0.01"
    };
    static readonly Geometry[] imageIcons = glyphs.Select(x => Geometry.Parse(x)).ToArray();
    static readonly Geometry[] fileIcons = {
        imageIcons[0],
        Geometry.Parse("M3 4H21V8H3Z M5 8V20H19V8 M10 12H14"),
        Geometry.Parse("M9 5H6Q4 5 4 7V20Q4 22 6 22H18Q20 22 20 20V7Q20 5 18 5H15 M9 3H15V7H9Z"),
        Geometry.Parse("M9 9H21V21H9Z M15 6V3H3V15H6"),
        Geometry.Parse("M2 6Q2 4 4 4H9L12 7H20Q22 7 22 9V18Q22 20 20 20H4Q2 20 2 18Z"),
        Geometry.Parse("M10 14L14 10 M8 11L5 14A4 4 0 0 0 11 20L14 17 M10 7L13 4A4 4 0 0 1 19 10L16 13"),
        Geometry.Parse("M2 17C7 15 13 3 10 3C6 3 2 19 8 16L13 11L12 16Q12 18 16 15L18 13Q18 17 22 15 M3 21H21")
    };
    Geometry[] icons = imageIcons;
    double Step => 360d / icons.Length;
    Geometry sector = Slice(45, 146);
    Geometry highlight = Slice(45, 149);
    static Geometry Slice(double angle, double radius)
    {
        var g = new StreamGeometry();
        using (var context = g.Open())
        {
            context.BeginFigure(Polar(0, radius), true, true);
            context.ArcTo(Polar(angle, radius), new Size(radius, radius), 0, false, SweepDirection.Clockwise, false, false);
            context.LineTo(Polar(angle, 48), false, false);
            context.ArcTo(Polar(0, 48), new Size(48, 48), 0, false, SweepDirection.Counterclockwise, false, false);
        }
        g.Freeze();
        return g;
    }
    internal void Configure(string? file)
    {
        Format = file == null ? "" : Path.GetExtension(file).TrimStart('.').ToUpperInvariant();
        Caption = file == null ? L.FileLabel : Images.SizeOf(file);
        if (file != null && !Images.Accept(file))
        {
            var actions = FileTools.Actions(file);
            Titles = actions.Select(FileTools.Title).ToArray();
            choices = actions.Select(a => a == FileAction.Convert ? FileTools.Targets(file) : Array.Empty<string>()).ToArray();
            icons = actions.Select(a => fileIcons[(int)a]).ToArray();
        }
        else if (icons != imageIcons)
        {
            Titles = ImageTitles();
            choices = ImageChoices();
            icons = imageIcons;
        }
        sector = Slice(Step, 146);
        highlight = Slice(Step, 149);
        Begin();
    }
    readonly Stopwatch time = Stopwatch.StartNew();
    readonly double[] light = new double[8];
    readonly DispatcherTimer timer = new() { Interval = TimeSpan.FromMilliseconds(15) };
    long last, showChoices;
    public int Index { get; private set; } = -1;
    public int Option { get; private set; } = -1;
    public string Caption = L.Photo;
    public string Format = "";
    public bool Dark;
    public ImageSource? Behind;
    public bool Bright = true;
    public Wheel()
    {
        Width = Height = Half * 2;
        timer.Tick += (_, _) =>
        {
            long now = time.ElapsedMilliseconds;
            double dt = (now - last) / 85d; last = now;
            bool pending = now < 155 || now - showChoices < 125;
            for (int i = 0; i < icons.Length; i++)
            {
                double target = Index == i ? 1 : 0;
                light[i] += Clamp(target - light[i], -dt, dt);
                if (light[i] != target) pending = true;
            }
            InvalidateVisual();
            if (!pending) timer.Stop();
        };
        Unloaded += (_, _) => timer.Stop();
    }
    public void Begin()
    {
        Index = Option = -1; Array.Clear(light);
        last = showChoices = 0; time.Restart(); timer.Start(); InvalidateVisual();
    }
    public static Point Polar(double angle, double r) => new(Math.Sin(angle * Math.PI / 180) * r, -Math.Cos(angle * Math.PI / 180) * r);
    public Point Bubble(int k)
    {
        int count = choices[Index].Length;
        double spacing = count == 4 ? 20 : 29.5;
        return Polar((Index + .5) * Step + (k - (count - 1) / 2d) * spacing, 225);
    }
    public void Move(Point p)
    {
        int idx = Index, sub = -1;
        double r = Math.Sqrt(p.X * p.X + p.Y * p.Y);
        if (r < 45 || r > 270) idx = -1;
        else if (r <= 152)
        {
            double angle = (Math.Atan2(p.X, -p.Y) * 180 / Math.PI + 360) % 360;
            idx = (int)(angle / Step) % icons.Length;
        }
        else if (idx >= 0)
        {
            for (int k = 0; k < choices[idx].Length; k++) if ((p - Bubble(k)).Length < 37) sub = k;
            if (choices[idx].Length == 0 && r > 170) idx = -1;
        }
        if (idx == Index && sub == Option) return;
        long now = time.ElapsedMilliseconds;
        if (!timer.IsEnabled) last = now;
        if (idx != Index) showChoices = now;
        Index = idx; Option = sub; timer.Start(); InvalidateVisual();
    }
    public (int, int) Hit(Point p)
    {
        Move(p);
        return (Option >= 0 || ((Vector)p).Length <= 154) ? (Index, Option) : (-1, -1);
    }
    public void FinishAnimation()
    {
        timer.Stop(); time.Stop(); last = 1000; showChoices = 0;
        for (int i = 0; i < icons.Length; i++) light[i] = Index == i ? 1 : 0;
        InvalidateVisual();
    }
    void Text(DrawingContext d, string s, double x, double y, double size, Brush ink, double width)
    {
        FormattedText Make(double f) => new(s, L.Culture, FlowDirection.LeftToRight,
            new Typeface(new FontFamily("Segoe UI"), FontStyles.Normal, FontWeights.SemiBold, FontStretches.Normal), f, ink, VisualTreeHelper.GetDpi(this).PixelsPerDip);
        var t = Make(size);
        if (t.Width > width) t = Make(Math.Max(9, size * width / t.Width));
        d.DrawText(t, new Point(x - t.Width / 2, y - t.Height / 2 - 0.65));
    }
    void Glass(DrawingContext d, Point center, double r, bool active = false)
    {
        bool hub = r == 40, main = r == 150;
        double pad = main ? 56 : hub ? 12 : 19;
        var shadow = new RadialGradientBrush();
        shadow.GradientStops.Add(new(Hex(main ? "21000000" : "19000000"), r / (r + pad) * .90));
        shadow.GradientStops.Add(new(Hex(main ? "10000000" : "0C000000"), (r + pad * .38) / (r + pad)));
        shadow.GradientStops.Add(new(Hex("00000000"), 1));
        if (!hub) d.DrawEllipse(shadow, null, new Point(center.X, center.Y + (main ? 11 : 6)), r + pad, r + pad);
        if (!hub && Behind != null)
        {
            d.PushClip(new EllipseGeometry(center, r, r));
            d.DrawImage(Behind, new Rect(-Half, -Half, 2 * Half, 2 * Half)); d.Pop();
        }
        string tint = (active ? "BF96989C" : hub ? "3D0F1217" : "330F1217");
        d.DrawEllipse(Ink(tint), null, center, r, r);
        if (!hub)
        {
            var gloss = new RadialGradientBrush(Hex("49FFFFFF"), Hex("00FFFFFF"))
            {
                Center = new Point(.5, 0),
                GradientOrigin = new Point(.5, 0),
                RadiusX = .61,
                RadiusY = .39
            };
            d.DrawEllipse(gloss, null, center, r, r);
        }
        d.DrawEllipse(null, new Pen(Grad(active ? "FFFFFFFF" : "C0FFFFFF", active ? "DEFFFFFF" : "68FFFFFF"), active ? 1.7 : 1), center, r - .5, r - .5);
    }
    static readonly SolidColorBrush Graphite = Ink("27282B"), Chalk = Ink("F4F4F5"), Faint = Ink("ACADB1");
    static readonly Pen Divider = new(Ink("46474A"), .9);
    static void Matte(DrawingContext d, Point center, double radius, bool selected = false)
    {
        double pad = radius > 50 ? 21 : 10;
        var shade = new RadialGradientBrush();
        shade.GradientStops.Add(new(Hex("23000000"), radius / (radius + pad) * .96));
        shade.GradientStops.Add(new(Hex("0A000000"), (radius + .48 * pad) / (radius + pad)));
        shade.GradientStops.Add(new(Hex("00000000"), 1));
        d.DrawEllipse(shade, null, new Point(center.X, center.Y + pad * .26), radius + pad, radius + pad);
        d.DrawEllipse(selected ? Chalk : Graphite, null, center, radius, radius);
    }
    protected override void OnRender(DrawingContext d)
    {
        long now = time.IsRunning ? time.ElapsedMilliseconds : last;
        d.PushTransform(new TranslateTransform(Half, Half));
        d.PushOpacity(Clamp(now / 100d, 0, 1));
        if (Dark) Matte(d, default, 149); else Glass(d, default, 150);
        var normal = Dark ? Ink("DCDDE0") : Ink(Bright ? "D6000000" : "F3FFFFFF");
        for (int i = 0; i < icons.Length; i++)
        {
            d.PushTransform(new RotateTransform(i * Step));
            if (!Dark) d.DrawGeometry(Ink("330F1217"), new Pen(Ink("80FFFFFF"), 1), sector);
            if (light[i] > 0)
            {
                d.PushOpacity(light[i]);
                if (Dark) d.DrawGeometry(Ink("45464A"), null, highlight);
                else d.DrawGeometry(Grad("38FFFFFF", "58FFFFFF"), new Pen(Grad("C0FFFFFF", "60FFFFFF"), 1.8), sector);
                d.Pop();
            }
            d.Pop();
            Point pos = Polar((i + .5) * Step, 97);
            d.PushTransform(new TranslateTransform(pos.X - 12, pos.Y - 12));
            var pen = new Pen(new SolidColorBrush(normal.Color * (float)(1 - light[i]) + Colors.White * (float)light[i]), Dark ? 1.55 : 1.75)
            {
                LineJoin = PenLineJoin.Round,
                StartLineCap = PenLineCap.Round,
                EndLineCap = PenLineCap.Round
            };
            d.DrawGeometry(null, pen, icons[i]); d.Pop();
        }
        if (Dark)
        {
            for (int i = 0; i < icons.Length; i++) d.DrawLine(Divider, Polar(Step * i, 53), Polar(Step * i, 140));
            d.DrawEllipse(Ink("1C1D1F"), null, default, 48, 48);
        }
        else Glass(d, default, 40);
        var central = Dark || !Bright ? Chalk : Ink("EB000000");
        string label = Index < 0 ? Caption : icons == imageIcons && Index == 2 && Option == 3 ? L.RemoveBackground : Titles[Index];
        if (Dark && Index < 0 && Format.Length > 0)
        {
            Text(d, Format, 0, -10, 11, Faint, 68);
            Text(d, label, 0, 8, 15, central, 78);
        }
        else if (!L.Russian && Index == 2 && Option == 3)
        {
            Text(d, L.Remove, 0, -8, 12, central, 65);
            Text(d, L.Background.ToLowerInvariant(), 0, 8, 11, central, Dark ? 78 : 69);
        }
        else Text(d, label, 0, 0, Dark ? 14 : 13.5, central, Dark ? 81 : 69);
        if (Index >= 0)
        {
            for (int k = 0; k < choices[Index].Length; k++)
            {
                var p = Bubble(k);
                bool hit = Option == k;
                double t = Clamp((now - showChoices) / 100d, 0, 1);
                d.PushOpacity(t);
                if (Dark) Matte(d, p, 30, hit); else Glass(d, p, 30, hit);
                Text(d, choices[Index][k], p.X, p.Y, 13.5, hit ? (Dark ? Graphite : Brushes.White) : normal, 52);
                d.Pop();
            }
        }
        d.Pop(); d.Pop();
    }
}
