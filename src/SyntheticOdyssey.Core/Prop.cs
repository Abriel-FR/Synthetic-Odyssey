namespace SyntheticOdyssey.Core;

/// <summary>The three places the props come from.</summary>
public enum Place { Scrapyard, NeonAlley, Laboratory }

/// <summary>In the order of the approved mock-up: for each place, the ones to break, then the ones to throw.</summary>
public enum PropKind
{
    Fridge, Barrel, Tires, JerryCan, RobotHead, Crate, OldScreen,
    ArcadeCabinet, AirConditioner, VendingMachine, NeonSign, Lantern, LightBollard, Battery,
    RobotArm, HoloProjector, ServerRack, EnergyTank, HoverProbe, DataCube, CryoCanister,
}

/// <param name="Throwable">The owner can grab it and throw it. All of them can be broken.</param>
/// <param name="Width">Size at rest, in pixels at 100 % display scale.</param>
public sealed record PropInfo(PropKind Kind, string Name, Place Place, bool Throwable, double Width, double Height)
{
    /// <summary>In the order of the kinds. The sizes are those of the approved pictures.</summary>
    public static readonly IReadOnlyList<PropInfo> All =
    [
        new(PropKind.Fridge, "Abandoned fridge", Place.Scrapyard, false, 76, 128),
        new(PropKind.Barrel, "Toxic barrel", Place.Scrapyard, false, 47, 67),
        new(PropKind.Tires, "Pile of tires", Place.Scrapyard, false, 57, 48),
        new(PropKind.JerryCan, "Jerry can", Place.Scrapyard, true, 40, 46),
        new(PropKind.RobotHead, "Robot head", Place.Scrapyard, true, 45, 42),
        new(PropKind.Crate, "Reinforced crate", Place.Scrapyard, true, 59, 44),
        new(PropKind.OldScreen, "Old screen", Place.Scrapyard, true, 48, 46),
        new(PropKind.ArcadeCabinet, "Arcade cabinet", Place.NeonAlley, false, 77, 131),
        new(PropKind.AirConditioner, "Air conditioner", Place.NeonAlley, false, 71, 71),
        new(PropKind.VendingMachine, "Vending machine", Place.NeonAlley, false, 81, 134),
        new(PropKind.NeonSign, "Neon sign", Place.NeonAlley, false, 53, 107),
        new(PropKind.Lantern, "Lantern", Place.NeonAlley, true, 37, 48),
        new(PropKind.LightBollard, "Light bollard", Place.NeonAlley, true, 51, 46),
        new(PropKind.Battery, "Battery", Place.NeonAlley, true, 29, 42),
        new(PropKind.RobotArm, "Robot arm", Place.Laboratory, false, 49, 105),
        new(PropKind.HoloProjector, "Holographic projector", Place.Laboratory, false, 67, 105),
        new(PropKind.ServerRack, "Server rack", Place.Laboratory, false, 73, 126),
        new(PropKind.EnergyTank, "Energy tank", Place.Laboratory, false, 57, 105),
        new(PropKind.HoverProbe, "Hover probe", Place.Laboratory, true, 61, 42),
        new(PropKind.DataCube, "Data cube", Place.Laboratory, true, 47, 38),
        new(PropKind.CryoCanister, "Cryo canister", Place.Laboratory, true, 29, 48),
    ];

    public static PropInfo Of(PropKind kind) => All[(int)kind];
}

public enum PropAction { Appear, Rest, Hit, Held, Fly, Break, Leave }

/// <summary>A small object on the taskbar. X is its center and Y its lowest point, also while it is held or flies.</summary>
public sealed class Prop
{
    // The pictures play at 24 a second. A broken prop stays on its last picture, then fades from BreakFadeTime.
    public const double AppearLength = 8 / 24.0, HitLength = 6 / 24.0, LeaveLength = 8 / 24.0, BreakFadeTime = 44 / 24.0, BreakLength = 56 / 24.0;

    internal Prop(PropInfo info, double x, double y, double scale, int health, double stay) =>
        (Info, X, Y, Width, Height, Health, StayFor) = (info, x, y, info.Width * scale, info.Height * scale, health, stay);

    public PropInfo Info { get; }
    public double X { get; internal set; }
    public double Y { get; internal set; }

    /// <summary>Size at rest, in screen pixels.</summary>
    public double Width { get; }
    public double Height { get; }

    /// <summary>Blows left before it breaks.</summary>
    public int Health { get; internal set; }
    public PropAction Action { get; private set; } = PropAction.Appear;

    /// <summary>Seconds since the current action began.</summary>
    public double ActionTime { get; internal set; }

    /// <summary>Direction of the last throw: -1 for left, 1 for right. It spins that way.</summary>
    public int Spin { get; internal set; } = 1;

    /// <summary>Pieces of scrap that came out of it, once it is broken. The pet already has them.</summary>
    public int Scrap { get; internal set; }

    /// <summary>It can be clicked, or grabbed when it is one to throw.</summary>
    public bool Usable => Action is PropAction.Rest or PropAction.Hit;

    internal double StayFor { get; set; }
    internal double SpeedX { get; set; }
    internal double SpeedY { get; set; }
    internal bool Gone => Action == PropAction.Break && ActionTime > BreakLength || Action == PropAction.Leave && ActionTime > LeaveLength;

    internal void Begin(PropAction action)
    {
        Action = action;
        ActionTime = 0;
    }
}
