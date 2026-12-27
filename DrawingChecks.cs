namespace Orbit;

internal static class DrawingChecks
{
    static void Snap(FrameworkElement element, string file, int w, int h)
    {
        element.Measure(new Size(w, h)); element.Arrange(new Rect(0, 0, w, h)); element.UpdateLayout();
        var target = new RenderTargetBitmap(w, h, 96, 96, PixelFormats.Pbgra32);
        target.Render(element);
        var encoder = new PngBitmapEncoder(); encoder.Frames.Add(BitmapFrame.Create(target));
        using var output = File.Create(file); encoder.Save(output);
    }
    static void Wait(Task task)
    {
        var frame = new DispatcherFrame();
        var dispatcher = Dispatcher.CurrentDispatcher;
        task.ContinueWith(_ => dispatcher.BeginInvoke(new Action(() => frame.Continue = false)));
        Dispatcher.PushFrame(frame); task.GetAwaiter().GetResult();
    }
    static void Add(Sketch s, Tool tool, SKColor color, int x, int y, int x2, int y2, int width = 8)
    {
        s.Begin(tool, color, width, new(x, y)); s.Extend(new(x2, y2)); s.Commit();
    }
    public static void Run(string dir, Action<bool, string> check)
    {
        SKColor value = default;
        var picker = new ColorPicker(SKColors.Black, c => value = c);
        picker.Pick(new Point(248, 124));
        check(value == SKColors.Red, "wheel red");
        picker.Pick(new Point(124, 124)); check(value == SKColors.White, "wheel white");
        picker.fields[3].Text = "#39ABD2";
        check(value == new SKColor(57, 171, 210), "hex");
        picker.fields[1].Text = "92"; check(value == new SKColor(57, 92, 210), "RGB");
        Snap(picker, Path.Combine(dir, "colors.png"), 282, 393);

        using var img = new SKBitmap(300, 160);
        img.Erase(SKColors.White);
        using (var c = new SKCanvas(img))
        {
            using var black = new SKPaint { Color = SKColors.Black };
            c.DrawRect(150, 0, 150, 160, black);
        }
        using var sketch = new Sketch(img);
        sketch.Display();
        Add(sketch, Tool.Pen, SKColors.Red, 10, 20, 100, 20);
        Add(sketch, Tool.Pen, SKColors.Blue, 10, 40, 100, 40);
        Add(sketch, Tool.Marker, SKColors.Red, 10, 60, 100, 60);
        Add(sketch, Tool.Blur, SKColors.White, 125, 75, 175, 75, 40);
        using (var result = sketch.Render())
        {
            check(result.GetPixel(55, 20) == SKColors.Red && result.GetPixel(55, 40) == SKColors.Blue, "independent colours");
            check(result.GetPixel(55, 60).Green is > 0 and < 255, "marker alpha");
            check(result.GetPixel(150, 75).Red is > 0 and < 255 && result.GetPixel(150, 140) == SKColors.Black, "blur only inside stroke");
        }
        Add(sketch, Tool.Eraser, SKColors.Blue, 55, 18, 55, 30, 12);
        Add(sketch, Tool.Eraser, SKColors.White, 140, 75, 165, 75);
        using (var result = sketch.Render())
        {
            check(result.GetPixel(55, 20) == SKColors.White && result.GetPixel(35, 20) == SKColors.Red, "partial erase");
            check(result.GetPixel(150, 75) == SKColors.Black && result.GetPixel(149, 75) == SKColors.White, "erase blur");
        }
        sketch.Undo();
        using (var undo = sketch.Render()) check(undo.GetPixel(150, 75).Red > 0 && sketch.CanRedo, "undo");
        sketch.Redo();
        using (var redo = sketch.Render()) check(redo.GetPixel(150, 75) == SKColors.Black && !sketch.CanRedo, "redo");
        foreach (var t in new[] { Tool.Box, Tool.Oval, Tool.Arrow, Tool.Line })
        {
            using var test = new Sketch(img);
            Add(test, t, SKColors.Red, 10, 20, 110, 120);
            using var result = test.Render();
            check(result.GetPixel(60, t is Tool.Oval or Tool.Box ? 20 : 70) == SKColors.Red, t.ToString());
        }

        using var noise = new SKBitmap(1600, 1000);
        var rng = new Random(212);
        var data = new SKColor[1600000];
        for (int i = 0; i < data.Length; i++)
        {
            int x = i % 1600, y = i / 1600;
            int k = rng.Next(54);
            data[i] = new SKColor((byte)(30 + x / 10 + k), (byte)(25 + y / 6 + k), (byte)(180 - x / 12 + k));
        }
        noise.Pixels = data;
        var input = Images.Encode(noise, "jpg", 88);
        using var source = SKBitmap.Decode(input);
        foreach (int percent in QuickCompression.Reductions)
        {
            var quick = QuickCompression.Encode(source, input.Length, percent);
            using var result = SKBitmap.Decode(quick);
            check(quick.Length * 100L <= input.Length * (100L - percent) && result.Width == source.Width && result.Height == source.Height, $"quick -{percent}% {input.Length} -> {quick.Length}");
        }
        check(QuickCompression.Reduction(-1) == 40, "default preset");
        bool refused = false;
        try { QuickCompression.Encode(img, 120, 60); } catch (InvalidDataException) { refused = true; }
        check(refused, "impossible target rejected");
        var large = Images.Encode(source, "jpg", 95);
        check(large.Length > input.Length, $"JPEG {input.Length} -> {large.Length} at 95");
        var compression = new Editor(source, "compress", input.Length, 95, new JpegFrame(large));
        check(!compression.Save.IsEnabled && !Images.Smaller(input.Length, input), "block equal and larger");
        Snap((FrameworkElement)compression.Content, Path.Combine(dir, "compression.png"), (int)compression.Width, (int)compression.Height);
        byte[] Photodata(BitmapSource frame)
        {
            var bytes = new byte[frame.PixelWidth * frame.PixelHeight * 4];
            frame.CopyPixels(bytes, frame.PixelWidth * 4, 0);
            return bytes;
        }
        byte[] Display() => Photodata((BitmapSource)compression.Photo.Source);
        var at95 = Display();
        using (var reference = SKBitmap.Decode(large))
            check(at95.SequenceEqual(Photodata(Images.Preview(reference))), "initial 95% preview when larger");
        compression.Compare(true);
        var uncompressed = Display();
        check(!at95.SequenceEqual(uncompressed) && uncompressed.SequenceEqual(Photodata(Images.Preview(source))), "hold original");
        compression.Compare(false);
        check(at95.SequenceEqual(Display()), "release restores preview");
        compression.qualitySlider!.Value = 93;
        compression.qualitySlider.Value = 60;
        Wait(compression.Pending);
        check(compression.Save.IsEnabled && compression.Result().SequenceEqual(Images.Encode(source, "jpg", 60)), $"save slider result {compression.Result().Length} at 60");
        using var decoded = SKBitmap.Decode(compression.Result());
        var at60 = Display();
        check(!at60.SequenceEqual(at95) && at60.SequenceEqual(Photodata(Images.Preview(decoded))), "display matches saved JPEG");
        void CheckRegion(SKBitmap image, string name)
        {
            var r = compression.VisibleRegion;
            using var subset = new SKBitmap();
            bool cropped = image.ExtractSubset(subset, SKRectI.Create(r.X, r.Y, r.Width, r.Height));
            check(cropped && subset.Width == r.Width && subset.Height == r.Height &&
                subset.Pixels.Select(c => (uint)c).SequenceEqual(System.Runtime.InteropServices.MemoryMarshal.Cast<byte, uint>(Display()).ToArray()), name);
        }
        compression.SetActualSize(true);
        CheckRegion(decoded, "1:1 matches exact JPEG pixels");
        compression.PanTo(new Point(99999, 99999));
        var last = compression.VisibleRegion;
        check(last.X + last.Width == source.Width && last.Y + last.Height == source.Height, "pan to bottom right");
        CheckRegion(decoded, "panned JPEG exact pixels");
        compression.Compare(true);
        CheckRegion(source, "original preserves 1:1 pan");
        compression.qualitySlider.Value = 35;
        Wait(compression.Pending);
        CheckRegion(source, "slider during comparison");
        compression.Compare(false);
        using (var next = SKBitmap.Decode(compression.Result()))
            CheckRegion(next, "release shows latest JPEG");
        compression.SetActualSize(false);
        Snap((FrameworkElement)compression.Content, Path.Combine(dir, "compression-fit.png"), (int)compression.Width, (int)compression.Height);
        compression.qualitySlider.Value = 20;
        var pending = compression.Pending;
        compression.Close(); Wait(pending);
        check(pending.IsCompletedSuccessfully, "close during update");

        var editor = new Editor(source, "pen");
        var drawing = editor.sketch!;
        Add(drawing, Tool.Pen, SKColors.White, 160, 380, 510, 290, 15);
        Add(drawing, Tool.Arrow, SKColors.White, 790, 590, 1140, 315, 14);
        Add(drawing, Tool.Oval, new SKColor(255, 230, 60), 1110, 90, 1390, 320, 13);
        Add(drawing, Tool.Blur, SKColors.Black, 250, 650, 550, 650, 120);
        editor.RefreshDrawing();
        Snap((FrameworkElement)editor.Content, Path.Combine(dir, "drawing.png"), (int)editor.Width, (int)editor.Height);
        editor.Close();
        using var saved = SKBitmap.Decode(editor.Result());
        check(saved.GetPixel(335, 335) == SKColors.White && saved.GetPixel(1250, 90) == new SKColor(255, 230, 60), "export after close");
    }
}
