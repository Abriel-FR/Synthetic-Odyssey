using System.Windows;
using System.Windows.Media;
using SyntheticOdyssey.Core;
using static SyntheticOdyssey.App.OverlayCanvas;

namespace SyntheticOdyssey.App;

/// <summary>What the code draws for the events: the rings of the chest and the bubble of the merchant.</summary>
internal sealed class EventMarks
{
    /// <summary>The ring touches the chest exactly on the beat, and shows up this long before.</summary>
    private const double RingLength = 0.8, RingFrom = 104, RingTo = 56, ChestMiddle = -40;
    private const double DrawRate = 30;

    private static readonly Color Dark = Color.FromRgb(0x0D, 0x11, 0x19), Cyan = Color.FromRgb(0x39, 0xD5, 0xFF), Amber = Color.FromRgb(0xFF, 0xB5, 0x2E),
        Red = Color.FromRgb(0xFF, 0x5A, 0x5F), Pale = Color.FromRgb(0xF4, 0xF7, 0xFB), Rubber = Color.FromRgb(0x3E, 0x3C, 0x4A);

    private readonly OverlayCanvas _ringCanvas = new(112, 176, 76);
    private SpriteOverlay? _rings;
    private (int, int, int, double) _ringsDrawn;
    private int _results;
    private double _resultAt;

    private readonly OverlayCanvas _bubbleCanvas = new(78, 186, 0);
    private SpriteOverlay? _bubble;
    private double _bubbleScale;

    /// <summary>The bubble of a merchant that waits for the owner.</summary>
    public SpriteOverlay Bubble(double scale)
    {
        if (_bubble is not null && scale == _bubbleScale) return _bubble;
        _bubbleScale = scale;
        return _bubble = _bubbleCanvas.Draw(scale, dc =>
        {
            dc.DrawGeometry(new SolidColorBrush(Dark), Line(Cyan, 2.5), Geometry.Parse("M31,-181 L67,-181 L74,-174 L74,-143 L47,-143 L37,-133 L38,-143 L31,-143 Z"));
            dc.PushTransform(new MatrixTransform(0.5, 0, 0, 0.5, 52.5, -162));
            EmoteBubble.DrawCredit(dc);
            dc.Pop();
        });
    }

    /// <summary>A light for each beat above the chest, a cross for each mistake that jams its lock, and the rings that close on it.</summary>
    public SpriteOverlay Rings(ChestEvent chest, double scale)
    {
        double time = chest.PhaseTime;
        if (chest.Results.Count != _results) (_results, _resultAt) = (chest.Results.Count, time);
        var wanted = ((int)((chest.Jammed ? chest.JammedFor : time) * DrawRate), _results, chest.Mistakes, scale);
        if (_rings is not null && wanted == _ringsDrawn) return _rings;
        _ringsDrawn = wanted;
        return _rings = _ringCanvas.Draw(scale, dc =>
        {
            var middle = new Point(0, ChestMiddle);
            double since = _results == 0 ? 1 : time - _resultAt;
            bool wrong = chest.MistakeAgo < 0.3, hit = !wrong && since < 0.22 && chest.Results[^1], flash = wrong || hit;
            Ring(RingTo + (hit ? 10 * since / 0.22 : 0), chest.Jammed || wrong ? Red : hit ? Pale : Cyan, flash ? 5 : 2.5, flash ? 1 : 0.55);

            for (int i = _results; i < chest.Beats.Count && !chest.Jammed; i++)
            {
                double left = (chest.Beats[i] - time) / RingLength;
                if (left > 1) break;
                // Two can be on their way: the next one to touch the chest stands out.
                bool next = i == _results;
                Ring(RingTo + (RingFrom - RingTo) * Math.Max(0, left), next ? Amber : Rubber, next ? 4.5 : 2.5, Math.Min(next ? 1 : 0.6, (1 - left) * 4));
            }

            for (int i = 0; i < chest.Beats.Count; i++)
            {
                var at = new Point((i - (chest.Beats.Count - 1) / 2.0) * 13, -146);
                var color = i >= _results ? Rubber : chest.Results[i] ? Cyan : Red;
                dc.DrawEllipse(new SolidColorBrush(color), Line(Dark, 2), at, 4.5, 4.5);
            }

            for (int i = 0; i < chest.MaxMistakes; i++)
            {
                bool made = i < chest.Mistakes, last = made && i == chest.Mistakes - 1;
                double size = 5 + (last ? 5 * Math.Max(0, 1 - chest.MistakeAgo / 0.2) : 0);
                Cross(new Point((i - (chest.MaxMistakes - 1) / 2.0) * 20, -164), size, made ? Red : Rubber, 3.5);
            }
            if (chest.Jammed) Padlock(chest.JammedFor);
            else if (wrong) Cross(middle, 20 + 12 * Math.Max(0, 1 - chest.MistakeAgo / 0.1), Red, 9);

            void Cross(Point at, double size, Color color, double width)
            {
                foreach (var pen in (Pen[])[Line(Dark, width + 4), Line(color, width)])
                {
                    dc.DrawLine(pen, at + new Vector(-size, -size), at + new Vector(size, size));
                    dc.DrawLine(pen, at + new Vector(-size, size), at + new Vector(size, -size));
                }
            }

            void Padlock(double ago)
            {
                double drop = -16 * Math.Max(0, 1 - ago / 0.12); // the shackle snaps shut
                var shackle = Geometry.Parse("M-11,-46 L-11,-58 A11,11 0 0 1 11,-58 L11,-46").Clone();
                shackle.Transform = new TranslateTransform(0, drop);
                dc.DrawGeometry(null, Line(Dark, 11), shackle);
                dc.DrawGeometry(null, Line(Pale, 5.5), shackle);
                dc.DrawRoundedRectangle(new SolidColorBrush(Red), Line(Dark, 3), new Rect(-19, -48, 38, 30), 4, 4);
                dc.DrawEllipse(new SolidColorBrush(Dark), null, new Point(0, -35), 4, 4);
                dc.DrawLine(Line(Dark, 3.5), new Point(0, -35), new Point(0, -26));
                ChallengeMarks.Word(dc, "Locked!", new Point(0, -112), Red, Math.Min(ago, 0.3));
            }

            void Ring(double radius, Color color, double width, double opacity)
            {
                dc.PushOpacity(opacity);
                dc.DrawEllipse(null, Line(Dark, width + 3), middle, radius, radius);
                dc.DrawEllipse(null, Line(color, width), middle, radius, radius);
                dc.Pop();
            }
        });
    }
}
