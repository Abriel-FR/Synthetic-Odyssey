using Game = SyntheticOdyssey.Core.Tests.CombatTests.Game;

namespace SyntheticOdyssey.Core.Tests;

public class EventsTests
{
    private const double Tick = 1 / 60.0, Ground = 1032;
    private static readonly Box Area = new(0, 0, 1920, Ground);
    private static readonly CombatTuning NoFight = new() { MinCalm = 1e9, MaxCalm = 1e9 };

    /// <summary>Everything that runs together in the game.</summary>
    private sealed class World
    {
        public Game Game { get; }
        public Props Props { get; }
        public Events Events { get; }
        public Loot Loot { get; }
        public Pet Pet => Game.Pet;
        public GameEvent Event => Events.Current!;
        public List<Find> Finds { get; } = [];
        public double Time { get; private set; }

        public World(int seed = 1, CombatTuning? combat = null, EventTuning? tuning = null, double x = 900, double scale = 1)
        {
            Game = new Game(combat ?? NoFight, seed, x);
            Props = new Props(new PropTuning(), scale, Game.Progress, Game.Inventory, new Random(seed));
            Loot = new Loot(new LootTuning(), Game.Progress, Game.Inventory, new Random(seed));
            Game.Combat.Won += Loot.FightWon;
            Loot.Found += Finds.Add;
            Events = new Events(tuning ?? new EventTuning(), scale, Loot, Game.Inventory, new Random(seed));
        }

        public void Place(params Box[] windows) => Game.Map = new DesktopMap(Area, [.. windows.Select((box, i) => new DesktopWindow(i + 1, box))], 150);

        public void Step(double seconds = Tick)
        {
            Pet.Step(seconds, Game.Map);
            Game.Combat.Step(seconds, Pet, Game.Map.Area);
            Loot.Step(Pet);
            Props.Step(seconds, Pet, Game.Combat, Game.Map);
            Events.Step(seconds, Pet, Game.Combat, Props, Game.Map);
            Time += seconds;
        }

        public void Run(double seconds, double tick = Tick)
        {
            for (double t = 0; t < seconds; t += tick) Step(tick);
        }

        public double RunUntil(Func<bool> done, double limit, double tick = Tick)
        {
            double start = Time;
            while (!done())
            {
                Assert.True(Time - start < limit, "It never happened.");
                Step(tick);
            }
            return Time - start;
        }

        /// <summary>Makes an event come, until it can be begun.</summary>
        public T Call<T>(EventKind kind) where T : GameEvent
        {
            Events.Call(kind);
            RunUntil(() => Events.Current?.Phase == EventPhase.Waiting, 120);
            return Assert.IsAssignableFrom<T>(Events.Current);
        }
    }

    [Fact]
    public void One_event_every_20_to_40_minutes_that_leaves_after_10_to_15()
    {
        var kinds = new List<EventKind>();
        var waits = new List<double>();
        for (int seed = 0; seed < 6; seed++)
        {
            var world = new World(seed);
            EventKind? last = null;
            double before = 0;
            for (int i = 0; i < 25; i++)
            {
                world.RunUntil(() => world.Events.Current is not null, 45 * 60, 0.1);
                waits.Add(world.Time - before);
                before = world.Time;
                kinds.Add(world.Event.Kind);
                Assert.NotEqual(last, world.Event.Kind);
                last = world.Event.Kind;
                Assert.InRange(world.RunUntil(() => world.Events.Current is null, 20 * 60, 0.1), 10 * 60, 15 * 60 + 5);
            }
            // Ignored, they give nothing and leave the pet as it was.
            Assert.Empty(world.Finds);
            Assert.Null(world.Pet.Goal);
        }
        Assert.All(waits, wait => Assert.InRange(wait, 20 * 60, 42 * 60)); // the pet may be walking when the time comes
        Assert.InRange(waits.Average(), 28 * 60, 32 * 60);
        Assert.All(Enum.GetValues<EventKind>().Where(kind => kind != EventKind.Merchant), kind => Assert.InRange(kinds.Count(k => k == kind), 8, 28));
        Assert.InRange(kinds.Count(kind => kind == EventKind.Merchant) / (waits.Sum() / (8 * 3600)), 4, 5); // in 8 hours
    }

    [Fact]
    public void Ignored_events_do_not_slow_the_pet_down()
    {
        Assert.InRange(Xp(new EventTuning()) / (double)Xp(new EventTuning { MinWait = 1e9, MaxWait = 1e9 }), 0.9, 1.1);

        static int Xp(EventTuning tuning) => Enumerable.Range(0, 4).AsParallel().Sum(seed =>
        {
            var world = new World(seed, new CombatTuning(), tuning);
            world.Run(8 * 3600);
            var progress = world.Game.Progress;
            return progress.Xp + Enumerable.Range(1, progress.Level - 1).Sum(progress.Tuning.XpToNext);
        });
    }

    [Fact]
    public void The_bubble_comes_back_until_the_owner_begins()
    {
        var world = new World();
        var chest = world.Call<ChestEvent>(EventKind.Chest);
        Assert.True(world.Events.Announcing);
        world.Run(9);
        Assert.False(world.Events.Announcing);
        world.RunUntil(() => world.Events.Announcing, 121);
        world.Events.Click(world.Pet);
        Assert.Equal(EventPhase.Running, chest.Phase);
        Assert.False(world.Events.Announcing);
    }

    [Theory]
    [InlineData(EventKind.Chest)] [InlineData(EventKind.Wave)] [InlineData(EventKind.Boss)] [InlineData(EventKind.Duel)]
    public void What_stands_on_the_taskbar_has_its_own_place(EventKind kind)
    {
        for (int seed = 0; seed < 40; seed++)
        {
            var world = new World(seed);
            world.Place(new Box(1200, 700, 1700, 1000));
            world.Run(10);
            world.Events.Call(kind);
            world.RunUntil(() => world.Events.Current is not null, 120);
            var (thing, half) = (world.Event, GameEvent.SizeOf(kind).Width / 2);
            Assert.Equal(Ground, thing.Y);
            Assert.True(thing.X + half <= 1200 || thing.X - half >= 1700);
            Assert.True(Math.Abs(thing.X - world.Pet.X) > half + 100);
            // The props that come later stay away from it too.
            foreach (var prop in world.Props.All.ToList()) for (int i = 0; i < 3; i++) world.Props.Click(prop);
            world.Run(9.5 * 60, 0.1); // before it leaves
            Assert.All(world.Props.All, prop => Assert.True(Math.Abs(prop.X - thing.X) >= half + prop.Width / 2));
        }
    }

    // ---- Stairs ----

    [Fact]
    public void One_window_is_not_enough_to_reach_the_cache()
    {
        for (int seed = 0; seed < 100; seed++)
        {
            var world = new World(seed);
            var stairs = world.Call<StairsEvent>(EventKind.Stairs);
            Assert.InRange(Ground - stairs.Y, 500, 610);
            Assert.InRange(stairs.X, 250, 1670);
            for (double top = 200; top < 1000; top += 20)
            {
                world.Place(new Box(stairs.X - 200, top, stairs.X + 200, top + 60));
                Assert.False(world.Pet.CanReach((stairs.X, stairs.Y - 35), world.Game.Map));
            }
        }
    }

    /// <summary>Two windows like stairs, from the left or from the right, as the owner could place them.</summary>
    [Theory]
    [InlineData(true)] [InlineData(false)]
    public void The_pet_climbs_windows_placed_like_stairs(bool overlapping)
    {
        for (int seed = 0; seed < 20; seed++)
        {
            var world = new World(seed, seed % 2 == 0 ? NoFight : new CombatTuning());
            var stairs = world.Call<StairsEvent>(EventKind.Stairs);
            world.Run(20);
            Assert.False(stairs.OnItsWay);

            // The owner puts the pet on the side that has room, at the foot of the stairs.
            int direction = stairs.X > 960 ? 1 : -1;
            world.Pet.PickUp();
            world.Pet.CarryTo(stairs.X - direction * 600, Ground - 10);
            world.Pet.Release();
            world.Run(3);
            // The step in front, and the other one behind it, higher and further.
            double low = Ground - 280, high = Ground - 540, near = stairs.X - direction * 130;
            double gap = overlapping ? 60 : -40;
            world.Place(Across(near + direction * gap, near - direction * 330, low, low + 200), Across(near, near + direction * 500, high, high + 220));
            Assert.True(world.Pet.CanReach((stairs.X, stairs.Y - 35), world.Game.Map), $"No way, seed {seed}, cache at {stairs.X}");
            world.RunUntil(() => stairs.Phase == EventPhase.Won, 240);
            Assert.NotNull(stairs.Find!.Item);
            Assert.InRange(stairs.Find.Scrap, 8, 15);
            Assert.Equal(2, world.Pet.SupportWindow);
            world.Run(3);
            Assert.Null(world.Events.Current);
            Assert.Null(world.Pet.Goal);
        }

        static Box Across(double a, double b, double top, double bottom) => new(Math.Min(a, b), top, Math.Max(a, b), bottom);
    }

    /// <summary>When it says that it is on its way, it gets there, whatever the windows are.</summary>
    [Fact]
    public void It_reaches_the_cache_nearly_each_time_there_is_a_way()
    {
        int ways = 0, reached = 0;
        var lost = new List<int>();
        for (int seed = 0; seed < 1500; seed++)
        {
            var random = new Random(seed);
            var world = new World(seed);
            var stairs = world.Call<StairsEvent>(EventKind.Stairs);
            world.Place([.. Enumerable.Range(0, random.Next(2, 6)).Select(_ =>
            {
                double left = Math.Clamp(stairs.X + random.Next(-900, 500), 0, 1700), top = random.Next(300, 850);
                return new Box(left, top, left + random.Next(200, 700), top + random.Next(60, 300));
            })]);
            for (int i = 0; i < 60 * 20 && !stairs.OnItsWay; i++) world.Step();
            if (!stairs.OnItsWay) continue;
            ways++;
            for (int i = 0; i < 60 * 90 && stairs.Phase == EventPhase.Waiting; i++) world.Step();
            if (stairs.Phase == EventPhase.Won) reached++;
            else lost.Add(seed);
        }
        Assert.True(ways > 40, $"{ways} ways");
        Assert.True(reached >= ways * 0.95, $"{reached} of {ways}: {string.Join(", ", lost)}");
    }

    [Fact]
    public void Dropped_next_to_the_cache_the_pet_does_not_get_it()
    {
        var world = new World();
        var stairs = world.Call<StairsEvent>(EventKind.Stairs);
        world.Place(new Box(stairs.X - 100, stairs.Y, stairs.X + 100, stairs.Y + 100));
        world.Pet.PickUp();
        world.Pet.CarryTo(stairs.X, stairs.Y - 20);
        world.Run(1);
        world.Pet.Release();
        world.RunUntil(() => world.Pet.SupportWindow == 1, 5);
        world.Run(3);
        Assert.Equal(EventPhase.Waiting, stairs.Phase);
    }

    // ---- Wave ----

    [Fact]
    public void A_click_on_the_rift_starts_the_wave_and_winning_it_gives_the_reward()
    {
        var world = new World(combat: NoFight with { MinDamage = 0, MaxDamage = 0 });
        var wave = world.Call<WaveEvent>(EventKind.Wave);
        world.Events.Click(world.Pet);
        world.RunUntil(() => world.Game.Combat.Fighting, 30);
        Assert.InRange(world.Game.Combat.Glitches[0].X, wave.X - 60, wave.X + 60);
        world.RunUntil(() => wave.FightsWon == 1, 30);
        world.RunUntil(() => wave.Phase == EventPhase.Won, 60);
        Assert.Equal(3, wave.FightsWon);
        Assert.Contains(wave.Find!, world.Finds);
    }

    [Fact]
    public void A_lost_wave_gives_nothing_and_takes_nothing()
    {
        var world = new World(combat: NoFight with { MinDamage = 500, MaxDamage = 500 });
        world.Run(1);
        int scrap = world.Game.Inventory.Scrap;
        var wave = world.Call<WaveEvent>(EventKind.Wave);
        world.Events.Click(world.Pet);
        world.RunUntil(() => wave.Phase == EventPhase.Leave, 60);
        Assert.Null(wave.Find);
        Assert.Equal(scrap, world.Game.Inventory.Scrap);
    }

    [Fact]
    public void Clicked_during_a_fight_the_rift_waits_for_its_end()
    {
        var world = new World(combat: new CombatTuning { MinCalm = 30, MaxCalm = 30, MinDamage = 0, MaxDamage = 0 });
        var wave = world.Call<WaveEvent>(EventKind.Wave);
        world.RunUntil(() => world.Game.Combat.Fighting, 60);
        world.Events.Click(world.Pet);
        Assert.Equal((EventPhase.Running, 0), (wave.Phase, world.Game.Combat.WaveLeft));
        world.RunUntil(() => world.Game.Combat.WaveLeft == 3, 20);
    }

    // ---- Chest ----

    /// <summary>Clicks this long after each beat.</summary>
    private static ChestEvent Play(World world, Func<int, double> late, double tick = Tick)
    {
        var chest = world.Call<ChestEvent>(EventKind.Chest);
        world.Events.Click(world.Pet);
        for (int i = 0; i < chest.Beats.Count; i++)
        {
            world.RunUntil(() => chest.PhaseTime >= chest.Beats[i] + late(i), 5, tick);
            world.Events.Click(world.Pet);
        }
        world.RunUntil(() => chest.Over, 3, tick);
        return chest;
    }

    [Theory]
    [InlineData(0)] [InlineData(-0.12)] [InlineData(0.1)]
    public void A_good_rhythm_opens_the_chest_with_everything_inside(double late)
    {
        var chest = Play(new World(), _ => late, 1 / 30.0);
        Assert.Equal(8, chest.Hits);
        Assert.InRange(chest.Find!.Scrap, 8, 15);
        Assert.NotNull(chest.Find.Item);
    }

    [Fact]
    public void Each_chest_has_its_own_rhythm_as_long_as_the_others()
    {
        var rhythms = new HashSet<string>();
        for (int seed = 0; seed < 20; seed++)
        {
            var beats = new World(seed).Call<ChestEvent>(EventKind.Chest).Beats;
            var gaps = beats.Skip(1).Zip(beats, (next, beat) => Math.Round(next - beat, 3)).ToList();
            Assert.Equal(new EventTuning().BeatGaps, gaps.Order());
            Assert.Equal((8, 7.0), (beats.Count, Math.Round(beats[^1], 3)));
            rhythms.Add(string.Join(" ", gaps));
        }
        Assert.True(rhythms.Count > 15);
    }

    /// <summary>One wrong click is one mistake, before or after its beat, and so is a beat without a click.</summary>
    [Theory]
    [InlineData(-0.2)] [InlineData(0.2)] [InlineData(null)]
    public void Each_mistake_leaves_less_and_the_third_one_jams_the_lock(double? late)
    {
        var averages = new List<double>();
        for (int mistakes = 0; mistakes <= 3; mistakes++)
        {
            var finds = new List<Find?>();
            for (int seed = 0; seed < 60; seed++)
            {
                var world = new World(seed);
                var chest = PlayAt(world, beats => beats.Select((beat, i) => i % 2 == 0 && i / 2 < mistakes ? beat + late : beat).OfType<double>());
                Assert.Equal((mistakes, mistakes == 3), (chest.Mistakes, chest.Jammed));
                Assert.Equal(mistakes == 3 ? EventPhase.Leave : EventPhase.Won, chest.Phase);
                finds.Add(chest.Find);
                Assert.Equal(mistakes == 0, double.IsInfinity(chest.MistakeAgo));
                if (mistakes == 3) Assert.Equal((null, 0), (chest.Find!.Item, chest.Find.Cores));
            }
            averages.Add(finds.Average(find => find?.Scrap ?? 0));
            Assert.InRange(finds.Count(find => find?.Item is not null) / 60.0, new[] { 1, 0.4, 0.1, 0 }[mistakes], new[] { 1, 0.8, 0.45, 0 }[mistakes]);
        }
        Assert.InRange(averages[0], 10.5, 12.5);
        Assert.InRange(averages[1], 6, 8);
        Assert.InRange(averages[2], 2, 4);
        Assert.InRange(averages[3], 1, 2);
    }

    [Fact]
    public void Each_mistake_lowers_the_odds_of_the_high_rarities()
    {
        var tuning = new EventTuning();
        var world = new World();
        var high = tuning.ChestShares.Select(share =>
        {
            var items = Enumerable.Range(0, 30000).Select(_ => world.Loot.Give(tuning.ChestReward, share).Item).OfType<Item>().Where(item => item.Rarity != Rarity.Unique).ToList();
            return items.Count(item => item.Rarity >= Rarity.VeryRare) / (double)items.Count;
        }).ToList();
        Assert.InRange(high[0], 0.10, 0.13);
        Assert.InRange(high[1], 0.085, 0.105);
        Assert.InRange(high[2], 0.06, 0.09);
    }

    [Fact]
    public void Every_extra_click_counts_even_right_after_a_good_one()
    {
        var chest = PlayAt(new World(), beats => [.. beats, beats[1] + 0.05, beats[3] + 0.1]);
        Assert.Equal((8, 2, EventPhase.Won), (chest.Hits, chest.Mistakes, chest.Phase));
        chest = PlayAt(new World(), beats => [.. beats, beats[1] + 0.05, beats[1] + 0.1, beats[1] + 0.15]);
        Assert.Equal((2, true, EventPhase.Leave), (chest.Hits, chest.Jammed, chest.Phase));
    }

    [Fact]
    public void A_double_click_at_the_start_is_not_a_mistake()
    {
        var chest = PlayAt(new World(), beats => [0.1, 0.3, .. beats]);
        Assert.Equal((8, 0), (chest.Hits, chest.Mistakes));
    }

    /// <summary>Clicks all the time, at a steady or a random pace, without looking.</summary>
    [Fact]
    public void Clicking_everywhere_never_pays()
    {
        for (int seed = 0; seed < 10; seed++)
            for (double every = 0.05; every < 0.6; every += 0.05)
                Assert.True(PlayAt(new World(seed), _ => Enumerable.Range(1, 200).Select(i => 0.5 + i * every)).Jammed);

        var random = new Random(1);
        int open = 0, tries = 0;
        for (int seed = 0; seed < 40; seed++)
            for (double every = 0.6; every < 1.3; every += 0.1, tries++)
            {
                double shift = random.NextDouble() * every;
                if (!PlayAt(new World(seed), _ => Enumerable.Range(0, 20).Select(i => 0.6 + shift + i * every + random.NextDouble() * 0.1)).Jammed) open++;
            }
        Assert.InRange(open / (double)tries, 0, 0.05);
    }

    /// <summary>Clicks at these times, on the clock of the chest, as long as it runs.</summary>
    private static ChestEvent PlayAt(World world, Func<IReadOnlyList<double>, IEnumerable<double>> clicks)
    {
        var chest = world.Call<ChestEvent>(EventKind.Chest);
        world.Events.Click(world.Pet);
        foreach (double at in clicks(chest.Beats).Order())
        {
            world.RunUntil(() => chest.Over || chest.PhaseTime >= at, 20);
            if (chest.Over) break;
            world.Events.Click(world.Pet);
        }
        world.RunUntil(() => chest.Over, 15);
        return chest;
    }

    [Fact]
    public void No_fight_begins_during_the_rhythm()
    {
        var world = new World(combat: new CombatTuning { MinCalm = 20, MaxCalm = 20 }, tuning: new EventTuning { FirstBeat = 60 });
        var chest = world.Call<ChestEvent>(EventKind.Chest);
        world.RunUntil(() => !world.Game.Combat.Fighting, 60);
        world.Events.Click(world.Pet);
        world.Step();
        while (chest.Phase == EventPhase.Running)
        {
            Assert.False(world.Game.Combat.Fighting);
            world.Step();
        }
        world.RunUntil(() => world.Game.Combat.Fighting, 60);
    }

    // ---- Thief ----

    [Fact]
    public void Six_clicks_catch_the_thief_and_each_one_gives_scrap()
    {
        var world = new World();
        world.Run(1);
        var thief = world.Call<ThiefEvent>(EventKind.Thief);
        int before = world.Game.Inventory.Scrap;
        world.Events.Click(world.Pet);
        Assert.True(thief.Dashing);
        world.Events.Click(world.Pet); // too fast to be touched again
        Assert.Equal((5, before + 1), (thief.Health, world.Game.Inventory.Scrap));
        while (thief.Health > 0)
        {
            world.RunUntil(() => !thief.Dashing, 1);
            world.Events.Click(world.Pet);
        }
        Assert.Equal(EventPhase.Won, thief.Phase);
        Assert.Equal(before + 6 + thief.Find!.Scrap, world.Game.Inventory.Scrap);
        world.Events.Click(world.Pet);
        Assert.Equal(before + 6 + thief.Find.Scrap, world.Game.Inventory.Scrap);
    }

    [Fact]
    public void It_gets_away_after_20_seconds_and_never_leaves_the_screen()
    {
        for (int seed = 0; seed < 20; seed++)
        {
            var world = new World(seed);
            var thief = world.Call<ThiefEvent>(EventKind.Thief);
            world.Run(60);
            Assert.Equal(EventPhase.Waiting, thief.Phase);
            world.Events.Click(world.Pet);
            double x = thief.X, travelled = 0;
            Assert.InRange(world.RunUntil(() =>
            {
                Assert.InRange(thief.X, 45, 1920 - 45);
                travelled += Math.Abs(thief.X - x);
                x = thief.X;
                return thief.Phase == EventPhase.Leave;
            }, 25), 19.9, 20.1);
            Assert.InRange(travelled, 4500, 5500);
            Assert.Null(thief.Find);
        }
    }

    // ---- Boss and duel ----

    [Theory]
    [InlineData(EventKind.Boss, true)] [InlineData(EventKind.Boss, false)] [InlineData(EventKind.Duel, true)] [InlineData(EventKind.Duel, false)]
    public void A_challenge_starts_with_a_click_and_only_a_win_gives_the_reward(EventKind kind, bool wins)
    {
        var world = new World(combat: NoFight with { MinDamage = wins ? 0 : 500, MaxDamage = wins ? 0 : 500, ChallengeLimit = 200 });
        world.Run(1);
        int scrap = world.Game.Inventory.Scrap;
        var challenge = world.Call<ChallengeEvent>(kind);
        world.Run(60);
        Assert.False(world.Game.Combat.Challenged);
        world.Events.Click(world.Pet);
        world.RunUntil(() => challenge.InFight, 30);
        var enemy = Assert.Single(world.Game.Combat.Glitches);
        Assert.InRange(enemy.X, challenge.X - 60, challenge.X + 60);
        Assert.Equal((kind == EventKind.Boss, (challenge as DuelEvent)?.Outfit), (enemy.Boss, enemy.Outfit));
        world.RunUntil(() => challenge.Over, 250);
        Assert.Equal((wins ? EventPhase.Won : EventPhase.Leave, wins), (challenge.Phase, challenge.Find is not null));
        Assert.Equal(enemy.X, challenge.X);
        if (!wins) Assert.Equal(scrap, world.Game.Inventory.Scrap);
        world.RunUntil(() => world.Events.Current is null, 5);
        Assert.False(world.Game.Combat.Challenged);
    }

    [Theory]
    [InlineData(EventKind.Boss)] [InlineData(EventKind.Duel)]
    public void The_pet_comes_down_from_its_window_first(EventKind kind)
    {
        var world = new World(x: 960);
        world.Place(new Box(700, 500, 1200, 700), new Box(600, 800, 1300, 900));
        world.Pet.PickUp();
        world.Pet.CarryTo(960, 480);
        world.Pet.Release();
        world.RunUntil(() => world.Pet.SupportWindow == 1, 5);
        world.Events.Call(kind);
        world.RunUntil(() => world.Events.Current?.Phase == EventPhase.Waiting, 120);
        world.Pet.PickUp();
        world.Pet.CarryTo(960, 480);
        world.Pet.Release();
        world.RunUntil(() => world.Pet.SupportWindow == 1, 5);
        world.Events.Click(world.Pet);
        world.RunUntil(() => world.Event is ChallengeEvent { InFight: true }, 30);
        Assert.Equal((0, Ground), ((int)world.Pet.SupportWindow, world.Pet.Y));
        // It walks out from the windows it stands in front of, as after any fall.
        world.RunUntil(() => world.Events.Current is null, 60);
        world.RunUntil(() => world.Pet.Action == PetAction.Walk, 300);
    }

    [Fact]
    public void Rivals_wear_anything_that_exists()
    {
        var outfits = Enumerable.Range(0, 60).Select(seed => world(seed).Outfit).ToList();
        Assert.True(outfits.Distinct().Count() > 50);
        Assert.Equal(5, outfits.Select(outfit => outfit.WeaponType).Distinct().Count());
        Assert.All(outfits, outfit =>
        {
            Assert.NotNull(Looks.Find(outfit.Helmet, Slot.Helmet));
            Assert.NotNull(Looks.Find(outfit.Torso, Slot.Torso));
            Assert.NotNull(Looks.Find(outfit.Legs, Slot.Legs));
            Assert.True(Looks.Find(outfit.Weapon, Slot.Weapon)!.Set);
        });

        static DuelEvent world(int seed) => new World(seed).Call<DuelEvent>(EventKind.Duel);
    }

    // ---- Whole days ----

    /// <summary>An owner who does everything well earns more, but the fights and searches stay the heart of the game.</summary>
    [Fact]
    public void Events_that_all_go_well_give_about_11_items_in_8_hours()
    {
        var tuning = new EventTuning();
        double each = (tuning.MinBetweenMerchants + tuning.MaxBetweenMerchants) / 2.0;
        double events = 8 * 3600 / ((tuning.MinWait + tuning.MaxWait) / 2) * each / (each + 1);
        Assert.InRange(events * tuning.Reward.ItemChance, 10, 13);
        Assert.InRange(events * (tuning.Reward.MinScrap + tuning.Reward.MaxScrap) / 2, 110, 150);
    }

    [Fact]
    public void Sizes_and_speeds_follow_the_display_scale()
    {
        var scaled = new EventTuning().ScaledBy(1.5);
        Assert.Equal((810, 390), (scaled.MinCacheHeight, scaled.RunSpeed));
        Assert.Equal(new EventTuning().ChaseLength, scaled.ChaseLength);
    }
}
