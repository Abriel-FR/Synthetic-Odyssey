using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace SyntheticOdyssey.App;

/// <summary>Draws small pictures over a character. The same memory serves for all of them, so only the last one can be shown.</summary>
/// <param name="half">Half the width of the pictures at 100 %.</param>
/// <param name="above">How far they go above the ground point.</param>
/// <param name="under">How far they go under it.</param>
internal sealed class OverlayCanvas(int half, int above, int under)
{
    private RenderTargetBitmap? _bitmap;
    private uint[] _pixels = [];

    /// <summary>The drawing is around the ground point, at 100 %.</summary>
    public SpriteOverlay Draw(double scale, Action<DrawingContext> draw)
    {
        int middle = (int)Math.Ceiling(half * scale), top = (int)Math.Ceiling(above * scale), width = middle * 2, height = top + (int)Math.Ceiling(under * scale);
        var visual = new DrawingVisual();
        using (var dc = visual.RenderOpen())
        {
            dc.PushTransform(new MatrixTransform(scale, 0, 0, scale, middle, top));
            draw(dc);
        }
        if (_bitmap is null || _bitmap.PixelWidth != width || _bitmap.PixelHeight != height)
        {
            _bitmap = new RenderTargetBitmap(width, height, 96, 96, PixelFormats.Pbgra32);
            _pixels = new uint[width * height];
        }
        else _bitmap.Clear();
        _bitmap.Render(visual);
        _bitmap.CopyPixels(_pixels, width * 4, 0);
        return new SpriteOverlay(_pixels, width, height, -middle, -top);
    }

    public static Pen Line(Color color, double width) =>
        new(new SolidColorBrush(color), width) { LineJoin = PenLineJoin.Round, StartLineCap = PenLineCap.Round, EndLineCap = PenLineCap.Round };
}
