using System.Globalization;
using System.Windows;
using System.Windows.Media;
using SyntheticOdyssey.Core;
using static SyntheticOdyssey.App.OverlayCanvas;

namespace SyntheticOdyssey.App;

/// <summary>What the owner aims at during the fight against a boss or a rival: the weak spot that is lit, and the ring that closes on the rival.</summary>
internal sealed class ChallengeMarks
{
    /// <summary>A click this far from the middle of a weak spot still counts, at 100 %.</summary>
    public const double SpotRadius = 30;

    private const double Rate = 24, WordLength = 0.8, RingTo = 30, RingSpeed = 95, RingFrom = 1;

    /// <summary>How high the middle of a rival is.</summary>
    private const double Chest = -78;

    private static readonly Color Dark = Color.FromRgb(0x0D, 0x11, 0x19), Yellow = Color.FromRgb(0xFF, 0xE4, 0x5C), Pale = Color.FromRgb(0xFF, 0xF8, 0xD8), Cyan = Color.FromRgb(0x39, 0xD5, 0xFF),
        Red = Color.FromRgb(0xFF, 0x5A, 0x5F), Magenta = Color.FromRgb(0xFF, 0x2B, 0xD6);

    /// <summary>The four weak spots of each kind, on the giant pictures, from the ground point.</summary>
    private static readonly Point[][] Spots =
    [
        [new(43, -196), new(-5, -250), new(-76, -205), new(56, -98)], // drone
        [new(30, -242), new(-12, -292), new(75, -130), new(0, -62)], // jellyfish
        [new(60, -68), new(-55, -130), new(-5, -100), new(97, -133)], // spider
        [new(75, -135), new(5, -105), new(-50, -125), new(40, -50)], // hound
        [new(70, -195), new(-50, -195), new(70, -80), new(-88, -97)], // brute
        [new(67, -228), new(14, -185), new(58, -62), new(-30, -82)], // stalker
    ];

    private readonly OverlayCanvas _canvas;
    private readonly bool _boss;
    private SpriteOverlay? _picture;
    private (int, int, int, int, double) _drawn;
    private int _spotsHit;
    private Point _hitAt;
    private double _wordFor = double.PositiveInfinity;

    public ChallengeMarks(bool boss)
    {
        _boss = boss;
        _canvas = boss ? new(150, 420, 10) : new(130, 230, 40);
    }

    /// <summary>Where the lit weak spot is, or null.</summary>
    public static Point? SpotOf(Glitch glitch, Combat combat) =>
        glitch is { Boss: true, Active: true } && combat.WeakSpot is { } spot ? new Point(Spots[(int)glitch.Kind][spot].X * glitch.Facing, Spots[(int)glitch.Kind][spot].Y) : null;

    /// <param name="top">Top of the health bar: the stars of a stunned boss turn above it.</param>
    /// <returns>Null when there is nothing to show.</returns>
    public SpriteOverlay? Picture(Glitch glitch, Combat combat, double top, double seconds, double scale)
    {
        if (_boss) return Boss(glitch, combat, top, seconds, scale);

        var hitIn = glitch.HitIn is <= RingFrom ? glitch.HitIn : null; // the ring comes a little later than the pose
        bool now = combat.CanParry(glitch), missed = glitch.ParryMissed && glitch.Action is GlitchAction.WindUp or GlitchAction.Strike;
        _wordFor = combat.ParriedAgo;
        bool parried = _wordFor < WordLength;
        if (hitIn is null && !missed && !parried) return _picture = null;
        if (!Changed((hitIn is { } left ? (int)(left * 60) : -1, now ? 1 : 0, missed ? 1 : 0, parried ? (int)(_wordFor * Rate) : -1, scale))) return _picture;
        return _picture = _canvas.Draw(scale, dc =>
        {
            var middle = new Point(0, Chest);
            if (hitIn is { } seconds)
            {
                Ring(dc, middle, RingTo, now ? Pale : Cyan, now ? 5 : 2.5);
                Ring(dc, middle, RingTo + Math.Max(0, seconds) * RingSpeed, Magenta, 4);
            }
            if (parried)
            {
                if (_wordFor < 0.25) Burst(dc, new Point(40 * glitch.Facing, Chest), _wordFor / 0.25, Cyan);
                Word(dc, "Parried!", new Point(0, -196 - 16 * _wordFor), Cyan, _wordFor);
            }
            else if (missed) Word(dc, "Too early!", new Point(0, -196), Red, 0);
        });
    }

    private SpriteOverlay? Boss(Glitch glitch, Combat combat, double top, double seconds, double scale)
    {
        _wordFor += seconds;
        if (combat.WeakSpotsHit != _spotsHit)
        {
            _spotsHit = combat.WeakSpotsHit;
            if (_spotsHit > 0) _wordFor = 0;
        }
        var spot = SpotOf(glitch, combat);
        if (spot is { } lit) _hitAt = lit;
        bool word = _wordFor < WordLength, stunned = glitch is { Active: true, StunnedFor: > 0.1 };
        if (spot is null && !word && !stunned) return _picture = null;
        double part = 1 - combat.WeakSpotTime / combat.WeakSpotLength;
        if (!Changed((spot is null ? -1 : combat.WeakSpot!.Value * 1000 + (int)(combat.WeakSpotTime * Rate), word ? (int)(_wordFor * Rate) : -1, stunned ? (int)(glitch.StunnedFor * 12) : -1, glitch.Facing, scale))) return _picture;
        return _picture = _canvas.Draw(scale, dc =>
        {
            if (stunned)
                for (int i = 0; i < 3; i++)
                {
                    double turn = -glitch.StunnedFor * 5 + i * 2.1;
                    dc.DrawRectangle(new SolidColorBrush(Cyan), Line(Dark, 2.5), new Rect(Math.Cos(turn) * 46 - 5, top - 22 + Math.Sin(turn) * 8, 10, 10));
                }
            if (spot is { } at)
            {
                // Nearly invisible, so that the whole disc takes the click.
                dc.DrawEllipse(new SolidColorBrush(Color.FromArgb(2, 255, 255, 255)), null, at, SpotRadius, SpotRadius);
                double beat = 13 + Math.Sin(combat.WeakSpotTime * 12) * 2;
                Ring(dc, at, beat, Yellow, 4);
                dc.DrawEllipse(new SolidColorBrush(Pale), Line(Dark, 1.5), at, 5, 5);
                Arc(dc, at, 24, part, Line(Dark, 6));
                Arc(dc, at, 24, part, Line(Colors.White, 3));
            }
            if (word)
            {
                if (_wordFor < 0.25) Burst(dc, _hitAt, _wordFor / 0.25, Yellow);
                bool third = stunned && _spotsHit % 3 == 0;
                Word(dc, third ? "Stunned!" : "Critical!", new Point(Math.Clamp(_hitAt.X, -90, 90), _hitAt.Y - 28 - 20 * _wordFor), third ? Cyan : Yellow, _wordFor);
            }
        });
    }

    private bool Changed((int, int, int, int, double) wanted)
    {
        if (_picture is not null && wanted == _drawn) return false;
        _drawn = wanted;
        return true;
    }

    private static void Ring(DrawingContext dc, Point middle, double radius, Color color, double width)
    {
        dc.DrawEllipse(null, Line(Dark, width + 3), middle, radius, radius);
        dc.DrawEllipse(null, Line(color, width), middle, radius, radius);
    }

    /// <summary>A part of a circle, from the top and to the right.</summary>
    private static void Arc(DrawingContext dc, Point middle, double radius, double part, Pen pen)
    {
        double angle = Math.Clamp(part, 0.01, 0.999) * Math.PI * 2;
        var shape = new StreamGeometry();
        using (var path = shape.Open())
        {
            path.BeginFigure(middle + new Vector(0, -radius), false, false);
            path.ArcTo(middle + new Vector(Math.Sin(angle) * radius, -Math.Cos(angle) * radius), new Size(radius, radius), 0, part > 0.5, SweepDirection.Clockwise, true, false);
        }
        dc.DrawGeometry(null, pen, shape);
    }

    private static void Burst(DrawingContext dc, Point middle, double part, Color color)
    {
        dc.PushOpacity(1 - part * 0.7);
        foreach (var pen in (Pen[])[Line(Dark, 7), Line(color, 3.5)])
            for (int i = 0; i < 9; i++)
            {
                double angle = i * Math.PI * 2 / 9 + 0.3, length = i % 2 == 0 ? 16 : 10;
                var way = new Vector(Math.Cos(angle), Math.Sin(angle));
                dc.DrawLine(pen, middle + way * (12 + 26 * part), middle + way * (12 + 26 * part + length * (1 - part)));
            }
        dc.Pop();
    }

    /// <param name="ago">Seconds since the word appeared: it fades at the end.</param>
    private static void Word(DrawingContext dc, string word, Point at, Color color, double ago)
    {
        var text = new FormattedText(word, CultureInfo.InvariantCulture, FlowDirection.LeftToRight, new Typeface(Theme.Font, FontStyles.Normal, FontWeights.Bold, FontStretches.Normal), 20, Brushes.White, 1);
        var shape = text.BuildGeometry(new Point(at.X - text.Width / 2, at.Y - text.Height / 2));
        dc.PushOpacity(Math.Clamp((WordLength - ago) * 4, 0, 1));
        dc.DrawGeometry(null, Line(Dark, 5), shape);
        dc.DrawGeometry(new SolidColorBrush(color), null, shape);
        dc.Pop();
    }
}
