namespace SyntheticOdyssey.Core;

/// <summary>Numbers of the props: seconds, and pixels at 100 % display scale.</summary>
public sealed record PropTuning
{
    /// <summary>Props on the taskbar at the same time. Each one is a window, and hides a bit of what is behind it.</summary>
    public int ToBreak { get; init; } = 1;
    public int ToThrow { get; init; } = 2;

    /// <summary>Level from which the props come from each place, in the order of the places. The same as for the sets of that style.</summary>
    public IReadOnlyList<int> PlaceLevels { get; init; } = [1, 10, 20];

    /// <summary>Clicks, or hits of the pet, that break a prop.</summary>
    public int Health { get; init; } = 3;
    public int MinScrap { get; init; } = 1;
    public int MaxScrap { get; init; } = 3;

    /// <summary>Time before another prop takes the place of a broken one. It is what limits the scrap.</summary>
    public double MinReplace { get; init; } = 6 * 60;
    public double MaxReplace { get; init; } = 12 * 60;

    /// <summary>A prop that nobody touches makes room for another one after this time.</summary>
    public double MinStay { get; init; } = 20 * 60;
    public double MaxStay { get; init; } = 30 * 60;

    /// <summary>The first ones come this long after the start, at most. Then how long to wait when there is no room.</summary>
    public double MaxFirstDelay { get; init; } = 5;
    public double NoRoomDelay { get; init; } = 5;

    /// <summary>Free room around a new prop, and between it and the pet.</summary>
    public double Gap { get; init; } = 40;
    public double PetGap { get; init; } = 150;

    /// <summary>From time to time the pet breaks one itself, never one to throw. It does so when it rests at the right distance.</summary>
    public double MinPetBreak { get; init; } = 10 * 60;
    public double MaxPetBreak { get; init; } = 20 * 60;
    public double MinPetReach { get; init; } = 70;
    public double MaxPetReach { get; init; } = 160;

    /// <summary>Damage of a throw, compared with one blow of the pet, and how long it stuns.</summary>
    public double ThrowPower { get; init; } = 3;
    public double ThrowStun { get; init; } = 3;

    // The flight, as in the approved mock-up. The speed of a throw is limited to MaxThrow in each direction.
    public double Gravity { get; init; } = 887;
    public double MaxThrow { get; init; } = 887;
    /// <summary>The speed of the hand is measured over this time.</summary>
    public double ThrowTime { get; init; } = 0.1;
    /// <summary>Slower than this it does not hurt a glitch, and faster than that it breaks on the ground.</summary>
    public double MinHitSpeed { get; init; } = 177;
    public double BreakSpeed { get; init; } = 524;
    /// <summary>Part of its speed it keeps when it bounces on a side of the screen.</summary>
    public double Bounce { get; init; } = 0.35;

    /// <summary>Half the width, and the height, of what a throw can hit on a glitch.</summary>
    public double GlitchHalfWidth { get; init; } = 45;
    public double GlitchHeight { get; init; } = 140;

    public PropTuning ScaledBy(double scale) => this with
    {
        Gap = Gap * scale,
        PetGap = PetGap * scale,
        MinPetReach = MinPetReach * scale,
        MaxPetReach = MaxPetReach * scale,
        Gravity = Gravity * scale,
        MaxThrow = MaxThrow * scale,
        MinHitSpeed = MinHitSpeed * scale,
        BreakSpeed = BreakSpeed * scale,
        GlitchHalfWidth = GlitchHalfWidth * scale,
        GlitchHeight = GlitchHeight * scale,
    };
}
