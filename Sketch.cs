namespace Orbit;

internal enum Tool { Pen, Marker, Line, Arrow, Box, Oval, Blur, Eraser }

internal sealed class Stroke(Tool tool, SKColor color, float width, SKPoint start)
{
    internal readonly Tool Tool = tool;
    internal readonly SKColor Color = color;
    internal readonly float Width = width;
    internal readonly List<SKPoint> Points = new() { start, start };
    public void Add(SKPoint point)
    {
        if (Tool is Tool.Box or Tool.Oval or Tool.Line or Tool.Arrow) Points[^1] = point;
        else if (point != Points[^1]) Points.Add(point);
    }
}

internal sealed class Sketch(SKBitmap original) : IDisposable
{
    readonly List<Stroke> history = new();
    int count;
    Stroke? active;
    SKBitmap? blurred, preview, committed, frame;
    WriteableBitmap? screen;
    public bool CanUndo => count > 0 || active != null;
    public bool CanRedo => count < history.Count && active == null;
    public void Begin(Tool tool, SKColor color, float width, SKPoint point) => active = new Stroke(tool, color, width, point);
    public void Extend(SKPoint point) => active?.Add(point);
    public void Commit()
    {
        if (active == null) return;
        history.RemoveRange(count, history.Count - count);
        history.Add(active); count++;
        if (committed != null) Paint(committed, active, preview!);
        active = null;
    }
    public void Undo() { active = null; if (count > 0) count--; Rebuild(); }
    public void Redo() { if (CanRedo) count++; Rebuild(); }
    void Rebuild()
    {
        if (committed == null) return;
        Reset(committed, preview!);
        for (int i = 0; i < count; i++) Paint(committed, history[i], preview!);
    }
    static void Reset(SKBitmap dst, SKBitmap src)
    {
        using var c = new SKCanvas(dst);
        c.Clear(SKColors.Transparent); c.DrawBitmap(src, 0, 0);
    }
    public BitmapSource Display()
    {
        if (preview == null)
        {
            double ratio = Math.Min(1, 1400d / Math.Max(original.Width, original.Height));
            var info = new SKImageInfo(Math.Max(1, (int)Math.Round(original.Width * ratio)), Math.Max(1, (int)Math.Round(original.Height * ratio)), SKColorType.Bgra8888, SKAlphaType.Premul);
            preview = original.Resize(info, new SKSamplingOptions(SKFilterMode.Linear));
            committed = new SKBitmap(info); frame = new SKBitmap(info);
            screen = new WriteableBitmap(info.Width, info.Height, 96, 96, PixelFormats.Pbgra32, null);
            Rebuild();
        }
        var image = committed!;
        if (active != null)
        {
            image = frame!;
            Reset(image, committed!); Paint(image, active, preview);
        }
        screen!.WritePixels(new Int32Rect(0, 0, image.Width, image.Height), image.GetPixels(), image.ByteCount, image.RowBytes);
        return screen;
    }
    public SKBitmap Render()
    {
        var result = original.Copy();
        for (int i = 0; i < count; i++) Paint(result, history[i], original);
        return result;
    }
    SKBitmap Blur()
    {
        if (blurred != null) return blurred;
        double scale = Math.Min(1, 720d / Math.Max(original.Width, original.Height));
        int w = Math.Max(1, (int)Math.Round(original.Width * scale)), h = Math.Max(1, (int)Math.Round(original.Height * scale));
        using var small = original.Resize(new SKImageInfo(w, h), new SKSamplingOptions(SKFilterMode.Linear));
        var b = new SKBitmap(w, h);
        using var c = new SKCanvas(b); c.Clear(SKColors.Transparent);
        float radius = Math.Clamp(Math.Max(w, h) / 90f, 2, 9);
        using var filter = SKImageFilter.CreateBlur(radius, radius, SKShaderTileMode.Clamp);
        using var paint = new SKPaint { ImageFilter = filter };
        c.DrawBitmap(small, 0, 0, paint);
        return blurred = b;
    }
    void Paint(SKBitmap dest, Stroke stroke, SKBitmap clean)
    {
        using var canvas = new SKCanvas(dest);
        canvas.Scale((float)dest.Width / original.Width, (float)dest.Height / original.Height);
        var type = stroke.Tool;
        using var p = new SKPaint
        {
            Style = SKPaintStyle.Stroke,
            StrokeJoin = SKStrokeJoin.Round,
            StrokeCap = SKStrokeCap.Round,
            IsAntialias = true,
            Color = type == Tool.Marker ? stroke.Color.WithAlpha(100) : stroke.Color,
            StrokeWidth = stroke.Width
        };
        var a = stroke.Points[0]; var b = stroke.Points[^1];
        if (type is Tool.Eraser or Tool.Blur)
        {
            var bitmap = type == Tool.Eraser ? clean : Blur();
            var transform = SKMatrix.CreateScale((float)original.Width / bitmap.Width, (float)original.Height / bitmap.Height);
            using var image = type == Tool.Blur ? SKImage.FromBitmap(bitmap) : null;
            using var shader = image == null ? SKShader.CreateBitmap(bitmap, SKShaderTileMode.Clamp, SKShaderTileMode.Clamp, transform)
                : SKShader.CreateImage(image, SKShaderTileMode.Clamp, SKShaderTileMode.Clamp, new SKSamplingOptions(SKFilterMode.Linear), transform);
            p.Shader = shader; p.Color = SKColors.White; p.BlendMode = SKBlendMode.Src;
        }
        if (type is Tool.Oval or Tool.Box)
        {
            var rect = new SKRect(Math.Min(a.X, b.X), Math.Min(a.Y, b.Y), Math.Max(a.X, b.X), Math.Max(a.Y, b.Y));
            if (type == Tool.Box) canvas.DrawRect(rect, p); else canvas.DrawOval(rect, p);
            return;
        }
        using var path = new SKPath();
        path.MoveTo(a);
        for (int i = 1; i < stroke.Points.Count; i++) path.LineTo(stroke.Points[i]);
        if (type == Tool.Arrow)
        {
            float dx = b.X - a.X, dy = b.Y - a.Y;
            float length = MathF.Min(MathF.Sqrt(dx * dx + dy * dy) * .44f, p.StrokeWidth * 4.5f);
            float angle = MathF.Atan2(dy, dx);
            foreach (float sign in new[] { -1f, 1f })
            {
                float alpha = angle + sign * .58f;
                path.MoveTo(b); path.LineTo(b.X - length * MathF.Cos(alpha), b.Y - length * MathF.Sin(alpha));
            }
        }
        if (a == b && stroke.Points.Count == 2)
        {
            p.Style = SKPaintStyle.Fill; canvas.DrawCircle(a, p.StrokeWidth / 2, p);
        }
        else canvas.DrawPath(path, p);
    }
    public void Dispose()
    {
        preview?.Dispose(); committed?.Dispose(); frame?.Dispose(); blurred?.Dispose();
        preview = committed = frame = blurred = null; screen = null;
    }
}
