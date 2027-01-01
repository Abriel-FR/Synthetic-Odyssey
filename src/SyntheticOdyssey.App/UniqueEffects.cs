using System.Windows;
using System.Windows.Media;
using SyntheticOdyssey.Core;
using static SyntheticOdyssey.App.EffectShapes;

namespace SyntheticOdyssey.App;

/// <summary>
/// What the effect of a unique weapon looks like, over the pet and the enemies: a second cut, a hotter and hotter impact, lightning,
/// a final cut, or what flows back to the pet. Its window only exists while there is something to see.
/// </summary>
/// <param name="pet">The window of the pet.</param>
internal sealed class UniqueEffects(nint pet) : IDisposable
{
    private const double Rate = 24;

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
        var colors = UniqueColors[(int)effect.Type];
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

    /// <summary>In front of the pet and of the enemies.</summary>
    private sealed class Window(nint pet) : SpriteWindow(null, 0, pet, takesClicks: false)
    {
        public void Draw(SpriteOverlay picture, double x, double y, double scale) => Show(new Scene(Clip.Empty, 0, 1, Overlay: picture), x, y, scale);
    }
}
