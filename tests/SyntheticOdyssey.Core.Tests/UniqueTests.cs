using Xunit.Abstractions;
using Game = SyntheticOdyssey.Core.Tests.CombatTests.Game;

namespace SyntheticOdyssey.Core.Tests;

public class UniqueTests
{
    private static readonly ItemTuning Tuning = new();
    private static readonly CombatTuning Plain = new() { MinCalm = 1, MaxCalm = 1, PairChance = 0, MaxPairChance = 0, ChargedChance = 0, MaxDodgeChance = 0, BlowsPerSpecial = int.MaxValue, TimeLimit = 1000, MinDamage = 1, MaxDamage = 1 };

    private static Inventory With(WeaponType type, string set = Looks.Prototype, Rarity rarity = Rarity.Legendary, Skill skill = Skill.Barrier)
    {
        var saved = InventoryTests.Wearing(set, rarity, type, skill).Saved;
        saved.Worn![(int)Slot.Weapon] = new SavedItem { Slot = (int)Slot.Weapon, Look = Looks.Uniques[(int)type].Id, Rarity = (int)Rarity.Unique };
        return new Inventory(Tuning, saved);
    }

    [Fact]
    public void One_for_each_weapon_stronger_than_any_legendary_one()
    {
        double best = new Item(Tuning, Slot.Weapon, Looks.Find(Looks.Prototype, Slot.Weapon)!, Rarity.Legendary).Power;
        for (int type = 0; type < 5; type++)
        {
            var item = new Item(Tuning, Slot.Weapon, Looks.Uniques[type], Rarity.Unique);
            Assert.Equal((WeaponType)type, item.Weapon!.Type);
            Assert.InRange(item.Power, best, best * 1.2);
            Assert.NotEmpty(item.Look.Effect);
        }
        Assert.Throws<ArgumentException>(() => new Item(Tuning, Slot.Weapon, Looks.Uniques[0], Rarity.Legendary));
        Assert.Throws<ArgumentException>(() => new Item(Tuning, Slot.Weapon, Looks.All[0], Rarity.Unique));
    }

    [Fact]
    public void Is_saved_and_never_recycled_by_itself()
    {
        var inventory = With(WeaponType.Axe);
        Assert.Equal(("Last Word", "lastword", WeaponType.Axe), (inventory[Slot.Weapon].Name, inventory.Outfit.Weapon, inventory.Outfit.WeaponType));
        Assert.Equivalent(inventory.Saved, new Inventory(Tuning, inventory.Saved).Saved, strict: true);

        inventory.ToggleLock(inventory[Slot.Weapon]);
        for (int i = 0; i < 25; i++) Assert.Null(inventory.Receive(0, 0, new Item(Tuning, Slot.Weapon, Looks.Uniques[i % 5], Rarity.Unique)).Recycled);
        Assert.Equal(25, inventory.Bag.Count);

        var wrong = new SavedGear { Bag = [new SavedItem { Slot = 3, Look = "lastword", Rarity = 3 }, new SavedItem { Slot = 3, Look = "base", Rarity = 4 }] };
        Assert.Empty(new Inventory(Tuning, wrong).Bag);
    }

    /// <summary>Damage of each hit in a row on one enemy that never falls.</summary>
    private static (Game Game, List<int> Hits) Beat(WeaponType type, int count)
    {
        var game = new Game(Plain with { MinHealth = 1000000, MaxHealth = 1000000 }, health: 100000, gear: With(type));
        game.RunUntil(() => game.Combat.Fighting);
        var glitch = game.Combat.Glitches[0];
        var hits = new List<int>();
        int before = glitch.Health;
        game.RunUntil(() =>
        {
            if (glitch.Health < before) hits.Add(before - glitch.Health);
            before = glitch.Health;
            return hits.Count >= count;
        });
        return (game, hits);
    }

    [Fact]
    public void A_ghost_blade_follows_each_hit_of_Afterimage()
    {
        var (game, hits) = Beat(WeaponType.Blade, 12);
        for (int i = 0; i < hits.Count; i += 2) Assert.Equal((hits[0], hits[1]), (hits[i], hits[i + 1]));
        Assert.Equal(0.25, hits[1] / (double)hits[0], 0.01);
        Assert.InRange(game.Combat.UniqueAgo, 0, 0.05);
        Assert.Same(game.Combat.Glitches[0], game.Combat.UniqueTarget);

        Assert.Null(game.Combat.GhostIn);
        game.RunUntil(() => game.Combat.GhostIn is not null, 5);
        Assert.InRange(game.RunUntil(() => game.Combat.GhostIn is null, 1), 0.15, 0.25);
        Assert.InRange(game.Combat.UniqueAgo, 0, 0.05);
    }

    [Fact]
    public void The_ghost_of_a_hit_that_ends_the_fight_vanishes()
    {
        var game = new Game(Plain with { MinHealth = 1, MaxHealth = 1 }, health: 100000, gear: With(WeaponType.Blade));
        game.RunUntil(() => game.Combat.Fighting);
        game.RunUntil(() => !game.Combat.Fighting);
        Assert.Equal((null, double.PositiveInfinity), (game.Combat.GhostIn, game.Combat.UniqueAgo));
        game.Run(0.5);
        Assert.Equal(double.PositiveInfinity, game.Combat.UniqueAgo);
    }

    [Fact]
    public void Supernova_hits_harder_and_harder_on_the_same_enemy()
    {
        var (game, hits) = Beat(WeaponType.Cannon, 14);
        Assert.Equal(hits.Order(), hits);
        Assert.Equal(1.5, hits[^1] / (double)hits[0], 0.05);
        Assert.Equal(1, game.Combat.Heat, 6);
        game.Pet.PickUp();
        game.RunUntil(() => !game.Combat.Fighting, 1100);
        Assert.Equal(0, game.Combat.Heat);
    }

    [Fact]
    public void Thunderclap_stuns_with_every_sixth_punch()
    {
        var (game, _) = Beat(WeaponType.Fists, 5);
        Assert.Equal(double.PositiveInfinity, game.Combat.UniqueAgo);
        game.RunUntil(() => game.Combat.UniqueAgo < 0.02, 5);
        Assert.InRange(game.Combat.Glitches[0].StunnedFor, 0.5, 0.6);
    }

    [Fact]
    public void Last_word_finishes_off_an_enemy_that_is_almost_beaten()
    {
        var game = new Game(Plain with { MinHealth = 400, MaxHealth = 400 }, health: 100000, gear: With(WeaponType.Axe));
        game.RunUntil(() => game.Combat.Fighting);
        var glitch = game.Combat.Glitches[0];
        int before = glitch.Health, last = 0;
        game.RunUntil(() =>
        {
            if (glitch.Health > 0) Assert.True(glitch.Health > glitch.MaxHealth * 0.18);
            if (glitch.Health < before) last = before;
            before = glitch.Health;
            return !game.Combat.Fighting;
        });
        Assert.Equal(0, glitch.Health);
        Assert.True(last > 0);
    }

    [Fact]
    public void Twin_leeches_repair_the_pet()
    {
        var game = new Game(Plain with { MinHealth = 1000000, MaxHealth = 1000000, MinDamage = 400, MaxDamage = 400 }, health: 100000, gear: With(WeaponType.Daggers));
        game.RunUntil(() => game.Combat.PetHealth < game.Combat.PetMaxHealth, 60);
        int before = game.Combat.PetHealth;
        double ago = game.Combat.UniqueAgo;
        bool healed = false;
        game.RunUntil(() =>
        {
            healed |= game.Combat.UniqueAgo < 0.02 && game.Combat.PetHealth > before;
            before = game.Combat.PetHealth;
            return healed;
        }, 60);
    }

    /// <summary>A unique weapon is a real reward, but the pet still has to fight.</summary>
    [Theory]
    [InlineData(WeaponType.Blade)] [InlineData(WeaponType.Cannon)] [InlineData(WeaponType.Fists)] [InlineData(WeaponType.Axe)] [InlineData(WeaponType.Daggers)]
    public void Helps_without_ending_the_fights(WeaponType type)
    {
        var (won, seconds) = Won(type, With(type).Saved);
        var (wonBefore, secondsBefore) = Won(type, InventoryTests.Wearing(Looks.Prototype, Rarity.Legendary, type).Saved);
        output.WriteLine($"{type}: {won:P1} in {seconds:F1} s, legendary {wonBefore:P1} in {secondsBefore:F1} s");
        Assert.True(won - seconds / 20 > wonBefore - secondsBefore / 20);
        Assert.InRange(won, 0.9, 0.995);
        Assert.InRange(seconds, 4.3, 8);
    }

    private readonly ITestOutputHelper output;
    public UniqueTests(ITestOutputHelper output) => this.output = output;

    private static (double Won, double Seconds) Won(WeaponType type, SavedGear gear)
    {
        var results = Enumerable.Range(0, 100).AsParallel().SelectMany(seed =>
        {
            var list = new List<(bool Won, double Seconds)>();
            var worn = gear with { Worn = [.. gear.Worn!.Select(item => item! with { Skill = item.Skill is null ? null : seed % 5 })] };
            var game = new Game(new CombatTuning(), seed, level: 30, gear: new Inventory(Tuning, worn));
            for (int i = 0; i < 15; i++)
            {
                game.RunUntil(() => game.Combat.Fighting);
                double length = game.RunUntil(() => !game.Combat.Fighting);
                list.Add((game.Pet.Action == PetAction.Celebrate, length));
            }
            return list;
        }).ToList();
        return (results.Average(r => r.Won ? 1 : 0), results.Where(r => r.Won).Average(r => r.Seconds));
    }
}
