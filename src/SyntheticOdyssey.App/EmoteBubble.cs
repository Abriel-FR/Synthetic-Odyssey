using System.Windows;
using System.Windows.Media;
using SyntheticOdyssey.Core;

namespace SyntheticOdyssey.App;

/// <summary>A small bubble in front of the pet's head, in the units of the skin.</summary>
public static class EmoteBubble
{
    private static readonly Point Center = new(124, -279);
    private static readonly Brush Paper = Frozen("#F4F7FB"), Ink = Frozen("#0D1119"), Red = Frozen("#FF5A5F"), Blue = Frozen("#1FA9E0"), Amber = Frozen("#F2A417");
    private static readonly Pen Outline = Stroke(Ink, 6);

    private static readonly Geometry Tail = Shape("M-34,14 L-56,38 L-20,32"),
        Heart = Shape("M0,24 C-34,2 -26,-22 -12,-22 C-4,-22 0,-15 0,-11 C0,-15 4,-22 12,-22 C26,-22 34,2 0,24 Z"),
        Drop = Shape("M0,-25 C4,-12 15,-4 15,8 A15,15 0 0 1 -15,8 C-15,-4 -4,-12 0,-25 Z"),
        Note = Shape("M-3,16 L-3,-20 L16,-13"),
        Question = Shape("M-11,-10 C-11,-26 13,-26 12,-10 C11,0 0,-2 0,8"),
        Exclamation = Shape("M0,-21 L0,6"),
        Spiral = Shape("M0,0 C5,-9 15,-2 10,9 C3,22 -20,16 -19,-3 C-18,-22 9,-28 21,-12"),
        Star = Shape("M0,-27 L7,-9 L26,-8 L11,4 L16,23 L0,12 L-16,23 L-11,4 L-26,-8 L-7,-9 Z"),
        Zs = Shape("M-20,-4 L-3,-4 L-20,18 L-3,18 M5,-22 L18,-22 L5,-6 L18,-6");

    private static readonly Pen BluePen = Stroke(Blue, 8), AmberPen = Stroke(Amber, 10), InkPen = Stroke(Ink, 7);

    /// <param name="time">Seconds since the bubble appeared.</param>
    /// <param name="facing">-1 when everything is drawn mirrored: the picture is turned back.</param>
    public static void Draw(DrawingContext dc, Emote emote, double time, int facing)
    {
        if (emote == Emote.None) return;

        // Grows slightly too big, then settles.
        double size = time >= 0.3 ? 1 : Math.Max(0.2, Math.Sin(time / 0.3 * 2) * 1.1);
        dc.PushTransform(new TranslateTransform(Center.X, Center.Y));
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
