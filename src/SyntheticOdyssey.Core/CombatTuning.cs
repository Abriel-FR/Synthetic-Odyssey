namespace SyntheticOdyssey.Core;

/// <summary>Numbers of the fights: seconds, health points, and pixels at 100 % display scale.</summary>
public sealed record CombatTuning
{
    /// <summary>Quiet time between two fights.</summary>
    public double MinCalm { get; init; } = 60;
    public double MaxCalm { get; init; } = 180;

    /// <summary>The glitches give up after this time: a fight is never long.</summary>
    public double TimeLimit { get; init; } = 15;

    public int PetHealth { get; init; } = 42;

    /// <summary>Damage of one blow of the pet, and of one click of its owner.</summary>
    public int PetAttack { get; init; } = 10;
    public double MinStrikeDelay { get; init; } = 1.1;
    public double MaxStrikeDelay { get; init; } = 1.3;
    public double PetReach { get; init; } = 72;

    public double PairChance { get; init; } = 0.3;
    public int MinHealth { get; init; } = 40;
    public int MaxHealth { get; init; } = 70;

    /// <summary>Glitches that come in pairs are weaker.</summary>
    public int MinPairHealth { get; init; } = 21;
    public int MaxPairHealth { get; init; } = 40;

    public int MinDamage { get; init; } = 8;
    public int MaxDamage { get; init; } = 18;
    public double PairDamage { get; init; } = 0.6;
    public double MinAttackDelay { get; init; } = 0.8;
    public double MaxAttackDelay { get; init; } = 2;

    public double SpawnDistance { get; init; } = 230;
    public double GlitchSpeed { get; init; } = 150;

    /// <summary>Distance from the pet at which a glitch hovers, and room between two on the same side.</summary>
    public double Standoff { get; init; } = 58;
    public double PairGap { get; init; } = 50;

    /// <summary>Time the pet stays switched off after a defeat, and how much of it one click saves.</summary>
    public double MinReboot { get; init; } = 120;
    public double MaxReboot { get; init; } = 180;
    public double RebootHelp { get; init; } = 15;

    public CombatTuning ScaledBy(double scale) => this with
    {
        PetReach = PetReach * scale,
        SpawnDistance = SpawnDistance * scale,
        GlitchSpeed = GlitchSpeed * scale,
        Standoff = Standoff * scale,
        PairGap = PairGap * scale,
    };
}
