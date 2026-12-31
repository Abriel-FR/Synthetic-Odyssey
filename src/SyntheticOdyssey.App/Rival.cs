using SyntheticOdyssey.Core;

namespace SyntheticOdyssey.App;

/// <summary>The pictures of the rival of a duel: a pet in the colors of the glitches.</summary>
internal static class Rival
{
    private const double Rate = 24, GuardRate = 18, DefeatLength = 35 / Rate;

    /// <summary>Its animations, besides the attack.</summary>
    public static readonly string[] Clips = ["calm", "draw", "defeat", "guard", "hit", "walk"];

    /// <summary>Top of its health bar, like the one of the pet.</summary>
    public const int BarY = -166;

    /// <summary>The colors of the pet become dark metal, and its lights turn magenta.</summary>
    public static uint Recolor(uint color)
    {
        double alpha = color >> 24;
        if (alpha == 0) return color;
        double red = Part(16), green = Part(8), blue = Part(0);
        double light = red * 0.3 + green * 0.59 + blue * 0.11, vivid = Math.Max(red, Math.Max(green, blue)) - Math.Min(red, Math.Min(green, blue));
        double metal = light < 0.5 ? light * 0.8 : light, glow = Math.Clamp((vivid - 0.25) * 3.2, 0, 1), shine = Math.Clamp(light * 1.5 + 0.45, 0, 1);
        return color & 0xFF000000 | Whole(0.045, 0.66, 1) << 16 | Whole(0.035, 0.62, 0.17) << 8 | Whole(0.075, 0.78, 0.84);

        double Part(int shift) => Math.Min(1, (color >> shift & 255) / alpha);
        uint Whole(double dark, double pale, double lit) => (uint)Math.Round(((dark * (1 - light) + pale * metal) * (1 - glow) + lit * shine * glow) * alpha);
    }

    /// <summary>One cycle of the walk moves the body forward by this much, at 100 %.</summary>
    private const double StrideLength = 62.5;

    /// <param name="since">Seconds since it started or stopped walking.</param>
    /// <returns>ShiftX is how far from its place to draw it, at 100 %, so that its feet do not slide between two pictures.</returns>
    public static (string Clip, int Frame, double ShiftX) PictureOf(Glitch glitch, double since)
    {
        if (glitch is { Action: GlitchAction.Hover, StunnedFor: 0, HitAgo: >= 16 / Rate })
        {
            // It puts its weapon down to walk, then draws it again.
            if (glitch.Moving && since < 0.15) return ("draw", 9 - (int)(since * 60), 0);
            if (!glitch.Moving && since < 10 / Rate) return ("draw", (int)(since * Rate), 0);
            if (glitch.Moving)
            {
                double step = glitch.Walked / StrideLength * 24, whole = Math.Floor(step);
                return ("walk", (int)(((long)whole % 24 + 24) % 24), -glitch.Facing * (step - whole) * StrideLength / 24);
            }
        }
        var (clip, frame) = Still(glitch);
        return (clip, frame, 0);
    }

    private static (string Clip, int Frame) Still(Glitch glitch)
    {
        double t = glitch.ActionTime;
        int at = (int)(t * Rate);
        return glitch.Action switch
        {
            GlitchAction.Appear => ("draw", Math.Min(at, 9)),
            GlitchAction.WindUp or GlitchAction.Strike => ("strike", glitch.AttackFrame),
            GlitchAction.Die => ("defeat", at),
            GlitchAction.Leave => ("guard", at),
            _ when glitch.StunnedFor > 0 => ("hit", Math.Min((int)(glitch.HitAgo * Rate), 7)),
            _ when glitch.HitAgo < 16 / Rate => ("hit", (int)(glitch.HitAgo * Rate)),
            _ => ("guard", (int)(t * GuardRate) % 24),
        };
    }

    /// <summary>It waits for the owner, then stays on its knees once it has lost.</summary>
    public static (string Clip, int Frame) PictureOf(DuelEvent duel) => duel.Phase == EventPhase.Won
        ? ("defeat", (int)(Math.Min(DefeatLength, duel.PhaseTime) * Rate))
        : ("calm", (int)(duel.PhaseTime * 10) % 24);
}
