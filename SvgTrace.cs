using System.Globalization;
using System.Text;
namespace Orbit;

// Trace boundaries between flat colour regions. Transparent holes share the same
// compound path as their surroundings, and are cut out with even-odd filling.
internal static class SvgTrace
{
    const int PaletteLimit = 96;
    static readonly CultureInfo Inv = CultureInfo.InvariantCulture;
    public static byte[] Encode(SKBitmap source)
    {
        int width = source.Width, height = source.Height;
        double scale = Math.Min(1, Math.Min(2400d / Math.Max(width, height), Math.Sqrt(1_200_000d / width / height)));
        int w = Math.Max(1, (int)Math.Round(width * scale)), h = Math.Max(1, (int)Math.Round(height * scale));
        using var reduced = scale < 1 ? source.Resize(new SKImageInfo(w, h), new SKSamplingOptions(SKFilterMode.Linear)) : null;
        if (scale < 1 && reduced == null) throw new IOException(L.SvgMemory);
        var pixels = (reduced ?? source).Pixels;
        var palette = Quantize(pixels);
        int stride = w + 2;
        var cells = new byte[stride * (h + 2)];
        for (int y = 0; y < h; y++)
            for (int x = 0; x < w; x++)
            {
                var pixel = pixels[y * w + x];
                if (pixel.Alpha != 0) cells[(y + 1) * stride + x + 1] = palette.map[Key(pixel, palette.exact)];
            }
        var contours = Trace(cells, stride, h, palette.colors.Count);
        var svg = new StringBuilder();
        svg.Append(Inv, $"<svg xmlns=\"http://www.w3.org/2000/svg\" width=\"{width}\" height=\"{height}\" viewBox=\"0 0 {w} {h}\" preserveAspectRatio=\"none\" fill-rule=\"evenodd\">\n");
        for (int i = 1; i < palette.colors.Count; i++)
        {
            if (contours[i].Length == 0) continue;
            var color = palette.colors[i];
            svg.Append(Inv, $"<path fill=\"#{color.Red:X2}{color.Green:X2}{color.Blue:X2}\"");
            if (color.Alpha < 255) svg.Append(Inv, $" fill-opacity=\"{color.Alpha / 255d:0.####}\"");
            svg.Append(" d=\"").Append(contours[i]).Append("\"/>\n");
        }
        svg.Append("</svg>");
        return Encoding.UTF8.GetBytes(svg.ToString());
    }

    static uint Key(SKColor c, bool exact) => exact ? (uint)c : ((uint)c & 0xF0F8F8F8);
    sealed class Bin(uint key)
    {
        public readonly uint Key = key;
        public long R, G, B, A;
        public int Count;
        public void Add(SKColor c) { R += c.Red; G += c.Green; B += c.Blue; A += c.Alpha; Count++; }
        public int Value(int axis) => (int)((axis switch { 0 => R, 1 => G, 2 => B, _ => A }) / Count);
    }
    static (List<SKColor> colors, Dictionary<uint, byte> map, bool exact) Quantize(SKColor[] pixels)
    {
        bool exact = pixels.Where(c => c.Alpha > 0).Distinct().Take(PaletteLimit + 1).Count() <= PaletteLimit;
        var hist = new Dictionary<uint, Bin>();
        foreach (var c in pixels)
        {
            if (c.Alpha == 0) continue;
            uint key = Key(c, exact);
            if (!hist.TryGetValue(key, out var bin)) hist[key] = bin = new Bin(key);
            bin.Add(c);
        }
        var colors = new List<SKColor> { SKColors.Transparent };
        var map = new Dictionary<uint, byte>();
        if (hist.Count == 0) return (colors, map, exact);
        // Median cut favours large, high-contrast ranges while retaining small details.
        var queue = new PriorityQueue<(Bin[] items, int axis), double>();
        void Enqueue(Bin[] items)
        {
            int best = 0, axis = 0;
            for (int n = 0; n < 4; n++)
            {
                int range = items.Max(p => p.Value(n)) - items.Min(p => p.Value(n));
                if (range > best) { best = range; axis = n; }
            }
            queue.Enqueue((items, axis), -best * Math.Sqrt(items.Sum(b => b.Count)));
        }
        Enqueue(hist.Values.ToArray());
        while (queue.Count < Math.Min(PaletteLimit, hist.Count))
        {
            var (items, axis) = queue.Dequeue();
            if (items.Length < 2) { Enqueue(items); break; }
            Array.Sort(items, (a, b) => a.Value(axis).CompareTo(b.Value(axis)));
            int half = items.Sum(p => p.Count) / 2, split = 0;
            do { half -= items[split++].Count; } while (split < items.Length - 1 && half > 0);
            Enqueue(items[..split]); Enqueue(items[split..]);
        }
        while (queue.Count > 0)
        {
            var group = queue.Dequeue().items;
            int n = group.Sum(p => p.Count);
            byte Avg(Func<Bin, long> channel) => (byte)((group.Sum(channel) + n / 2) / n);
            foreach (var b in group) map[b.Key] = (byte)colors.Count;
            colors.Add(new SKColor(Avg(b => b.R), Avg(b => b.G), Avg(b => b.B), Avg(b => b.A)));
        }
        return (colors, map, exact);
    }
    static StringBuilder[] Trace(byte[] cells, int stride, int h, int count)
    {
        var paths = Enumerable.Range(0, count).Select(_ => new StringBuilder()).ToArray();
        // Clockwise edges: top, right, bottom, left. Follow each edge once.
        int[] step = { 1, stride, -1, -stride }, outside = { -stride, 1, stride, -1 }, corner = { 0, 1, stride + 1, stride };
        var seen = new byte[cells.Length];
        for (int y = 1; y <= h; y++) for (int x = 1; x < stride - 1; x++)
        {
            int start = y * stride + x; byte color = cells[start];
            if (color == 0) continue;
            for (int edge = 0; edge < 4; edge++)
            {
                if (cells[start + outside[edge]] == color || (seen[start] & (1 << edge)) != 0) continue;
                int cell = start, dir = edge, v = start + corner[edge];
                var path = paths[color];
                path.Append('M').Append(v % stride - 1).Append(' ').Append(v / stride - 1);
                do
                {
                    seen[cell] |= (byte)(1 << dir);
                    int next = cell + step[dir], old = dir;
                    if (cells[next] != color) dir = (dir + 1) & 3;
                    else if (cells[next + outside[dir]] == color)
                    {
                        cell = next + outside[dir]; dir = (dir + 3) & 3;
                    }
                    else cell = next;
                    if (cell == start && dir == edge) break;
                    if (old != dir)
                    {
                        v = cell + corner[dir];
                        if ((old & 1) == 0) path.Append('H').Append(v % stride - 1);
                        else path.Append('V').Append(v / stride - 1);
                    }
                } while (true);
                path.Append('Z');
            }
        }
        return paths;
    }
}
