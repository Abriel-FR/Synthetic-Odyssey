using System.Windows;
using System.Windows.Media;
using SyntheticOdyssey.Core;
using static SyntheticOdyssey.App.OverlayCanvas;

namespace SyntheticOdyssey.App;

/// <summary>What the code draws for the events: the rings of the chest.</summary>
internal sealed class EventMarks
{
    /// <summary>The ring touches the chest exactly on the beat, and shows up this long before.</summary>
    private const double RingLength = 0.8, RingFrom = 104, RingTo = 56, ChestMiddle = -40;
    private const double DrawRate = 30;

    private static readonly Color Dark = Color.FromRgb(0x0D, 0x11, 0x19), Cyan = Color.FromRgb(0x39, 0xD5, 0xFF), Amber = Color.FromRgb(0xFF, 0xB5, 0x2E),
        Red = Color.FromRgb(0xFF, 0x5A, 0x5F), Pale = Color.FromRgb(0xF4, 0xF7, 0xFB), Rubber = Color.FromRgb(0x3E, 0x3C, 0x4A);

    private readonly OverlayCanvas _ringCanvas = new(112, 156, 76);
    private SpriteOverlay? _rings;
    private (int, int, double) _ringsDrawn;
    private int _results;
    private double _resultAt;

    /// <summary>A light for each beat above the chest, and the rings that close on it.</summary>
    public SpriteOverlay Rings(ChestEvent chest, double scale)
    {
        double time = chest.PhaseTime;
        if (chest.Results.Count != _results) (_results, _resultAt) = (chest.Results.Count, time);
        var wanted = ((int)(time * DrawRate), _results, scale);
        if (_rings is not null && wanted == _ringsDrawn) return _rings;
        _ringsDrawn = wanted;
        return _rings = _ringCanvas.Draw(scale, dc =>
        {
            var middle = new Point(0, ChestMiddle);
            double since = _results == 0 ? 1 : time - _resultAt;
            bool flash = since < 0.22, hit = _results > 0 && chest.Results[^1];
            Ring(RingTo + (flash && hit ? 10 * since / 0.22 : 0), flash ? hit ? Pale : Red : Cyan, flash ? 5 : 2.5, flash ? 1 : 0.55);

            for (int i = _results; i < chest.Beats.Count; i++)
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
