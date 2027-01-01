using System.Windows;
using System.Windows.Media;
using SyntheticOdyssey.Core;
using static SyntheticOdyssey.App.EffectShapes;
using static SyntheticOdyssey.App.NativeMethods;
using Point = System.Windows.Point;

namespace SyntheticOdyssey.App;

/// <summary>
/// The effects of the abilities, in the colors of the weapon. Each one has its own windows, just large enough, that only exist while
/// there is something to see: one in front of the pet, and one behind it for what goes around it.
/// </summary>
/// <param name="pet">The window of the pet.</param>
internal sealed class MoveEffects(nint pet) : IDisposable
{
    private const double Rate = 24, GhostLength = 0.32, GhostEvery = 62;

    internal enum Kind { Start, Path, Tackle, Brake, Block, Spark, SecondJump, Throw, Grip, Ignition, TakeOff, Pull, Stick, Step, Landing }

    /// <param name="Length">In seconds.</param>
    /// <param name="Half">Half the width of its drawing, at 100 %.</param>
    internal readonly record struct Look(double Length, int Half, int Above, int Under, bool Behind = false);

    internal static Look LookOf(Kind kind) => kind switch
    {
        Kind.Start => new(0.4, 110, 170, 20, true),
        Kind.Path => new(0.75, 330, 165, 15, true),
        Kind.Tackle => new(0.42, 120, 110, 80),
        Kind.Brake => new(0.55, 110, 50, 12),
        Kind.Block => new(0.45, 130, 120, 110),
        Kind.Spark => new(0.35, 90, 80, 90),
        Kind.SecondJump => new(0.5, 110, 50, 90, true),
        Kind.Throw => new(0.3, 50, 50, 50),
        Kind.Grip => new(0.45, 80, 70, 90),
        Kind.Ignition => new(0.45, 90, 40, 70, true),
        Kind.TakeOff => new(0.5, 90, 40, 12),
        Kind.Pull => new(0.25, 60, 4, 90),
        Kind.Stick => new(0.5, 110, 30, 90, true),
        Kind.Step => new(0.42, 40, 6, 30),
        _ => new(0.55, 110, 40, 12),
    };

    private readonly List<Shot> _shots = [];
    private readonly List<(Window Window, Clip Clip, int Frame, int Facing, double X, double Y, double Start)> _ghosts = [];
    private readonly Dictionary<Clip, Clip> _tinted = [];
    private Layer? _held;
    private PetAction _action;
    private double _time, _blocked = double.PositiveInfinity, _jumped = double.PositiveInfinity, _tackled = double.PositiveInfinity, _hookOut, _flipFrom, _ghostAt, _nextArc, _dashX;
    private bool _fromCeiling, _braked, _pulled;
    private int _count, _step;

    /// <summary>Something moves fast.</summary>
    public bool Active => _shots.Count > 0 || _ghosts.Count > 0 || _held is not null;

    /// <param name="shown">The picture of the pet.</param>
    public void Update(double seconds, Pet owner, Combat combat, ThiefEvent? thief, Outfit outfit, SpriteSheet sheet, PetAnimator.Picture shown, double scale)
    {
        _time += seconds;
        var colors = ColorsOf(outfit);
        Notice(owner, combat, thief, scale);
        _action = owner.Action;

        for (int i = _shots.Count - 1; i >= 0; i--)
        {
            var shot = _shots[i];
            if (shot.Kind == Kind.Path) shot.To = _dashX;
            if (shot.Update(_time, colors, scale)) continue;
            shot.Dispose();
            _shots.RemoveAt(i);
        }
        ShowGhosts(owner, sheet, shown, colors, scale);
        ShowHeld(owner, colors, scale);
    }

    /// <summary>Starts what begins at this moment.</summary>
    private void Notice(Pet owner, Combat combat, ThiefEvent? thief, double scale)
    {
        bool begins = owner.Action != _action;
        double x = owner.X, y = owner.Y;
        int facing = owner.Facing;

        if (owner.Action == PetAction.Dash)
        {
            if (begins) _braked = false;
            _dashX = x;
            if (owner.ActionTime >= Pet.DashStart && !_shots.Exists(shot => shot.Kind == Kind.Path) && !_braked)
            {
                Add(Kind.Start, owner.DashFrom, y, facing);
                Add(Kind.Path, owner.DashFrom + facing * 260 * scale, y, facing);
                _ghostAt = owner.DashFrom;
            }
            if (owner.ActionTime >= Pet.DashEnd && !_braked)
            {
                _braked = true;
                Add(Kind.Brake, x + facing * 26 * scale, y, facing);
            }
        }
        if (thief is not null)
        {
            if (thief.TackledAgo < _tackled) Add(Kind.Tackle, thief.X, thief.Y - 40 * scale, facing);
            _tackled = thief.TackledAgo;
        }

        if (combat.BlockedAgo < _blocked)
        {
            int side = combat.BlockedFrom is { } from ? from.X < x ? -1 : 1 : facing;
            Add(owner.Action == PetAction.Block ? Kind.Block : Kind.Spark, x + side * 52 * scale, y - 92 * scale, side);
        }
        _blocked = combat.BlockedAgo;

        if (owner.SecondJumpAgo < _jumped) Add(Kind.SecondJump, x, y - 14 * scale, facing);
        _jumped = owner.SecondJumpAgo;

        double hook = owner.HookOut;
        if (owner.Hook is { } corner)
        {
            if (hook > 0 && _hookOut == 0) Add(Kind.Throw, x + Hand(owner).X * scale, y + Hand(owner).Y * scale, facing);
            if (hook >= 1 && _hookOut < 1) Add(Kind.Grip, corner.X, corner.Y, facing);
        }
        _hookOut = hook;

        if (begins && owner.Action == PetAction.Glide) Add(Kind.Ignition, x, y - 6 * scale, facing);
        if (owner.Action == PetAction.Flip)
        {
            if (begins)
            {
                (_flipFrom, _pulled) = (y, false);
                Add(Kind.TakeOff, x, y, facing);
            }
            double part = Math.Min(1, owner.ActionTime / Pet.FlipLength);
            if (part > 0.68 && !_pulled)
            {
                _pulled = true;
                double end = _flipFrom + (y - _flipFrom) / (part * (2 - part)); // where its jump ends: the window is as high as the pet over it
                Add(Kind.Pull, x, end - SpriteSheet.PetHeight * scale, facing);
            }
        }
        if (owner.UpsideDown)
        {
            if (_action == PetAction.Flip)
            {
                Add(Kind.Stick, x, y, facing);
                _nextArc = _time + 1;
            }
            int step = (int)(owner.Stride * 2);
            bool walks = owner.Action == PetAction.HangWalk && step != _step;
            if (walks || _time > _nextArc)
            {
                Add(Kind.Step, x + (walks || _count % 2 == 0 ? 1 : -1) * facing * 13 * scale, y, facing);
                _nextArc = _time + 1.6 + _count % 3 * 0.7;
            }
            _step = step;
        }
        if (begins && owner.Action == PetAction.Land && (_fromCeiling || _action == PetAction.Glide)) Add(Kind.Landing, x, y, facing);
        _fromCeiling = owner.FromCeiling;
    }

    private void Add(Kind kind, double x, double y, int facing) => _shots.Add(new Shot(pet, kind, _time, _count++, x, y, facing));

    /// <summary>The pet leaves a few pictures of itself along its dash, in one color.</summary>
    private void ShowGhosts(Pet owner, SpriteSheet sheet, PetAnimator.Picture shown, Color[] colors, double scale)
    {
        if (owner.Action == PetAction.Dash && owner.ActionTime is >= Pet.DashStart and < Pet.DashEnd + 0.04 && Math.Abs(owner.X - _ghostAt) >= GhostEvery * scale)
        {
            _ghostAt = owner.X;
            var clip = sheet[shown.Clip];
            if (!_tinted.TryGetValue(clip, out var tinted)) _tinted[clip] = tinted = clip with { Palette = Array.ConvertAll(clip.Palette, color => Tint(color, colors)) };
            _ghosts.Add((new Window(pet, front: false, sheet), tinted, shown.Frame, shown.Facing, owner.X, owner.Y, _time));
        }
        for (int i = _ghosts.Count - 1; i >= 0; i--)
        {
            var (window, clip, frame, facing, x, y, start) = _ghosts[i];
            double part = (_time - start) / GhostLength;
            // The pet has to be away from it first: it would only look blurred.
            if (part < 1) window.Draw(new Scene(clip, frame, facing, Opacity: Math.Round(0.62 * (1 - part) * 16) / 16), x, y, scale);
            else
            {
                window.Dispose();
                _ghosts.RemoveAt(i);
            }
        }
        if (_ghosts.Count == 0) _tinted.Clear();
    }

    /// <summary>Keeps the lights and the shadows of a premultiplied color, between two shades.</summary>
    private static uint Tint(uint color, Color[] shades)
    {
        uint alpha = color >> 24;
        if (alpha == 0) return 0;
        double light = ((color >> 16 & 255) * 0.3 + (color >> 8 & 255) * 0.59 + (color & 255) * 0.11) / alpha;
        return alpha << 24 | Part(shades[0].R, shades[2].R) << 16 | Part(shades[0].G, shades[2].G) << 8 | Part(shades[0].B, shades[2].B);

        uint Part(byte dark, byte bright) => (uint)((dark + (bright - dark) * light) * alpha / 255);
    }

    /// <summary>The cable of the hook, or the jets under the soles: they follow the pet.</summary>
    private void ShowHeld(Pet owner, Color[] colors, double scale)
    {
        double x = owner.X, y = owner.Y;
        int step = (int)(_time * Rate);
        if (owner.Hook is { } hook && owner.HookOut > 0)
        {
            var hand = Hand(owner);
            var from = new Point((x - hook.X) / scale + hand.X, (y - hook.Y) / scale + hand.Y);
            _held ??= new Layer(pet, true, new OverlayCanvas((int)Math.Abs(from.X) + 50, 30, (int)Math.Max(0, from.Y) + 40));
            _held.Draw(hook.X, hook.Y, scale, dc => DrawCable(dc, from, owner.HookOut, step, colors));
        }
        else if (owner.Action == PetAction.Glide)
        {
            _held ??= new Layer(pet, false, new OverlayCanvas(60, 40, 70));
            double fuel = owner.Fuel, since = owner.ActionTime;
            _held.Draw(x, y, scale, dc => DrawJets(dc, owner.Facing, since, fuel, step, colors), step);
        }
        else
        {
            _held?.Dispose();
            _held = null;
        }
    }

    /// <summary>Its left palm while it throws the hook and while it is pulled, from the ground point.</summary>
    private static Vector Hand(Pet owner) => (owner.Action == PetAction.Reel, owner.Facing > 0) switch
    {
        (false, true) => new(18, -150), (false, false) => new(6, -147), (true, true) => new(19, -162), _ => new(8, -160),
    };

    internal static void DrawCable(DrawingContext dc, Point hand, double part, int step, Color[] colors)
    {
        var way = new Point(0, 0) - hand;
        var random = new Random(step);
        var end = hand + way * Out(part);
        double length = way.Length, slack = 9 * (1 - part);
        var across = new Vector(-way.Y, way.X) / Math.Max(1, length);
        const int steps = 24;
        var line = new StreamGeometry();
        using (var path = line.Open())
        {
            path.BeginFigure(hand, false, false);
            for (int i = 1; i <= steps; i++)
            {
                double along = i / (double)steps;
                path.LineTo(hand + (end - hand) * along + across * slack * Math.Sin(along * 15 + step) * Math.Sin(Math.PI * along), true, true);
            }
        }
        dc.DrawGeometry(null, OverlayCanvas.Line(Faint(colors[1]), 7), line);
        dc.DrawGeometry(null, OverlayCanvas.Line(Color.FromRgb(16, 24, 34), 3.6), line);
        dc.DrawGeometry(null, OverlayCanvas.Line(colors[1], 1.5), line);
        if (part >= 1)
        {
            // Two charges run down the tight cable.
            for (int i = 0; i < 2; i++)
            {
                double head = (step * 0.11 + i * 0.5) % 1, size = Math.Min(0.5, 70 / length);
                var from = end - way * Math.Min(1, head);
                Bolt(dc, random, from, end - way * Math.Min(1, head + size), 2.2, colors, rough: true);
            }
            Star(dc, random, hand, 9, colors);
        }

        // The hook: a body and three claws that look where it goes.
        way /= Math.Max(1, length);
        var tip = end + way * 7;
        foreach (var (color, grow) in new[] { (Color.FromRgb(16, 24, 34), 2.6), (Color.FromRgb(196, 210, 222), 0.0) })
        {
            Lens(dc, end - way * (9 + grow), tip + way * grow, 6.5 + grow * 1.6, color);
            foreach (double turn in new[] { -1, 0.15, 1 })
                dc.DrawGeometry(null, OverlayCanvas.Line(color, 2.1 + grow), Claw(tip, tip + way * 1 + across * 7 * turn, tip - way * 8 + across * 9 * turn));
        }
        dc.DrawEllipse(new SolidColorBrush(colors[2]), null, end, 1.9, 1.9);

        static Geometry Claw(Point from, Point middle, Point to)
        {
            var shape = new StreamGeometry();
            using var path = shape.Open();
            path.BeginFigure(from, false, false);
            path.QuadraticBezierTo(middle, to, true, true);
            return shape;
        }
    }

    /// <summary>Two thin jets, that cough when there is almost no fuel left.</summary>
    internal static void DrawJets(DrawingContext dc, int facing, double since, double fuel, int step, Color[] colors)
    {
        // The soles, from the first picture of the glide to its loop.
        double settled = Out(Math.Min(1, since * Rate / 6));
        var soles = facing > 0 ? new[] { (new Point(21, -23), new Point(9, -8)), (new Point(-34, -28), new Point(-22, -13)) } : [(new Point(-14, -22), new Point(-5, -7)), (new Point(14, -29), new Point(4, -14))];
        for (int i = 0; i < 2; i++)
        {
            var random = new Random(step * 2 + i);
            bool coughs = fuel < 0.3 && random.NextDouble() < 0.55 - fuel;
            var at = soles[i].Item1 + (soles[i].Item2 - soles[i].Item1) * settled;
            var way = new Vector(-facing * 0.1, 1);
            double power = (since < 0.2 ? 1.35 : 1) * (fuel < 0.3 ? 0.6 + fuel : 1) * (0.88 + random.NextDouble() * 0.24);
            if (coughs) Dust(dc, random, at + new Vector(0, 8), 0.35 + random.NextDouble() * 0.3, 3, 0, 9);
            else
            {
                foreach (var (color, wide) in Layers(colors, 6.2)) Jet(dc, at, way, (12 + wide * 2.6) * power, wide, color);
                dc.DrawEllipse(new SolidColorBrush(colors[3]), null, at + way * 11 * power, 1.3, 2.6);
            }
            for (int j = 0; j < 3; j++)
            {
                double age = (step * 0.09 + j / 3.0 + i * 0.17) % 1;
                var ember = new Random(j + i * 7 + (int)(step * 0.09 + j / 3.0 + i * 0.17) * 31);
                var place = at + way * (12 + 44 * age) + new Vector((ember.NextDouble() - 0.5) * 20 * age, 0);
                Lens(dc, place, place + way * 5 * (1 - age), 2.2 * (1 - age), colors[1 + j % 2]);
            }
        }

        static void Jet(DrawingContext dc, Point from, Vector way, double length, double width, Color color)
        {
            var across = new Vector(way.Y, -way.X) * width / 2;
            Fill(dc, [from - across * 0.7, from + way * length * 0.25 - across, from + way * length, from + way * length * 0.25 + across, from + across * 0.7], color);
        }
    }

    /// <param name="to">For the path of a dash: where the pet is now, from the middle of the drawing.</param>
    /// <param name="front">What goes in front of the pet, or behind it.</param>
    internal static void Draw(DrawingContext dc, Kind kind, int seed, double part, int side, double to, bool front, Color[] colors)
    {
        var shape = new Random(seed * 100);
        var jump = new Random(seed * 100 + (int)(part * LookOf(kind).Length * Rate)); // for what changes at each picture
        var at = new Point(0, 0);
        double left = 1 - part;
        switch (kind)
        {
            case Kind.Start when !front:
                // The air opens behind it, across its way.
                dc.PushTransform(new ScaleTransform(0.34, 1));
                Ring(dc, new Point(0, -76), 24 + 62 * Out(part), 11 * left, colors);
                dc.Pop();
                break;
            case Kind.Start:
                Dust(dc, shape, at, part, 12, -side, 95);
                Sparks(dc, shape, new Point(0, -12), part, colors, 7, -side, 70);
                break;

            case Kind.Path:
                double from = -side * 260, reach = (to - from) * side;
                if (reach < 12) break;
                if (!front)
                {
                    // Thin lines of speed, that get shorter from where it came.
                    for (int i = 0; i < 11; i++)
                    {
                        double high = -12 - 128 * shape.NextDouble(), near = shape.NextDouble() * 0.5, far = Math.Min(1, near + 0.3 + shape.NextDouble() * 0.5), thick = 1.6 + shape.NextDouble() * 2.8, tail = near + (far - near) * Math.Min(1, part * 1.5);
                        if (part > 0.66) break;
                        Lens(dc, new Point(from + side * reach * tail, high), new Point(from + side * reach * far, high), thick * 2.2, Faint(colors[1]));
                        Lens(dc, new Point(from + side * reach * tail, high), new Point(from + side * reach * far, high), thick * (1 - part), colors[i % 3 == 0 ? 3 : 2]);
                    }
                    break;
                }
                // Lightning stays a moment on its way.
                dc.PushOpacity(Math.Min(1, left * 1.7));
                for (int i = 0; i < 3; i++)
                {
                    double begin = Math.Min(0.8, part * 0.9) + jump.NextDouble() * 0.12, finish = begin + 0.25 + jump.NextDouble() * 0.5;
                    if (finish > 1) finish = 1;
                    if (finish - begin < 0.08) continue;
                    double high = -30 - 42 * i;
                    Bolt(dc, jump, new Point(from + side * reach * begin, high + jump.Next(-12, 12)), new Point(from + side * reach * finish, high + jump.Next(-12, 12)), (i == 1 ? 3.4 : 2.1) * (0.5 + left / 2), colors, rough: true);
                }
                dc.Pop();
                break;

            case Kind.Tackle:
                Ring(dc, at, 14 + 66 * Out(part), 11 * left, colors);
                if (part < 0.6) Star(dc, shape, at, 62 * (1 - part / 0.6), colors);
                Arcs(dc, jump, at, 5, 34, 74, 2.8, left, colors);
                Sparks(dc, shape, at, part, colors, 16, side, 92);
                break;

            case Kind.Brake:
                Dust(dc, shape, at, part, 13, side, 78);
                if (part < 0.5) Sparks(dc, shape, new Point(0, -3), part * 2, colors, 7, side, 56);
                break;

            case Kind.Block:
                if (part < 0.7)
                {
                    double own = part / 0.7;
                    dc.PushOpacity(1 - own * own);
                    Crescent(dc, new Point(-side * 46, 0), 62 + 16 * Out(own), side, own, colors, 1.15);
                    dc.Pop();
                }
                Ring(dc, at, 10 + 74 * Out(part), 8 * left, colors);
                if (part < 0.55) Star(dc, shape, at, 66 * (1 - part / 0.55), colors);
                Arcs(dc, jump, at, 6, 30, 78, 3, left, colors);
                Sparks(dc, shape, at, part, colors, 18, side, 96);
                Sparks(dc, shape, at, part, colors, 6, -side, 60);
                break;
            case Kind.Spark:
                Ring(dc, at, 8 + 40 * Out(part), 6 * left, colors);
                if (part < 0.6) Star(dc, shape, at, 42 * (1 - part / 0.6), colors);
                Sparks(dc, shape, at, part, colors, 12, side, 66);
                break;

            case Kind.SecondJump:
                FlatRing(dc, at, 16 + 66 * Out(part), 11 * left, colors, front);
                if (part > 0.14) FlatRing(dc, at + new Vector(0, 8), 10 + 42 * Out((part - 0.14) / 0.86), 7 * left, colors, front);
                if (!front)
                {
                    Dust(dc, shape, at + new Vector(0, 10), part, 8, 0, 70);
                    break;
                }
                for (int i = 0; i < 3; i++)
                {
                    // On the ring itself.
                    double angle = 0.3 + i + jump.NextDouble() * 0.5, radius = 16 + 66 * Out(part);
                    if (part > 0.12 && left > 0.25) Bolt(dc, jump, new Point(radius * Math.Cos(angle), radius * 0.3 * Math.Sin(angle)), new Point(radius * Math.Cos(angle + 0.7), radius * 0.3 * Math.Sin(angle + 0.7)), 2.3 * left + 0.5, colors);
                }
                Falling(dc, shape, at, part, 14, 48, 74, colors);
                break;

            case Kind.Throw:
                Ring(dc, at, 5 + 24 * Out(part), 5 * left, colors);
                if (part < 0.6) Star(dc, shape, at, 26 * (1 - part / 0.6), colors);
                break;
            case Kind.Grip:
                Ring(dc, at, 7 + 42 * Out(part), 7 * left, colors);
                if (part < 0.6) Star(dc, shape, at, 44 * (1 - part / 0.6), colors);
                Arcs(dc, jump, at, 4, 16, 44, 2.4, left, colors);
                Falling(dc, shape, at, part, 10, 30, 70, colors);
                break;

            case Kind.Ignition:
                FlatRing(dc, at, 12 + 50 * Out(part), 8 * left, colors, front);
                if (front) Falling(dc, shape, at, part, 9, 34, 54, colors);
                break;

            case Kind.TakeOff:
                Dust(dc, shape, at, part, 12, 0, 66);
                if (part < 0.5) Sparks(dc, shape, new Point(side * 8, -3), part * 2, colors, 5, side, 40);
                break;
            case Kind.Pull:
                // From the window to the soles that come near.
                for (int i = -1; i <= 1; i++)
                    Bolt(dc, jump, new Point(i * 20 + jump.Next(-6, 6), 0), new Point(i * 9 + jump.Next(-5, 5), 32 * left + 6), i == 0 ? 3.2 : 2.2, colors);
                break;
            case Kind.Stick:
                FlatRing(dc, at + new Vector(0, 5), 14 + 66 * Out(part), 10 * left, colors, front);
                if (!front) break;
                foreach (int foot in new[] { -14, 14 })
                {
                    Arcs(dc, jump, new Point(foot, 3), 2, 12, 34, 2.4, left, colors, below: true);
                    if (part < 0.5) Star(dc, shape, new Point(foot, 3), 24 * (1 - part * 2), colors);
                }
                Falling(dc, shape, at, part, 14, 44, 72, colors);
                break;
            case Kind.Step:
                if (part < 0.55)
                    for (int i = 0; i < 2; i++) Bolt(dc, jump, new Point(-13 + i * 8 + jump.Next(-3, 3), 1), new Point(6 + i * 7 + jump.Next(-3, 3), 5 + jump.Next(0, 6)), 1.8, colors);
                dc.PushOpacity(left);
                Lens(dc, new Point(-20, 2.5), new Point(20, 2.5), 9, Faint(colors[1]));
                Lens(dc, new Point(-14, 2), new Point(14, 2), 3.4, colors[2]);
                dc.Pop();
                break;

            case Kind.Landing:
                Dust(dc, shape, at, part, 16, 0, 84);
                break;
        }
    }

    /// <summary>Short lightning all around a place.</summary>
    private static void Arcs(DrawingContext dc, Random random, Point middle, int count, double near, double far, double width, double left, Color[] colors, bool below = false)
    {
        if (left < 0.42) return;
        for (int i = 0; i < count; i++)
        {
            double angle = (i + random.NextDouble() * 0.8) / count * Math.PI * (below ? 1 : 2), turn = (random.NextDouble() - 0.5) * 0.8;
            Bolt(dc, random, middle + new Vector(Math.Cos(angle), Math.Sin(angle)) * near * (0.3 + random.NextDouble() * 0.7), middle + new Vector(Math.Cos(angle + turn), Math.Sin(angle + turn)) * far * (0.65 + random.NextDouble() * 0.35), width * left + 0.4, colors);
        }
    }

    /// <summary>Sparks that leave to the sides, then drop.</summary>
    private static void Falling(DrawingContext dc, Random random, Point from, double part, int count, double wide, double low, Color[] colors)
    {
        for (int i = 0; i < count; i++)
        {
            double across = (random.NextDouble() * 2 - 1) * wide, down = low * (0.35 + random.NextDouble() * 0.65), length = (6 + random.NextDouble() * 9) * (1 - part);
            var at = from + new Vector(across * (0.25 + 0.75 * Out(part)), 4 + down * part * (0.5 + 0.5 * part));
            var way = new Vector(across * 0.012, 1);
            if (length < 1.2) continue;
            Lens(dc, at, at + way * length * 1.25, 5 * (1 - part * 0.5), colors[1]);
            Lens(dc, at, at + way * length, 2.4 * (1 - part * 0.5), colors[3]);
        }
    }

    public void Dispose()
    {
        foreach (var shot in _shots) shot.Dispose();
        foreach (var ghost in _ghosts) ghost.Window.Dispose();
        _held?.Dispose();
        _shots.Clear();
        _ghosts.Clear();
        _tinted.Clear();
        _held = null;
    }

    /// <summary>An effect that stays where it began.</summary>
    private sealed class Shot(nint pet, Kind kind, double start, int seed, double x, double y, int facing) : IDisposable
    {
        private readonly Look _look = LookOf(kind);
        private Layer? _front, _back;

        public Kind Kind => kind;

        /// <summary>On the screen: where the pet is now.</summary>
        public double To { get; set; }

        /// <returns>False once there is nothing left to see.</returns>
        public bool Update(double time, Color[] colors, double scale)
        {
            double part = (time - start) / _look.Length, to = (To - x) / scale;
            if (part >= 1) return false;
            int step = (int)((time - start) * Rate);
            Show(ref _front, true);
            if (_look.Behind) Show(ref _back, false);
            return true;

            void Show(ref Layer? layer, bool front)
            {
                layer ??= new Layer(pet, front, new OverlayCanvas(_look.Half, _look.Above, _look.Under));
                layer.Draw(x, y, scale, dc => Draw(dc, kind, seed, part, facing, to, front, colors), step);
            }
        }

        public void Dispose()
        {
            _front?.Dispose();
            _back?.Dispose();
        }
    }

    /// <summary>A drawing and its window.</summary>
    private sealed class Layer(nint pet, bool front, OverlayCanvas canvas) : IDisposable
    {
        private readonly Window _window = new(pet, front);
        private SpriteOverlay? _picture;
        private int _step = -1;
        private double _scale;

        /// <param name="step">It is only drawn again when this changes. Without it, it always is.</param>
        public void Draw(double x, double y, double scale, Action<DrawingContext> draw, int step = -1)
        {
            if (_picture is null || step < 0 || step != _step || scale != _scale) _picture = canvas.Draw(scale, draw);
            (_step, _scale) = (step, scale);
            _window.Draw(new Scene(Clip.Empty, 0, 1, Overlay: _picture), x, y, scale);
        }

        public void Dispose() => _window.Dispose();
    }

    /// <summary>A window with an owner is always above it. What goes behind has none, and goes right under the pet.</summary>
    private sealed class Window(nint pet, bool front, SpriteSheet? sheet = null) : SpriteWindow(sheet, 0, front ? pet : 0, takesClicks: false)
    {
        private bool _placed;

        public void Draw(in Scene scene, double x, double y, double scale)
        {
            const uint noMove = 0x2;
            Show(scene, x, y, scale);
            if (_placed || front) return;
            _placed = true;
            SetWindowPos(Handle, pet, 0, 0, 0, 0, noMove | SwpNoSize | SwpNoActivate);
        }
    }
}
