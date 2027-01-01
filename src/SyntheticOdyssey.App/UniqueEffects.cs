using System.Windows;
using System.Windows.Media;
using SyntheticOdyssey.Core;

namespace SyntheticOdyssey.App;

/// <summary>
/// What the effect of a unique weapon looks like, over the pet and the enemies: a second cut, a hotter and hotter impact, lightning,
/// a final cut, or what flows back to the pet. Its window only exists while there is something to see.
/// </summary>
/// <param name="pet">The window of the pet.</param>
internal sealed class UniqueEffects(nint pet) : IDisposable
{
    private const double Rate = 24;

    /// <summary>From the darkest to the lightest, in the order of the types of weapons.</summary>
    private static readonly Color[][] Colors =
    [
        Shades(0x0B7F66, 0x24E0B0, 0x9CFFE6, 0xF0FFFA), Shades(0xB8330A, 0xFF7A1F, 0xFFC96B, 0xFFF8E6), Shades(0xB8860A, 0xFFDA1F, 0xFFF37A, 0xFFFFEE),
        Shades(0x7A0018, 0xFF1E3C, 0xFF8C98, 0xFFF2F3), Shades(0x2F8A12, 0x7CF531, 0xC9FF96, 0xF8FFEE),
    ];

    /// <summary>How long each one lasts, in seconds.</summary>
    private static readonly double[] Lengths = [0.36, 0.32, 0.45, 0.5, 0.5];

    private sealed record Effect(WeaponType Type, int Seed, double Start, Point Pet, Point Target, Point[] Others, double Heat);

    private readonly List<Effect> _effects = [];
    private OverlayCanvas? _canvas;
    private Window? _window;
    private SpriteOverlay? _picture;
    private double _time, _uniqueAgo = double.PositiveInfinity, _heat;
    private int _count, _drawn;
    private (double X, double Y) _from;

    /// <summary>Something moves fast.</summary>
    public bool Active => _effects.Count > 0;

    public void Update(double seconds, Pet owner, Combat combat, WeaponType type, double scale)
    {
        _time += seconds;
        _effects.RemoveAll(effect => _time - effect.Start >= Lengths[(int)effect.Type]);
        bool hot = combat.Heat > _heat || combat.Heat >= 1 && combat.Glitches.Any(glitch => glitch.HitAgo <= seconds);
        var target = combat.UniqueAgo < _uniqueAgo ? combat.UniqueTarget : hot ? combat.Glitches.MinBy(glitch => glitch.HitAgo) : null;
        if (hot) type = WeaponType.Cannon;
        (_uniqueAgo, _heat) = (combat.UniqueAgo, combat.Heat);
        if (target is not null)
        {
            if (_effects.Count == 0) _from = (owner.X, owner.Y); // the drawing stays there while the pet moves
            _effects.Add(new Effect(type, _count++, _time, Place(owner.X, owner.Y, 78), Middle(target), [.. combat.Glitches.Where(other => other != target && other.StunnedFor > 0).Select(Middle)], combat.Heat));
        }
        if (_effects.Count == 0)
        {
            if (_window is not null) Dispose();
            return;
        }

        _canvas ??= new OverlayCanvas(270, 230, 24);
        int step = (int)(_time * Rate) * 8 + _effects.Count;
        if (_picture is null || step != _drawn) _picture = _canvas.Draw(scale, dc => { foreach (var effect in _effects) Draw(dc, effect); });
        _drawn = step;
        (_window ??= new Window(pet)).Draw(_picture, _from.X, _from.Y, scale);

        Point Middle(Glitch glitch) => Place(glitch.X, glitch.Y, glitch.Boss ? 150 : glitch.Outfit is not null ? 78 : 48);
        Point Place(double x, double y, double up) => new((x - _from.X) / scale, (y - _from.Y) / scale - up);
    }

    public void Dispose()
    {
        _window?.Dispose();
        (_window, _canvas, _picture) = (null, null, null);
        _effects.Clear();
    }

    private void Draw(DrawingContext dc, Effect effect)
    {
        double part = Math.Clamp((_time - effect.Start) / Lengths[(int)effect.Type], 0, 1);
        var colors = Colors[(int)effect.Type];
        int side = effect.Target.X < effect.Pet.X ? -1 : 1;
        // The same shape for the whole effect, except for the lightning that jumps from one picture to the next.
        var random = new Random(effect.Seed * 100 + (effect.Type == WeaponType.Fists ? (int)(part * 10) : 0));
        var at = effect.Target;
        switch (effect.Type)
        {
            case WeaponType.Blade:
                // Ghosts of the blade cut again, one after the other.
                for (int i = 2; i >= 0; i--)
                {
                    double own = Math.Clamp(part * 1.5 - i * 0.16, 0, 1);
                    if (own is <= 0 or >= 1) continue;
                    dc.PushOpacity((1 - own * own) * (1 - i * 0.28));
                    Crescent(dc, at + new Vector(-side * (26 + i * 13), 4), 66 - i * 4, side, own, colors, i == 0 ? 1 : 0.7);
                    dc.Pop();
                }
                Sparks(dc, random, at, part, colors, 9, side, 60);
                break;
            case WeaponType.Cannon:
                double size = 0.55 + 0.75 * effect.Heat;
                Ring(dc, at, (12 + 46 * Out(part)) * size, 9 * (1 - part) * size, colors);
                Star(dc, random, at, 58 * size * (1 - part), effect.Heat > 0.6 ? [colors[1], colors[2], colors[3], colors[3]] : colors);
                Sparks(dc, random, at, part, colors, 6 + (int)(12 * effect.Heat), side, 80 * size);
                break;
            case WeaponType.Fists:
                dc.PushOpacity(Math.Min(1, (1 - part) * 2.2));
                Ring(dc, at, 14 + 62 * Out(part), 7 * (1 - part), colors);
                for (int i = 0; i < 4; i++)
                {
                    double angle = random.NextDouble() * Math.PI * 2;
                    Bolt(dc, random, at, at + new Vector(Math.Cos(angle), Math.Sin(angle)) * (38 + random.NextDouble() * 34), 2.6, colors);
                }
                var last = at;
                foreach (var other in effect.Others)
                {
                    Bolt(dc, random, last, other, 5, colors);
                    Star(dc, random, other, 34 * (1 - part), colors);
                    last = other;
                }
                dc.Pop();
                break;
            case WeaponType.Axe:
                // One line that goes through the enemy, opens, and closes on itself.
                double open = part < 0.18 ? part / 0.18 : 1 - (part - 0.18) / 0.82;
                var way = new Vector(side * 0.62, 0.78);
                double reach = 112 * Out(Math.Min(1, part / 0.18));
                foreach (var (color, width) in Layers(colors, 26 * open)) Lens(dc, at - way * reach, at + way * reach * 0.8, width, color);
                Sparks(dc, random, at, part, colors, 18, side, 95);
                Sparks(dc, random, at, part, colors, 12, -side, 80);
                break;
            case WeaponType.Daggers:
                // Three threads leave the enemy and go into the chest of the pet.
                for (int i = 0; i < 3; i++)
                {
                    double head = Math.Clamp(part * 1.45 - i * 0.12, 0, 1), tail = Math.Clamp(head - 0.42, 0, 1);
                    if (head <= 0 || tail >= 0.58) continue;
                    var middle = effect.Target + (effect.Pet - effect.Target) * 0.5 + new Vector(0, new[] { -58, 34, -20 }[i] + random.Next(-10, 10));
                    Thread(dc, effect.Target, middle, effect.Pet, tail, head, new[] { 6.5, 5.2, 4.4 }[i], colors);
                }
                if (part > 0.6) Ring(dc, effect.Pet, 8 + 24 * (part - 0.6) / 0.4, 5 * (1 - part) / 0.4, colors);
                break;
        }
    }

    /// <summary>The same shape four times, thinner and lighter, over a wide and faint one that makes it glow.</summary>
    private static (Color Color, double Width)[] Layers(Color[] colors, double width) =>
        [(Faint(colors[1]), width * 2.1), (colors[0], width * 1.35), (colors[1], width), (colors[2], width * 0.62), (colors[3], width * 0.3)];

    private static void Ring(DrawingContext dc, Point middle, double radius, double width, Color[] colors)
    {
        if (width < 0.4) return;
        foreach (var (color, wide) in Layers(colors, width)) dc.DrawEllipse(null, new Pen(new SolidColorBrush(color), wide), middle, radius, radius);
    }

    private static void Crescent(DrawingContext dc, Point middle, double radius, int side, double part, Color[] colors, double strength)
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
    private static void Lens(DrawingContext dc, Point from, Point to, double width, Color color)
    {
        var way = to - from;
        if (way.Length < 1 || width <= 0) return;
        var across = new Vector(-way.Y, way.X) / way.Length * width / 2;
        Fill(dc, [from, from + way * 0.42 + across, to, from + way * 0.58 - across], color);
    }

    private static void Bolt(DrawingContext dc, Random random, Point from, Point to, double width, Color[] colors)
    {
        var way = to - from;
        int steps = Math.Max(4, (int)(way.Length / 16));
        var across = new Vector(-way.Y, way.X) / Math.Max(1, way.Length);
        var line = new StreamGeometry();
        using (var path = line.Open())
        {
            path.BeginFigure(from, false, false);
            for (int i = 1; i < steps; i++) path.LineTo(from + way * (i / (double)steps) + across * (i % 2 * 2 - 1) * (3 + random.NextDouble() * 9), true, false);
            path.LineTo(to, true, false);
        }
        foreach (var (color, wide) in Layers(colors, width)) dc.DrawGeometry(null, new Pen(new SolidColorBrush(color), wide) { LineJoin = PenLineJoin.Miter }, line);
    }

    private static void Thread(DrawingContext dc, Point from, Point middle, Point to, double tail, double head, double width, Color[] colors)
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

    private static void Star(DrawingContext dc, Random random, Point middle, double radius, Color[] colors)
    {
        if (radius < 3) return;
        double turn = random.NextDouble();
        foreach (var (color, size) in Layers(colors, radius))
            Fill(dc, [.. Enumerable.Range(0, 16).Select(i => (Angle: turn + i * Math.PI / 8, Far: size * (i % 2 == 1 ? 0.2 : i % 4 == 0 ? 1 : 0.55)))
                .Select(point => middle + new Vector(Math.Cos(point.Angle), Math.Sin(point.Angle)) * point.Far)], color);
    }

    private static void Sparks(DrawingContext dc, Random random, Point from, double part, Color[] colors, int count, int side, double far)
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

    private static void Fill(DrawingContext dc, Point[] points, Color color)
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
    private static double Out(double part) => 1 - Math.Pow(1 - part, 3);

    private static Color Faint(Color color) => Color.FromArgb(60, color.R, color.G, color.B);
    private static Color[] Shades(params int[] colors) => Array.ConvertAll(colors, color => Color.FromRgb((byte)(color >> 16), (byte)(color >> 8), (byte)color));

    /// <summary>In front of the pet and of the enemies.</summary>
    private sealed class Window(nint pet) : SpriteWindow(null, 0, pet, takesClicks: false)
    {
        public void Draw(SpriteOverlay picture, double x, double y, double scale) => Show(new Scene(Clip.Empty, 0, 1, Overlay: picture), x, y, scale);
    }
}
