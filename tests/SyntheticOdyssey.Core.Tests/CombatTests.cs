namespace SyntheticOdyssey.Core.Tests;

public class CombatTests
{
    private static readonly Box Area = new(0, 0, 1920, 1032);
    private static readonly DesktopMap Taskbar = new(Area, [], new PetTuning().Height);
    private static readonly CombatTuning Quick = new() { MinCalm = 1, MaxCalm = 1 };

    /// <summary>Only quick blows, and no dodge.</summary>
    private static readonly CombatTuning Plain = Quick with { ChargedChance = 0, DodgeChance = 0, DodgePerSpeed = 0, BlowsPerSpecial = int.MaxValue };
    private const double Tick = 1 / 30.0;

    internal sealed class Game
    {
        public Pet Pet { get; }
        public Combat Combat { get; }
        public Progress Progress { get; }
        public Inventory Inventory { get; }
        public DesktopMap Map { get; set; } = Taskbar;
        public double Time { get; private set; }

        public Game(CombatTuning? tuning = null, int seed = 1, double x = 900, double y = 1032, int level = 1, int? health = null, Inventory? gear = null)
        {
            var random = new Random(seed);
            Pet = new Pet(new PetTuning(), random, x, y);
            var levels = new ProgressTuning();
            if (health is { } fixedHealth)
                levels = levels with { FirstLevel = levels.FirstLevel with { Health = fixedHealth }, PerLevel = levels.PerLevel with { Health = 0 } };
            Progress = new Progress(levels, new SavedProgress { Level = level });
            Inventory = gear ?? new Inventory(ItemTuning.Nothing);
            Combat = new Combat(tuning ?? Quick, Progress, Inventory, random);
        }

        public void Step()
        {
            Pet.Step(Tick, Map);
            Combat.Step(Tick, Pet, Area);
            Time += Tick;
        }

        /// <summary>Returns how long it took.</summary>
        public double RunUntil(Func<bool> done, double limit = 400)
        {
            double start = Time;
            while (!done())
            {
                Assert.True(Time - start < limit, "It never happened.");
                Step();
            }
            return Time - start;
        }

        public void Run(double seconds)
        {
            for (double end = Time + seconds; Time < end;) Step();
        }
    }

    [Fact]
    public void Glitches_come_40_to_60_seconds_after_the_last_fight()
    {
        var game = new Game(new CombatTuning());
        for (int i = 0; i < 30; i++)
        {
            double wait = game.RunUntil(() => game.Combat.Fighting);
            if (i > 0) Assert.InRange(wait, 39, 70); // it may be in the air when the time comes
            game.RunUntil(() => !game.Combat.Fighting);
            if (!game.Pet.Powered) game.RunUntil(() => game.Pet.Powered);
        }
    }

    [Theory]
    [InlineData(1)] [InlineData(10)] [InlineData(30)] [InlineData(60)]
    public void Fights_are_short_and_mostly_won_without_help(int level)
    {
        foreach (var tuning in new[] { ItemTuning.Nothing, new ItemTuning() })
            Assert.InRange(PartWon(level, () => new Inventory(tuning)).Won, 0.8, 0.95);
    }

    public static TheoryData<WeaponType, Skill> Styles
    {
        get
        {
            var all = new TheoryData<WeaponType, Skill>();
            foreach (var weapon in Enum.GetValues<WeaponType>())
                foreach (var skill in Enum.GetValues<Skill>()) all.Add(weapon, skill);
            return all;
        }
    }

    [Theory, MemberData(nameof(Styles))]
    public void Every_weapon_and_skill_is_worth_about_the_same(WeaponType weapon, Skill skill)
    {
        var (won, seconds) = PartWon(10, () => InventoryTests.Wearing(Looks.Base, Rarity.Common, weapon, skill));
        Assert.InRange(won, 0.8, 0.97);
        Assert.InRange(seconds, 6.5, 9.3);
    }

    [Theory]
    [InlineData(5, Looks.Salvage, Rarity.Rare)] [InlineData(30, Looks.Prototype, Rarity.VeryRare)]
    public void Better_equipment_wins_more_fights(int level, string set, Rarity rarity) =>
        Assert.InRange(PartWonInARow(level, () => InventoryTests.Wearing(set, rarity)).Won, 0.9, 0.98);

    /// <summary>It must be able to lose, but less often than with its first equipment.</summary>
    [Theory]
    [InlineData(3)] [InlineData(10)] [InlineData(30)]
    public void Fights_stay_a_challenge_with_good_equipment(int level) =>
        Assert.InRange(Enumerable.Range(0, 20).Average(pet => PartWon(level, () => new Inventory(new ItemTuning(), Found(level, pet, hours: 60)), fights: 60).Won), 0.89, 0.97);

    /// <summary>Even with the best equipment, a skill does not end the fights at once.</summary>
    [Theory, MemberData(nameof(Styles))]
    public void A_legendary_set_still_has_to_fight(WeaponType weapon, Skill skill)
    {
        var (won, seconds) = PartWonInARow(30, () => InventoryTests.Wearing(Looks.Prototype, Rarity.Legendary, weapon, skill));
        Assert.InRange(won, 0.88, 0.99);
        Assert.InRange(seconds, 4.8, 8);
    }

    /// <summary>What the pet chooses to wear by itself helps it to win, and does not trade its attack for luck.</summary>
    [Theory]
    [InlineData(5)] [InlineData(15)]
    public void Equips_itself_well(int level)
    {
        for (int pet = 0; pet < 40; pet++)
        {
            var saved = Found(level, pet);
            // Against glitches that ignore the equipment, to see what it is worth.
            Assert.InRange(PartWon(level, () => new Inventory(new ItemTuning(), saved), fights: 150, Quick with { HealthPerGear = 0, DamagePerGear = 0 }).Won, 0.84, 1);
        }
    }

    /// <summary>The equipment of a pet that found about one item per hour.</summary>
    private static SavedGear Found(int level, int seed, double hours = 12)
    {
        var inventory = new Inventory(new ItemTuning());
        var loot = new Loot(new LootTuning(), new Progress(new ProgressTuning(), new SavedProgress { Level = level }), inventory, new Random(seed));
        loot.ComeBack(TimeSpan.FromHours(hours));
        return inventory.Saved;
    }

    /// <summary>The same for pets that fight again and again, so that their skill is not ready every time.</summary>
    private static (double Won, double Seconds) PartWonInARow(int level, Func<Inventory> gear)
    {
        const int pets = 60, fights = 15;
        int won = 0;
        double seconds = 0;
        for (int seed = 0; seed < pets; seed++)
        {
            var game = new Game(new CombatTuning(), seed: seed, level: level, gear: gear());
            for (int i = 0; i < fights; i++)
            {
                game.RunUntil(() => game.Combat.Fighting);
                double length = game.RunUntil(() => !game.Combat.Fighting);
                if (game.Pet.Action != PetAction.Celebrate) continue;
                won++;
                seconds += length;
            }
        }
        return (won / (double)(pets * fights), seconds / won);
    }

    /// <summary>The part of the fights it wins, and how long these last.</summary>
    private static (double Won, double Seconds) PartWon(int level, Func<Inventory> gear, int fights = 1000, CombatTuning? tuning = null)
    {
        int won = 0;
        double seconds = 0;
        for (int seed = 0; seed < fights; seed++)
        {
            var game = new Game(tuning, seed: seed, level: level, gear: gear());
            game.RunUntil(() => game.Combat.Fighting);
            Assert.InRange(game.Combat.Glitches.Count, 1, 2);
            double length = game.RunUntil(() => !game.Combat.Fighting);
            Assert.InRange(length, 1, 15.1);
            if (game.Pet.Action == PetAction.Celebrate)
            {
                won++;
                seconds += length;
            }
        }
        return (won / (double)fights, seconds / won);
    }

    [Fact]
    public void A_click_hits_at_once()
    {
        var game = new Game(Plain with { ClickPower = 1, PairChance = 0, MinHealth = 30, MaxHealth = 30 });
        game.RunUntil(() => game.Combat.Fighting);
        var glitch = Assert.Single(game.Combat.Glitches);

        game.Combat.Click(glitch, game.Pet);
        Assert.Equal(20, glitch.Health);
        Assert.Equal(0, glitch.HitAgo);
        game.RunUntil(() => glitch.Health < 20);
        Assert.Equal((PetAction.Strike, BlowKind.Quick), (game.Pet.Action, game.Pet.Blow.Kind));
        Assert.Equal(10, glitch.Health);

        game.Combat.Click(glitch, game.Pet);
        Assert.False(game.Combat.Fighting);
        Assert.Equal(PetAction.Celebrate, game.Pet.Action);
        game.Combat.Click(glitch, game.Pet); // too late, nothing happens
        game.Run(1);
        Assert.Empty(game.Combat.Glitches);
        game.RunUntil(() => game.Pet.Action != PetAction.Celebrate);
        Assert.Contains(game.Pet.Action, new[] { PetAction.Idle, PetAction.Walk });
    }

    [Fact]
    public void Starts_again_by_itself_after_a_defeat()
    {
        var game = new Game(health: 1);
        game.RunUntil(() => !game.Pet.Powered);
        Assert.Equal(PetAction.Off, game.Pet.Action);
        double off = game.RunUntil(() => game.Pet.Powered);
        Assert.InRange(off, 119, 181);
        Assert.Equal(PetAction.Reboot, game.Pet.Action);
        Assert.Empty(game.Combat.Glitches);
        game.RunUntil(() => game.Combat.Fighting);
        Assert.Equal(1, game.Combat.PetHealth);
    }

    [Fact]
    public void Starts_again_sooner_with_clicks()
    {
        var game = new Game(health: 1);
        game.RunUntil(() => !game.Pet.Powered);
        for (int i = 0; i < 12; i++) game.Combat.HelpReboot();
        Assert.True(game.RunUntil(() => game.Pet.Powered) < 1);
    }

    [Fact]
    public void Stays_off_when_carried_and_dropped()
    {
        var game = new Game(health: 1);
        game.RunUntil(() => !game.Pet.Powered);
        game.Pet.PickUp();
        game.Pet.CarryTo(300, 500);
        game.Run(1);
        game.Pet.Release();
        game.Run(3);
        Assert.Equal((PetAction.Off, 1032), (game.Pet.Action, game.Pet.Y));
    }

    [Fact]
    public void Glitches_give_up_when_the_pet_is_carried_away()
    {
        var game = new Game();
        game.RunUntil(() => game.Combat.Fighting);
        game.Pet.PickUp();
        double length = game.RunUntil(() => !game.Combat.Fighting);
        Assert.InRange(length, 14, 15.1);
        Assert.Equal(PetAction.Carried, game.Pet.Action);
        Assert.Equal(game.Combat.PetMaxHealth, game.Combat.PetHealth);
        game.Run(1);
        Assert.Empty(game.Combat.Glitches);
    }

    [Fact]
    public void The_fight_goes_on_after_a_fall()
    {
        var window = new DesktopMap(Area, [new DesktopWindow(1, new Box(600, 500, 1300, 700))], new PetTuning().Height);
        var game = new Game(Quick with { PairChance = 0, TimeLimit = 60 }, y: 400, health: 1000) { Map = window };
        game.RunUntil(() => game.Combat.Glitches is [{ Action: GlitchAction.WindUp }]);
        Assert.Equal(500, game.Pet.Y);
        game.Map = Taskbar;
        game.RunUntil(() => !game.Combat.Fighting);
        Assert.Equal((PetAction.Celebrate, 1032), (game.Pet.Action, game.Pet.Y));
    }

    [Theory]
    [InlineData(20)] [InlineData(1900)]
    public void Fights_at_the_edge_of_the_screen(double x)
    {
        var game = new Game(Quick with { PairChance = 1, MaxPairChance = 1 }, x: x, health: 1000);
        game.RunUntil(() => game.Combat.Fighting);
        game.RunUntil(() =>
        {
            Assert.All(game.Combat.Glitches, g => Assert.InRange(g.X, Area.Left, Area.Right));
            return !game.Combat.Fighting;
        });
        Assert.Equal(PetAction.Celebrate, game.Pet.Action);
    }

    [Fact]
    public void A_click_is_worth_a_bit_more_than_half_a_blow()
    {
        var game = new Game(Plain with { PairChance = 0, MinHealth = 30, MaxHealth = 30 });
        game.RunUntil(() => game.Combat.Fighting);
        var glitch = Assert.Single(game.Combat.Glitches);
        game.Combat.Click(glitch, game.Pet);
        Assert.Equal(24, glitch.Health);
        game.RunUntil(() => glitch.Health < 24);
        Assert.Equal(14, glitch.Health);
    }

    [Theory]
    [InlineData(0, 6)] [InlineData(1, 8)]
    public void Every_glitch_beaten_gives_experience(double pairChance, int xp)
    {
        var game = new Game(Quick with { PairChance = pairChance, MaxPairChance = 1 }, health: 1000);
        game.RunUntil(() => game.Combat.Fighting);
        game.RunUntil(() => !game.Combat.Fighting);
        Assert.Equal((1, xp), (game.Progress.Level, game.Progress.Xp));
    }

    [Fact]
    public void Glitches_are_weaker_after_a_defeat_and_recover_with_the_wins()
    {
        // Every glitch has the same health and the level does not change, so that only the relief counts.
        var game = new Game(Plain with { PairChance = 0, MaxPairChance = 0, MinHealth = 1000, MaxHealth = 1000, TimeLimit = 1e6 }, level: 60);
        int Next()
        {
            game.RunUntil(() => game.Combat.Fighting, 1e6);
            return game.Combat.Glitches[0].MaxHealth;
        }
        void Lose() => game.RunUntil(() => !game.Pet.Powered, 1e6);
        void Win()
        {
            for (int i = 0; game.Combat.Fighting; i++) game.Combat.Throw(game.Combat.Glitches[0], game.Pet, 1000, 0);
        }

        double full = Next();
        foreach (int health in (int[])[88, 76, 64, 64])
        {
            Lose();
            Assert.Equal(health / 100.0, Next() / full, 0.001);
        }
        for (int health = 67; health <= 100; health += 3)
        {
            Win();
            Assert.Equal(health / 100.0, Next() / full, 0.001);
        }
        Win();
        Assert.Equal(full, Next());
    }

    [Fact]
    public void Glitches_hit_harder_as_the_pet_grows()
    {
        Assert.True(FirstWound(level: 30) > 3 * FirstWound(level: 1));

        static double FirstWound(int level)
        {
            double total = 0;
            for (int seed = 0; seed < 50; seed++)
            {
                var game = new Game(Quick with { PairChance = 0, PairChancePerLevel = 0 }, seed, level: level);
                game.RunUntil(() => game.Combat.PetHealth < game.Combat.PetMaxHealth);
                total += game.Combat.PetMaxHealth - game.Combat.PetHealth;
            }
            return total;
        }
    }
}
