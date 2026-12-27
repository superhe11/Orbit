using System.Windows.Controls.Primitives;
using System.Windows.Shapes;
namespace Orbit;

public partial class Editor
{
    internal Sketch? sketch;
    Tool current;
    readonly List<Button> tools = new();
    readonly Slider size = new() { Minimum = 1, Maximum = 86, Value = 4, Width = 124, Margin = new Thickness(9, 0, 0, 0), VerticalAlignment = VerticalAlignment.Center, IsSnapToTickEnabled = true, IsMoveToPointEnabled = true };
    readonly double[] widths = { 4, 22, 4, 5, 4, 4, 46, 32 };
    readonly Ellipse outline = new()
    {
        Stroke = Brushes.White,
        StrokeThickness = 1.3,
        IsHitTestVisible = false,
        Effect = new System.Windows.Media.Effects.DropShadowEffect { BlurRadius = 2, ShadowDepth = 0, Opacity = .95 }
    };
    Button? undo, redo, custom;
    Popup? picker;
    readonly (string title, string geometry)[] actions ={
        (L.Brush,"M4,16 L16,4 Q18,2 20,4 Q22,6 20,8 L8,20 L3,21 Z M14,6 L18,10 M4,16 L8,20"),
        (L.Marker,"M3,20 H13 M5,16 L16,5 L20,9 L9,20 M10,11 L14,15 M16,5 L18,3 L22,7 L20,9"),
        (L.Line,"M4,20 L20,4"),
        (L.Arrow,"M4,20 L20,4 M8,4 H20 V16"),
        (L.Rectangle,"M3,5 H21 V19 H3 Z"),
        (L.Oval,"M22,12 A10,8 0 1 1 2,12 A10,8 0 1 1 22,12 Z"),
        (L.Blur,"M12,2 C10,6 4.5,10 4.5,14.2 A7.5,7.5 0 0 0 19.5,14.2 C19.5,10 14,6 12,2 Z M8,14 A4,4 0 0 0 12,18"),
        (L.Eraser,"M3,14 L14,3 Q15,2 16,3 L22,9 L11,20 H8 L3,15 Z M8,9 L15,16 M10,20 H22")
    };
    void BuildDrawingTools()
    {
        sketch = new Sketch(source);
        for (int i = 0; i < actions.Length; i++)
        {
            int n = i;
            var (title, geometry) = actions[i];
            var icon = new System.Windows.Shapes.Path
            {
                Data = Geometry.Parse(geometry),
                StrokeThickness = 1.7,
                StrokeLineJoin = PenLineJoin.Round,
                StrokeStartLineCap = PenLineCap.Round,
                StrokeEndLineCap = PenLineCap.Round,
                Width = 24,
                Height = 24,
                Stretch = Stretch.None
            };
            var button = new Button { Width = 36, Height = 36, Padding = new Thickness(0), Content = icon, ToolTip = title, Margin = new Thickness(0, 0, i == 1 || i == 5 ? 9 : 3, 0) };
            System.Windows.Automation.AutomationProperties.SetName(button, title);
            button.Click += (_, _) => Use((Tool)n);
            DrawingTools.Children.Add(button); tools.Add(button);
        }
        size.ToolTip = L.Thickness; size.AutoToolTipPlacement = AutoToolTipPlacement.BottomRight;
        size.ValueChanged += (_, _) => widths[(int)current] = size.Value;
        DrawingTools.Children.Add(size);
        undo = Add(L.Undo, Undo); undo.ToolTip = "Ctrl+Z";
        redo = Add("", Redo); redo.ToolTip = L.Redo;
        redo.Width = 36; redo.Height = 34; redo.Padding = new Thickness();
        redo.Content = new System.Windows.Shapes.Path { Data = Geometry.Parse("M2,15 Q2,6 10,6 H18 M12,1 L18,6 12,12"), Stroke = Brushes.White, StrokeThickness = 1.6 };
        Use(Tool.Pen);
        RefreshDrawing();
    }
    void Use(Tool tool)
    {
        current = tool;
        size.Value = widths[(int)current];
        for (int i = 0; i < tools.Count; i++)
        {
            bool active = i == (int)tool;
            tools[i].Background = active ? Ink("E9EAEB") : Brushes.Transparent;
            ((System.Windows.Shapes.Path)tools[i].Content).Stroke = active ? Ink("242529") : Ink("E5E5E6");
        }
        UpdateOutline();
    }
    void OpenPicker()
    {
        if (custom == null) return;
        picker = new Popup
        {
            PlacementTarget = custom,
            Placement = PlacementMode.Top,
            StaysOpen = false,
            AllowsTransparency = true,
            Child = new ColorPicker(color, SetColor),
            VerticalOffset = -8
        };
        picker.IsOpen = true;
    }
    internal void RefreshDrawing()
    {
        if (sketch == null) return;
        Photo.Source = sketch.Display();
        Save.IsEnabled = undo!.IsEnabled = sketch.CanUndo;
        redo!.IsEnabled = sketch.CanRedo;
    }
    void UpdateOutline()
    {
        if (sketch == null || !Layer.IsMouseOver) return;
        var pt = Mouse.GetPosition(Layer);
        if (!Layer.Children.Contains(outline)) Layer.Children.Add(outline);
        double diameter = Math.Max(4, size.Value);
        outline.Width = outline.Height = diameter;
        Canvas.SetLeft(outline, pt.X - diameter / 2); Canvas.SetTop(outline, pt.Y - diameter / 2);
    }
    void PenLeave(object sender, MouseEventArgs e) => Layer.Children.Remove(outline);
    void EndStroke(object sender, MouseEventArgs e)
    {
        if (sketch == null) return;
        sketch.Commit(); RefreshDrawing();
    }
    void Redo()
    {
        if (sketch == null || Layer.IsMouseCaptured) return;
        sketch.Redo(); RefreshDrawing();
    }
    void Keys(object sender, KeyEventArgs e)
    {
        if (picker?.IsOpen == true)
        {
            if (e.Key == Key.Escape) { picker.IsOpen = false; e.Handled = true; }
            return;
        }
        if (e.Key == Key.Escape) { Close(); return; }
        if (!Keyboard.Modifiers.HasFlag(ModifierKeys.Control) || op is not ("pen" or "hide")) return;
        if (e.Key == Key.Z && !Keyboard.Modifiers.HasFlag(ModifierKeys.Shift)) { Undo(); e.Handled = true; }
        else if (e.Key is Key.Y or Key.Z) { Redo(); e.Handled = true; }
    }
}
