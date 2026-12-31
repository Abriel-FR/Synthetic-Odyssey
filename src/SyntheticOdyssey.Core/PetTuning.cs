namespace SyntheticOdyssey.Core;

/// <summary>Sizes and speeds, in pixels at 100 % display scale.</summary>
public sealed record PetTuning
{
    public double Height { get; init; } = 150;
    public double HalfWidth { get; init; } = 34;

    /// <summary>How far past an edge the center of the pet can be before it loses its footing.</summary>
    public double FootReach { get; init; } = 12;

    /// <summary>
    /// The feet do not slide when it walks one stride in the 24 pictures of the walk. That is what these two say.
    /// </summary>
    public double WalkSpeed { get; init; } = 62.5;
    public double StrideLength { get; init; } = 62.5;

    /// <summary>How far the pictures of the last and first steps carry the body.</summary>
    public double StopShift { get; init; } = 10.8;
    public double StartShift { get; init; } = 10.2;

    public double AirSpeed { get; init; } = 160;
    public double Gravity { get; init; } = 1950;
    public double MaxFallSpeed { get; init; } = 1500;

    /// <summary>How far above its path it goes when it jumps down. Twice that when it jumps up.</summary>
    public double HopHeight { get; init; } = 28;

    /// <summary>It jumps straight on windows up to this height, and climbs by the edge on higher ones.</summary>
    public double JumpReach { get; init; } = 155;
    public double ClimbReach { get; init; } = 360;

    /// <summary>Distance to the window when it starts its jump, and past the edge where it lands.</summary>
    public double LeapDistance { get; init; } = 80;
    public double LandingRoom { get; init; } = 50;

    // From the pictures of the climb: the edge is this high above its feet when it grabs it, and this far in front.
    // It ends up standing past the edge.
    public double ArmReach { get; init; } = 154.8;
    public double HangShift { get; init; } = 12.9;
    public double ClimbShift { get; init; } = 31.8;

    /// <summary>Above this speed, the pet loses its grip on a moving window.</summary>
    public double GripSpeed { get; init; } = 700;

    /// <summary>Falls higher than this one make the pet tumble and land dazed.</summary>
    public double TumbleHeight { get; init; } = 200;

    public double MinRest { get; init; } = 2;
    public double MaxRest { get; init; } = 7;
    public double MinWalk { get; init; } = 3;
    public double MaxWalk { get; init; } = 12;
    public double EdgeHopChance { get; init; } = 0.4;

    /// <summary>On the way to a goal, how long it rests, and how often it looks for a better way.</summary>
    public double RouteRest { get; init; } = 0.6;
    public double RouteRefresh { get; init; } = 0.25;

    public PetTuning ScaledBy(double scale) => this with
    {
        Height = Height * scale,
        HalfWidth = HalfWidth * scale,
        FootReach = FootReach * scale,
        WalkSpeed = WalkSpeed * scale,
        AirSpeed = AirSpeed * scale,
        Gravity = Gravity * scale,
        MaxFallSpeed = MaxFallSpeed * scale,
        StrideLength = StrideLength * scale,
        StopShift = StopShift * scale,
        StartShift = StartShift * scale,
        HopHeight = HopHeight * scale,
        JumpReach = JumpReach * scale,
        ClimbReach = ClimbReach * scale,
        LeapDistance = LeapDistance * scale,
        LandingRoom = LandingRoom * scale,
        ArmReach = ArmReach * scale,
        HangShift = HangShift * scale,
        ClimbShift = ClimbShift * scale,
        GripSpeed = GripSpeed * scale,
        TumbleHeight = TumbleHeight * scale,
    };
}
