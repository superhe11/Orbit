using System.Windows.Ink;

namespace Orbit;

public partial class SignWindow : Window
{
    readonly PdfFile pdf;
    readonly List<SignatureMark> marks = [];
    readonly Stack<SignatureMark[]> history = new();
    int page, selected = -1;
    double zoom = 1;
    bool working, resizing;
    SignatureImage? last;
    SignatureMark? origin;
    Point start;
    internal string? Output { get; private set; }

    internal SignWindow(PdfFile pdf)
    {
        InitializeComponent();
        this.pdf = pdf;
        Title = Heading.Text = L.SignPdf;
        Width = Math.Min(Width, SystemParameters.WorkArea.Width);
        Height = Math.Min(Height, SystemParameters.WorkArea.Height);
        Controls.Width = Math.Max(675, Width - 72);
        Total.Text = "/ " + pdf.Count;
        Draw.Content = L.DrawSignature;
        Import.Content = L.LoadSignature;
        Again.Content = L.RepeatSignature;
        Save.Content = L.SaveCopy;
        PadTitle.Text = L.Signature;
        Insert.Content = L.Insert;
        Clear.Content = L.ClearInk;
        Black.ToolTip = L.Black;
        Blue.ToolTip = L.Russian ? "Синий" : "Blue";
        Exit.ToolTip = PadExit.ToolTip = L.Close;
        Undo.ToolTip = UndoInk.ToolTip = L.Undo;
        Delete.ToolTip = L.DeleteInk;
        Prev.ToolTip = L.PrevPage;
        Next.ToolTip = L.NextPage;
        Number.ToolTip = L.Page;
        Minus.ToolTip = L.ZoomOut;
        Plus.ToolTip = L.ZoomIn;
        Pad.Strokes.StrokesChanged += (_, _) => UpdatePad();
        ChangePen(Black, new RoutedEventArgs());
        Loaded += async (_, _) => await LoadPage(0);
        PreviewKeyDown += Keys;
        Closing += (_, e) => { if (working) e.Cancel = true; };
    }

    void StartDrag(object sender, MouseButtonEventArgs e)
    {
        if (e.LeftButton == MouseButtonState.Pressed && (e.OriginalSource == sender || e.OriginalSource == Heading)) DragMove();
    }

    void UpdateActions()
    {
        Prev.IsEnabled = page > 0;
        Next.IsEnabled = page + 1 < pdf.Count;
        Number.Text = (page + 1).ToString();
        Delete.IsEnabled = selected >= 0;
        Again.IsEnabled = last != null;
        Undo.IsEnabled = history.Count > 0;
        Save.IsEnabled = marks.Count > 0;
        Plus.IsEnabled = zoom < 3;
        Minus.IsEnabled = zoom > 1;
    }

    void SetWorking(bool value)
    {
        working = value;
        Main.IsEnabled = !value;
        Cursor = value ? Cursors.Wait : Cursors.Arrow;
        if (value) Error.Visibility = Visibility.Collapsed;
    }

    void ShowError(string text)
    {
        Error.Text = text; Error.Visibility = Visibility.Visible;
    }

    async Task LoadPage(int index)
    {
        if (working || index < 0 || index >= pdf.Count) return;
        SetWorking(true);
        try
        {
            var image = await pdf.Render(index);
            page = index;
            selected = -1;
            PageImage.Source = image;
            Fit();
            Viewer.ScrollToTop();
            Viewer.ScrollToLeftEnd();
        }
        catch (Exception) { ShowError(L.PdfError); }
        finally
        {
            UpdateActions();
            Controls.IsEnabled = PageImage.Source != null;
            SetWorking(false);
        }
    }

    void Fit()
    {
        if (PageImage.Source is not BitmapSource bitmap) return;
        double scale = zoom * Math.Min((Viewer.ActualWidth - 24) / bitmap.PixelWidth, (Viewer.ActualHeight - 24) / bitmap.PixelHeight);
        Sheet.Width = Math.Max(1, Math.Round(scale * bitmap.PixelWidth));
        Sheet.Height = Math.Max(1, Math.Round(scale * bitmap.PixelHeight));
        Redraw();
    }

    async void Previous(object sender, RoutedEventArgs e) => await LoadPage(page - 1);
    async void Following(object sender, RoutedEventArgs e) => await LoadPage(page + 1);
    void SelectNumber(object sender, KeyboardFocusChangedEventArgs e) => Number.SelectAll();
    async void Jump(object sender, KeyEventArgs e)
    {
        if (e.Key != Key.Enter) return;
        e.Handled = true;
        if (int.TryParse(Number.Text, out int n) && n > 0 && n <= pdf.Count) await LoadPage(n - 1);
        Number.Text = (page + 1).ToString();
        Viewer.Focus();
    }

    void ZoomIn(object sender, RoutedEventArgs e) => Zoom(0.5);
    void ZoomOut(object sender, RoutedEventArgs e) => Zoom(-0.5);
    void Zoom(double delta)
    {
        if (working || PageImage.Source == null) return;
        double x = (Viewer.HorizontalOffset + Viewer.ViewportWidth / 2) / Math.Max(1, Viewer.ExtentWidth);
        double y = (Viewer.VerticalOffset + Viewer.ViewportHeight / 2) / Math.Max(1, Viewer.ExtentHeight);
        if (selected >= 0)
        {
            var r = marks[selected].Bounds;
            x = r.Left + r.Width / 2; y = r.Top + r.Height / 2;
        }
        zoom = Math.Clamp(zoom + delta, 1, 3);
        Fit();
        Viewer.UpdateLayout();
        Viewer.ScrollToHorizontalOffset(x * Viewer.ExtentWidth - Viewer.ViewportWidth / 2);
        Viewer.ScrollToVerticalOffset(y * Viewer.ExtentHeight - Viewer.ViewportHeight / 2);
    }

    void ChangePen(object sender, RoutedEventArgs e)
    {
        bool blue = sender == Blue;
        Pad.DefaultDrawingAttributes = new DrawingAttributes
        {
            Width = 2.4, Height = 2.4, FitToCurve = true, IgnorePressure = true,
            Color = Hex(blue ? "244DAF" : "17181B")
        };
        Blue.Content = blue ? "✓" : "";
        Black.Content = blue ? "" : "✓";
    }

    void StartDrawing(object sender, RoutedEventArgs e)
    {
        Pad.Strokes.Clear();
        PadOverlay.Visibility = Visibility.Visible;
        Main.IsEnabled = false;
        UpdatePad(); Pad.Focus();
    }
    void UpdatePad() => Insert.IsEnabled = Clear.IsEnabled = UndoInk.IsEnabled = Pad.Strokes.Count > 0;
    void ClearPad(object sender, RoutedEventArgs e) => Pad.Strokes.Clear();
    void UndoStroke(object sender, RoutedEventArgs e)
    {
        if (Pad.Strokes.Count > 0) Pad.Strokes.RemoveAt(Pad.Strokes.Count - 1);
    }
    void ClosePad(object sender, RoutedEventArgs e)
    {
        PadOverlay.Visibility = Visibility.Collapsed;
        Main.IsEnabled = true;
        Pad.Strokes.Clear();
    }
    internal static SignatureImage DrawInk(StrokeCollection strokes, double width, double height)
    {
        var ink = new DrawingVisual();
        using (var dc = ink.RenderOpen()) strokes.Draw(dc);
        var bmp = new RenderTargetBitmap((int)(width * 3), (int)(height * 3), 288, 288, PixelFormats.Pbgra32);
        bmp.Render(ink);
        return SignatureImage.FromBitmap(bmp, false);
    }
    void InsertInk(object sender, RoutedEventArgs e)
    {
        try
        {
            var ink = DrawInk(Pad.Strokes, Pad.ActualWidth, Pad.ActualHeight);
            ClosePad(sender, e);
            Add(ink);
        }
        catch (InvalidDataException ex) { ClosePad(sender, e); ShowError(ex.Message); }
    }
    async void LoadInk(object sender, RoutedEventArgs e)
    {
        var picker = new Microsoft.Win32.OpenFileDialog
        {
            Title = L.Signature, Filter = $"{L.ImageFilter}|{Images.Pattern}", AddToRecent = false
        };
        if (picker.ShowDialog(this) != true) return;
        var file = picker.FileName;
        SetWorking(true);
        try { Add(await Task.Run(() => SignatureImage.Import(file))); }
        catch (Exception ex) { ShowError(ex.Message); }
        finally { SetWorking(false); }
    }
    void Repeat(object sender, RoutedEventArgs e)
    {
        if (last != null) Add(last);
    }

    void Remember() => history.Push(marks.ToArray());
    internal void Add(SignatureImage ink)
    {
        Error.Visibility = Visibility.Collapsed;
        Remember();
        last = ink;
        double aspect = (double)ink.Width / ink.Height;
        double w = Math.Min(Sheet.Width * .25, Sheet.Height * .15 * aspect), h = w / aspect;
        var center = Viewer.TranslatePoint(new Point(Viewer.ActualWidth / 2, Viewer.ActualHeight / 2), Sheet);
        double x = Math.Clamp(center.X - w / 2, 0, Sheet.Width - w);
        double y = Math.Clamp(center.Y - h / 2, 0, Sheet.Height - h);
        var bounds = new Rect(x / Sheet.Width, y / Sheet.Height, w / Sheet.Width, h / Sheet.Height);
        while (marks.Any(m => m.Page == page && m.Bounds == bounds) && bounds.Bottom + bounds.Height + .02 <= 1)
            bounds.Y += bounds.Height + .02;
        marks.Add(new(page, ink, bounds));
        selected = marks.Count - 1;
        Redraw();
    }
    void DeleteMark(object sender, RoutedEventArgs e)
    {
        if (selected < 0) return;
        Remember(); marks.RemoveAt(selected); selected = -1; Redraw();
    }
    async void UndoEdit(object sender, RoutedEventArgs e)
    {
        if (!history.TryPop(out var previous)) return;
        var changed = marks.Except(previous).Concat(previous.Except(marks)).FirstOrDefault();
        marks.Clear(); marks.AddRange(previous);
        selected = -1;
        if (changed != null && changed.Page != page) await LoadPage(changed.Page);
        else Redraw();
    }

    Rect ScreenRect(Rect r) => new(r.X * Sheet.Width, r.Y * Sheet.Height, r.Width * Sheet.Width, r.Height * Sheet.Height);
    void Redraw()
    {
        Layer.Children.Clear();
        for (int i = 0; i < marks.Count; ++i)
        {
            var mark = marks[i];
            if (mark.Page != page) continue;
            var r = ScreenRect(mark.Bounds);
            var image = new Image { Source = mark.Ink.Preview, Width = r.Width, Height = r.Height, Stretch = Stretch.Fill, Cursor = Cursors.SizeAll };
            Canvas.SetLeft(image, r.X); Canvas.SetTop(image, r.Y);
            Layer.Children.Add(image);
        }
        if (selected >= 0)
        {
            var r = ScreenRect(marks[selected].Bounds);
            var outline = new Border { Width = r.Width + 6, Height = r.Height + 6, BorderBrush = Ink("3974DD"), BorderThickness = new Thickness(1.3), IsHitTestVisible = false };
            Canvas.SetLeft(outline, r.X - 3); Canvas.SetTop(outline, r.Y - 3); Layer.Children.Add(outline);
            var handle = new Border { Width = 14, Height = 14, CornerRadius = new CornerRadius(7), Background = Ink("3974DD"), BorderThickness = new Thickness(1.5), BorderBrush = Brushes.White, Cursor = Cursors.SizeNWSE };
            Canvas.SetLeft(handle, r.Right - 5); Canvas.SetTop(handle, r.Bottom - 5); Layer.Children.Add(handle);
        }
        UpdateActions();
    }
    void ChooseMark(object sender, MouseButtonEventArgs e)
    {
        start = e.GetPosition(Layer);
        resizing = selected >= 0 && (start - ScreenRect(marks[selected].Bounds).BottomRight).Length <= 14;
        if (!resizing) selected = marks.FindLastIndex(m => m.Page == page && ScreenRect(m.Bounds).Contains(start));
        if (selected >= 0)
        {
            origin = marks[selected]; last = origin.Ink;
            Layer.CaptureMouse();
        }
        Viewer.Focus(); Redraw(); e.Handled = true;
    }
    void MoveMark(object sender, MouseEventArgs e)
    {
        if (origin == null || !Layer.IsMouseCaptured || selected < 0) return;
        Vector delta = e.GetPosition(Layer) - start;
        Rect r = origin.Bounds;
        if (resizing)
        {
            double max = Math.Min((1 - r.Left) / r.Width, (1 - r.Top) / r.Height);
            var diagonal = new Vector(Sheet.Width * r.Width, Sheet.Height * r.Height);
            double scale = 1 + (delta * diagonal) / diagonal.LengthSquared;
            scale = Math.Clamp(scale, Math.Min(max, .035 / r.Width), max);
            r.Width *= scale; r.Height *= scale;
        }
        else
        {
            r.X = Clamp(r.X + delta.X / Sheet.Width, 0, 1 - r.Width);
            r.Y = Clamp(r.Y + delta.Y / Sheet.Height, 0, 1 - r.Height);
        }
        marks[selected] = origin with { Bounds = r };
        Redraw();
    }
    void EndMove(object sender, MouseEventArgs e)
    {
        if (origin != null && selected >= 0 && marks[selected] != origin)
        {
            var snapshot = marks.ToArray();
            snapshot[selected] = origin;
            history.Push(snapshot);
        }
        origin = null;
        if (Layer.IsMouseCaptured) Layer.ReleaseMouseCapture();
        UpdateActions();
    }
    void Keys(object sender, KeyEventArgs e)
    {
        if (working || origin != null) return;
        if (e.Key == Key.Escape)
        {
            if (PadOverlay.IsVisible) ClosePad(sender, e); else Close();
        }
        else if (e.Key == Key.Z && Keyboard.Modifiers == ModifierKeys.Control)
        {
            if (PadOverlay.IsVisible) UndoStroke(sender, e); else UndoEdit(sender, e);
        }
        else if (PadOverlay.IsVisible || Number.IsKeyboardFocusWithin) return;
        else if (e.Key == Key.Delete) DeleteMark(sender, e);
        else if (e.Key == Key.PageDown) Following(sender, e);
        else if (e.Key == Key.PageUp) Previous(sender, e);
        else return;
        e.Handled = true;
    }
    void Cancel(object sender, RoutedEventArgs e) => Close();
    async void SavePdf(object sender, RoutedEventArgs e)
    {
        if (marks.Count == 0 || working) return;
        SetWorking(true);
        try
        {
            var snapshot = marks.ToArray();
            Output = await Task.Run(() => pdf.Save(snapshot));
        }
        catch (Exception ex) { ShowError(ex.Message); }
        finally { SetWorking(false); }
        if (Output != null) DialogResult = true;
    }
}
