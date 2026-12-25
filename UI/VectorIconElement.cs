using System.Windows.Controls;
using System.Windows.Shapes;

namespace XiaoheiDesktopPet.UI;

public static class VectorIconElement
{
    public static UIElement Create(string pathData, Color color, double size, Thickness? margin = null)
    {
        var path = new Path
        {
            Data = Geometry.Parse(pathData),
            Stroke = new SolidColorBrush(color),
            StrokeThickness = 2.0,
            StrokeStartLineCap = PenLineCap.Round,
            StrokeEndLineCap = PenLineCap.Round,
            StrokeLineJoin = PenLineJoin.Round,
            Width = 24,
            Height = 24,
            Stretch = Stretch.Uniform
        };

        return new Viewbox
        {
            Width = size,
            Height = size,
            Margin = margin ?? new Thickness(0),
            VerticalAlignment = VerticalAlignment.Center,
            HorizontalAlignment = HorizontalAlignment.Center,
            Child = path
        };
    }
}
