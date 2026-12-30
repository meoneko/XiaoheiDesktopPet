using System.Windows.Controls;
using System.Windows.Media.Imaging;
using System.Windows.Shapes;
using XiaoheiDesktopPet.Characters;

namespace XiaoheiDesktopPet.SettingsUi;

internal static class SkinPreviewRenderer
{
    private const double PreviewWidth = 44;
    private const double PreviewHeight = 40;
    private const double VectorCanvasWidth = 56;
    private const double VectorCanvasHeight = 52;
    private const double OutlineWidth = 2.0;

    public static UIElement CreatePreview(PetSkin? skin, BitmapSource? packThumbnail)
    {
        if (packThumbnail != null)
        {
            var image = new Image
            {
                Source = packThumbnail,
                Width = PreviewWidth,
                Height = PreviewHeight,
                Stretch = Stretch.Uniform,
                HorizontalAlignment = HorizontalAlignment.Center,
                VerticalAlignment = VerticalAlignment.Center
            };
            RenderOptions.SetBitmapScalingMode(image, BitmapScalingMode.HighQuality);
            return image;
        }

        PetSkin resolved = skin ?? PetSkin.BuiltInSkins[0];
        return CreateVectorCatHead(resolved);
    }

    private static Viewbox CreateVectorCatHead(PetSkin skin)
    {
        Brush bodyBrush = FrozenBrush(skin.BodyColor);
        Brush outlineBrush = FrozenBrush(skin.OutlineColor);
        Brush earBrush = FrozenBrush(skin.InnerEarColor);
        Brush eyeBrush = FrozenBrush(skin.EyeScleraColor);
        Brush pupilBrush = FrozenBrush(skin.PupilColor);
        Brush blushBrush = FrozenBrush(skin.BlushColor, 0.70);

        var canvas = new Canvas
        {
            Width = VectorCanvasWidth,
            Height = VectorCanvasHeight
        };

        canvas.Children.Add(CreatePath("M13,24 L11,8 L23,17 Z", bodyBrush, outlineBrush, OutlineWidth));
        canvas.Children.Add(CreatePath("M43,24 L45,8 L33,17 Z", bodyBrush, outlineBrush, OutlineWidth));
        canvas.Children.Add(CreatePath("M14.5,21 L13.5,12.5 L20.5,18 Z", earBrush, null, 0));
        canvas.Children.Add(CreatePath("M41.5,21 L42.5,12.5 L35.5,18 Z", earBrush, null, 0));

        var head = new Ellipse
        {
            Width = 36,
            Height = 30,
            Fill = bodyBrush,
            Stroke = outlineBrush,
            StrokeThickness = OutlineWidth
        };
        Canvas.SetLeft(head, 10);
        Canvas.SetTop(head, 15);
        canvas.Children.Add(head);

        if (skin.HasCalicoPatches)
        {
            AddClippedCalicoPatches(canvas, skin);
        }

        if (skin.HasTabbyStripes)
        {
            Brush stripeBrush = FrozenBrush(skin.StripeColor);
            canvas.Children.Add(CreateStrokePath("M24,16 L24,20 M28,15 L28,21 M32,16 L32,20", stripeBrush, 2.0));
        }

        AddEye(canvas, 17.8, 26.4, eyeBrush, pupilBrush);
        AddEye(canvas, 31.8, 26.4, eyeBrush, pupilBrush);
        AddBlush(canvas, 13, 32.9, blushBrush);
        AddBlush(canvas, 37, 32.9, blushBrush);
        canvas.Children.Add(CreateStrokePath("M26,34.5 Q28,36.5 30,34.5", outlineBrush, 1.5));

        return new Viewbox
        {
            Width = PreviewWidth,
            Height = PreviewHeight,
            HorizontalAlignment = HorizontalAlignment.Center,
            VerticalAlignment = VerticalAlignment.Center,
            Child = canvas
        };
    }

    private static void AddClippedCalicoPatches(Canvas canvas, PetSkin skin)
    {
        var patchLayer = new Canvas
        {
            Width = VectorCanvasWidth,
            Height = VectorCanvasHeight,
            Clip = new EllipseGeometry(new Point(28, 30), 17, 14)
        };

        var patchA = new Ellipse
        {
            Width = 12,
            Height = 12,
            Fill = FrozenBrush(skin.PatchColorA, 0.90)
        };
        Canvas.SetLeft(patchA, 13);
        Canvas.SetTop(patchA, 15);

        var patchB = new Ellipse
        {
            Width = 10,
            Height = 10,
            Fill = FrozenBrush(skin.PatchColorB, 0.88)
        };
        Canvas.SetLeft(patchB, 33);
        Canvas.SetTop(patchB, 21);

        patchLayer.Children.Add(patchA);
        patchLayer.Children.Add(patchB);
        canvas.Children.Add(patchLayer);
    }

    private static void AddEye(Canvas canvas, double left, double top, Brush eyeBrush, Brush pupilBrush)
    {
        var sclera = new Ellipse { Width = 6.4, Height = 7.2, Fill = eyeBrush };
        Canvas.SetLeft(sclera, left);
        Canvas.SetTop(sclera, top);
        canvas.Children.Add(sclera);

        var pupil = new Ellipse { Width = 4.0, Height = 4.0, Fill = pupilBrush };
        Canvas.SetLeft(pupil, left + 1.5);
        Canvas.SetTop(pupil, top + 1.8);
        canvas.Children.Add(pupil);

        var glint = new Ellipse { Width = 1.4, Height = 1.4, Fill = Brushes.White };
        Canvas.SetLeft(glint, left + 2.8);
        Canvas.SetTop(glint, top + 1.5);
        canvas.Children.Add(glint);
    }

    private static void AddBlush(Canvas canvas, double left, double top, Brush blushBrush)
    {
        var blush = new Ellipse { Width = 6.0, Height = 3.2, Fill = blushBrush };
        Canvas.SetLeft(blush, left);
        Canvas.SetTop(blush, top);
        canvas.Children.Add(blush);
    }

    private static Path CreatePath(string data, Brush fill, Brush? stroke, double strokeThickness) => new()
    {
        Data = Geometry.Parse(data),
        Fill = fill,
        Stroke = stroke,
        StrokeThickness = strokeThickness,
        StrokeLineJoin = PenLineJoin.Round
    };

    private static Path CreateStrokePath(string data, Brush stroke, double strokeThickness) => new()
    {
        Data = Geometry.Parse(data),
        Stroke = stroke,
        StrokeThickness = strokeThickness,
        StrokeStartLineCap = PenLineCap.Round,
        StrokeEndLineCap = PenLineCap.Round
    };

    private static Brush FrozenBrush(Color color, double opacity = 1.0)
    {
        var brush = new SolidColorBrush(color) { Opacity = opacity };
        brush.Freeze();
        return brush;
    }
}
