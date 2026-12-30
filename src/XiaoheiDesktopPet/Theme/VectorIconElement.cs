using System.Windows.Controls;
using System.Windows.Shapes;

namespace XiaoheiDesktopPet.Theme;

public static class VectorIconElement
{
    public static UIElement Create(string pathData, Color color, double size, Thickness? margin = null)
    {
        return Create(pathData, new SolidColorBrush(color), size, margin);
    }

    public static UIElement Create(string pathData, string brushResourceKey, double size, Thickness? margin = null)
    {
        var path = CreatePath(pathData);
        path.SetResourceReference(Shape.StrokeProperty, brushResourceKey);
        return Wrap(path, size, margin);
    }

    private static UIElement Create(string pathData, Brush stroke, double size, Thickness? margin)
    {
        var path = CreatePath(pathData);
        path.Stroke = stroke;
        return Wrap(path, size, margin);
    }

    private static Path CreatePath(string pathData) => new()
    {
        Data = Geometry.Parse(pathData),
        StrokeThickness = 2.0,
        StrokeStartLineCap = PenLineCap.Round,
        StrokeEndLineCap = PenLineCap.Round,
        StrokeLineJoin = PenLineJoin.Round,
        Width = 24,
        Height = 24,
        Stretch = Stretch.Uniform
    };

    private static Viewbox Wrap(Path path, double size, Thickness? margin) => new()
    {
        Width = size,
        Height = size,
        Margin = margin ?? new Thickness(0),
        VerticalAlignment = VerticalAlignment.Center,
        HorizontalAlignment = HorizontalAlignment.Center,
        Child = path
    };
}
