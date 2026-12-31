namespace SyntheticOdyssey.Core;

/// <summary>What the pet is worth in a fight.</summary>
/// <param name="Luck">For finding more loot, and rarer.</param>
public readonly record struct PetStats(int Health, int Attack, int Defense, int Speed, int Luck)
{
    public static PetStats operator +(PetStats a, PetStats b) =>
        new(a.Health + b.Health, a.Attack + b.Attack, a.Defense + b.Defense, a.Speed + b.Speed, a.Luck + b.Luck);

    public PetStats Times(double factor)
    {
        return new(Of(Health), Of(Attack), Of(Defense), Of(Speed), Of(Luck));
        int Of(int stat) => (int)Math.Round(stat * factor, MidpointRounding.AwayFromZero);
    }
}

/// <summary>Numbers of the levels: how fast they come and what each one gives.</summary>
public sealed record ProgressTuning
{
    public PetStats FirstLevel { get; init; } = new(Health: 42, Attack: 10, Defense: 5, Speed: 10, Luck: 5);

    /// <summary>What every level adds.</summary>
    public PetStats PerLevel { get; init; } = new(Health: 6, Attack: 2, Defense: 1, Speed: 1, Luck: 1);

    /// <summary>
    /// Experience to go from level 1 to 2, and how fast that need grows. With 8 hours of use a day, the pet reaches
    /// level 30 in 3 to 4 weeks.
    /// </summary>
    public double FirstLevelXp { get; init; } = 50;
    public double XpGrowth { get; init; } = 1.35;

    /// <summary>Experience for a glitch that came alone, and for each one of a pair.</summary>
    public int GlitchXp { get; init; } = 6;
    public int PairXp { get; init; } = 4;

    /// <summary>Time without the pet: about a quarter of what it earns when it is there, and no more than MaxAway.</summary>
    public double AwayXpPerHour { get; init; } = 60;
    public TimeSpan MinAway { get; init; } = TimeSpan.FromMinutes(10);
    public TimeSpan MaxAway { get; init; } = TimeSpan.FromHours(8);

    public PetStats StatsAt(int level)
    {
        int gained = level - 1;
        return new(
            FirstLevel.Health + PerLevel.Health * gained,
            FirstLevel.Attack + PerLevel.Attack * gained,
            FirstLevel.Defense + PerLevel.Defense * gained,
            FirstLevel.Speed + PerLevel.Speed * gained,
            FirstLevel.Luck + PerLevel.Luck * gained);
    }

    /// <summary>Experience needed to go from this level to the next.</summary>
    public int XpToNext(int level) => (int)Math.Round(FirstLevelXp * Math.Pow(level, XpGrowth));
}

/// <summary>What the pet earned while it was not running.</summary>
/// <param name="Counted">The part of that time that earned something.</param>
public sealed record AwayReport(TimeSpan Away, TimeSpan Counted, int Xp, int LevelBefore, int LevelAfter);

/// <summary>The level of the pet. Stats follow the level by themselves, so only the level and the experience are saved.</summary>
public sealed class Progress
{
    public Progress(ProgressTuning tuning, SavedProgress saved)
    {
        Tuning = tuning;
        Level = saved.Level;
        Gain(saved.Xp); // more than one level when the tuning now asks for less
    }

    public ProgressTuning Tuning { get; }
    public int Level { get; private set; }

    /// <summary>Experience since the current level began.</summary>
    public int Xp { get; private set; }
    public int XpToNext => Tuning.XpToNext(Level);
    
    /// <summary>What the level alone gives, without the equipment.</summary>
    public PetStats Stats => Tuning.StatsAt(Level);
    public SavedProgress Saved => new() { Level = Level, Xp = Xp };

    public void Gain(int xp)
    {
        Xp += xp;
        while (Xp >= XpToNext)
        {
            Xp -= XpToNext;
            Level++;
        }
    }

    /// <summary>
    /// Counts the time since the pet was last seen. Null when it was too short to matter, or when the clock went back.
    /// </summary>
    public AwayReport? ComeBack(TimeSpan away)
    {
        if (away < Tuning.MinAway) return null;
        var counted = away < Tuning.MaxAway ? away : Tuning.MaxAway;
        int before = Level, xp = (int)Math.Round(counted.TotalHours * Tuning.AwayXpPerHour);
        Gain(xp);
        return new AwayReport(away, counted, xp, before, Level);
    }
}
