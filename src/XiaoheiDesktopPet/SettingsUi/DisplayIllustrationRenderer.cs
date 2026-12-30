using System.Windows.Controls;
using System.Windows.Shapes;
using XiaoheiDesktopPet.Theme;

namespace XiaoheiDesktopPet.SettingsUi;

internal static class DisplayIllustrationRenderer
{
    private const double BoxHeight = 38;
    private const double BoxRadius = 6;
    private const double CanvasWidth = 110;
    private const double CanvasHeight = 38;

    public static UIElement CreateTaskbarInside()
    {
        var canvas = CreateCanvas();
        canvas.Children.Add(CreateTaskbarBar(y: 22, height: 12));
        AddMiniCatHead(canvas, centerX: 55, centerY: 24);
        return WrapBox(canvas);
    }

    public static UIElement CreateTaskbarAbove()
    {
        var canvas = CreateCanvas();
        canvas.Children.Add(CreateTaskbarBar(y: 24, height: 10));
        AddMiniCatHead(canvas, centerX: 55, centerY: 16);
        return WrapBox(canvas);
    }

    public static UIElement CreateNekoGlassCard()
    {
        var canvas = CreateCanvas();

        var card = new Rectangle
        {
            Width = 58,
            Height = 30,
            RadiusX = 6,
            RadiusY = 6,
            StrokeThickness = 1.5
        };
        card.SetResourceReference(Shape.StrokeProperty, FluentThemeKeys.AccentBrush);
        card.SetResourceReference(Shape.FillProperty, FluentThemeKeys.AccentSoftBrush);
        Canvas.SetLeft(card, 26);
        Canvas.SetTop(card, 4);
        canvas.Children.Add(card);

        canvas.Children.Add(CreateAccentRect(33, 10, 20, 7, 0.75));
        canvas.Children.Add(CreateAccentRect(57, 10, 20, 7, 0.40));
        canvas.Children.Add(CreateAccentRect(33, 21, 44, 6, 0.35));

        return WrapBox(canvas);
    }

    public static UIElement CreateRadialCatWheel()
    {
        var canvas = CreateCanvas();

        var arc = new Path
        {
            Data = Geometry.Parse("M32,30 A23,23 0 0 1 78,30"),
            StrokeThickness = 1.5,
            StrokeDashArray = new DoubleCollection { 3, 3 }
        };
        arc.SetResourceReference(Shape.StrokeProperty, FluentThemeKeys.AccentBrush);
        canvas.Children.Add(arc);

        canvas.Children.Add(CreateAccentDot(34, 24, 5, 0.75));
        canvas.Children.Add(CreateAccentDot(47, 12, 5, 1.0));
        canvas.Children.Add(CreateAccentDot(63, 12, 5, 1.0));
        canvas.Children.Add(CreateAccentDot(76, 24, 5, 0.75));

        return WrapBox(canvas);
    }

    private static Canvas CreateCanvas() => new()
    {
        Width = CanvasWidth,
        Height = CanvasHeight
    };

    private static Border WrapBox(Canvas canvas)
    {
        var viewbox = new Viewbox
        {
            Width = CanvasWidth,
            Height = CanvasHeight,
            HorizontalAlignment = HorizontalAlignment.Center,
            VerticalAlignment = VerticalAlignment.Center,
            Child = canvas
        };

        var box = new Border
        {
            Height = BoxHeight,
            CornerRadius = new CornerRadius(BoxRadius),
            BorderThickness = new Thickness(1),
            Margin = new Thickness(0, 0, 0, 6),
            Child = viewbox
        };
        box.SetResourceReference(Border.BackgroundProperty, FluentThemeKeys.WindowBackgroundBrush);
        box.SetResourceReference(Border.BorderBrushProperty, FluentThemeKeys.DividerBrush);
        return box;
    }

    private static Rectangle CreateTaskbarBar(double y, double height)
    {
        var bar = new Rectangle
        {
            Width = 102,
            Height = height,
            RadiusX = 3,
            RadiusY = 3,
            Opacity = 0.25
        };
        bar.SetResourceReference(Shape.FillProperty, FluentThemeKeys.TextSecondaryBrush);
        Canvas.SetLeft(bar, 4);
        Canvas.SetTop(bar, y);
        return bar;
    }

    private static void AddMiniCatHead(Canvas canvas, double centerX, double centerY)
    {
        var head = new Ellipse
        {
            Width = 14,
            Height = 14
        };
        head.SetResourceReference(Shape.FillProperty, FluentThemeKeys.AccentBrush);
        Canvas.SetLeft(head, centerX - 7);
        Canvas.SetTop(head, centerY - 7);
        canvas.Children.Add(head);

        double earTop = centerY - 11;
        string earsData =
            $"M{centerX - 5},{centerY - 4} L{centerX - 3},{earTop} L{centerX},{centerY - 6} " +
            $"M{centerX + 5},{centerY - 4} L{centerX + 3},{earTop} L{centerX},{centerY - 6}";
        var ears = new Path
        {
            Data = Geometry.Parse(earsData),
            StrokeThickness = 1.6,
            StrokeStartLineCap = PenLineCap.Round,
            StrokeEndLineCap = PenLineCap.Round,
            StrokeLineJoin = PenLineJoin.Round
        };
        ears.SetResourceReference(Shape.StrokeProperty, FluentThemeKeys.AccentBrush);
        canvas.Children.Add(ears);
    }

    private static Rectangle CreateAccentRect(double left, double top, double width, double height, double opacity)
    {
        var rect = new Rectangle
        {
            Width = width,
            Height = height,
            RadiusX = 2,
            RadiusY = 2,
            Opacity = opacity
        };
        rect.SetResourceReference(Shape.FillProperty, FluentThemeKeys.AccentBrush);
        Canvas.SetLeft(rect, left);
        Canvas.SetTop(rect, top);
        return rect;
    }

    private static Ellipse CreateAccentDot(double centerX, double centerY, double radius, double opacity)
    {
        var dot = new Ellipse
        {
            Width = radius * 2,
            Height = radius * 2,
            Opacity = opacity
        };
        dot.SetResourceReference(Shape.FillProperty, FluentThemeKeys.AccentBrush);
        Canvas.SetLeft(dot, centerX - radius);
        Canvas.SetTop(dot, centerY - radius);
        return dot;
    }
}
