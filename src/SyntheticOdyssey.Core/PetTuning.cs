namespace SyntheticOdyssey.Core;

/// <summary>Sizes and speeds, in pixels at 100 % display scale.</summary>
public sealed record PetTuning
{
    public double Height { get; init; } = 88;
    public double HalfWidth { get; init; } = 20;

    /// <summary>How far past an edge the center of the pet can be before it loses its footing.</summary>
    public double FootReach { get; init; } = 8;

    public double WalkSpeed { get; init; } = 38;
    public double AirSpeed { get; init; } = 130;
    public double Gravity { get; init; } = 1500;
    public double MaxFallSpeed { get; init; } = 1300;
    public double JumpReach { get; init; } = 240;

    /// <summary>Above this speed, the pet loses its grip on a moving window.</summary>
    public double GripSpeed { get; init; } = 700;

    /// <summary>Falls higher than this one make the pet tumble and land dazed.</summary>
    public double TumbleHeight { get; init; } = 150;

    public double MinRest { get; init; } = 2;
    public double MaxRest { get; init; } = 7;
    public double MinWalk { get; init; } = 3;
    public double MaxWalk { get; init; } = 12;
    public double EdgeHopChance { get; init; } = 0.4;

    public PetTuning ScaledBy(double scale) => this with
    {
        Height = Height * scale,
        HalfWidth = HalfWidth * scale,
        FootReach = FootReach * scale,
        WalkSpeed = WalkSpeed * scale,
        AirSpeed = AirSpeed * scale,
        Gravity = Gravity * scale,
        MaxFallSpeed = MaxFallSpeed * scale,
        JumpReach = JumpReach * scale,
        GripSpeed = GripSpeed * scale,
        TumbleHeight = TumbleHeight * scale,
    };
}
