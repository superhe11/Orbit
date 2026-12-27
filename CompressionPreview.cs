using System.Windows.Automation;
namespace Orbit;

// The preview and save operation use the same JPEG. The original stays untouched.
internal sealed class JpegFrame : IDisposable
{
    internal byte[] Bytes { get; }
    internal SKBitmap Pixels { get; }
    internal BitmapSource Fit { get; }

    internal JpegFrame(byte[] encoded)
    {
        Bytes = encoded;
        Pixels = SKBitmap.Decode(encoded) ?? throw new InvalidDataException(L.OpenJpegFailed);
        try { Fit = Images.Preview(Pixels); }
        catch { Pixels.Dispose(); throw; }
    }
    public void Dispose() => Pixels.Dispose();
}

public partial class Editor
{
    JpegFrame? jpeg;
    BitmapSource? originalFit;
    Button originalButton = null!, scaleButton = null!;
    bool comparing, actualSize;
    Point? grab;
    Point center, grabCenter;
    WriteableBitmap? viewport;
    internal Int32Rect VisibleRegion { get; private set; }

    void BuildPreview()
    {
        originalFit = (BitmapSource)Photo.Source;
        center = new Point(source.Width / 2d, source.Height / 2d);
        originalButton = new Button { Content = L.Original, ToolTip = L.HoldOriginal, Height = 34, Padding = new Thickness(13, 4, 13, 4) };
        scaleButton = new Button { Content = "1:1", ToolTip = L.ActualSize, Height = 34, MinWidth = 56, Padding = new Thickness(12, 4, 12, 4) };
        DrawingTools.Children.Add(originalButton);
        DrawingTools.Children.Add(scaleButton);
        AutomationProperties.SetName(scaleButton, L.ActualSize);
        originalButton.PreviewMouseLeftButtonDown += (_, e) =>
        {
            e.Handled = true;
            if (originalButton.CaptureMouse()) Compare(true);
        };
        originalButton.PreviewMouseLeftButtonUp += (_, e) =>
        {
            originalButton.ReleaseMouseCapture(); Compare(false); e.Handled = true;
        };
        originalButton.LostMouseCapture += (_, _) => Compare(false);
        PreviewKeyDown += (_, e) =>
        {
            if (e.Key != Key.Space) return;
            e.Handled = true;
            if (!e.IsRepeat) Compare(true);
        };
        PreviewKeyUp += (_, e) =>
        {
            if (e.Key == Key.Space) { Compare(false); e.Handled = true; }
        };
        Deactivated += (_, _) => Compare(false);
        scaleButton.Click += (_, _) => SetActualSize(!actualSize);
        Layer.MouseLeftButtonDown += (_, e) =>
        {
            if (e.ClickCount == 2)
            {
                SetActualSize(!actualSize, e.GetPosition(Layer)); e.Handled = true; return;
            }
            if (!actualSize) return;
            grab = e.GetPosition(Stage); grabCenter = center;
            Layer.CaptureMouse(); e.Handled = true;
        };
        Layer.MouseMove += (_, e) =>
        {
            if (grab is not Point start || !Layer.IsMouseCaptured) return;
            var delta = e.GetPosition(Stage) - start;
            var dpi = VisualTreeHelper.GetDpi(this);
            PanTo(new Point(grabCenter.X - delta.X * dpi.DpiScaleX, grabCenter.Y - delta.Y * dpi.DpiScaleY));
        };
        Layer.LostMouseCapture += (_, _) => grab = null;
        Layer.MouseWheel += (_, e) =>
        {
            SetActualSize(e.Delta > 0, e.GetPosition(Layer)); e.Handled = true;
        };
        DpiChanged += (_, _) => RefreshPreview();
        Closed += (_, _) => { jpeg?.Dispose(); jpeg = null; viewport = null; };
    }

    static void Pressed(Button button, bool on)
    {
        button.Background = Ink(on ? "E9EAEB" : "38393C");
        button.Foreground = on ? Ink("242529") : Brushes.White;
    }
    internal void Compare(bool on)
    {
        if (comparing == on || closed) return;
        comparing = on;
        Pressed(originalButton, on);
        RefreshPreview();
    }
    internal void SetActualSize(bool on, Point? focus = null)
    {
        if (actualSize == on) return;
        if (on && focus is Point p && Layer.ActualWidth > 0 && Layer.ActualHeight > 0)
            center = new Point(p.X / Layer.ActualWidth * source.Width, p.Y / Layer.ActualHeight * source.Height);
        actualSize = on;
        if (!on) { Layer.ReleaseMouseCapture(); viewport = null; }
        Pressed(scaleButton, on);
        Layer.Cursor = on ? Cursors.Hand : Cursors.Arrow;
        RefreshPreview();
    }
    internal void PanTo(Point point)
    {
        center = point; RefreshPreview();
    }

    void RefreshPreview()
    {
        if (jpeg == null || closed) return;
        if (!actualSize)
        {
            double fit = Math.Min(Stage.ActualWidth / source.Width, Stage.ActualHeight / source.Height);
            if (fit > 0)
            {
                Surface.Width = source.Width * fit; Surface.Height = source.Height * fit;
            }
            RenderOptions.SetBitmapScalingMode(Photo, BitmapScalingMode.HighQuality);
            Photo.Source = comparing ? originalFit : jpeg.Fit;
            return;
        }

        // Copy only the visible pixels at the monitor's physical resolution.
        var dpi = VisualTreeHelper.GetDpi(this);
        int w = Math.Min(source.Width, (int)Math.Round(Stage.ActualWidth * dpi.DpiScaleX));
        int h = Math.Min(source.Height, (int)Math.Round(Stage.ActualHeight * dpi.DpiScaleY));
        if (w < 1 || h < 1) return;
        int x = (int)Clamp(Math.Round(center.X - w / 2d), 0, source.Width - w);
        int y = (int)Clamp(Math.Round(center.Y - h / 2d), 0, source.Height - h);
        center = new Point(x + w / 2d, y + h / 2d);
        VisibleRegion = new Int32Rect(x, y, w, h);
        Surface.Width = w / dpi.DpiScaleX; Surface.Height = h / dpi.DpiScaleY;
        RenderOptions.SetBitmapScalingMode(Photo, BitmapScalingMode.NearestNeighbor);
        var bmp = comparing ? source : jpeg.Pixels;
        if (viewport == null || viewport.PixelWidth != w || viewport.PixelHeight != h)
            viewport = new WriteableBitmap(w, h, 96, 96, PixelFormats.Pbgra32, null);
        int offset = y * bmp.RowBytes + x * 4;
        viewport.WritePixels(new Int32Rect(0, 0, w, h), IntPtr.Add(bmp.GetPixels(), offset), bmp.ByteCount - offset, bmp.RowBytes);
        Photo.Source = viewport;
    }
}
