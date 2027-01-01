using System.Windows;
using System.Windows.Media;
using SyntheticOdyssey.Core;

namespace SyntheticOdyssey.App;

/// <summary>
/// What the effect of a unique weapon looks like, over the pet and the enemies: a ghost blade, a hotter and hotter impact, lightning,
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

    /// <summary>How long each one lasts, in seconds. The first one is only the impact of the ghost blade.</summary>
    private static readonly double[] Lengths = [0.3, 0.32, 0.45, 0.5, 0.5];

    private sealed record Effect(WeaponType Type, int Seed, double Start, Point Pet, Point Target, Point[] Others, double Heat);

    /// <summary>A blade alone that cuts after the one of the pet. It hits at <see cref="GhostHit"/>, or fades when there is nothing to hit.</summary>
    private sealed class GhostBlade(double start, Point from, Point to, int side)
    {
        public double Start => start;
        public Point From => from;
        public Point To => to;
        public int Side => side;
        public bool Hit;
        public double GoneAt = double.PositiveInfinity;
    }

    private static readonly double GhostHit = new CombatTuning().GhostDelay;
    private const double GhostEnd = 0.2, GhostFade = 0.07;

    private readonly List<Effect> _effects = [];
    private readonly List<GhostBlade> _ghosts = [];
    private OverlayCanvas? _canvas;
    private Window? _window;
    private SpriteOverlay? _picture;
    private double? _ghostIn;
    private double _time, _uniqueAgo = double.PositiveInfinity, _heat;
    private int _count, _drawn;
    private (double X, double Y) _from;

    /// <summary>Something moves fast.</summary>
    public bool Active => _effects.Count + _ghosts.Count > 0;

    public void Update(double seconds, Pet owner, Combat combat, WeaponType type, double scale)
    {
        _time += seconds;
        _effects.RemoveAll(effect => _time - effect.Start >= Lengths[(int)effect.Type]);
        _ghosts.RemoveAll(ghost => _time >= Math.Min(ghost.Start + GhostHit + GhostEnd, ghost.GoneAt + GhostFade));
        bool hot = combat.Heat > _heat || combat.Heat >= 1 && combat.Glitches.Any(glitch => glitch.HitAgo <= seconds);
        var target = combat.UniqueAgo < _uniqueAgo ? combat.UniqueTarget : hot ? combat.Glitches.MinBy(glitch => glitch.HitAgo) : null;
        if (hot) type = WeaponType.Cannon;
        (_uniqueAgo, _heat) = (combat.UniqueAgo, combat.Heat);
        if (!Active) _from = (owner.X, owner.Y); // the drawing stays there while the pet moves
        FollowGhost(owner, combat, target is not null && type == WeaponType.Blade);
        if (target is not null)
        {
            _effects.Add(new Effect(type, _count++, _time, Place(owner.X, owner.Y, 78), Middle(target), [.. combat.Glitches.Where(other => other != target && other.StunnedFor > 0).Select(Middle)], combat.Heat));
        }
        if (!Active)
        {
            if (_window is not null) Dispose();
            return;
        }

        _canvas ??= new OverlayCanvas(270, 230, 24);
        int step = (int)(_time * Rate) * 8 + _effects.Count + _ghosts.Count;
        if (_picture is null || step != _drawn) _picture = _canvas.Draw(scale, dc =>
            {
                foreach (var ghost in _ghosts) Draw(dc, ghost);
                foreach (var effect in _effects) Draw(dc, effect);
            });
        _drawn = step;
        (_window ??= new Window(pet)).Draw(_picture, _from.X, _from.Y, scale);

        Point Middle(Glitch glitch) => Place(glitch.X, glitch.Y, glitch.Boss ? 150 : glitch.Outfit is not null ? 78 : 48);
        Point Place(double x, double y, double up) => new((x - _from.X) / scale, (y - _from.Y) / scale - up);

        // It sets off when the blow of the pet lands, and arrives when the rules make it hit.
        void FollowGhost(Pet owner, Combat combat, bool hits)
        {
            if (hits && _ghosts.Find(ghost => !ghost.Hit) is { } landed) landed.Hit = true;
            else if (combat.GhostIn is null && _ghostIn is not null)
                foreach (var ghost in _ghosts)
                    if (!ghost.Hit) ghost.GoneAt = Math.Min(ghost.GoneAt, _time);
            if (combat.GhostIn is { } left && (_ghostIn is not { } before || left > before))
            {
                int side = owner.Facing;
                var enemy = combat.Glitches.Where(glitch => glitch.Active && (glitch.X - owner.X) * side > 0).MinBy(glitch => Math.Abs(glitch.X - owner.X));
                var to = enemy is null ? Place(owner.X + side * 100 * scale, owner.Y, 60) : Middle(enemy);
                _ghosts.Add(new GhostBlade(_time - (GhostHit - left), Place(owner.X, owner.Y, 84), to, side));
            }
            _ghostIn = combat.GhostIn;
        }
    }

    public void Dispose()
    {
        _window?.Dispose();
        (_window, _canvas, _picture) = (null, null, null);
        _effects.Clear();
        _ghosts.Clear();
    }

    /// <summary>It appears raised over the shoulder of the pet, flies to the enemy while it comes down, and goes through it.</summary>
    private void Draw(DrawingContext dc, GhostBlade ghost)
    {
        double time = _time - ghost.Start, shown = Math.Clamp(time / (GhostHit * 0.35), 0, 1);
        double swing = Math.Clamp((time / GhostHit - 0.3) / 0.7, 0, 1), after = Math.Clamp((time - GhostHit) / GhostEnd, 0, 1);
        double opacity = shown * (1 - after * after) * Math.Clamp(1 - (_time - ghost.GoneAt) / GhostFade, 0, 1);
        if (opacity <= 0) return;
        var colors = Colors[(int)WeaponType.Blade];
        double angle = Raised + (Low - Raised) * (swing * swing * 0.72 + Out(after) * 0.28);
        var hand = ghost.From + (ghost.To + new Vector(-ghost.Side * 58, -26) - ghost.From) * (swing * (2 - swing));
        dc.PushTransform(new MatrixTransform(ghost.Side, 0, 0, 1, hand.X, hand.Y));
        dc.PushOpacity(opacity);

        // What it leaves behind itself, as wide as its way in the last moments.
        double tail = Math.Max(Raised, angle - 1.5 * swing * (1 - after * 0.6));
        for (int i = 0; i < 6; i++)
        {
            double from = tail + (angle - tail) * i / 6;
            if (angle - from < 0.05) continue;
            var points = new Point[24];
            for (int p = 0; p < 12; p++)
            {
                double along = p / 11.0, at = from + (angle - from) * along;
                points[p] = At(GhostLength, at);
                points[^(p + 1)] = At(GhostLength * (1 - 0.62 * along), at);
            }
            Fill(dc, points, Color.FromArgb(26, colors[1].R, colors[1].G, colors[1].B));
        }

        dc.PushTransform(new RotateTransform(angle * 180 / Math.PI));
        // A curved and thin blade, its guard and its grip, in a light that gets thinner and brighter.
        for (int i = 6; i >= 1; i--) Sabre(dc, i * 1.5, -0.5, 0.5, Color.FromArgb(24, colors[1].R, colors[1].G, colors[1].B));
        Sabre(dc, 0.8, -0.5, 0.5, colors[0]);
        Sabre(dc, 0, -0.5, 0.5, colors[1]);
        Sabre(dc, 0, -0.32, 0.02, colors[0]); // the groove
        Sabre(dc, 0, 0.16, 0.5, colors[3]); // the edge
        foreach (var (color, width) in Layers(colors, 5))
        {
            Lens(dc, new Point(-20, 1.5), new Point(5, 0), width * 1.3, color);
            Lens(dc, new Point(1, -11), new Point(5, 13), width * 1.2, color);
        }
        dc.Pop();
        dc.Pop();
        dc.Pop();

        static Point At(double far, double angle) => new(far * Math.Cos(angle), far * Math.Sin(angle));

        // A strip of the blade, from -0.5 on its back to 0.5 on its edge.
        static void Sabre(DrawingContext dc, double wider, double back, double edge, Color color)
        {
            const int steps = 16;
            var points = new Point[steps * 2];
            for (int i = 0; i < steps; i++)
            {
                double along = i / (steps - 1.0), x = 4 + (GhostLength - 4) * along, middle = -15 * along * along;
                double width = 11 * (1 - 0.25 * along) * Math.Min(1, Math.Sqrt((1 - along) / 0.3)), lean = -4 * Math.Max(0, along - 0.7) / 0.3;
                points[i] = new Point(x, middle + lean + width * back - wider);
                points[^(i + 1)] = new Point(x, middle + lean + width * edge + wider);
            }
            Fill(dc, points, color);
        }
    }

    private const double GhostLength = 98, Raised = -2.5, Low = 0.75;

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
                // The ghost blade comes out of the enemy.
                Star(dc, random, at, 40 * (1 - part), colors);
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
