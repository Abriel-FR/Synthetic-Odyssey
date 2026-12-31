using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace SyntheticOdyssey.App;

/// <summary>Small marks drawn over a fighter: arcs that pin the pet to the ground, and crosses on a glitch that repairs itself.</summary>
internal static class StatusMarks
{
    public const double RepairLength = 0.6;

    /// <summary>Half the width of the pictures, and how far they go above and under the ground point, at 100 %.</summary>
    private const int Half = 48, Above = 110, Under = 8;
    private const double ArcRate = 12, CrossRate = 24;

    private static readonly Color Magenta = Color.FromRgb(0xFF, 0x2B, 0xD6), Pale = Color.FromRgb(0xFF, 0xC4, 0xF3), Acid = Color.FromRgb(0xB4, 0xFF, 0x1A), Dark = Color.FromRgb(0x14, 0x10, 0x1E);

    private static SpriteOverlay? _arcs, _crosses;
    private static (int Picture, double Scale) _arcsDrawn, _crossesDrawn;

    /// <summary>Arcs from the ground to the legs of the pet. They change 12 times a second, and shrink at the end.</summary>
    /// <param name="left">Seconds before the pet is free.</param>
    public static SpriteOverlay Arcs(double left, double scale)
    {
        var wanted = ((int)(left * ArcRate), scale);
        if (_arcs is not null && wanted == _arcsDrawn) return _arcs;
        _arcsDrawn = wanted;
        return _arcs = Draw(scale, dc =>
        {
            var random = new Random(wanted.Item1);
            double grown = Math.Min(1, left / 0.2);
            foreach (var (foot, knee, height) in ((double, double, double)[])[(-40, -13, 50), (-27, -17, 26), (-6, 8, 34), (24, 15, 28), (40, 11, 54)])
                Bolt(dc, random, new Point(foot, 2), new Point(knee, -height * grown));
        });
    }

    /// <summary>Three crosses that rise and fade.</summary>
    /// <param name="ago">Seconds since the glitch repaired itself.</param>
    public static SpriteOverlay Crosses(double ago, double scale)
    {
        var wanted = ((int)(ago * CrossRate), scale);
        if (_crosses is not null && wanted == _crossesDrawn) return _crosses;
        _crossesDrawn = wanted;
        return _crosses = Draw(scale, dc =>
        {
            foreach (var (x, y, size, late) in ((double, double, double, double)[])[(-22, -40, 7, 0), (20, -54, 9, 0.08), (0, -28, 6, 0.16)])
            {
                double part = (ago - late) / (RepairLength - 0.16);
                if (part is < 0 or > 1) continue;
                dc.PushOpacity(Math.Min(1, (1 - part) * 3));
                double top = y - 34 * part;
                foreach (var pen in (Pen[])[Line(Dark, 6.5), Line(Acid, 3.5)])
                {
                    dc.DrawLine(pen, new Point(x - size, top), new Point(x + size, top));
                    dc.DrawLine(pen, new Point(x, top - size), new Point(x, top + size));
                }
                dc.Pop();
            }
        });
    }

    /// <summary>A broken line, thick on the ground and pointed at the other end.</summary>
    private static void Bolt(DrawingContext dc, Random random, Point from, Point to)
    {
        const int steps = 7;
        var middle = new Point[steps + 1];
        for (int i = 0; i <= steps; i++)
        {
            double part = i / (double)steps, jump = i is 0 or steps ? 0 : (i % 2 * 2 - 1) * (2 + random.NextDouble() * 5);
            middle[i] = new Point(from.X + (to.X - from.X) * part + jump, from.Y + (to.Y - from.Y) * part + random.NextDouble() * 3);
        }
        var bolt = Shape(2.6);
        dc.DrawGeometry(null, Line(Dark, 2.4), bolt);
        dc.DrawGeometry(new SolidColorBrush(Magenta), null, bolt);
        dc.DrawGeometry(new SolidColorBrush(Pale), null, Shape(1));

        StreamGeometry Shape(double half)
        {
            var shape = new StreamGeometry();
            using var path = shape.Open();
            path.BeginFigure(Side(0, -half), true, true);
            for (int i = 1; i <= steps; i++) path.LineTo(Side(i, -half), true, false);
            for (int i = steps - 1; i >= 0; i--) path.LineTo(Side(i, half), true, false);
            return shape;
        }

        Point Side(int i, double half) => new(middle[i].X + half * (1 - i / (double)steps), middle[i].Y);
    }

    private static Pen Line(Color color, double width) => new(new SolidColorBrush(color), width) { LineJoin = PenLineJoin.Bevel };

    private static SpriteOverlay Draw(double scale, Action<DrawingContext> draw)
    {
        int middle = (int)Math.Ceiling(Half * scale), above = (int)Math.Ceiling(Above * scale), width = middle * 2, height = above + (int)Math.Ceiling(Under * scale);
        var visual = new DrawingVisual();
        using (var dc = visual.RenderOpen())
        {
            dc.PushTransform(new MatrixTransform(scale, 0, 0, scale, middle, above));
            draw(dc);
        }
        var bitmap = new RenderTargetBitmap(width, height, 96, 96, PixelFormats.Pbgra32);
        bitmap.Render(visual);
        var pixels = new uint[width * height];
        bitmap.CopyPixels(pixels, width * 4, 0);
        return new SpriteOverlay(pixels, width, height, -middle, -above);
    }
}
