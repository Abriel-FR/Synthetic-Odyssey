namespace SyntheticOdyssey.Core;

/// <summary>Numbers of the events: seconds, and pixels at 100 % display scale.</summary>
public sealed record EventTuning
{
    /// <summary>Time between the beginnings of two events. Longer than <see cref="MaxStay"/>, so there is never more than one.</summary>
    public double MinWait { get; init; } = 20 * 60;
    public double MaxWait { get; init; } = 40 * 60;

    /// <summary>An event that nobody begins goes away after this time, and nothing is lost.</summary>
    public double MinStay { get; init; } = 10 * 60;
    public double MaxStay { get; init; } = 15 * 60;

    /// <summary>
    /// Chance of each kind compared with the others, in the order of the kinds. The same kind never comes twice in a row.
    /// The merchant is not one of them: it comes after a number of other events, so that no day goes by without it.
    /// </summary>
    public IReadOnlyList<double> Weights { get; init; } = [1, 1, 1, 1, 1, 1];

    /// <summary>Other events between two merchants: that makes 4 or 5 of them in 8 hours.</summary>
    public int MinBetweenMerchants { get; init; } = 2;
    public int MaxBetweenMerchants { get; init; } = 3;
    public ShopTuning Shop { get; init; } = new();

    /// <summary>The bubble that announces an event, then shorter reminders until the owner begins it.</summary>
    public double BubbleLength { get; init; } = 8;
    public double ReminderLength { get; init; } = 4;
    public double ReminderEvery { get; init; } = 120;

    /// <summary>For an event that went well.</summary>
    public Reward Reward { get; init; } = new(MinScrap: 8, MaxScrap: 15, ItemChance: 1, CoreChance: 0.1, ExtraLuck: 60, MinCredits: 15, MaxCredits: 30, UniqueChance: 0.015);

    /// <summary>Free room around the things that stand on the taskbar, and between them and the pet.</summary>
    public double Gap { get; init; } = 30;
    public double PetGap { get; init; } = 120;

    // Stairs: how high the cache floats above the taskbar. The pet touches what is up to 510 above it from a single window.
    public double MinCacheHeight { get; init; } = 540;
    public double MaxCacheHeight { get; init; } = 640;
    public double CacheSideGap { get; init; } = 250;
    /// <summary>When its time is over, it still waits this long for a pet that is on its way.</summary>
    public double CachePatience { get; init; } = 60;

    /// <summary>Fights of a wave, each one against two weak glitches.</summary>
    public int WaveFights { get; init; } = 3;

    /// <summary>
    /// Chest: when the first beat comes, then the times between two beats. Each chest shuffles them, so the rhythm
    /// is never known in advance but always as hard and as long.
    /// </summary>
    public double FirstBeat { get; init; } = 1.6;
    public IReadOnlyList<double> BeatGaps { get; init; } = [0.55, 0.55, 0.7, 0.7, 0.9, 0.9, 1.1];
    /// <summary>A click this long before or after a beat still counts.</summary>
    public double BeatTolerance { get; init; } = 0.16;
    /// <summary>Better odds than the others for a perfect rhythm, because each mistake lowers them.</summary>
    public Reward ChestReward { get; init; } = new(MinScrap: 8, MaxScrap: 15, ItemChance: 1, CoreChance: 0.1, ExtraLuck: 120, MinCredits: 30, MaxCredits: 50, UniqueChance: 0.03);
    /// <summary>
    /// Part of the reward after 0, 1, 2... mistakes: the scrap, the chances of an item and of a core, and the better
    /// odds for the high rarities. One more mistake and the lock jams.
    /// </summary>
    public IReadOnlyList<double> ChestShares { get; init; } = [1, 0.6, 0.25];
    public Reward JamReward { get; init; } = new(MinScrap: 1, MaxScrap: 2, ItemChance: 0, CoreChance: 0, ExtraLuck: 0);

    // Thief: every click takes one piece of scrap from it, and the last one its whole bag.
    public int ThiefHealth { get; init; } = 6;
    public double ChaseLength { get; init; } = 20;
    public double StrollSpeed { get; init; } = 60;
    public double RunSpeed { get; init; } = 260;
    /// <summary>After a click it runs away faster, and cannot be clicked at once.</summary>
    public double DashSpeed { get; init; } = 520;
    public double DashLength { get; init; } = 0.35;

    /// <summary>The boss is the hardest one. Its numbers and those of the duel are in <see cref="CombatTuning"/>.</summary>
    public Reward BossReward { get; init; } = new(MinScrap: 12, MaxScrap: 20, ItemChance: 1, CoreChance: 0.25, ExtraLuck: 120, MinCredits: 40, MaxCredits: 60, UniqueChance: 0.04);

    public EventTuning ScaledBy(double scale) => this with
    {
        Gap = Gap * scale,
        PetGap = PetGap * scale,
        MinCacheHeight = MinCacheHeight * scale,
        MaxCacheHeight = MaxCacheHeight * scale,
        CacheSideGap = CacheSideGap * scale,
        StrollSpeed = StrollSpeed * scale,
        RunSpeed = RunSpeed * scale,
        DashSpeed = DashSpeed * scale,
    };
}
