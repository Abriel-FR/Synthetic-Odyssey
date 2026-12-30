namespace SyntheticOdyssey.Core;

/// <summary>Numbers of the fights: seconds, health points, and pixels at 100 % display scale.</summary>
public sealed record CombatTuning
{
    /// <summary>Quiet time between the end of a fight, or of a reboot, and the next fight.</summary>
    public double MinCalm { get; init; } = 40;
    public double MaxCalm { get; init; } = 60;

    /// <summary>The glitches give up after this time: a fight is never long.</summary>
    public double TimeLimit { get; init; } = 15;

    /// <summary>Damage of one click of the owner, compared with one blow of the pet.</summary>
    public double ClickPower { get; init; } = 1;

    /// <summary>Time between two blows of the pet at level 1. Each point of speed makes it strike a little more often.</summary>
    public double MinStrikeDelay { get; init; } = 1.1;
    public double MaxStrikeDelay { get; init; } = 1.3;
    public double StrikesPerSpeed { get; init; } = 0.005;
    public double PetReach { get; init; } = 72;

    /// <summary>This much defense halves the damage the pet takes, twice as much leaves a third of it, and so on.</summary>
    public double HalvingDefense { get; init; } = 50;

    /// <summary>Glitches come in pairs more often as the pet grows.</summary>
    public double PairChance { get; init; } = 0.3;
    public double PairChancePerLevel { get; init; } = 0.003;
    public double MaxPairChance { get; init; } = 0.4;

    // Health and damage of the glitches at level 1. They grow with the level like the stats of the pet, so that
    // glitches hit harder and harder but fights stay as short.
    public int MinHealth { get; init; } = 40;
    public int MaxHealth { get; init; } = 70;

    /// <summary>Glitches that come in pairs are weaker.</summary>
    public int MinPairHealth { get; init; } = 21;
    public int MaxPairHealth { get; init; } = 40;

    public int MinDamage { get; init; } = 9;
    public int MaxDamage { get; init; } = 20;
    public double PairDamage { get; init; } = 0.6;
    public double MinAttackDelay { get; init; } = 0.8;
    public double MaxAttackDelay { get; init; } = 2;

    /// <summary>How much more often glitches attack with each level of the pet.</summary>
    public double AttacksPerLevel { get; init; } = 0.002;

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
