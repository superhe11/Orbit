using System.Windows.Shapes;
namespace Orbit;

public partial class Editor : Window
{
    readonly SKBitmap source;
    readonly string op;
    readonly List<List<SKPoint>> marks = new();
    readonly TextBox width = new() { Width = 92, Padding = new Thickness(10, 7, 10, 7), Foreground = Brushes.White, Background = Ink("3C3D40"), BorderThickness = new Thickness(0), FontSize = 16, VerticalContentAlignment = VerticalAlignment.Center };
    readonly TextBlock amount = new() { VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(12, 0, 0, 0) };
    readonly List<Button> formats = new();
    readonly List<Button> swatches = new();
    SKColor color = SKColors.White;
    double zoom;
    SKRectI crop;
    public string Ext = "png";
    public int Quality = 92;
    public int TargetWidth;
    internal Editor(SKBitmap image, string mode, long original = long.MaxValue, int initial = 80, JpegFrame? encoded = null)
    {
        InitializeComponent();
        Language = System.Windows.Markup.XmlLanguage.GetLanguage(L.Culture.Name);
        Save.Content = L.SaveCopy;
        CloseButton.ToolTip = L.Close;
        System.Windows.Automation.AutomationProperties.SetName(CloseButton, L.Close);
        source = image; op = mode;
        Heading.Text = Title = mode switch
        {
            "convert" => L.Format,
            "compress" => L.JpegCompression,
            "resize" => L.Resize,
            "crop" => L.Crop,
            "pen" => L.Draw,
            "hide" => L.Redact,
            _ => L.BackgroundColor
        };
        var cursor = Forms.Cursor.Position;
        var area = Forms.Screen.FromPoint(cursor).WorkingArea;
        double dpi = Native.Scale(cursor);
        double screenWidth = area.Width / dpi, screenHeight = area.Height / dpi;
        double maxWidth = Math.Min(1260, screenWidth * .94), maxHeight = Math.Min(1080, screenHeight * .93);
        double aspect = (double)image.Width / image.Height;
        Width = Math.Round(Math.Min(maxWidth, Math.Max(780, (maxHeight - 172) * aspect + 76)));
        Height = Math.Round(Math.Min(maxHeight, Math.Max(660, (Width - 76) / aspect + 172)));
        WindowStartupLocation = WindowStartupLocation.Manual;
        Left = (area.Left + area.Width / 2d) / dpi - Width / 2;
        Top = (area.Top + area.Height / 2d) / dpi - Height / 2;
        Photo.Source = Images.Preview(source);
        PreviewKeyDown += Keys;
        Closed += (_, _) => { closed = true; if (picker != null) picker.IsOpen = false; sketch?.Dispose(); };
        Stage.SizeChanged += (_, _) => Fit();
        switch (op)
        {
            case "convert":
                foreach (string ext in Wheel.Formats.Select(f => f.ToLowerInvariant())) formats.Add(Add(ext == "webp" ? "WebP" : ext.ToUpperInvariant(), () => Select(ext)));
                Select("png"); break;
            case "compress":
                Compression(original, initial, encoded);
                break;
            case "resize":
                width.Text = source.Width.ToString(); TargetWidth = source.Width;
                width.TextChanged += (_, _) =>
                {
                    int.TryParse(width.Text, out TargetWidth);
                    double height = Math.Max(1, Math.Round((double)TargetWidth * source.Height / source.Width));
                    Save.IsEnabled = TargetWidth > 0 && TargetWidth <= 32768 && height <= 32768 && height * TargetWidth <= 64000000;
                    amount.Text = Save.IsEnabled ? $"×  {height} {L.Pixels}" : L.InvalidWidth;
                };
                Tools.Children.Add(new TextBlock { Text = L.Width, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 0, 14, 0) });
                Tools.Children.Add(width); Tools.Children.Add(amount); amount.Text = $"×  {source.Height} {L.Pixels}";
                Loaded += (_, _) => { width.Focus(); width.SelectAll(); };
                break;
            case "crop":
                SetCrop(false);
                Add(L.Square, () => SetCrop(true)); Add(L.Reset, () => SetCrop(false)); Tools.Children.Add(amount);
                break;
            case "hide":
                Add(L.Undo, Undo).ToolTip = "Ctrl+Z"; Save.IsEnabled = false; break;
            case "pen":
            case "bg":
                color = op == "pen" ? SKColor.Parse("FF554F") : SKColors.White;
                foreach (string code in new[] { "FFFFFF", "151517", "FF554F", "FFCE39", "B8F25C", "66BBFF", "C68CFF" })
                {
                    var btn = Add("", () => SetColor(SKColor.Parse(code))); btn.Width = btn.Height = 32; btn.Background = Ink(code); btn.Padding = new Thickness(0); btn.ToolTip = "#" + code; swatches.Add(btn);
                }
                custom = Add(L.Other, OpenPicker);
                if (op == "pen") BuildDrawingTools();
                SetColor(color); break;
        }
        if (op is "crop" or "hide" or "pen") Layer.Cursor = Cursors.Cross;
    }
    internal void SetColor(SKColor c)
    {
        color = c;
        var brush = new SolidColorBrush(Color.FromRgb(c.Red, c.Green, c.Blue));
        foreach (var b in swatches)
        {
            bool chosen = b.Background is SolidColorBrush fill && fill.Color == brush.Color;
            b.Content = chosen ? new System.Windows.Shapes.Path
            {
                Data = Geometry.Parse("M1 6 L5 10 13 1"),
                Stroke = (c.Red * .21 + c.Green * .72 + c.Blue * .07) > 132 ? Brushes.Black : Brushes.White,
                StrokeThickness = 1.7,
                StrokeLineJoin = PenLineJoin.Round
            } : null;
        }
        if (custom != null)
        {
            bool choose = swatches.All(b => b.Content == null);
            custom.Background = choose ? brush : Ink("38393C");
            custom.Foreground = choose && (c.Red * .21 + c.Green * .72 + c.Blue * .07) > 132 ? Brushes.Black : Brushes.White;
        }
        if (op == "bg") Surface.Background = brush;
    }
    void Fit()
    {
        if (op == "compress") { RefreshPreview(); return; }
        zoom = Math.Min(Stage.ActualWidth / source.Width, Stage.ActualHeight / source.Height);
        Surface.Width = source.Width * zoom; Surface.Height = source.Height * zoom; Draw();
    }
    void Select(string ext)
    {
        Ext = ext;
        foreach (var b in formats)
        {
            bool active = string.Equals(b.Content.ToString(), ext, StringComparison.OrdinalIgnoreCase);
            b.Background = Ink(active ? "E2E3E5" : "38393C");
            b.Foreground = Ink(active ? "202124" : "ECECEE");
        }

    }
    Button Add(string text, Action command)
    {
        var b = new Button { Content = text, VerticalAlignment = VerticalAlignment.Center }; b.Click += (_, _) => command(); Tools.Children.Add(b); return b;
    }
    void SetCrop(bool square)
    {
        int w = source.Width, h = source.Height, a = square ? Math.Min(w, h) : w, b = square ? a : h;
        crop = SKRectI.Create((w - a) / 2, (h - b) / 2, a, b); Draw();
    }
    void Undo()
    {
        if (Layer.IsMouseCaptured) return;
        if (sketch != null) { sketch.Undo(); RefreshDrawing(); return; }
        if (marks.Count > 0) marks.RemoveAt(marks.Count - 1);
        Draw();
    }
    SKPoint Locate(MouseEventArgs e)
    {
        var p = e.GetPosition(Layer);
        return new((float)Clamp(p.X / zoom, 0, source.Width), (float)Clamp(p.Y / zoom, 0, source.Height));
    }
    void PenDown(object sender, MouseButtonEventArgs e)
    {
        if (op is not ("pen" or "crop" or "hide")) return;
        if (op == "crop") marks.Clear();
        var p = Locate(e);
        if (sketch != null)
        {
            sketch.Begin(current, color, (float)(size.Value / zoom), p);
            Layer.CaptureMouse(); RefreshDrawing(); return;
        }
        marks.Add(new() { p, p }); Layer.CaptureMouse();
    }
    void PenMove(object sender, MouseEventArgs e)
    {
        if (sketch != null)
        {
            UpdateOutline();
            if (Layer.IsMouseCaptured) { sketch.Extend(Locate(e)); RefreshDrawing(); }
            return;
        }
        if (!Layer.IsMouseCaptured || marks.Count == 0) return;
        var p = Locate(e); var pts = marks[^1];
        if (op == "pen") pts.Add(p); else pts[^1] = p;
        if (op == "crop")
        {
            int x = (int)Math.Min(p.X, pts[0].X), y = (int)Math.Min(p.Y, pts[0].Y);
            int x2 = (int)Math.Max(p.X, pts[0].X), y2 = (int)Math.Max(p.Y, pts[0].Y);
            if (x2 > x && y2 > y) crop = new SKRectI(x, y, x2, y2);
        }
        Draw();
    }
    void PenUp(object sender, MouseButtonEventArgs e) { if (op != "compress") PenMove(sender, e); Layer.ReleaseMouseCapture(); }
    void Draw()
    {
        if (zoom <= 0 || sketch != null) return;
        Layer.Children.Clear();
        if (op == "crop")
        {
            var box = new Rect(crop.Left * zoom, crop.Top * zoom, crop.Width * zoom, crop.Height * zoom);
            var shade = new CombinedGeometry(GeometryCombineMode.Exclude, new RectangleGeometry(new Rect(0, 0, Surface.Width, Surface.Height)), new RectangleGeometry(box));
            Layer.Children.Add(new System.Windows.Shapes.Path { Data = shade, Fill = Ink("99000000") });
            Layer.Children.Add(new System.Windows.Shapes.Path { Data = new RectangleGeometry(box), Stroke = Brushes.White, StrokeThickness = 1.5 });
            amount.Text = $"{crop.Width} × {crop.Height}"; return;
        }
        if (op != "hide") return;
        Save.IsEnabled = marks.Count > 0;
        foreach (var pts in marks)
        {
            var a = pts[0]; var b = pts[^1];
            var rc = new Rect(new Point(a.X * zoom, a.Y * zoom), new Point(b.X * zoom, b.Y * zoom));
            Layer.Children.Add(new System.Windows.Shapes.Path { Data = new RectangleGeometry(rc), Fill = Brushes.Black });
        }
    }
    void StartDrag(object sender, MouseButtonEventArgs e) { if (e.LeftButton == MouseButtonState.Pressed && !DrawingTools.IsMouseOver) DragMove(); }
    void Cancel(object sender, RoutedEventArgs e) => Close();
    void Confirm(object sender, RoutedEventArgs e) => DialogResult = true;
    public byte[] Result()
    {
        if (op == "compress") return compressed ?? throw new InvalidOperationException(L.CompressionFailed);
        if (op == "convert") return Images.Encode(source, Ext, Quality);
        if (sketch != null) { try { using var drawing = sketch.Render(); return Images.Encode(drawing, Ext); } finally { if (closed) sketch.Dispose(); } }
        using var img = op == "resize" ? Images.Resize(source, TargetWidth) : Images.Render(source, op, crop, color, op == "crop" ? new() : marks);
        return Images.Encode(img, Ext);
    }
}
