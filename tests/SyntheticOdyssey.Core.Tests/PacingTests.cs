using Xunit.Abstractions;

namespace SyntheticOdyssey.Core.Tests;

/// <summary>Plays for weeks, so it has its own class: classes run at the same time.</summary>
public class PacingTests
{
    [Fact]
    public void Level_30_takes_three_to_four_weeks_of_eight_hours_a_day()
    {
        var game = new CombatTests.Game(new CombatTuning());
        int days = 0;
        for (; game.Progress.Level < 30; days++)
        {
            Assert.True(days < 40);
            game.Run(8 * 3600);
            game.Progress.ComeBack(TimeSpan.FromHours(16));
        }
        Assert.InRange(days, 21, 28);
    }

    /// <summary>An owner who plays 8 hours a day, wins two events out of three, sells what the pet does not wear and buys what is rare.</summary>
    [Fact]
    public void The_five_unique_weapons_take_about_a_month()
    {
        const int days = 28;
        var pets = Enumerable.Range(0, 24).AsParallel().Select(Play).ToList();
        double Average(Func<Month, double> value) => pets.Average(value);
        output.WriteLine($"5 uniques on day {Average(pet => pet.AllUniques):F1}, uniques {Average(pet => pet.Uniques):F1}, credits a day {Average(pet => pet.Credits / days):F0}, " +
            $"cores a day {Average(pet => pet.Cores / days):F1}, merchants a day {Average(pet => pet.Merchants / days):F1}, legendary pieces bought {Average(pet => pet.Legendaries):F1}, first unique on day {Average(pet => pet.FirstUnique):F1}");
        Assert.InRange(Average(pet => pet.AllUniques), 21, 32);
        Assert.InRange(Average(pet => pet.Merchants / days), 4, 5);
        Assert.InRange(Average(pet => pet.Credits / days), 700, 1600);
        Assert.InRange(Average(pet => pet.Cores / days), 8, 20);
        // Every rank of every ability takes about as long.
        double allRanks = AbilityInfo.All.Sum(info => Enumerable.Range(1, AbilityInfo.MaxRank).Sum(info.CostOf)) / Average(pet => pet.Cores / days);
        Assert.InRange(allRanks, 21, 32);
    }

    private sealed record Month(double AllUniques, double FirstUnique, double Uniques, double Credits, double Cores, double Merchants, double Legendaries);

    private static Month Play(int seed)
    {
        const int day = 8 * 3600, most = 60;
        var random = new Random(seed);
        var game = new CombatTests.Game(new CombatTuning { MinCalm = 1e12, MaxCalm = 1e12 }, seed, level: 12, gear: new Inventory(new ItemTuning()));
        var inventory = game.Inventory;
        var loot = new Loot(new LootTuning(), game.Progress, inventory, random);
        var props = new Props(new PropTuning(), 1, game.Progress, inventory, random);
        var tuning = new EventTuning();
        var events = new Events(tuning, 1, loot, inventory, random);
        var found = new HashSet<Look>();
        GameEvent? last = null;
        double all = most, first = most, uniques = 0, credits = 0, cores = 0, merchants = 0, legendaries = 0;
        for (int second = 0; second < most * day; second++)
        {
            bool counted = second < 28 * day;
            if (!counted && all < most) break;
            game.Pet.Step(1, game.Map);
            loot.Step(game.Pet);
            events.Step(1, game.Pet, game.Combat, props, game.Map);
            int creditsBefore = inventory.Credits, coresBefore = inventory.Cores;
            if (second % 60 == 0 && random.NextDouble() < 0.9)
            {
                loot.FightWon();
                inventory.Receive(0, 0, credits: 2);
            }
            if (second % day == 0) loot.ComeBack(TimeSpan.FromHours(8));
            if (events.Current is { Phase: EventPhase.Waiting } now && now != last)
            {
                last = now;
                if (now is MerchantEvent merchant)
                {
                    merchants += counted ? 1 : 0;
                    events.Click(game.Pet);
                    foreach (var item in inventory.Bag.Where(item => item.Rarity is Rarity.Common or Rarity.Rare or Rarity.Legendary).ToList()) merchant.Sell(item);
                    foreach (var item in inventory.Bag.Where(item => item.Rarity == Rarity.VeryRare).ToList()) inventory.Recycle(item);
                    int earned = inventory.Credits;
                    credits += counted ? earned - creditsBefore : 0;
                    foreach (var offer in merchant.Offers.OrderByDescending(offer => offer.Item?.Rarity ?? 0).Where(offer => offer.Cores > 0 || offer.Item is { Rarity: >= Rarity.Legendary }))
                        if (merchant.Buy(offer)?.Item is not null && counted) legendaries++;
                    creditsBefore = inventory.Credits;
                }
                else if (random.Next(3) > 0) loot.Give(now.Kind switch { EventKind.Boss => tuning.BossReward, EventKind.Chest => tuning.ChestReward, _ => tuning.Reward });
            }
            if (counted)
            {
                credits += inventory.Credits - creditsBefore;
                cores += inventory.Cores - coresBefore;
            }
            foreach (var item in inventory.Worn.Concat(inventory.Bag))
            {
                if (item.Rarity != Rarity.Unique || !found.Add(item.Look)) continue;
                double at = second / (double)day;
                uniques += counted ? 1 : 0;
                if (found.Count == 1) first = at;
                if (found.Count == 5) all = at;
            }
        }
        return new(all, first, uniques, credits, cores, merchants, legendaries);
    }

    private readonly ITestOutputHelper output;
    public PacingTests(ITestOutputHelper output) => this.output = output;
}
