using System.Windows.Ink;
using PdfSharp.Pdf;
using PdfSharp.Pdf.IO;

namespace Orbit;

internal static class PdfChecks
{
    internal static void Run(string dir, Action<bool, string> test)
    {
        var path = Path.Combine(dir, "forms.pdf");
        using (var doc = new PdfDocument())
        {
            for (int i = 0; i < 4; i++)
            {
                var page = doc.AddPage();
                page.MediaBox = new PdfRectangle(new PdfSharp.Drawing.XPoint(0, 0), new PdfSharp.Drawing.XPoint(612, 792));
                page.CropBox = new PdfRectangle(new PdfSharp.Drawing.XPoint(34, 70), new PdfSharp.Drawing.XPoint(568, 725));
                page.Rotate = i * 90;
            }
            doc.Save(path);
        }
        var stroke = new System.Windows.Ink.Stroke(new StylusPointCollection(new[] {
            new Point(10, 10), new Point(10, 65), new Point(90, 65), new Point(120, 45)
        }), new DrawingAttributes { Width = 6, Height = 6, Color = Colors.Blue });
        var ink = SignWindow.DrawInk(new StrokeCollection { stroke }, 170, 90);
        test(ink.Width < 510 && ink.Height < 270 && ink.Alpha.Contains((byte)0) && ink.Alpha.Contains((byte)255), "cropped transparent ink");
        var png = Path.Combine(dir, "ink.png");
        using (var bitmap = new SKBitmap(240, 100))
        {
            bitmap.Erase(SKColors.White);
            using var canvas = new SKCanvas(bitmap);
            using var pen = new SKPaint { Color = SKColors.Blue, StrokeWidth = 9 };
            canvas.DrawLine(22, 25, 22, 78, pen);
            canvas.DrawLine(22, 78, 208, 78, pen);
            File.WriteAllBytes(png, Images.Encode(bitmap, "png"));
        }
        var imported = SignatureImage.Import(png);
        test(imported.Width < 240 && imported.Alpha[imported.Width - 2] == 0, "transparent white paper");
        Task.Run(() => Verify(path, ink, imported, test)).GetAwaiter().GetResult();
    }

    static async Task Verify(string path, SignatureImage ink, SignatureImage imported, Action<bool, string> test)
    {
        var original = File.ReadAllBytes(path);
        using var pdf = await PdfFile.Open(path);
        SignatureMark[] marks = Enumerable.Range(0, 4).Select(i => new SignatureMark(i, i % 2 == 0 ? ink : imported, new Rect(.20, .60, .30, .10))).ToArray();
        string result = pdf.Save(marks);
        test(pdf.Save(marks) != result && original.SequenceEqual(File.ReadAllBytes(path)), "PDF original and earlier output preserved");
        using var signed = await PdfFile.Open(result);
        test(signed.Count == 4, "page count");
        for (int i = 0; i < 4; i++)
        {
            var frame = await signed.Render(i);
            var bgra = new FormatConvertedBitmap(frame, PixelFormats.Bgra32, null, 0);
            int w = bgra.PixelWidth, h = bgra.PixelHeight;
            var bytes = new byte[4 * w * h];
            bgra.CopyPixels(bytes, w * 4, 0);
            int minX = w, minY = h, maxX = 0, maxY = 0;
            for (int p = 0; p < bytes.Length; p += 4)
            {
                if (bytes[p] - bytes[p + 2] < 100) continue;
                int x = p / 4 % w, y = p / 4 / w;
                minX = Math.Min(x, minX); minY = Math.Min(y, minY);
                maxX = Math.Max(x, maxX); maxY = Math.Max(y, maxY);
            }
            test(Math.Abs(minX / (double)w - .2) < .01 && Math.Abs(maxX / (double)w - .5) < .01 &&
                Math.Abs(minY / (double)h - .6) < .01 && Math.Abs(maxY / (double)h - .7) < .01,
                $"ink on cropped page {i * 90} degrees at {minX},{minY} to {maxX},{maxY} of {w}x{h}");
        }
    }
}
