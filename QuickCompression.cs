namespace Orbit;

internal static class QuickCompression
{
    internal static readonly int[] Reductions = { 20, 40, 60 };
    internal const int Custom = 3;
    // The bare sector is the middle preset. Only the explicit custom choice opens a dialog.
    internal static int Reduction(int option) => Reductions[option < 0 ? 1 : option];
    internal static byte[] Encode(SKBitmap source, long original, int percent)
    {
        long target = original * (100 - percent) / 100;
        using var flat = Images.Flatten(source);
        byte[]? best = null;
        int low = 10, high = 96;
        // Bound by actual output bytes, keeping the pixel dimensions unchanged.
        while (low <= high)
        {
            int quality = (low + high) / 2;
            using var sample = flat.Encode(SKEncodedImageFormat.Jpeg, quality)
                ?? throw new IOException(L.JpegEncodingFailed);
            if (sample.Size <= target)
            {
                best = sample.ToArray();
                low = quality + 1;
            }
            else high = quality - 1;
        }
        return best ?? throw new InvalidDataException(L.TargetFailed(percent));
    }
}
