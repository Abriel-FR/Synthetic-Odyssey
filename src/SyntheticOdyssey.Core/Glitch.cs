namespace SyntheticOdyssey.Core;

public enum GlitchKind { Drone, Jellyfish, Spider, Hound, Brute, Stalker }

public enum GlitchAction { Appear, Hover, WindUp, Strike, Die, Leave }

/// <summary>An enemy. It follows the pet wherever it goes, so windows and falls do not matter to it. Only a rival walks, or vanishes and comes back. X and Y are the ground point under it.</summary>
public sealed class Glitch(GlitchKind kind, double x, double y, int side, int health, double strength, int xp)
{
    public const double AppearLength = 14 / 24.0, FlinchLength = 16 / 24.0, BlinkLength = 0.5, DieLength = 16 / 24.0, LeaveLength = 14 / 24.0;

    public GlitchKind Kind { get; } = kind;

    /// <summary>1, or more for a boss: only its weak spots can be clicked.</summary>
    public double Size { get; init; } = 1;
    public bool Boss => Size > 1;

    /// <summary>What a rival pet wears, or null for a glitch. Its attacks are those of its weapon, and its owner parries them.</summary>
    public Outfit? Outfit { get; init; }

    /// <summary>It hovers on its place next to the pet, or is on its way there.</summary>
    public bool Moving { get; internal set; }

    /// <summary>How far a rival has walked, in pixels at 100 %: more when it goes forward, less when it steps back. Its pictures follow it, so that its feet do not slide.</summary>
    public double Walked { get; internal set; }

    /// <summary>Speed of a rival that walks: below 0 to the left.</summary>
    internal double Speed { get; set; }

    /// <summary>Seconds since a rival began to vanish, to come back next to the pet, or null. It changes place at half of <see cref="BlinkLength"/>, and nothing touches it meanwhile.</summary>
    public double? BlinkTime => Action == GlitchAction.Hover ? Blink : null;
    internal double? Blink { get; set; }

    public double X { get; internal set; } = x;
    public double Y { get; internal set; } = y;

    /// <summary>The side of the pet it prefers: -1 for left, 1 for right.</summary>
    internal int Side { get; } = side;

    /// <summary>How much harder it hits than a lone glitch of level 1.</summary>
    internal double Strength { get; } = strength;
    internal int Xp { get; } = xp;

    /// <summary>Credits it drops when it is beaten.</summary>
    public int Credits { get; init; }
    internal double AttackIn { get; set; }

    /// <summary>The attack it is making, or the last one it made.</summary>
    public GlitchAttack Attack { get; private set; } = GlitchAttack.Plain;

    /// <summary>The next attack is the one that only its kind has. It makes it every other time.</summary>
    internal bool OwnNext { get; set; }

    /// <summary>Hits of the current attack that are over, whether they touched the pet or not.</summary>
    internal int HitsMade { get; set; }

    /// <summary>Seconds since the start of the current attack, wind up included.</summary>
    internal double AttackTime => Action == GlitchAction.Strike ? Attack.WindUp + ActionTime : ActionTime;

    /// <summary>The picture of its attack animation to show while it winds up and strikes.</summary>
    public int AttackFrame => Attack.FrameAt(AttackTime);

    public int Facing { get; internal set; } = -side;
    public int MaxHealth { get; } = health;
    public int Health { get; private set; } = health;
    public GlitchAction Action { get; private set; } = GlitchAction.Appear;

    /// <summary>Seconds since the current action began.</summary>
    public double ActionTime { get; private set; }

    /// <summary>Seconds since it was last hit.</summary>
    public double HitAgo { get; private set; } = double.PositiveInfinity;

    /// <summary>Seconds since it last repaired itself.</summary>
    public double RepairedAgo { get; private set; } = double.PositiveInfinity;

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
        RepairedAgo += seconds;
    }

    internal void Begin(GlitchAction action)
    {
        Action = action;
        ActionTime = 0;
    }

    /// <summary>Seconds before its attack hits, while it can still be parried, or null.</summary>
    public double? HitIn => Outfit is not null && !ParryMissed && HitsMade == 0 && Action is (GlitchAction.WindUp or GlitchAction.Strike) ? Attack.Hits[0] - AttackTime : null;

    /// <summary>The owner clicked too early on this attack, and cannot parry it any more.</summary>
    public bool ParryMissed { get; internal set; }

    /// <summary>The pet blocks every hit of this attack.</summary>
    internal bool Blocked { get; set; }

    /// <param name="attack">Instead of one of its kind.</param>
    internal void WindUp(GlitchAttack? attack = null)
    {
        ParryMissed = Blocked = false;
        Attack = attack ?? (OwnNext ? GlitchAttack.Of(Kind) : GlitchAttack.Plain);
        OwnNext = !OwnNext;
        HitsMade = 0;
        Begin(GlitchAction.WindUp);
    }

    internal void Repair(double part)
    {
        if (part <= 0) return;
        Health = Math.Min(MaxHealth, Health + (int)Math.Round(MaxHealth * part));
        RepairedAgo = 0;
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
