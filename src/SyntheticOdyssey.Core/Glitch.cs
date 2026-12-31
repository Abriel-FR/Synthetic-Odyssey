namespace SyntheticOdyssey.Core;

public enum GlitchKind { Drone, Jellyfish, Spider, Hound, Brute, Stalker }

public enum GlitchAction { Appear, Hover, WindUp, Strike, Die, Leave }

/// <summary>An enemy. It follows the pet wherever it goes, so windows and falls do not matter to it. X and Y are the ground point under it.</summary>
public sealed class Glitch(GlitchKind kind, double x, double y, int side, int health, double strength, int xp)
{
    public const double AppearLength = 14 / 24.0, WindUpLength = 0.35, StrikeLength = 26 / 24.0 - WindUpLength, StrikeHitTime = 13 / 24.0 - WindUpLength, DieLength = 16 / 24.0, LeaveLength = 14 / 24.0;

    public GlitchKind Kind { get; } = kind;

    /// <summary>It hovers on its place next to the pet, or is on its way there.</summary>
    public bool Moving { get; internal set; }

    public double X { get; internal set; } = x;
    public double Y { get; internal set; } = y;

    /// <summary>The side of the pet it prefers: -1 for left, 1 for right.</summary>
    internal int Side { get; } = side;

    /// <summary>How much harder it hits than a lone glitch of level 1.</summary>
    internal double Strength { get; } = strength;
    internal int Xp { get; } = xp;
    internal double AttackIn { get; set; }
    internal bool Landed { get; set; }

    public int Facing { get; internal set; } = -side;
    public int MaxHealth { get; } = health;
    public int Health { get; private set; } = health;
    public GlitchAction Action { get; private set; } = GlitchAction.Appear;

    /// <summary>Seconds since the current action began.</summary>
    public double ActionTime { get; private set; }

    /// <summary>Seconds since it was last hit.</summary>
    public double HitAgo { get; private set; } = double.PositiveInfinity;

    /// <summary>It can still fight and be hit.</summary>
    public bool Active => Action is not (GlitchAction.Die or GlitchAction.Leave);

    internal bool Gone => Action == GlitchAction.Die && ActionTime > DieLength || Action == GlitchAction.Leave && ActionTime > LeaveLength;

    /// <summary>Seconds during which it can neither move nor attack.</summary>
    public double StunnedFor { get; private set; }

    internal void Age(double seconds)
    {
        StunnedFor = Math.Max(0, StunnedFor - seconds);
        ActionTime += seconds;
        HitAgo += seconds;
    }

    internal void Begin(GlitchAction action)
    {
        Action = action;
        ActionTime = 0;
    }

    /// <summary>Loses the attack it was preparing.</summary>
    internal void Stun(double seconds)
    {
        if (!Active || Action == GlitchAction.Appear) return;
        StunnedFor = Math.Max(StunnedFor, seconds);
        if (Action != GlitchAction.Hover) Begin(GlitchAction.Hover);
    }

    internal void TakeHit(int damage)
    {
        Health = Math.Max(0, Health - damage);
        HitAgo = 0;
        if (Health == 0) Begin(GlitchAction.Die);
    }
}
