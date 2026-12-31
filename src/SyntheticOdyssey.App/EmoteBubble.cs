using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using SyntheticOdyssey.Core;

namespace SyntheticOdyssey.App;

/// <summary>A small bubble in front of the pet's head.</summary>
public static class EmoteBubble
{
    // Center of the bubble from the ground point of the pet, and half the size of its picture, at 100 %.
    private const double CenterX = 62, CenterY = -139, Half = 32, Unit = 0.5;
    private static readonly Brush Paper = Frozen("#0D1119"), Ink = Frozen("#F4F7FB"), Rim = Frozen("#39D5FF"), Red = Frozen("#FF5A5F"), Blue = Frozen("#39D5FF"), Amber = Frozen("#FFB52E");
    private static readonly Pen Outline = Stroke(Rim, 5);

    private static readonly Geometry Tail = Shape("M-34,14 L-56,38 L-20,32"),
        Heart = Shape("M0,24 C-34,2 -26,-22 -12,-22 C-4,-22 0,-15 0,-11 C0,-15 4,-22 12,-22 C26,-22 34,2 0,24 Z"),
        Drop = Shape("M0,-25 C4,-12 15,-4 15,8 A15,15 0 0 1 -15,8 C-15,-4 -4,-12 0,-25 Z"),
        Note = Shape("M-3,16 L-3,-20 L16,-13"),
        Question = Shape("M-11,-10 C-11,-26 13,-26 12,-10 C11,0 0,-2 0,8"),
        Exclamation = Shape("M0,-21 L0,6"),
        Spiral = Shape("M0,0 C5,-9 15,-2 10,9 C3,22 -20,16 -19,-3 C-18,-22 9,-28 21,-12"),
        Star = Shape("M0,-27 L7,-9 L26,-8 L11,4 L16,23 L0,12 L-16,23 L-11,4 L-26,-8 L-7,-9 Z"),
        Crate = Shape("M0,-22 L20,-12 L20,12 L0,22 L-20,12 L-20,-12 Z"), CrateEdges = Shape("M-20,-12 L0,-2 L20,-12 M0,-2 L0,22"),
        Zs = Shape("M-20,-4 L-3,-4 L-20,18 L-3,18 M5,-22 L18,-22 L5,-6 L18,-6");

    private static readonly Pen BluePen = Stroke(Blue, 8), AmberPen = Stroke(Amber, 10), InkPen = Stroke(Ink, 7), EdgePen = Stroke(Paper, 4);

    private static (Emote Emote, int Size, int Facing, double Scale) _drawn;
    private static SpriteOverlay? _picture;

    /// <summary>The bubble, or null when there is nothing to show. The same picture is returned as long as it does not change.</summary>
    /// <param name="time">Seconds since the bubble appeared.</param>
    internal static SpriteOverlay? Picture(Emote emote, double time, int facing, double scale)
    {
        if (emote == Emote.None) return _picture = null;

        var wanted = (emote, Math.Min(10, (int)(time * 30)), facing, scale);
        if (_picture is not null && wanted == _drawn) return _picture;
        _drawn = wanted;

        int side = (int)Math.Ceiling(Half * 2 * scale);
        var visual = new DrawingVisual();
        using (var dc = visual.RenderOpen())
        {
            dc.PushTransform(new MatrixTransform(Unit * scale * facing, 0, 0, Unit * scale, side / 2.0, side / 2.0));
            Draw(dc, emote, time, facing);
        }
        var bitmap = new RenderTargetBitmap(side, side, 96, 96, PixelFormats.Pbgra32);
        bitmap.Render(visual);
        var pixels = new uint[side * side];
        bitmap.CopyPixels(pixels, side * 4, 0);
        return _picture = new SpriteOverlay(pixels, side, side, (int)Math.Round(CenterX * scale * facing) - side / 2, (int)Math.Round(CenterY * scale) - side / 2);
    }

    /// <param name="facing">-1 when everything is drawn mirrored: the picture is turned back.</param>
    private static void Draw(DrawingContext dc, Emote emote, double time, int facing)
    {
        // Grows slightly too big, then settles.
        double size = time >= 0.3 ? 1 : Math.Max(0.2, Math.Sin(time / 0.3 * 2) * 1.1);
        dc.PushTransform(new ScaleTransform(size, size));
        dc.DrawGeometry(Paper, Outline, Tail);
        dc.DrawEllipse(Paper, Outline, default, 42, 42);
        dc.DrawGeometry(Paper, null, Tail);

        dc.PushTransform(new ScaleTransform(facing, 1));
        switch (emote)
        {
            case Emote.Heart: dc.DrawGeometry(Red, null, Heart); break;
            case Emote.Sweat: dc.DrawGeometry(Blue, null, Drop); break;
            case Emote.Dizzy: dc.DrawGeometry(null, AmberPen, Spiral); break;
            case Emote.Sleep: dc.DrawGeometry(null, BluePen, Zs); break;
            case Emote.LevelUp: dc.DrawGeometry(Amber, null, Star); break;
            case Emote.Loot:
                dc.DrawGeometry(Amber, null, Crate);
                dc.DrawGeometry(null, EdgePen, CrateEdges);
                break;
            case Emote.Music:
                dc.DrawGeometry(null, InkPen, Note);
                dc.DrawEllipse(Ink, null, new Point(-10, 16), 10, 8);
                break;
            case Emote.Question:
                dc.DrawGeometry(null, BluePen, Question);
                dc.DrawEllipse(Blue, null, new Point(0, 22), 5.5, 5.5);
                break;
            case Emote.Alert:
                dc.DrawGeometry(null, AmberPen, Exclamation);
                dc.DrawEllipse(Amber, null, new Point(0, 22), 6, 6);
                break;
        }
        dc.Pop();
        dc.Pop();
    }

    private static Geometry Shape(string path)
    {
        var shape = Geometry.Parse(path);
        shape.Freeze();
        return shape;
    }

    private static Brush Frozen(string color)
    {
        var brush = new SolidColorBrush((Color)ColorConverter.ConvertFromString(color));
        brush.Freeze();
        return brush;
    }

    private static Pen Stroke(Brush brush, double width)
    {
        var pen = new Pen(brush, width) { StartLineCap = PenLineCap.Round, EndLineCap = PenLineCap.Round, LineJoin = PenLineJoin.Round };
        pen.Freeze();
        return pen;
    }
}
