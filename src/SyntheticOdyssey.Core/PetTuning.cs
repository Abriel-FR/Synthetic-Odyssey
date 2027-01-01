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

    // Abilities. What their ranks change is in AbilityInfo.
    /// <summary>Longest dash, and how much farther than its target it goes.</summary>
    public double DashDistance { get; init; } = 420;
    public double DashOvershoot { get; init; } = 100;
    /// <summary>Time between two dashes without any reason, on its walk.</summary>
    public double MinStrollDash { get; init; } = 40;
    public double MaxStrollDash { get; init; } = 90;

    /// <summary>
    /// Chance to get onto a window that only the double jump or the grappling hook can reach. Otherwise it passes by or
    /// turns back, so that it still lives mostly on the taskbar.
    /// </summary>
    public double HighWindowChance { get; init; } = 0.35;
    public double ReelSpeed { get; init; } = 750;

    /// <summary>
    /// Thrusters: how long it falls before they start, how high the whole fall must be, and its speeds while it glides.
    /// They start in the falls that would daze it, and not in its small jumps.
    /// </summary>
    public double GlideDelay { get; init; } = 0.2;
    public double GlideMinHeight { get; init; } = 200;
    public double GlideFallSpeed { get; init; } = 120;
    public double GlideAirSpeed { get; init; } = 110;
    public double GlideBrake { get; init; } = 3500;

    /// <summary>Magnetic boots: how high the bottom of a window can be, and the room it needs under it.</summary>
    public double MinCeiling { get; init; } = 180;
    public double MaxCeiling { get; init; } = 460;
    /// <summary>Free way it wants under a window, on both sides together.</summary>
    public double CeilingRoom { get; init; } = 200;
    /// <summary>Chance to go under a window it walks below, for how long, and the time before the next one.</summary>
    public double CeilingChance { get; init; } = 0.5;
    public double MinHang { get; init; } = 10;
    public double MaxHang { get; init; } = 25;
    public double HangEvery { get; init; } = 40;

    /// <summary>
    /// After its owner puts it down, how long it uses its boots, double jump or hook at the first occasion, without any chance.
    /// And how far it goes for a high window.
    /// </summary>
    public double PlacedFor { get; init; } = 15;
    public double PlacedReach { get; init; } = 600;

    /// <summary>One pixel at 100 % display scale.</summary>
    internal double Pixel { get; init; } = 1;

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
        DashDistance = DashDistance * scale,
        DashOvershoot = DashOvershoot * scale,
        ReelSpeed = ReelSpeed * scale,
        GlideMinHeight = GlideMinHeight * scale,
        GlideFallSpeed = GlideFallSpeed * scale,
        GlideAirSpeed = GlideAirSpeed * scale,
        GlideBrake = GlideBrake * scale,
        MinCeiling = MinCeiling * scale,
        MaxCeiling = MaxCeiling * scale,
        CeilingRoom = CeilingRoom * scale,
        PlacedReach = PlacedReach * scale,
        Pixel = Pixel * scale,
    };
}
