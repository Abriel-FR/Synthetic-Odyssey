using System.Windows;
using System.Windows.Media;
using SyntheticOdyssey.Core;

namespace SyntheticOdyssey.App;

/// <summary>What the effects drawn by the code are made of. They weigh nothing, and take the colors of the weapon.</summary>
internal static class EffectShapes
{
    /// <summary>From the darkest to the lightest, in the order of the types of weapons.</summary>
    public static readonly Color[][] UniqueColors =
    [
        Shades(0x0B7F66, 0x24E0B0, 0x9CFFE6, 0xF0FFFA), Shades(0xB8330A, 0xFF7A1F, 0xFFC96B, 0xFFF8E6), Shades(0xB8860A, 0xFFDA1F, 0xFFF37A, 0xFFFFEE),
        Shades(0x7A0018, 0xFF1E3C, 0xFF8C98, 0xFFF2F3), Shades(0x2F8A12, 0x7CF531, 0xC9FF96, 0xF8FFEE),
    ];

    private static readonly Color[] Cyan = Shades(0x0A6C99, 0x39D5FF, 0xA6ECFF, 0xF3FCFF), Amber = Shades(0xA65A00, 0xFFB52E, 0xFFDD94, 0xFFF9EA),
        Red = Shades(0x8E120A, 0xFF4B3A, 0xFFA296, 0xFFF3F0), Violet = Shades(0x4B2CB8, 0xA68BFF, 0xD3C5FF, 0xF7F4FF);

    /// <summary>The colors of the weapon that the pet holds.</summary>
    public static Color[] ColorsOf(Outfit outfit) => outfit.Weapon switch
    {
        Looks.Base => Cyan, Looks.Salvage => Amber, Looks.Military => Red, Looks.Prototype => Violet, _ => UniqueColors[(int)outfit.WeaponType],
    };

    /// <summary>The same shape four times, thinner and lighter, over a wide and faint one that makes it glow.</summary>
    public static (Color Color, double Width)[] Layers(Color[] colors, double width) =>
        [(Faint(colors[1]), width * 2.1), (colors[0], width * 1.35), (colors[1], width), (colors[2], width * 0.62), (colors[3], width * 0.3)];

    public static void Ring(DrawingContext dc, Point middle, double radius, double width, Color[] colors)
    {
        if (width < 0.4) return;
        foreach (var (color, wide) in Layers(colors, width)) dc.DrawEllipse(null, new Pen(new SolidColorBrush(color), wide), middle, radius, radius);
    }

    public static void Crescent(DrawingContext dc, Point middle, double radius, int side, double part, Color[] colors, double strength)
    {
        double from = -2.1 + 2.2 * Math.Max(0, part * 1.3 - 0.45), to = -2.1 + 3.2 * Out(Math.Min(1, part * 2.2));
        if (to - from < 0.1) return;
        const int steps = 18;
        foreach (var (color, width) in Layers(colors, 17 * strength * (1 - part * 0.6)))
        {
            var points = new Point[steps * 2];
            for (int i = 0; i < steps; i++)
            {
                double along = i / (steps - 1.0), angle = from + (to - from) * along, half = width * Math.Sin(Math.PI * Math.Pow(along, 0.7)) / 2;
                points[i] = On(radius + half * 0.5, angle);
                points[^(i + 1)] = On(radius - half * 1.5, angle);
            }
            Fill(dc, points, color);
        }

        Point On(double far, double angle) => middle + new Vector(side * far * Math.Cos(angle), far * Math.Sin(angle));
    }

    /// <summary>Wide in the middle and pointed at both ends.</summary>
    public static void Lens(DrawingContext dc, Point from, Point to, double width, Color color)
    {
        var way = to - from;
        if (way.Length < 1 || width <= 0) return;
        var across = new Vector(-way.Y, way.X) / way.Length * width / 2;
        Fill(dc, [from, from + way * 0.42 + across, to, from + way * 0.58 - across], color);
    }

    public static void Bolt(DrawingContext dc, Random random, Point from, Point to, double width, Color[] colors, bool rough = false)
    {
        var way = to - from;
        int steps = Math.Max(4, (int)(way.Length / 16));
        var across = new Vector(-way.Y, way.X) / Math.Max(1, way.Length);
        var line = new StreamGeometry();
        using (var path = line.Open())
        {
            path.BeginFigure(from, false, false);
            for (int i = 1; i < steps; i++) path.LineTo(from + way * ((i + (rough ? random.NextDouble() - 0.5 : 0) * 0.9) / steps) + across * (rough ? random.NextDouble() * 24 - 12 : (i % 2 * 2 - 1) * (3 + random.NextDouble() * 9)), true, false);
            path.LineTo(to, true, false);
        }
        foreach (var (color, wide) in Layers(colors, width)) dc.DrawGeometry(null, new Pen(new SolidColorBrush(color), wide) { LineJoin = PenLineJoin.Miter }, line);
    }

    public static void Thread(DrawingContext dc, Point from, Point middle, Point to, double tail, double head, double width, Color[] colors)
    {
        const int steps = 14;
        foreach (var (color, wide) in Layers(colors, width))
        {
            var points = new Point[steps * 2];
            for (int i = 0; i < steps; i++)
            {
                double along = i / (steps - 1.0), t = tail + (head - tail) * along;
                var at = On(t);
                var way = On(Math.Min(1, t + 0.02)) - On(Math.Max(0, t - 0.02));
                var across = way.Length < 0.01 ? default : new Vector(-way.Y, way.X) / way.Length * wide * Math.Sqrt(along) / 2;
                points[i] = at + across;
                points[^(i + 1)] = at - across;
            }
            Fill(dc, points, color);
            dc.DrawEllipse(new SolidColorBrush(color), null, On(head), wide * 0.62, wide * 0.62);
        }

        Point On(double t) => new((1 - t) * (1 - t) * from.X + 2 * t * (1 - t) * middle.X + t * t * to.X, (1 - t) * (1 - t) * from.Y + 2 * t * (1 - t) * middle.Y + t * t * to.Y);
    }

    public static void Star(DrawingContext dc, Random random, Point middle, double radius, Color[] colors)
    {
        if (radius < 3) return;
        double turn = random.NextDouble();
        foreach (var (color, size) in Layers(colors, radius))
            Fill(dc, [.. Enumerable.Range(0, 16).Select(i => (Angle: turn + i * Math.PI / 8, Far: size * (i % 2 == 1 ? 0.2 : i % 4 == 0 ? 1 : 0.55)))
                .Select(point => middle + new Vector(Math.Cos(point.Angle), Math.Sin(point.Angle)) * point.Far)], color);
    }

    public static void Sparks(DrawingContext dc, Random random, Point from, double part, Color[] colors, int count, int side, double far)
    {
        for (int i = 0; i < count; i++)
        {
            double angle = (random.NextDouble() - 0.5) * 2.4 - 0.2, reach = far * (0.35 + random.NextDouble() * 0.65), length = (8 + random.NextDouble() * 12) * (1 - part);
            var way = new Vector(side * Math.Cos(angle), Math.Sin(angle));
            var at = from + way * (8 + reach * Out(part)) + new Vector(0, 34 * part * part);
            if (length < 1.5) continue;
            Lens(dc, at, at + way * length * 1.2, 5.5 * (1 - part * 0.5), colors[1]);
            Lens(dc, at, at + way * length, 2.6 * (1 - part * 0.5), colors[3]);
        }
    }

    public static void Fill(DrawingContext dc, Point[] points, Color color)
    {
        var shape = new StreamGeometry();
        using (var path = shape.Open())
        {
            path.BeginFigure(points[0], isFilled: true, isClosed: true);
            path.PolyLineTo(points[1..], false, false);
        }
        dc.DrawGeometry(new SolidColorBrush(color), null, shape);
    }

    /// <summary>Fast at first, then slower.</summary>
    public static double Out(double part) => 1 - Math.Pow(1 - part, 3);

    public static Color Faint(Color color) => Color.FromArgb(60, color.R, color.G, color.B);
    public static Color[] Shades(params int[] colors) => Array.ConvertAll(colors, color => Color.FromRgb((byte)(color >> 16), (byte)(color >> 8), (byte)color));

    /// <summary>A ring around the feet, seen from the side.</summary>
    /// <param name="front">The half that goes in front of the pet, or the one behind it.</param>
    public static void FlatRing(DrawingContext dc, Point middle, double radius, double width, Color[] colors, bool front)
    {
        const double flat = 0.3;
        dc.PushClip(new RectangleGeometry(new Rect(middle.X - 300, front ? middle.Y : middle.Y - 150, 600, 150)));
        dc.PushTransform(new ScaleTransform(1, flat, middle.X, middle.Y));
        Ring(dc, middle, radius, width, colors);
        dc.Pop();
        dc.Pop();
    }

    /// <summary>A little dust that opens along the ground.</summary>
    /// <param name="side">1 or -1 for one side only, 0 for both.</param>
    public static void Dust(DrawingContext dc, Random random, Point from, double part, int count, int side, double far)
    {
        for (int i = 0; i < count; i++)
        {
            int way = side != 0 ? side : i % 2 * 2 - 1;
            double reach = far * (0.25 + random.NextDouble() * 0.75), size = 2.5 + random.NextDouble() * 4, up = 3 + random.NextDouble() * 12, shade = 0.3 + random.NextDouble() * 0.3;
            var at = from + new Vector(way * reach * Out(part), -size * 0.5 - up * part);
            byte alpha = (byte)(255 * shade * (1 - part) * Math.Min(1, part * 6));
            dc.DrawEllipse(new SolidColorBrush(Color.FromArgb((byte)(alpha * 0.6), 120, 134, 150)), null, at + new Vector(0, 1.5), size * (1.2 + part * 1.6), size * (0.7 + part * 0.8));
            dc.DrawEllipse(new SolidColorBrush(Color.FromArgb(alpha, 214, 224, 234)), null, at, size * (0.9 + part * 1.3), size * (0.5 + part * 0.7));
        }
    }
}
