using Microsoft.ML.OnnxRuntime;

namespace Orbit;

internal static class Cutout
{
    const int Side = 1024, Plane = Side * Side;

    // Preserve existing cutouts, including soft edges. An unused alpha channel
    // in an opaque PNG must not bypass segmentation.
    internal static bool HasAlphaMask(SKBitmap src)
    {
        if (src.AlphaType == SKAlphaType.Opaque) return false;
        using var pixmap = src.PeekPixels();
        var pixels = pixmap.GetPixelSpan<SKColor>();
        int minimum = Math.Max(1, src.Width * src.Height / 500), clear = 0;
        foreach (var pixel in pixels) if (pixel.Alpha < 245 && ++clear >= minimum) return true;
        return false;
    }

    internal static SKBitmap Extract(SKBitmap src, bool force = false)
    {
        if (!force && HasAlphaMask(src)) return src.Copy();
        using var mask = Predict(src);
        using var full = mask.Resize(new SKImageInfo(src.Width, src.Height, SKColorType.Alpha8, SKAlphaType.Premul), new SKSamplingOptions(SKFilterMode.Linear));
        var result = new SKBitmap(src.Width, src.Height, SKColorType.Bgra8888, SKAlphaType.Premul);
        using var canvas = new SKCanvas(result);
        canvas.Clear(SKColors.Transparent);
        canvas.DrawBitmap(src, 0, 0);
        using var paint = new SKPaint { BlendMode = SKBlendMode.DstIn, Color = SKColors.White };
        canvas.DrawBitmap(full, 0, 0, paint);
        return result;
    }

    static SKBitmap Predict(SKBitmap src)
    {
        using var stream = typeof(Cutout).Assembly.GetManifestResourceStream("Orbit.ISNet")
            ?? throw new InvalidDataException(L.MissingModel);
        var model = GC.AllocateUninitializedArray<byte>((int)stream.Length);
        stream.ReadExactly(model);
        using var options = new SessionOptions
        {
            IntraOpNumThreads = Math.Clamp(Environment.ProcessorCount / 2, 1, 6),
            InterOpNumThreads = 1,
            EnableCpuMemArena = false
        };
        // This is a tray utility. Release the session and weights after each image.
        using var session = new InferenceSession(model, options);
        using var image = src.Resize(new SKImageInfo(Side, Side, SKColorType.Bgra8888, SKAlphaType.Premul), new SKSamplingOptions(SKFilterMode.Linear));
        float[] data = new float[Plane * 3];
        var pixels = image.Pixels;
        for (int i = 0; i < Plane; i++)
        {
            data[i] = pixels[i].Red / 255f - .5f;
            data[i + Plane] = pixels[i].Green / 255f - .5f;
            data[i + 2 * Plane] = pixels[i].Blue / 255f - .5f;
        }
        using var input = OrtValue.CreateTensorValueFromMemory(data, new long[] { 1, 3, Side, Side });
        using var runtime = new RunOptions();
        using var outputs = session.Run(runtime, new Dictionary<string, OrtValue> { { "input_image", input } }, new[] { "output_image" });
        var probabilities = outputs[0].GetTensorDataAsSpan<float>();
        var mask = new SKBitmap(Side, Side, SKColorType.Alpha8, SKAlphaType.Premul);
        using var map = mask.PeekPixels();
        var bytes = map.GetPixelSpan<byte>();
        int foreground = 0, background = 0;
        for (int i = 0; i < Plane; i++)
        {
            float v = probabilities[i];
            if (v > .55f) foreground++;
            if (v < .45f) background++;
            bytes[i] = (byte)Math.Clamp((v - .025f) * 255 / .95f + .5f, 0, 255);
        }
        if (foreground < 12 || background < 12)
        {
            mask.Dispose();
            throw new InvalidDataException(L.NoSubject);
        }
        mask.NotifyPixelsChanged();
        return mask;
    }
}
