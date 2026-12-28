using System.IO.Compression;
using System.Text;
using PdfSharp.Pdf;
using PdfSharp.Pdf.IO;
using Windows.Storage.Streams;
using PreviewDocument = Windows.Data.Pdf.PdfDocument;

namespace Orbit;

internal sealed record SignatureImage(BitmapSource Preview, byte[] Rgb, byte[] Alpha)
{
    internal int Width => Preview.PixelWidth;
    internal int Height => Preview.PixelHeight;

    internal static SignatureImage Import(string path)
    {
        using var image = Images.Load(path);
        double factor = Math.Min(1, 2000d / Math.Max(image.Width, image.Height));
        using var small = image.Resize(new SKImageInfo(Math.Max(1, (int)(image.Width * factor)),
            Math.Max(1, (int)(image.Height * factor)), SKColorType.Bgra8888, SKAlphaType.Premul),
            new SKSamplingOptions(SKFilterMode.Linear));
        var bitmap = BitmapSource.Create(small.Width, small.Height, 96, 96, PixelFormats.Pbgra32, null,
            small.GetPixels(), small.ByteCount, small.RowBytes);
        return FromBitmap(bitmap, true);
    }

    internal static SignatureImage FromBitmap(BitmapSource source, bool removePaper)
    {
        var bitmap = new FormatConvertedBitmap(source, PixelFormats.Bgra32, null, 0);
        int width = bitmap.PixelWidth, height = bitmap.PixelHeight;
        byte[] pixels = new byte[width * height * 4];
        bitmap.CopyPixels(pixels, width * 4, 0);
        int left = width, top = height, right = -1, bottom = -1;
        for (int i = 0; i < pixels.Length; i += 4)
        {
            if (removePaper)
            {
                int white = Math.Min(pixels[i], Math.Min(pixels[i + 1], pixels[i + 2]));
                if (white > 205) pixels[i + 3] = (byte)(pixels[i + 3] * Math.Max(0, 241 - white) / 36);
            }
            if (pixels[i + 3] < 8) continue;
            int x = i / 4 % width, y = i / 4 / width;
            left = Math.Min(left, x); top = Math.Min(top, y);
            right = Math.Max(right, x); bottom = Math.Max(bottom, y);
        }
        if (right < left || bottom < top) throw new InvalidDataException(L.BlankInk);
        int w = right - left + 1, h = bottom - top + 1;
        byte[] crop = new byte[w * h * 4], rgb = new byte[w * h * 3], alpha = new byte[w * h];
        for (int y = 0; y < h; y++)
            System.Buffer.BlockCopy(pixels, ((y + top) * width + left) * 4, crop, y * w * 4, w * 4);
        for (int i = 0; i < alpha.Length; i++)
        {
            rgb[i * 3] = crop[i * 4 + 2]; rgb[i * 3 + 1] = crop[i * 4 + 1];
            rgb[i * 3 + 2] = crop[i * 4]; alpha[i] = crop[i * 4 + 3];
        }
        var preview = BitmapSource.Create(w, h, 96, 96, PixelFormats.Bgra32, null, crop, w * 4);
        preview.Freeze();
        return new(preview, rgb, alpha);
    }
}

// Bounds use fractions of the visible, rotated page with the origin at top left.
internal sealed record SignatureMark(int Page, SignatureImage Ink, Rect Bounds);

internal sealed class PdfFile : IDisposable
{
    readonly string file;
    readonly FileStream source;
    readonly IRandomAccessStream input;
    readonly PreviewDocument preview;
    internal int Count => (int)preview.PageCount;

    PdfFile(string path, FileStream stream, IRandomAccessStream input, PreviewDocument preview)
    {
        file = path; source = stream; this.input = input; this.preview = preview;
    }

    internal static async Task<PdfFile> Open(string path)
    {
        var stream = File.Open(path, FileMode.Open, FileAccess.Read, FileShare.Read);
        var input = stream.AsRandomAccessStream();
        try
        {
            var preview = await PreviewDocument.LoadFromStreamAsync(input);
            if (preview.IsPasswordProtected) throw new InvalidDataException(L.PdfLocked);
            if (preview.PageCount == 0) throw new InvalidDataException(L.PdfError);
            return new(path, stream, input, preview);
        }
        catch (Exception ex)
        {
            input.Dispose(); stream.Dispose();
            if (ex is InvalidDataException) throw;
            throw new InvalidDataException(L.PdfError, ex);
        }
    }

    public void Dispose() { input.Dispose(); source.Dispose(); }

    internal async Task<BitmapSource> Render(int index)
    {
        using var page = preview.GetPage((uint)index);
        using var buffer = new InMemoryRandomAccessStream();
        var size = page.Size;
        double scale = 2400 / Math.Max(size.Width, size.Height);
        await page.RenderToStreamAsync(buffer, new Windows.Data.Pdf.PdfPageRenderOptions
        {
            DestinationWidth = (uint)Math.Max(1, Math.Round(size.Width * scale)),
            DestinationHeight = (uint)Math.Max(1, Math.Round(size.Height * scale))
        });
        buffer.Seek(0);
        using var reader = buffer.AsStreamForRead();
        var bitmap = BitmapFrame.Create(reader, BitmapCreateOptions.PreservePixelFormat, BitmapCacheOption.OnLoad);
        bitmap.Freeze();
        return bitmap;
    }

    internal string Save(IReadOnlyList<SignatureMark> marks)
    {
        if (marks.Count == 0) throw new InvalidOperationException(L.BlankInk);
        using var document = PdfReader.Open(file, PdfDocumentOpenMode.Modify);
        if (document.SecuritySettings.IsEncrypted || document.Internals.GetAllObjects().OfType<PdfDictionary>()
            .Any(d => d.Elements.ContainsKey("/ByteRange") || d.Elements.GetName("/Type") == "/Sig"))
            throw new InvalidDataException(L.PdfLocked);
        if (document.PageCount != Count) throw new InvalidDataException(L.PdfError);
        document.Version = Math.Max(14, document.Version);
        var cache = new Dictionary<SignatureImage, PdfDictionary>();
        foreach (var group in marks.GroupBy(mark => mark.Page))
        {
            var page = document.Pages[group.Key];
            var resources = page.Resources.Elements;
            var images = resources.GetDictionary("/XObject");
            if (images == null) resources["/XObject"] = images = new PdfDictionary(document);
            var commands = new StringBuilder();
            foreach (var mark in group)
            {
                if (!cache.TryGetValue(mark.Ink, out var image))
                {
                    var mask = ImageObject(document, mark.Ink, true);
                    image = ImageObject(document, mark.Ink, false);
                    image.Elements["/SMask"] = mask.Reference!;
                    cache.Add(mark.Ink, image);
                }
                string id = "/Orbit" + Guid.NewGuid().ToString("N");
                images.Elements[id] = image.Reference!;
                commands.Append(Matrix(page, mark.Bounds)).Append(' ').Append(id).Append(" Do Q\n");
            }
            page.Contents.AppendContent().CreateStream(Encoding.ASCII.GetBytes(commands.ToString()));
        }
        return FileTools.WriteCopy(file, "-signed", ".pdf", path => document.Save(path));
    }

    static PdfDictionary ImageObject(PdfDocument doc, SignatureImage ink, bool mask)
    {
        var obj = new PdfDictionary(doc);
        doc.Internals.AddObject(obj);
        var fields = obj.Elements;
        fields.SetName("/Type", "/XObject");
        fields.SetName("/Subtype", "/Image");
        fields.SetInteger("/Width", ink.Width);
        fields.SetInteger("/Height", ink.Height);
        fields.SetInteger("/BitsPerComponent", 8);
        fields.SetName("/ColorSpace", mask ? "/DeviceGray" : "/DeviceRGB");
        fields.SetName("/Filter", "/FlateDecode");
        using var bytes = new MemoryStream();
        using (var zip = new ZLibStream(bytes, CompressionLevel.Fastest, true))
            zip.Write(mask ? ink.Alpha : ink.Rgb);
        obj.CreateStream(bytes.ToArray());
        return obj;
    }

    static string Matrix(PdfPage page, Rect bounds)
    {
        var box = page.MediaBox;
        var crop = page.CropBoxReadOnly;
        double x = box.X1, y = box.Y1, right = box.X2, top = box.Y2;
        if (crop.Width > 0 && crop.Height > 0)
        {
            x = Math.Max(x, crop.X1); y = Math.Max(y, crop.Y1);
            right = Math.Min(right, crop.X2); top = Math.Min(top, crop.Y2);
        }
        double w = right - x, h = top - y;
        int angle = (page.Rotate % 360 + 360) % 360;
        Point Map(double u, double v) => angle switch
        {
            0 => new(x + w * u, top - h * v),
            90 => new(x + w * v, y + h * u),
            180 => new(right - w * u, y + h * v),
            270 => new(right - w * v, top - h * u),
            _ => throw new InvalidDataException(L.PdfError)
        };
        var p = Map(bounds.Left, bounds.Bottom);
        var a = Map(bounds.Right, bounds.Bottom) - p;
        var b = Map(bounds.Left, bounds.Top) - p;
        return FormattableString.Invariant($"q {a.X:0.######} {a.Y:0.######} {b.X:0.######} {b.Y:0.######} {p.X:0.######} {p.Y:0.######} cm");
    }
}
