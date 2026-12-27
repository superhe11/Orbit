global using System;
global using System.IO;
global using System.Linq;
global using System.Collections.Generic;
global using System.Threading.Tasks;
global using System.Windows;
global using System.Windows.Media;
global using System.Windows.Media.Imaging;
global using System.Windows.Controls;
global using System.Windows.Input;
global using System.Windows.Threading;
global using SkiaSharp;
global using Forms = System.Windows.Forms;
global using G = System.Drawing;
global using static Orbit.ColorsUI;

namespace Orbit;

internal static class Images
{
    public const string Pattern = "*.jpg;*.jpeg;*.png;*.webp;*.bmp;*.heic;*.heif;*.tif;*.tiff;*.avif";
    public static bool Accept(string path) => Pattern.Split(';').Contains("*" + Path.GetExtension(path), StringComparer.OrdinalIgnoreCase);
    public static string Size(long bytes) => bytes >= 1048576
        ? (bytes / 1048576d).ToString("0.#", L.Culture) + " " + L.Megabytes
        : bytes >= 1024 ? Math.Ceiling(bytes / 1024d).ToString(L.Culture) + " " + L.Kilobytes
        : bytes.ToString(L.Culture) + " " + L.Bytes;
    public static string SizeOf(string path)
    {
        try { return Size(new FileInfo(path).Length); } catch { return L.Photo; }
    }
    static void Check(int w, int h)
    {
        if (w <= 0 || h <= 0 || w > 32768 || h > 32768 || (long)w * h > 64000000)
            throw new InvalidDataException(L.TooLarge);
    }
    public static SKBitmap Load(string file)
    {
        using var stream = File.OpenRead(file);
        using var codec = SKCodec.Create(stream);
        if (codec == null)
        {
            stream.Position = 0;
            BitmapFrame f;
            try { f = BitmapFrame.Create(stream, BitmapCreateOptions.PreservePixelFormat, BitmapCacheOption.None); }
            catch { throw new InvalidDataException(L.ReadFailed); }
            Check(f.PixelWidth, f.PixelHeight);
            var bmp = new SKBitmap(f.PixelWidth, f.PixelHeight, SKColorType.Bgra8888, SKAlphaType.Premul);
            new FormatConvertedBitmap(f, PixelFormats.Pbgra32, null, 0).CopyPixels(Int32Rect.Empty, bmp.GetPixels(), bmp.ByteCount, bmp.RowBytes);
            return bmp;
        }
        int w = codec.Info.Width, h = codec.Info.Height;
        Check(w, h);
        if (codec.FrameCount > 1) throw new InvalidDataException(L.Animation);
        using var raw = new SKBitmap(w, h, SKColorType.Bgra8888, SKAlphaType.Premul);
        if (codec.GetPixels(raw.Info, raw.GetPixels()) != SKCodecResult.Success)
            throw new InvalidDataException(L.Incomplete);
        int n = (int)codec.EncodedOrigin;
        if (n <= 1) return raw.Copy();
        using var oriented = new SKBitmap(n >= 5 ? h : w, n >= 5 ? w : h);
        using var c = new SKCanvas(oriented);
        c.Clear(SKColors.Transparent);
        c.Translate(oriented.Width / 2f, oriented.Height / 2f);
        if (n >= 5) c.RotateDegrees(n == 5 || n == 8 ? -90 : 90);
        c.Scale(n is 2 or 3 or 5 or 7 ? -1 : 1, n is 3 or 4 ? -1 : 1);
        c.DrawBitmap(raw, -w / 2f, -h / 2f);
        return oriented.Copy();
    }
    public static BitmapSource Preview(SKBitmap bmp)
    {
        double f = Math.Min(1, 1400d / Math.Max(bmp.Width, bmp.Height));
        using var small = bmp.Resize(new SKImageInfo(Math.Max(1, (int)(bmp.Width * f)), Math.Max(1, (int)(bmp.Height * f)), SKColorType.Bgra8888, SKAlphaType.Premul), new SKSamplingOptions(SKFilterMode.Linear));
        var b = BitmapSource.Create(small.Width, small.Height, 96, 96, PixelFormats.Pbgra32, null, small.GetPixels(), small.ByteCount, small.RowBytes);
        b.Freeze();
        return b;
    }
    public static string Save(string src, string suffix, string ext, byte[] data)
    {
        string stem = Path.Combine(Path.GetDirectoryName(Path.GetFullPath(src))!, Path.GetFileNameWithoutExtension(src) + suffix);
        for (int i = 1; i <= 9999; i++)
        {
            string dest = stem + (i == 1 ? "" : $" ({i})") + "." + ext;
            FileStream fs;
            try { fs = new FileStream(dest, FileMode.CreateNew, FileAccess.Write, FileShare.None); }
            catch (IOException) when (File.Exists(dest)) { continue; }
            try { using (fs) fs.Write(data); return dest; }
            catch { File.Delete(dest); throw; }
        }
        throw new IOException(L.NameUnavailable);
    }
    public static bool Smaller(long original, byte[] encoded) => encoded.Length > 0 && encoded.LongLength < original;
    internal static SKBitmap Flatten(SKBitmap source)
    {
        var flat = new SKBitmap(source.Width, source.Height);
        using var c = new SKCanvas(flat);
        c.Clear(SKColors.White);
        c.DrawBitmap(source, 0, 0);
        return flat;
    }
    public static byte[] Encode(SKBitmap bmp, string ext, int quality = 92)
    {
        if (ext == "svg") return SvgTrace.Encode(bmp);
        var format = ext switch { "jpg" => SKEncodedImageFormat.Jpeg, "webp" => SKEncodedImageFormat.Webp, _ => SKEncodedImageFormat.Png };
        using var flat = format == SKEncodedImageFormat.Jpeg ? Flatten(bmp) : null;
        using var data = (flat ?? bmp).Encode(format, quality);
        return data?.ToArray() ?? throw new IOException(L.EncodingFailed);
    }
    public static SKBitmap Resize(SKBitmap src, int width)
    {
        double h = Math.Max(1, Math.Round((double)src.Height * width / src.Width));
        if (h > 32768) throw new InvalidDataException(L.TooTall);
        Check(width, (int)h);
        return src.Resize(new SKImageInfo(width, (int)h), new SKSamplingOptions(SKCubicResampler.Mitchell)) ?? throw new IOException(L.Memory);
    }
    public static SKBitmap Render(SKBitmap src, string op, SKRectI crop, SKColor color, List<List<SKPoint>> marks)
    {
        int w = src.Width, h = src.Height;
        bool turn = op == "turn";
        if (op == "crop" && !crop.IsEmpty) { w = crop.Width; h = crop.Height; }
        var output = new SKBitmap(turn ? h : w, turn ? w : h);
        using var c = new SKCanvas(output);
        c.Clear(op == "bg" ? color : SKColors.Transparent);
        if (turn) { c.Translate(h, 0); c.RotateDegrees(90); }
        if (op == "flip") { c.Translate(w, 0); c.Scale(-1, 1); }
        c.DrawBitmap(src, op == "crop" ? -crop.Left : 0, op == "crop" ? -crop.Top : 0);
        if (op == "hide")
        {
            using var p = new SKPaint { Color = SKColors.Black, Style = SKPaintStyle.Fill, IsAntialias = false };
            foreach (var line in marks)
            {
                var a = line[0]; var b = line[^1];
                c.DrawRect(Math.Min(a.X, b.X), Math.Min(a.Y, b.Y), Math.Abs(a.X - b.X), Math.Abs(a.Y - b.Y), p);
            }
        }
        return output;
    }
}
