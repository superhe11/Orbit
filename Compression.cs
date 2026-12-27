namespace Orbit;

public partial class Editor
{
    internal Task Pending { get; private set; } = Task.CompletedTask;
    byte[]? compressed;
    long originalBytes;
    bool closed;
    readonly TextBlock comparison = new() { VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(14, 0, 0, 0), FontSize = 14 };
    internal Slider? qualitySlider;
    void Compression(long original, int initial, JpegFrame? encoded)
    {
        Ext = "jpg"; Quality = initial; originalBytes = original;
        qualitySlider = new Slider
        {
            Minimum = 10,
            Maximum = 100,
            Value = Quality,
            Width = 204,
            VerticalAlignment = VerticalAlignment.Center,
            IsMoveToPointEnabled = true,
            IsSnapToTickEnabled = true,
            ToolTip = L.JpegQuality
        };
        Tools.Children.Add(new TextBlock { Text = L.Quality, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 0, 8, 0) });
        Tools.Children.Add(qualitySlider); Tools.Children.Add(amount); Tools.Children.Add(comparison);
        amount.Width = 44;
        BuildPreview();
        ShowEncoded(encoded ?? new JpegFrame(Images.Encode(source, Ext, Quality)));
        qualitySlider.ValueChanged += (_, _) =>
        {
            Quality = (int)qualitySlider.Value;
            amount.Text = $"{Quality}%"; Save.IsEnabled = false; compressed = null;
            comparison.Text = "…"; comparison.Foreground = Ink("B8BABF");
            if (Pending.IsCompleted) Pending = Dispatcher.InvokeAsync(MeasureCompression).Task.Unwrap();
        };
    }
    async Task MeasureCompression()
    {
        // Coalesce drag events without waiting for the user to release the slider.
        try
        {
            while (!closed)
            {
                await Task.Delay(45);
                if (closed) return;
                int q = Quality;
                var frame = await Task.Run(() => new JpegFrame(Images.Encode(source, "jpg", q)));
                if (closed || q != Quality) { frame.Dispose(); continue; }
                ShowEncoded(frame);
                break;
            }
        }
        catch (Exception) { comparison.Text = L.JpegError; Save.IsEnabled = false; }
    }
    void ShowEncoded(JpegFrame frame)
    {
        jpeg?.Dispose();
        jpeg = frame;
        RefreshPreview();
        var encoded = frame.Bytes;
        amount.Text = $"{Quality}%";
        bool fits = Images.Smaller(originalBytes, encoded);
        string before = Images.Size(originalBytes), after = Images.Size(encoded.Length);
        if (before == after) { before = originalBytes.ToString("N0", L.Culture) + " " + L.Bytes; after = encoded.Length.ToString("N0", L.Culture) + " " + L.Bytes; }
        comparison.Text = $"{before} → {after}";
        comparison.Foreground = Ink(fits ? "D9DADD" : "FFA48E");
        Save.IsEnabled = fits; compressed = fits ? encoded : null;
    }
}
