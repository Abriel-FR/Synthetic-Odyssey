namespace SyntheticOdyssey.Core.Tests;

public class LootTests
{
    /// <summary>A pet that is played 8 hours a day, without the time it takes to simulate its walks and fights.</summary>
    private sealed class Weeks
    {
        public Inventory Inventory { get; } = new(new ItemTuning());
        public List<Item> Items { get; } = [];
        private readonly Progress _progress;
        private readonly Loot _loot;
        private readonly Pet _pet;
        private readonly Random _random;
        private readonly DesktopMap _map = new(new Box(0, 0, 1920, 1032), [], new PetTuning().Height);

        public Weeks(int seed, int level)
        {
            var random = _random = new Random(seed);
            _progress = new Progress(new ProgressTuning(), new SavedProgress { Level = level });
            _loot = new Loot(new LootTuning(), _progress, Inventory, random);
            _loot.Found += find => { if (find.Item is { } item) Items.Add(item); };
            _pet = new Pet(new PetTuning { MinRest = 1e9, MaxRest = 1e9 }, random, 900, 1032);
        }

        public void Day()
        {
            // About one fight a minute, of which the pet wins 85 %.
            for (int second = 0; second < 8 * 3600; second++)
            {
                _pet.Step(1, _map);
                _loot.Step(_pet);
                if (second % 60 == 0 && _random.NextDouble() < 0.85) _loot.FightWon();
            }
            Items.AddRange(_loot.ComeBack(TimeSpan.FromHours(8)).Select(find => find.Item).OfType<Item>());
        }

        public bool Has(string set, Rarity least) => Items.Where(item => item.Look.Id == set && item.Rarity >= least).Select(item => item.Slot).Distinct().Count() == 5;
    }

    [Fact]
    public void First_full_set_of_rare_pieces_takes_two_to_three_days()
    {
        double days = Enumerable.Range(0, 200).Average(seed =>
        {
            var weeks = new Weeks(seed, level: 3);
            int day = 0;
            for (; !weeks.Has(Looks.Salvage, Rarity.Rare); day++) weeks.Day();
            return day;
        });
        Assert.InRange(days, 2, 3);
    }

    [Fact]
    public void Better_sets_wait_for_their_level()
    {
        Assert.DoesNotContain(Items(9), item => item.Look.Id is Looks.Military or Looks.Prototype);
        Assert.DoesNotContain(Items(19), item => item.Look.Id == Looks.Prototype);
        Assert.Contains(Items(19), item => item.Look.Id == Looks.Military);
        Assert.Contains(Items(20), item => item.Look.Id == Looks.Prototype);
        Assert.Equal(9, Items(1).Where(item => !item.Look.Set).Select(item => item.Look).Distinct().Count());
    }

    [Fact]
    public void Rarer_is_rarer()
    {
        var items = Items(1);
        double Part(Rarity rarity) => items.Count(item => item.Rarity == rarity) / (double)items.Count;
        Assert.InRange(Part(Rarity.Common), 0.65, 0.78);
        Assert.InRange(Part(Rarity.VeryRare), 0.04, 0.08);
        Assert.InRange(Part(Rarity.Legendary), 0.005, 0.02);
    }

    [Fact]
    public void Weapons_and_modules_come_in_every_kind()
    {
        var items = Items(1);
        foreach (var kind in items.Where(item => item.Weapon is not null).GroupBy(item => item.Weapon!.Type).Select(g => g.Count()).Concat(items.Where(item => item.Skill is not null).GroupBy(item => item.Skill).Select(g => g.Count())))
            Assert.InRange(kind / (double)items.Count, 0.02, 0.06);
        Assert.Equal(5, items.Where(item => item.Weapon is not null).Select(item => item.Weapon!.Type).Distinct().Count());
        Assert.Equal(5, items.Select(item => item.Skill).OfType<Skill>().Distinct().Count());
    }

    [Theory]
    [InlineData(1)] [InlineData(30)]
    public void High_rarities_come_in_reasonable_numbers(int level)
    {
        var items = Items(level);
        Assert.InRange(items.Count / 60.0, 50, 85);
        Assert.InRange(items.Count(item => item.Rarity == Rarity.VeryRare) / 60.0, 2, 6);
        Assert.InRange(items.Count(item => item.Rarity == Rarity.Legendary) / 60.0, 0.4, 1.5);
    }

    private static List<Item> Items(int level)
    {
        var weeks = new Weeks(1, level);
        for (int day = 0; day < 60; day++) weeks.Day();
        return weeks.Items;
    }

    [Fact]
    public void Searches_after_two_or_three_wins()
    {
        var random = new Random(1);
        var inventory = new Inventory(new ItemTuning());
        var loot = new Loot(new LootTuning(), new Progress(new ProgressTuning(), new SavedProgress()), inventory, random);
        var pet = new Pet(new PetTuning(), random, 900, 1032);
        var map = new DesktopMap(new Box(0, 0, 1920, 1032), [], new PetTuning().Height);
        int finds = 0;
        loot.Found += _ => finds++;
        void Until(Func<bool> done)
        {
            for (int i = 0; !done(); i++)
            {
                Assert.True(i < 10000);
                pet.Step(0.05, map);
                loot.Step(pet);
            }
        }

        loot.FightWon();
        for (int i = 0; i < 2000; i++)
        {
            pet.Step(0.05, map);
            loot.Step(pet);
            Assert.NotEqual(PetAction.Dig, pet.Action);
        }
        loot.FightWon();
        loot.FightWon();
        Until(() => pet.Action == PetAction.Dig);
        pet.PickUp(); // it starts again later, and finds nothing yet
        pet.Release();
        Until(() => pet.Action == PetAction.Dig);
        Assert.Equal(0, finds);
        Until(() => pet.Action != PetAction.Dig);
        Assert.Equal((1, PetAction.Idle), (finds, pet.Action));
        Assert.InRange(inventory.Scrap, 1, 4);
    }

    [Fact]
    public void Never_wins_more_than_three_fights_without_a_search()
    {
        var game = new CombatTests.Game(new CombatTuning(), gear: new Inventory(new ItemTuning()));
        var loot = new Loot(new LootTuning(), game.Progress, game.Inventory, new Random(1));
        int wins = 0, searches = 0;
        loot.Found += _ => (wins, searches) = (0, searches + 1);
        game.Combat.Won += () =>
        {
            loot.FightWon();
            Assert.InRange(++wins, 1, 3);
        };
        while (game.Time < 4 * 3600)
        {
            game.Step();
            loot.Step(game.Pet);
        }
        Assert.InRange(searches / 4.0, 14, 26); // an hour
    }

    [Fact]
    public void What_it_equips_by_itself_never_makes_it_a_loser()
    {
        Parallel.For(0, 30, seed =>
        {
            var game = new CombatTests.Game(new CombatTuning(), seed, gear: new Inventory(new ItemTuning()));
            var loot = new Loot(new LootTuning(), game.Progress, game.Inventory, new Random(seed));
            int won = 0, fights = 0;
            game.Combat.Won += () => { won++; loot.FightWon(); };
            for (bool fighting = false; game.Time < 3 * 3600; fighting = game.Combat.Fighting)
            {
                game.Step();
                loot.Step(game.Pet);
                if (game.Combat.Fighting && !fighting) fights++;
            }
            Assert.True(won > 0.8 * fights, $"Pet {seed} won {won} of {fights} fights");
        });
    }

    [Fact]
    public void Finds_a_little_while_away()
    {
        var inventory = new Inventory(new ItemTuning());
        var loot = new Loot(new LootTuning(), new Progress(new ProgressTuning(), new SavedProgress()), inventory, new Random(1));
        var finds = loot.ComeBack(TimeSpan.FromHours(8));
        Assert.Equal((64, 8), (inventory.Scrap, finds.Count(find => find.Item is not null)));
        Assert.Equal(9, finds.Count);
    }
}
