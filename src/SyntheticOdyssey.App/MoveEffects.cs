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

    internal enum Kind { Start, Path, Tackle, Brake, Block, Spark, SecondJump, Throw, Grip, Ignition, TakeOff, Stick, Landing }

    /// <param name="Length">In seconds.</param>
    /// <param name="Half">Half the width of its drawing, at 100 %.</param>
    internal readonly record struct Look(double Length, int Half, int Above, int Under, bool Behind = false);

    internal static Look LookOf(Kind kind) => kind switch
    {
        Kind.Start => new(0.4, 110, 170, 20, true),
        Kind.Path => new(0.7, 330, 165, 15, true),
        Kind.Tackle => new(0.42, 120, 110, 80),
        Kind.Brake => new(0.55, 110, 50, 12),
        Kind.Block => new(0.45, 130, 120, 110),
        Kind.Spark => new(0.35, 90, 80, 90),
        Kind.SecondJump => new(0.5, 110, 50, 90, true),
        Kind.Throw => new(0.3, 50, 50, 50),
        Kind.Grip => new(0.45, 80, 70, 90),
        Kind.Ignition => new(0.45, 90, 40, 70, true),
        Kind.TakeOff => new(0.5, 90, 40, 12),
        Kind.Stick => new(0.5, 110, 30, 90, true),
        _ => new(0.55, 110, 40, 12),
    };

    private readonly List<Shot> _shots = [];
    private readonly List<(Window Window, Clip Clip, int Frame, int Facing, double X, double Y, double Start)> _ghosts = [];
    private readonly Dictionary<Clip, Clip> _tinted = [];
    private Layer? _held;
    private SpriteSheet? _sheet;
    private PetAction _action;
    private double _time, _blocked = double.PositiveInfinity, _jumped = double.PositiveInfinity, _tackled = double.PositiveInfinity, _hookOut, _flipFrom, _ghostAt, _dashX, _holdsSince;
    private bool _fromCeiling, _braked;
    private int _count, _heldFor, _stepped;
    private readonly List<(double Time, Soles.Sole[] Soles)> _past = [];
    private readonly double[] _gaps = [99, 99];
    private readonly bool[] _nearing = new bool[2];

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
        ShowHeld(owner, shown, colors, scale);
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
                _flipFrom = y;
                if (_action == PetAction.Crouch) Add(Kind.TakeOff, x, y, facing); // from the hand of its owner, there is no ground under it
            }
        }
        if (owner.UpsideDown && _action == PetAction.Flip) Add(Kind.Stick, x, y, facing);
        if (begins && owner.Action == PetAction.Land && (_fromCeiling || _action == PetAction.Glide)) Add(Kind.Landing, x, y, facing);
        _fromCeiling = owner.FromCeiling;
    }

    private void Add(Kind kind, double x, double y, int facing) => _shots.Add(new Shot(pet, kind, _time, _count++, x, y, facing));

    /// <summary>The pet leaves a few pictures of itself along its dash, in one color.</summary>
    private void ShowGhosts(Pet owner, SpriteSheet sheet, PetAnimator.Picture shown, Color[] colors, double scale)
    {
        if (_sheet != sheet)
        {
            // The pictures of the previous outfit are closed: nothing can draw them any more.
            foreach (var ghost in _ghosts) ghost.Window.Dispose();
            _ghosts.Clear();
            _tinted.Clear();
            _sheet = sheet;
        }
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

    /// <summary>What follows the pet: the air in front of its dash, the cable of its hook, the jets or the light of its soles.</summary>
    private void ShowHeld(Pet owner, PetAnimator.Picture shown, Color[] colors, double scale)
    {
        double x = owner.X, y = owner.Y;
        int step = (int)(_time * Rate);
        var action = owner.Action;
        bool flips = action == PetAction.Flip, dashes = action == PetAction.Dash && owner.ActionTime is >= Pet.DashStart and < Pet.DashEnd;
        var soles = Soles.Of(shown);
        int held = owner.Hook is not null && owner.HookOut > 0 ? 1 : soles is null ? dashes ? 2 : 0 : action == PetAction.Glide ? 3 : flips ? 4 : owner.UpsideDown ? 5 : 0;
        if (held != _heldFor)
        {
            _held?.Dispose();
            _held = null;
            _heldFor = held;
            _past.Clear();
            if (held == 4) _gaps[0] = _gaps[1] = 99;
        }

        switch (held)
        {
            case 1:
                var hook = owner.Hook!.Value;
                var hand = Hand(owner);
                var from = new Point((x - hook.X) / scale + hand.X, (y - hook.Y) / scale + hand.Y);
                if (owner.HookOut < 1) _holdsSince = _time;
                _held ??= new Layer(pet, true, new OverlayCanvas((int)Math.Abs(from.X) + 50, 30, (int)Math.Max(0, from.Y) + 40));
                _held.Draw(hook.X, hook.Y, scale, dc => MoveShapes.DrawCable(dc, from, owner.HookOut, _time - _holdsSince, step, colors));
                break;

            case 2:
                _held ??= new Layer(pet, true, new OverlayCanvas(80, 125, 15));
                double rush = Math.Sin(Math.PI * Math.Clamp((owner.ActionTime - Pet.DashStart) / (Pet.DashEnd - Pet.DashStart), 0.1, 0.95));
                _held.Draw(x, y, scale, dc => MoveShapes.DrawBow(dc, owner.Facing, rush, step, colors));
                break;

            case 3:
                // On the screen, as the jets leave the pet.
                var shift = new Vector((x + shown.ShiftX * scale) / scale, y / scale);
                _past.Insert(0, (_time, Array.ConvertAll(soles!, sole => sole.Moved(shift))));
                while (_past.Count > 2 && _time - _past[^2].Time > 0.3) _past.RemoveAt(_past.Count - 1);
                _held ??= new Layer(pet, false, new OverlayCanvas(70, 45, 100));
                double fuel = owner.Fuel, since = owner.ActionTime;
                var back = new Vector(-x / scale, -y / scale);
                _held.Draw(x, y, scale, dc => MoveShapes.DrawJets(dc, _past.ConvertAll(was => (_time - was.Time, Array.ConvertAll(was.Soles, sole => sole.Moved(back)))), since, fuel, step, colors), step);
                break;

            case 4 or 5:
                double part = flips ? Math.Min(1, owner.ActionTime / Pet.FlipLength) : 1, ceiling = 0;
                if (flips && part > 0) ceiling = (_flipFrom + (y - _flipFrom) / (part * (2 - part)) - y) / scale - SpriteSheet.PetHeight; // where its jump ends: the window is as high as the pet over it
                if (_held is null || step != _stepped)
                {
                    // A sole that holds is seen a little under the window: the camera looks from above.
                    var rest = Soles.Of(new PetAnimator.Picture(shown.Facing > 0 ? "hangR" : "hangL", 0, shown.Facing))!;
                    for (int foot = 0; foot < 2; foot++)
                    {
                        double gap = Math.Max(0, soles![foot].Middle.Y - ceiling - rest[foot].Middle.Y);
                        if (Math.Abs(gap - _gaps[foot]) > 0.05) _nearing[foot] = gap < _gaps[foot];
                        _gaps[foot] = gap;
                    }
                    _stepped = step;
                }
                _held ??= new Layer(pet, true, flips ? new OverlayCanvas(75, 200, 15) : new OverlayCanvas(65, 14, 34));
                double power = flips ? Math.Clamp((part - 0.25) / 0.35, 0, 1) : 1, side = shown.ShiftX;
                _held.Draw(x + side * scale, y, scale, dc => MoveShapes.DrawMagnets(dc, soles!, ceiling, _gaps, _nearing, power, _time, step, colors), step);
                break;
        }
    }

    /// <summary>Its left palm while it throws the hook and while it is pulled, from the ground point.</summary>
    private static Vector Hand(Pet owner) => (owner.Action == PetAction.Reel, owner.Facing > 0) switch
    {
        (false, true) => new(18, -150), (false, false) => new(6, -147), (true, true) => new(19, -162), _ => new(8, -160),
    };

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
            case Kind.Start:
                MoveShapes.DrawGate(dc, side, part, front, colors);
                if (!front) break;
                Dust(dc, shape, at, part, 12, -side, 95);
                Sparks(dc, shape, new Point(0, -12), part, colors, 7, -side, 70);
                break;
            case Kind.Path:
                double from = -side * 260, reach = (to - from) * side;
                if (reach > 12) MoveShapes.DrawWake(dc, shape, from, side, reach, part, front, colors);
                break;

            case Kind.Tackle:
                Ring(dc, at, 14 + 66 * Out(part), 11 * left, colors);
                if (part < 0.6) Star(dc, shape, at, 62 * (1 - part / 0.6), colors);
                MoveShapes.Glow(dc, at, 64, 64, colors[1], 0.7 * left);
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
                MoveShapes.Glow(dc, at, 44, 44, colors[1], 0.7 * left);
                Falling(dc, shape, at, part, 10, 30, 70, colors);
                break;

            case Kind.Ignition:
                FlatRing(dc, at, 12 + 50 * Out(part), 8 * left, colors, front);
                break;

            case Kind.TakeOff:
                Dust(dc, shape, at, part, 12, 0, 66);
                if (part < 0.5) Sparks(dc, shape, new Point(side * 8, -3), part * 2, colors, 5, side, 40);
                break;
            case Kind.Stick:
                FlatRing(dc, at + new Vector(0, 4), 34 + 26 * Out(part), 5 * left, colors, front);
                break;

            case Kind.Landing:
                Dust(dc, shape, at, part, 16, 0, 84);
                break;
        }
    }

    /// <summary>Short lightning all around a place.</summary>
    private static void Arcs(DrawingContext dc, Random random, Point middle, int count, double near, double far, double width, double left, Color[] colors)
    {
        if (left < 0.42) return;
        for (int i = 0; i < count; i++)
        {
            double angle = (i + random.NextDouble() * 0.8) / count * Math.PI * 2, turn = (random.NextDouble() - 0.5) * 0.8;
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
