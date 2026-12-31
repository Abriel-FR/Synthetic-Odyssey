namespace SyntheticOdyssey.Core;

/// <summary>What a module can do in a fight. The numbers are in the save: never change them.</summary>
public enum Skill { Barrier = 0, NanoRepair = 1, Shockwave = 2, RailBeam = 3, MissileSwarm = 4 }

/// <summary>Numbers of a skill. The lists are in the order of the rarities.</summary>
/// <param name="GestureLength">How long the pet is busy with it.</param>
/// <param name="Start">When it takes effect. Something that interrupts the pet before that wastes it.</param>
/// <param name="Values">Part of the health of the pet for Barrier and Nano Repair, damage compared with its attack for the others.</param>
/// <param name="Delays">Seconds before it can be used again.</param>
public sealed record SkillInfo(string Name, double GestureLength, double Start, IReadOnlyList<double> Values, IReadOnlyList<double> Delays)
{
    /// <summary>For how long Barrier protects.</summary>
    public static readonly IReadOnlyList<double> BarrierLengths = [6, 7, 8, 10];
    public const double RepairLength = 2;

    /// <summary>For how long Shockwave leaves the enemies unable to do anything.</summary>
    public const double ShockwaveStun = 0.6;

    /// <summary>Missiles of the swarm, and the time between two of them.</summary>
    public static readonly IReadOnlyList<int> Missiles = [3, 4, 6, 8];
    private static readonly double[] MissileGaps = [2.2 / 24, 1.8 / 24, 1.4 / 24, 1.1 / 24];
    private const int BeamHits = 4;

    // The moments are those of the approved animations, at 24 pictures a second.
    private static readonly SkillInfo[] All =
    [
        new("Barrier", 28 / 24.0, 11 / 24.0, [0.20, 0.30, 0.42, 0.60], [45, 40, 34, 28]),
        new("Nano Repair", 28 / 24.0, 11 / 24.0, [0.15, 0.22, 0.32, 0.45], [60, 52, 45, 36]),
        new("Shockwave", 32 / 24.0, 14 / 24.0, [1.2, 1.7, 2.3, 3.2], [30, 27, 23, 18]),
        new("Rail Beam", 34 / 24.0, 13 / 24.0, [2.2, 3.0, 4.0, 5.5], [36, 32, 27, 21]),
        new("Missile Swarm", 28 / 24.0, 11 / 24.0, [1.8, 2.6, 4.2, 6.4], [32, 28, 24, 19]),
    ];

    public static SkillInfo Of(Skill skill) => All[(int)skill];

    /// <summary>When it hits an enemy, and with which part of the attack of the pet.</summary>
    internal static IReadOnlyList<(double At, double Power)> HitsOf(Skill skill, Rarity rarity)
    {
        var info = Of(skill);
        double total = info.Values[(int)rarity];
        int count = skill switch { Skill.Shockwave => 1, Skill.RailBeam => BeamHits, Skill.MissileSwarm => Missiles[(int)rarity], _ => 0 };
        double first = skill == Skill.MissileSwarm ? 22 / 24.0 : info.Start, gap = skill == Skill.MissileSwarm ? MissileGaps[(int)rarity] : 3 / 24.0;
        return [.. Enumerable.Range(0, count).Select(i => (first + i * gap, total / count))];
    }

    /// <summary>What an attack skill does more than with a Common module, compared with the attack of the pet.</summary>
    internal static double ExtraPower(Skill skill, Rarity rarity) =>
        skill is Skill.Barrier or Skill.NanoRepair ? 0 : Of(skill).Values[(int)rarity] - Of(skill).Values[0];

    /// <summary>What it does, for the page of the pet.</summary>
    public static string Describe(Skill skill, Rarity rarity)
    {
        int r = (int)rarity;
        double value = Math.Round(Of(skill).Values[r] * 100);
        return skill switch
        {
            Skill.Barrier => $"Absorbs {value}% of its health for {BarrierLengths[r]} s",
            Skill.NanoRepair => $"Restores {value}% of its health",
            Skill.Shockwave => $"{value}% of its attack on every enemy around, and stuns them",
            Skill.RailBeam => $"{value}% of its attack on one enemy",
            _ => $"{Missiles[r]} missiles at {Math.Round(value / Missiles[r])}% of its attack",
        };
    }
}

/// <summary>A skill that the pet used.</summary>
public sealed class SkillUse(Skill skill, Rarity rarity, Glitch target)
{
    internal IReadOnlyList<(double At, double Power)> Hits { get; } = SkillInfo.HitsOf(skill, rarity);
    internal int Landed { get; set; }

    public Skill Skill { get; } = skill;
    public Rarity Rarity { get; } = rarity;

    /// <summary>The enemy it aims at.</summary>
    public Glitch Target { get; } = target;

    /// <summary>Seconds since its gesture began.</summary>
    public double Time { get; internal set; }

    /// <summary>Its effect began. Until then something can interrupt it.</summary>
    public bool Started { get; internal set; }

    /// <summary>Something stopped its gesture, and what was left of its effect.</summary>
    public bool Interrupted { get; internal set; }

    /// <summary>It does nothing more, for example because the fight ended. Its pictures can go on.</summary>
    internal bool Over { get; set; }
}
