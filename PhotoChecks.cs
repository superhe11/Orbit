namespace Orbit;

internal static class PhotoChecks
{
    internal static void Run(string dir, string photo, Action<bool, string> check)
    {
        using var sample = Images.Load(photo);
        byte[] jpg = Images.Encode(sample, "jpg", 90);
        using var opaque = SKBitmap.Decode(jpg);
        check(!Cutout.HasAlphaMask(opaque), "opaque input");
        var timer = System.Diagnostics.Stopwatch.StartNew();
        using var subject = Cutout.Extract(opaque);
        var pixels = subject.Pixels;
        int clear = pixels.Count(c => c.Alpha == 0), solid = pixels.Count(c => c.Alpha == 255);
        check(clear > pixels.Length / 100 && solid > pixels.Length / 100, $"mask {clear} clear {solid} solid in {timer.ElapsedMilliseconds}ms");
        using var kept = Cutout.Extract(subject);
        check(kept.Pixels.SequenceEqual(pixels), "reuse existing alpha");
        var original = opaque.Pixels;
        foreach (int k in new[] { 0, 1, 2, 3 })
        {
            byte[] data;
            if (k == 2)
            {
                var editor = new Editor(kept, "bg");
                editor.SetColor(new SKColor(40, 143, 199));
                editor.Close(); data = editor.Result();
            }
            else data = Program.BackgroundBytes(subject, k);
            File.WriteAllBytes(Path.Combine(dir, $"photo-{k}.png"), data);
            using var output = SKBitmap.Decode(data);
            var expected = k switch { 0 => SKColors.White, 1 => SKColors.Black, 2 => new SKColor(40, 143, 199), _ => SKColors.Transparent };
            var decoded = output.Pixels;
            bool valid = output.Width == opaque.Width && output.Height == opaque.Height;
            for (int i = 0; i < pixels.Length && valid; i++)
            {
                if (pixels[i].Alpha == 0) valid = k == 3 ? decoded[i].Alpha == 0 : decoded[i] == expected;
                else if (pixels[i].Alpha == 255) valid = decoded[i] == original[i];
                else valid = decoded[i].Alpha == (k == 3 ? pixels[i].Alpha : 255);
            }
            check(valid, $"photo output {k}");
        }
        foreach (int percent in QuickCompression.Reductions)
        {
            var quick = QuickCompression.Encode(opaque, jpg.Length, percent);
            check(quick.Length * 100L <= jpg.Length * (100L - percent), $"photo -{percent}% {jpg.Length} -> {quick.Length}");
        }
    }
}
