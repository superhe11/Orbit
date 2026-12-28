namespace Orbit;

internal static class Checks
{
    // Run in a new, empty directory. Exercises the same WPF rendering and codecs as the tray app.
    public static int Run(string dir, string? photo = null)
    {
        if (Directory.Exists(dir)) return 2;
        Directory.CreateDirectory(dir);
        // Run WinRT and WPF checks on the same STA dispatcher as the tray app.
        var app = new Application { ShutdownMode = ShutdownMode.OnExplicitShutdown };
        app.Startup += async (_, _) => app.Shutdown(await RunChecks(dir, photo));
        return app.Run();
    }

    static async Task<int> RunChecks(string dir, string? photo)
    {
        var log = new List<string>();
        void Test(bool ok, string name)
        {
            if (!ok) throw new Exception(name);
            log.Add("OK " + name);
        }
        try
        {
            string preference = Path.Combine(dir, "language");
            L.Load(preference);
            Test(!L.Russian && L.Language == "Language" && Images.Size(1572864) == "1.5 MB", "English by default");
            using var trayMenu = new Forms.ContextMenuStrip();
            using var testIcon = new Forms.NotifyIcon();
            Program.ConfigureTray(trayMenu, testIcon, preference);
            var menu = trayMenu.Items.OfType<Forms.ToolStripMenuItem>().Single(x => x.Text == "Language");
            var en = (Forms.ToolStripMenuItem)menu.DropDownItems[0];
            var ru = (Forms.ToolStripMenuItem)menu.DropDownItems[1];
            Test(en.Checked && !ru.Checked && trayMenu.Items[0].Text == "Choose file…", "English tray");
            using var white = new G.Bitmap(560, 560);
            using (var g = G.Graphics.FromImage(white)) g.Clear(G.Color.White);
            var w = new Wheel { LayoutTransform = new ScaleTransform(Wheel.Magnification, Wheel.Magnification), Behind = RingWindow.Frost(white).Item1 };
            const int side = (int)(Wheel.Half * 2 * Wheel.Magnification);
            var stage = new Canvas { Width = side, Height = side, Background = Brushes.White };
            stage.Children.Add(w);
            void Snap(string name)
            {
                w.FinishAnimation();
                stage.Measure(new Size(side, side)); stage.Arrange(new Rect(0, 0, side, side)); stage.UpdateLayout();
                var target = new RenderTargetBitmap(side, side, 96, 96, PixelFormats.Pbgra32);
                target.Render(stage);
                var encoder = new PngBitmapEncoder(); encoder.Frames.Add(BitmapFrame.Create(target));
                using var f = File.Create(Path.Combine(dir, name + ".png")); encoder.Save(f);
            }
            Snap("base");
            for (int i = 0; i < 8; i++)
            {
                var p = Wheel.Polar(i * 45 + 22.5, 97);
                Test(w.Hit(p) == (i, -1), "section " + i);
                if (i is 3 or 4 or 6) continue;
                for (int k = 0; k < (i <= 2 ? 4 : 3); k++)
                {
                    w.Move(p);
                    var b = w.Bubble(k);
                    for (int t = 1; t <= 20; t++) w.Move(p + (b - p) * t / 20);
                    Test(w.Hit(b) == (i, k), $"choice {i}.{k}");
                }
            }
            Test(w.Hit(default) == (-1, -1) && w.Hit(new Point(260, 260)) == (-1, -1), "cancel");
            w.Move(Wheel.Polar(22.5, 97)); w.Move(w.Bubble(1));
            Snap("glass");
            w.Dark = true; w.Behind = null; w.Format = "PNG"; w.Caption = Images.Size(510543); Snap("dark");
            w.Move(w.Bubble(3)); Snap("svg");
            w.Move(Wheel.Polar(67.5, 97)); w.Move(w.Bubble(1)); Snap("presets");
            w.Move(Wheel.Polar(112.5, 97)); w.Move(w.Bubble(3)); Snap("background");
            w.Move(default); Snap("idle");
            var sample = Path.Combine(dir, "glass.png");
            using var src = Images.Load(sample);
            Test(src.Width == side && src.Height == side, "input");
            var orig = File.ReadAllBytes(sample);
            foreach (string ext in Wheel.Formats.Take(3).Select(f => f.ToLowerInvariant()))
            {
                string file = Images.Save(sample, "", ext, Images.Encode(src, ext));
                using var result = Images.Load(file);
                Test(result.Width == src.Width && result.Height == src.Height, "round trip " + ext);
            }
            string svg = Images.Save(sample, "", "svg", Images.Encode(src, "svg"));
            var root = System.Xml.Linq.XDocument.Load(svg).Root!;
            Test(root.Name.LocalName == "svg" && root.Elements().Any() && root.Elements().All(n => n.Name.LocalName == "path"), "SVG paths");
            Test(File.ReadAllBytes(sample).SequenceEqual(orig), "original intact");
            Test(Images.Encode(src, "jpg", 60).Length < Images.Encode(src, "jpg", 95).Length, "JPEG quality");
            using var reduced = Images.Resize(src, 160);
            Test(reduced.Width == 160 && reduced.Height == 160, "resize");
            using var input = new SKBitmap(32, 16); input.Erase(SKColors.Transparent); input.SetPixel(0, 0, SKColors.Red);
            using var rotated = Images.Render(input, "turn", default, default, new());
            Test(rotated.Width == 16 && rotated.GetPixel(15, 0) == SKColors.Red, "rotate");
            using var flipped = Images.Render(input, "flip", default, default, new());
            Test(flipped.GetPixel(31, 0) == SKColors.Red, "flip");
            using var cropped = Images.Render(input, "crop", new SKRectI(1, 1, 7, 5), default, new());
            Test(cropped.Width == 6 && cropped.Height == 4 && cropped.GetPixel(0, 0).Alpha == 0, "crop");
            using var filled = Images.Render(input, "bg", default, SKColors.White, new());
            Test(filled.GetPixel(1, 1) == SKColors.White && filled.GetPixel(0, 0) == SKColors.Red, "background");
            foreach (string op in new[] { "hide" })
            {
                using var marked = Images.Render(input, op, default, SKColors.Black, new() { new() { new SKPoint(2, 2), new SKPoint(10, 10) } });
                Test(marked.GetPixel(6, 6) == SKColors.Black && marked.GetPixel(14, 6).Alpha == 0, op);
            }
            using var mask = new SKBitmap(32, 16);
            mask.Erase(SKColors.Transparent);
            using (var g = new SKCanvas(mask))
            {
                using var paint = new SKPaint { Color = SKColors.Red };
                g.DrawRect(2, 2, 14, 12, paint);
                paint.Color = SKColors.Blue; g.DrawRect(5, 5, 4, 4, paint);
                paint.Color = new SKColor(0, 200, 0, 128); g.DrawRect(16, 14, 2, 2, paint);
            }
            var trace = System.Xml.Linq.XDocument.Parse(System.Text.Encoding.UTF8.GetString(Images.Encode(mask, "svg"))).Root!;
            Test(trace.Elements().Count() == 3 && trace.Elements().Any(n => n.Attribute("fill-opacity") != null), "SVG alpha");
            foreach (var shape in trace.Elements())
            {
                var geo = Geometry.Parse(shape.Attribute("d")!.Value);
                if (shape.Attribute("fill")!.Value == "#FF0000")
                    Test(geo.FillContains(new Point(3, 3)) && !geo.FillContains(new Point(6, 6)) && !geo.FillContains(new Point(16.5, 14.5)), "SVG hole and diagonal");
            }
            using var portrait = new SKBitmap(1080, 2376);
            portrait.Erase(SKColors.White);
            using (var canvas = new SKCanvas(portrait))
            {
                canvas.DrawBitmap(src, 190, 838);
            }
            foreach (string op in new[] { "crop", "hide", "pen", "compress", "convert", "bg", "resize" })
            {
                var editor = new Editor(op == "pen" ? portrait : src, op, orig.Length);
                int ew = (int)editor.Width, eh = (int)editor.Height;
                editor.Measure(new Size(ew, eh)); editor.Arrange(new Rect(0, 0, ew, eh)); editor.UpdateLayout();
                Test(editor.Result().Length > 0, "editor " + op);
                if (editor.Content is Border body)
                {
                    body.Measure(new Size(ew, eh)); body.Arrange(new Rect(0, 0, ew, eh)); body.UpdateLayout();
                    Test(editor.Save.TranslatePoint(new Point(), body).X >= editor.Tools.TranslatePoint(new Point(), body).X + editor.Tools.ActualWidth - 1, "toolbar " + op);
                    if (op == "pen") Test(editor.Surface.ActualHeight >= Math.Min(700, eh - 190), "portrait fills preview");
                    var screen = new RenderTargetBitmap(ew, eh, 96, 96, PixelFormats.Pbgra32);
                    screen.Render(body);
                    var enc = new PngBitmapEncoder(); enc.Frames.Add(BitmapFrame.Create(screen));
                    using var frame = File.Create(Path.Combine(dir, "editor-" + op + ".png")); enc.Save(frame);
                }
                editor.Close();
            }
            DrawingChecks.Run(dir, Test);
            FileChecks.Run(dir, Test);
            w.Configure("example.docx");
            w.Move(Wheel.Polar(30, 95));
            w.Move(w.Bubble(0));
            Snap("document");
            Test(w.Hit(w.Bubble(0)) == (0, 0) && w.choices[0][0] == "PDF", "DOCX to PDF");
            w.Configure("example.PDF");
            Test(w.Hit(Wheel.Polar(30, 95)) == (0, -1) && w.choices[0][0] == "DOCX", "PDF to DOCX");
            Test(w.Hit(Wheel.Polar(77, 95)) == (1, -1) && w.Titles[1] == "Sign", "PDF signature tool");
            await PdfChecks.Run(dir, Test);
            w.Configure("example.bin");
            for (int i = 0; i < 5; i++)
                Test(w.Hit(Wheel.Polar(72 * i + 36, 97)) == (i, -1) && w.choices[i].Length == 0, "file tool " + i);
            w.Configure("example.png");
            Test(w.Titles.Length == 8 && w.choices[0][2] == "WebP", "return to image menu");
            ru.PerformClick();
            Test(ru.Checked && !en.Checked && L.Russian && menu.Text == L.Language && trayMenu.Items[0].Text == L.Choose && testIcon.Text.Contains(L.Gesture), "switch tray to Russian");
            L.Load(Path.Combine(dir, "missing"));
            Test(!L.Russian, "default after cleared preference");
            L.Load(preference);
            Test(L.Russian && Images.Size(1572864) == "1,5 МБ", "Russian selection persists");
            var russianRing = new Wheel();
            Test(russianRing.Titles[1] == "Сжать" && russianRing.choices[1][3] == "Своё" && russianRing.choices[2][3] == "Убрать", "Russian wheel");
            var ruEditor = new Editor(src, "pen");
            Test(ruEditor.Title == "Рисунок" && ruEditor.Save.Content.ToString() == "Сохранить копию" && ruEditor.DrawingTools.Children[0] is Button brush && (string)brush.ToolTip == "Кисть", "Russian editor");
            ruEditor.Close();
            en.PerformClick();
            L.Load(preference);
            var enEditor = new Editor(src, "pen");
            Test(en.Checked && !ru.Checked && !L.Russian && menu.Text == "Language" && enEditor.Title == "Draw" && enEditor.Save.Content.ToString() == "Save a copy" && enEditor.DrawingTools.Children[0] is Button pen && (string)pen.ToolTip == "Brush", "back to English");
            enEditor.Close();
            Test(new Wheel().choices[1][3] == "Custom" && new Wheel().choices[2][3] == "Remove", "English wheel");
            if (photo != null) PhotoChecks.Run(dir, photo, Test);
            return 0;
        }
        catch (Exception e) { log.Add(e.ToString()); return 1; }
        finally { File.WriteAllLines(Path.Combine(dir, "checks.txt"), log); }
    }
}
