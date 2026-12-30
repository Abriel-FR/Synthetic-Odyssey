using System.Windows;
using System.Windows.Media;
using SyntheticOdyssey.Core;

namespace SyntheticOdyssey.App;

/// <summary>
/// Placeholder look of the glitches: a broken block in magenta and acid green, colors that only enemies have.
/// The ground under the glitch is at (0, 0) and it looks right. The units are those of the pet.
/// </summary>
public static class GlitchSkin
{
    private const double Middle = -110;

    private static readonly Brush Magenta = Frozen("#FF2BD6"), Acid = Frozen("#B4FF1A"), Ink = Frozen("#140A1C"),
        Cyan = Frozen("#39D5FF"), Track = Frozen("#B0140A1C"),
        // Invisible, but enough for Windows to give the clicks to the glitch and not to what is behind.
        ClickArea = Frozen("#01000000");
    private static readonly Pen InkPen = new(Ink, 7) { LineJoin = PenLineJoin.Round };

    // The body is cut in slices, so that each one can slip sideways.
    private static readonly Geometry[] Slices =
    [
        Shape("M-34,-62 L22,-70 L52,-34 L-56,-28 Z"),
        Shape("M-60,-26 L58,-32 L64,4 L-50,8 Z"),
        Shape("M-46,11 L60,7 L36,38 L-58,34 Z"),
        Shape("M-40,38 L30,41 L4,72 L-14,52 Z"),
    ];
    private static readonly Geometry[] Shards = [Shape("M-84,-46 L-66,-58 L-68,-34 Z"), Shape("M70,-52 L88,-40 L72,-30 Z"), Shape("M62,34 L82,30 L70,52 Z")];
    private static readonly Geometry Eyes = Shape("M4,-22 L24,-12 L24,0 L4,-4 Z M54,-24 L36,-12 L36,0 L52,-6 Z"),
        Star = Shape("M0,-62 L12,-20 L46,-42 L24,-8 L64,4 L22,14 L36,50 L4,24 L-20,58 L-18,16 L-62,18 L-26,-4 L-50,-38 L-12,-20 Z");

    static GlitchSkin() => InkPen.Freeze();

    public static void Draw(DrawingContext dc, Glitch glitch)
    {
        double t = glitch.ActionTime, shown = 1, size = 1, tilt = 0, slip = 1;
        double hit = Math.Max(0, 1 - glitch.HitAgo / 0.22);
        switch (glitch.Action)
        {
            case GlitchAction.Appear: shown = t / Glitch.AppearLength; slip = 7 * (1 - shown) + 1; break;
            case GlitchAction.WindUp: tilt = -16 * t / Glitch.WindUpLength; size = 1 + 0.18 * t / Glitch.WindUpLength; slip = 2.5; break;
            case GlitchAction.Strike: tilt = 22; break;
            case GlitchAction.Die: shown = 1 - t / Glitch.DieLength; slip = 14 * (1 - shown); size = 1 + 0.25 * (1 - shown); break;
            case GlitchAction.Leave: shown = 1 - t / Glitch.LeaveLength; slip = 9 * (1 - shown) + 1; break;
        }
        shown = Math.Clamp(shown, 0, 1);

        // The picture jumps about ten times a second instead of moving smoothly.
        int beat = (int)(t * 10) + glitch.MaxHealth;
        double hover = Math.Sin(t * 4) * 5;
        if (glitch.Active) dc.DrawEllipse(ClickArea, null, new Point(0, Middle), 96, 96);

        dc.PushTransform(new TranslateTransform(-14 * hit, Middle + hover));
        dc.PushTransform(new RotateTransform(tilt));
        dc.PushTransform(new ScaleTransform(size, size));
        dc.PushOpacity(shown);
        for (int i = 0; i < Slices.Length; i++)
        {
            double jump = Noise(beat, i) * 7 * slip;
            dc.PushTransform(new TranslateTransform(jump, 0));
            if (hit > 0.5)
            {
                dc.DrawGeometry(Brushes.White, InkPen, Slices[i]);
            }
            else
            {
                dc.DrawGeometry(null, InkPen, Slices[i]);
                Offset(dc, -6, Acid, Slices[i]);
                dc.DrawGeometry(i == beat % 7 ? Acid : Magenta, null, Slices[i]);
            }
            dc.Pop();
        }
        for (int i = 0; i < Shards.Length; i++)
        {
            dc.PushTransform(new TranslateTransform(Noise(beat, i + 9) * 6 * slip, Noise(beat, i + 17) * 6));
            dc.DrawGeometry(i == 1 ? Magenta : Acid, InkPen, Shards[i]);
            dc.Pop();
        }
        dc.DrawGeometry(Ink, null, Eyes);
        dc.Pop();
        dc.Pop();
        dc.Pop();
        dc.Pop();

        if (hit > 0) DrawImpact(dc, new Point(18, Middle), hit, glitch.MaxHealth + glitch.Health);
        if (glitch.Active && glitch.Action != GlitchAction.Appear) DrawHealth(dc, -206, glitch.Health / (double)glitch.MaxHealth, Magenta);
    }

    /// <summary>The flash of a blow. It fades from 1 to 0.</summary>
    public static void DrawImpact(DrawingContext dc, Point at, double strength, double angle)
    {
        double size = 0.55 + 0.55 * (1 - strength);
        dc.PushOpacity(Math.Min(1, strength * 2));
        dc.PushTransform(new TranslateTransform(at.X, at.Y));
        dc.PushTransform(new RotateTransform(angle * 37));
        dc.PushTransform(new ScaleTransform(size * 1.25, size * 1.25));
        dc.DrawGeometry(Cyan, InkPen, Star);
        dc.PushTransform(new ScaleTransform(0.6, 0.6));
        dc.DrawGeometry(Brushes.White, null, Star);
        dc.Pop();
        dc.Pop();
        dc.Pop();
        dc.Pop();
        dc.Pop();
    }

    public static void DrawHealth(DrawingContext dc, double y, double part, Brush brush)
    {
        dc.DrawRectangle(Track, null, new Rect(-48, y, 96, 14));
        dc.DrawRectangle(brush, null, new Rect(-45, y + 3, 90 * part, 8));
    }

    private static void Offset(DrawingContext dc, double x, Brush brush, Geometry shape)
    {
        dc.PushTransform(new TranslateTransform(x, 0));
        dc.DrawGeometry(brush, null, shape);
        dc.Pop();
    }

    /// <summary>Always the same value from -1 to 1 for the same numbers.</summary>
    private static double Noise(int beat, int part)
    {
        uint mixed = (uint)(beat * 73856093 ^ part * 19349663) * 2654435761;
        return (mixed >> 16) / 32767.5 - 1;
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
}
