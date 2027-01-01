using Game = SyntheticOdyssey.Core.Tests.CombatTests.Game;

namespace SyntheticOdyssey.Core.Tests;

public class AbilityTests(Xunit.Abstractions.ITestOutputHelper output)
{
    private static readonly Box Area = new(0, 0, 1920, 1032);
    private static readonly PetTuning Tuning = new();
    /// <summary>Always on the move, and never shy.</summary>
    private static readonly PetTuning Walker = Tuning with { MinRest = 0, MaxRest = 0.1, MinWalk = 1000, MaxWalk = 1001, EdgeHopChance = 0, HighWindowChance = 1, CeilingChance = 1 };
    private const double Tick = 1 / 30.0;

    private static DesktopMap Map(params DesktopWindow[] frontToBack) => new(Area, frontToBack, Tuning.Height);
    private static DesktopWindow Win(int id, double left, double top, double right, double bottom) => new(id, new Box(left, top, right, bottom));

    private static Abilities With(Ability ability, int rank = 1)
    {
        var ranks = new int[6];
        ranks[(int)ability] = rank;
        return new Abilities(ranks);
    }

    private static Pet NewPet(double x, double y, Abilities? abilities, PetTuning? tuning = null, int seed = 1) => new(tuning ?? Walker, new Random(seed), x, y, abilities);

    private static bool RunUntil(Pet pet, DesktopMap map, Func<bool> done, double limit = 120, double tick = Tick)
    {
        for (double t = 0; t < limit; t += tick)
        {
            pet.Step(tick, map);
            if (done()) return true;
        }
        return false;
    }

    private static Box BodyOf(Pet pet, double scale = 1)
    {
        double height = Tuning.Height * scale, half = Tuning.HalfWidth * scale;
        return pet.UpsideDown ? new(pet.X - half, pet.Y, pet.X + half, pet.Y + height) : new(pet.X - half, pet.Y - height, pet.X + half, pet.Y);
    }

    // ---- Unlocking ----

    [Fact]
    public void The_level_makes_an_ability_available_and_cores_raise_it()
    {
        var inventory = new Inventory(ItemTuning.Nothing, new SavedGear { Cores = 25 });
        inventory.Raise(Ability.Dash, level: 4);
        Assert.False(inventory.Abilities.Has(Ability.Dash));
        Assert.Equal((25, 0.0), (inventory.Cores, inventory.Abilities.ValueOf(Ability.Dash)));

        int version = inventory.Version;
        foreach (int left in new[] { 21, 13, 1 })
        {
            Assert.True(inventory.CanRaise(Ability.Dash, 5));
            inventory.Raise(Ability.Dash, 5);
            Assert.Equal(left, inventory.Cores);
        }
        Assert.Equal((3, 5.0), (inventory.Abilities.RankOf(Ability.Dash), inventory.Abilities.ValueOf(Ability.Dash)));
        Assert.Equal(version + 3, inventory.Version);
        inventory.Receive(0, 100);
        Assert.False(inventory.CanRaise(Ability.Dash, 50));

        // In any order.
        inventory.Raise(Ability.MagneticBoots, 25);
        Assert.Equal((1, 0), (inventory.Abilities.RankOf(Ability.MagneticBoots), inventory.Abilities.RankOf(Ability.Parry)));
    }

    [Fact]
    public void An_ability_needs_enough_cores()
    {
        var inventory = new Inventory(ItemTuning.Nothing, new SavedGear { Cores = 3 });
        Assert.False(inventory.CanRaise(Ability.Dash, 30));
        inventory.Raise(Ability.Dash, 30);
        Assert.Equal((3, 0), (inventory.Cores, inventory.Abilities.RankOf(Ability.Dash)));
    }

    [Fact]
    public void Cores_can_move_from_one_ability_to_another()
    {
        var inventory = new Inventory(ItemTuning.Nothing, new SavedGear { Abilities = [2, 0, 0] });
        Assert.False(inventory.CanRaise(Ability.DoubleJump, 12));
        inventory.Lower(Ability.Dash);
        Assert.Equal((8, 1), (inventory.Cores, inventory.Abilities.RankOf(Ability.Dash)));
        inventory.Raise(Ability.DoubleJump, 12);
        Assert.Equal((2, 1), (inventory.Cores, inventory.Abilities.RankOf(Ability.DoubleJump)));
        for (int i = 0; i < 3; i++) inventory.Lower(Ability.Dash);
        Assert.Equal((6, 0), (inventory.Cores, inventory.Abilities.RankOf(Ability.Dash)));
    }

    [Theory]
    [InlineData(PetAction.Dash)] [InlineData(PetAction.Grapple)] [InlineData(PetAction.Reel)] [InlineData(PetAction.Glide)]
    [InlineData(PetAction.Flip)] [InlineData(PetAction.Hang)] [InlineData(PetAction.HangWalk)]
    public void Taking_an_ability_back_while_it_is_used_leaves_the_pet_well(PetAction during)
    {
        var inventory = new Inventory(ItemTuning.Nothing, new SavedGear { Abilities = [1, 0, 0, 1, 1, 1] });
        var pet = NewPet(300, 1032, inventory.Abilities);
        var map = Map(during is PetAction.Grapple or PetAction.Reel ? Win(1, 700, 450, 1200, 1032) : Win(1, 500, 300, 1300, 700));
        if (during == PetAction.Dash) map = Map();
        if (during == PetAction.Glide)
        {
            pet = NewPet(900, 300, inventory.Abilities);
            RunUntil(pet, map, () => false, 1);
            map = Map();
        }
        Assert.True(RunUntil(pet, map, () => pet.Action == during));
        foreach (var ability in Enum.GetValues<Ability>()) inventory.Lower(ability);
        Assert.True(double.IsFinite(pet.Fuel));
        Assert.True(RunUntil(pet, map, () => pet.Action == PetAction.Walk && !pet.UpsideDown, 15));
    }

    [Fact]
    public void Ranks_are_saved()
    {
        var inventory = new Inventory(ItemTuning.Nothing, new SavedGear { Abilities = [1, 0, 3] });
        Assert.Equal([1, 0, 3, 0, 0, 0], inventory.Saved.Abilities!);
        Assert.Equal([3, 0, 0, 0, 0, 0], new Inventory(ItemTuning.Nothing, new SavedGear { Abilities = [9, -4, 0, 0, 0, 0, 7] }).Saved.Abilities!);
        Assert.All(new Inventory(ItemTuning.Nothing, new SavedGear()).Saved.Abilities!, rank => Assert.Equal(0, rank));
    }

    [Fact]
    public void The_table_of_abilities_is_complete()
    {
        Assert.Equal(Enum.GetValues<Ability>(), AbilityInfo.All.Select(info => info.Ability).Order());
        Assert.All(AbilityInfo.All, info => Assert.Equal(AbilityInfo.MaxRank, info.Values.Count));
        Assert.Equal(AbilityInfo.All.Select(info => info.Level).Order(), AbilityInfo.All.Select(info => info.Level));
        Assert.Equal("Blocks 12% of the attacks", AbilityInfo.Of(Ability.Parry).RankText(1));
        Assert.Equal("Flies for 1.5 s", AbilityInfo.Of(Ability.Thrusters).RankText(1));
    }

    // ---- Everywhere ----

    [Theory]
    [InlineData(1, 1)] [InlineData(2, 1)] [InlineData(3, 1)] [InlineData(4, 1.5)] [InlineData(5, 1.5)] [InlineData(6, 2)]
    public void Never_enters_a_window_and_never_gets_stuck(int seed, double scale)
    {
        var area = new Box(0, 0, 1920 * scale, 1032 * scale);
        DesktopWindow At(int id, double left, double top, double right, double bottom) => new(id, new Box(left * scale, top * scale, right * scale, bottom * scale));
        var map = new DesktopMap(area, [At(1, 200, 700, 600, 1032), At(2, 700, 350, 1300, 700), At(3, 1400, 480, 1800, 1032), At(4, 550, 200, 800, 420)], Tuning.Height * scale);
        var tuning = (Tuning with { MaxRest = 2.1, HangEvery = 5, HighWindowChance = 0.7, MinStrollDash = 5, MaxStrollDash = 10 }).ScaledBy(scale);
        var pet = new Pet(tuning, new Random(seed), 100 * scale, 1000 * scale, new Abilities([3, 3, 3, 3, 3, 3]));
        var seen = new HashSet<PetAction>();
        for (double t = 0; t < 3600; t += Tick)
        {
            pet.Step(Tick, map);
            seen.Add(pet.Action);
            Assert.True(pet.ActionTime < 30, $"Stuck in {pet.Action}.");
            if (pet.Action is PetAction.Climb or PetAction.Reel || pet.ReachesForEdge) continue; // in front of the window it climbs
            if (map.Solids.FirstOrDefault(solid => solid.Bounds.Overlaps(BodyOf(pet, scale), 0.5 * scale)) is { WindowId: not 0 } entered)
                Assert.Fail($"{pet.Action} at {pet.X / scale:F0}, {pet.Y / scale:F0} after {t:F1} s, in window {entered.WindowId}.");
        }
        Assert.Superset(new HashSet<PetAction> { PetAction.Dash, PetAction.Grapple, PetAction.Reel, PetAction.Climb, PetAction.Flip, PetAction.Hang, PetAction.HangWalk, PetAction.HangTurn }, seen);
    }

    [Fact]
    public void Survives_windows_that_move_open_and_close_all_the_time()
    {
        Parallel.For(0, 12, seed =>
        {
            var random = new Random(seed);
            var pet = NewPet(900, 1032, new Abilities([3, 3, 3, 3, 3, 3]), Tuning with { MaxRest = 2.1, HangEvery = 3, HighWindowChance = 0.8, CeilingChance = 1 }, seed);
            var windows = new List<DesktopWindow>();
            double stuck = 0;
            int outside = 0;
            var map = Map();
            for (int i = 0; i < 60000; i++)
            {
                if (random.Next(60) == 0)
                {
                    if (windows.Count > 0 && random.Next(3) == 0) windows.RemoveAt(random.Next(windows.Count));
                    else if (windows.Count < 5)
                    {
                        double left = random.Next(0, 1500), top = random.Next(0, 850);
                        windows.Insert(0, Win(i + 1, left, top, left + random.Next(100, 900), Math.Min(1032, top + random.Next(60, 700))));
                    }
                }
                if (windows.Count > 0 && random.Next(4) == 0)
                {
                    var (id, box) = windows[0];
                    double dx = random.Next(-15, 16), dy = random.Next(-15, 16);
                    windows[0] = new(id, new Box(box.Left + dx, box.Top + dy, box.Right + dx, box.Bottom + dy));
                }
                map = Map([.. windows]);
                if (i % 900 == 899)
                {
                    pet.PickUp();
                    pet.CarryTo(random.Next(40, 1880), random.Next(200, 1032));
                    pet.Release();
                }
                pet.Step(Tick, map);
                // A window can carry it out for a moment.
                outside = pet.X is >= 0 and <= 1920 && pet.Y <= 1032 ? 0 : outside + 1;
                Assert.True(outside < 4, $"Out of the screen: {pet.Action}.");
                Assert.Equal(pet.UpsideDown, pet.Action is PetAction.Hang or PetAction.HangWalk or PetAction.HangTurn);
                Assert.Equal(pet.Hook is not null, pet.Action is PetAction.Grapple or PetAction.Reel);
                stuck = pet.Action is PetAction.Fall or PetAction.Jump or PetAction.Glide or PetAction.Reel or PetAction.Flip ? stuck + Tick : 0;
                Assert.True(stuck < 12, $"Never lands: {pet.Action}.");
            }
        });
    }

    [Fact]
    public void Without_abilities_nothing_changes()
    {
        var map = Map(Win(1, 700, 350, 1300, 700), Win(2, 1400, 480, 1800, 1032));
        var pet = NewPet(500, 1032, null);
        Assert.False(RunUntil(pet, map, () => pet.Action > PetAction.Skill || pet.Y < 1000, 600));
    }

    // ---- Dash ----

    [Fact]
    public void Dashes_now_and_then_on_a_free_way()
    {
        var pet = NewPet(100, 1032, With(Ability.Dash));
        var map = Map();
        Assert.True(RunUntil(pet, map, () => pet.Action == PetAction.Dash));
        double from = pet.X;
        Assert.Equal(from, pet.DashFrom);
        Assert.True(RunUntil(pet, map, () => pet.Action != PetAction.Dash, 1));
        Assert.Equal(Tuning.DashDistance, Math.Abs(pet.X - from), 1);
        Assert.False(RunUntil(pet, map, () => pet.Action == PetAction.Dash, 30));
    }

    /// <summary>The number of times it tackles the thief during a chase of 20 seconds. The owner only clicks once.</summary>
    private static double Tackles(int rank)
    {
        const int thieves = 200;
        int tackles = 0;
        Parallel.For(0, thieves, seed =>
        {
            var random = new Random(seed);
            var pet = NewPet(random.Next(100, 1800), 1032, With(Ability.Dash, rank), Tuning, seed);
            var game = new Game(new CombatTuning { MinCalm = 1e9, MaxCalm = 1e9 }, seed);
            var tuning = new EventTuning { Weights = [0, 0, 0, 1, 0, 0], MinWait = 0, MaxWait = 0, MinBetweenMerchants = 9, MaxBetweenMerchants = 9 };
            var events = new Events(tuning, 1, new Loot(new LootTuning(), game.Progress, game.Inventory, random), game.Inventory, random);
            var props = new Props(new PropTuning(), 1, game.Progress, game.Inventory, random);
            events.Call(EventKind.Thief);
            bool clicked = false;
            double before = double.PositiveInfinity;
            for (double t = 0; t < 200; t += Tick)
            {
                pet.Step(Tick, game.Map);
                events.Step(Tick, pet, game.Combat, props, game.Map);
                if (events.Current is not ThiefEvent thief) { if (clicked) break; continue; }
                if (thief.Phase == EventPhase.Waiting && !clicked) { events.Click(pet); clicked = true; }
                if (thief.TackledAgo < before) Interlocked.Increment(ref tackles);
                before = thief.TackledAgo;
                if (thief.Over) { Assert.Null(pet.Chase); break; }
                Assert.Equal(thief.Phase == EventPhase.Running && thief.PhaseTime > 0, pet.Chase is not null);
            }
        });
        return tackles / (double)thieves;
    }

    [Fact]
    public void Tackles_the_thief_more_often_with_each_rank()
    {
        double[] tackles = [Tackles(0), Tackles(1), Tackles(2), Tackles(3)];
        output.WriteLine("Tackles of the pet in a chase, for each rank: " + string.Join(" ", tackles));
        Assert.True(tackles[0] == 0 && tackles[1] is > 1 and < 3 && tackles[2] > tackles[1] && tackles[3] > tackles[2] && tackles[3] < 4.5, string.Join(" ", tackles));
    }

    // ---- Parry ----

    [Fact]
    public void Blocks_its_part_of_the_attacks()
    {
        foreach (int rank in new[] { 0, 1, 3 })
        {
            var gear = new Inventory(ItemTuning.Nothing, new SavedGear { Abilities = [0, rank] });
            var game = new Game(new CombatTuning { MinCalm = 1, MaxCalm = 1, DodgeChance = 0, DodgePerSpeed = 0 }, seed: 3, gear: gear, health: 100000);
            int blocked = 0, hits = 0, gestures = 0;
            double blockedAgo = double.PositiveInfinity, hitAgo = double.PositiveInfinity;
            var before = game.Pet.Action;
            for (int i = 0; i < 400000; i++)
            {
                game.Step();
                if (game.Combat.BlockedAgo < blockedAgo) { blocked++; Assert.NotNull(game.Combat.BlockedFrom); }
                if (game.Combat.PetHitAgo < hitAgo) hits++;
                if (game.Pet.Action == PetAction.Block && before != PetAction.Block) gestures++;
                (blockedAgo, hitAgo, before) = (game.Combat.BlockedAgo, game.Combat.PetHitAgo, game.Pet.Action);
            }
            double expected = rank == 0 ? 0 : AbilityInfo.Of(Ability.Parry).Values[rank - 1];
            Assert.InRange(blocked / (double)(blocked + hits), expected - 0.035, expected + 0.035);
            Assert.Equal(rank > 0, gestures > 0);
        }
    }

    // ---- Higher windows ----

    [Theory]
    [InlineData(Ability.DoubleJump, 1, 420)] [InlineData(Ability.DoubleJump, 2, 480)] [InlineData(Ability.DoubleJump, 3, 540)]
    [InlineData(Ability.GrapplingHook, 1, 590)] [InlineData(Ability.GrapplingHook, 2, 740)] [InlineData(Ability.GrapplingHook, 3, 880)]
    public void Gets_onto_windows_as_high_as_its_rank_allows(Ability ability, int rank, double height)
    {
        var map = Map(Win(1, 700, 1032 - height, 1200, 1032 - 60));
        for (int seed = 1; seed <= 10; seed++)
        {
            var pet = NewPet(seed % 2 == 0 ? 400 : 1500, 1032, With(ability, rank), seed: seed);
            bool hooked = false, jumpedAgain = false;
            Assert.True(RunUntil(pet, map, () =>
            {
                hooked |= pet.Hook is not null;
                jumpedAgain |= pet.SecondJumpAgo == 0;
                return pet.Action == PetAction.Climb;
            }));
            Assert.Equal((1032 - height, ability == Ability.GrapplingHook, ability == Ability.DoubleJump), (pet.Y, hooked, jumpedAgain));
            RunUntil(pet, map, () => false, 3);
            Assert.Equal((1, 1032 - height), ((int)pet.SupportWindow, pet.Y));

            if (rank == 1) continue;
            var lower = NewPet(400, 1032, With(ability, rank - 1), seed: seed);
            Assert.False(RunUntil(lower, map, () => lower.Y < 1000, 60));
        }
    }

    [Fact]
    public void Falls_when_the_window_it_is_pulled_to_closes()
    {
        var pet = NewPet(400, 1032, With(Ability.GrapplingHook));
        Assert.True(RunUntil(pet, Map(Win(1, 700, 500, 1200, 900)), () => pet.Action == PetAction.Reel && pet.Y < 900));
        pet.Step(Tick, Map());
        Assert.Equal((PetAction.Fall, null, 0.0), (pet.Action, pet.Hook, pet.HookOut));
        Assert.True(RunUntil(pet, Map(), () => pet.Action == PetAction.Walk, 6));
        Assert.Equal(1032, pet.Y);
    }

    [Fact]
    public void Goes_to_a_goal_by_a_window_that_only_its_hook_reaches()
    {
        var map = Map(Win(1, 700, 400, 1200, 900));
        var goal = (950.0, 330.0);
        var pet = NewPet(300, 1032, With(Ability.GrapplingHook, 2), Tuning with { HighWindowChance = 0 });
        RunUntil(pet, map, () => false, 1);
        Assert.False(NewPet(300, 1032, null).CanReach(goal, map));
        Assert.True(pet.CanReach(goal, map));
        pet.Goal = goal;
        Assert.True(RunUntil(pet, map, () => pet.Touches(goal), 60));
    }

    // ---- Thrusters ----

    private static Pet SlipsFrom(double height, int rank, DesktopMap after, out double glided)
    {
        var pet = NewPet(500, 1032 - height, rank == 0 ? null : With(Ability.Thrusters, rank), Tuning);
        RunUntil(pet, Map(Win(9, 300, 1032 - height, 900, 1032 - height + 60)), () => false, 1);
        Assert.Equal(9, pet.SupportWindow);
        double time = 0;
        Assert.True(RunUntil(pet, after, () =>
        {
            if (pet.Action == PetAction.Glide) { time += Tick; Assert.InRange(pet.Fuel, 0, 1); }
            return pet.Action == PetAction.Land;
        }, 15));
        glided = time;
        return pet;
    }

    [Fact]
    public void Glides_for_longer_with_each_rank_and_lands_softly()
    {
        double[] times = [.. Enumerable.Range(0, 4).Select(rank => { SlipsFrom(800, rank, Map(), out double time); return time; })];
        Assert.Equal(0, times[0]);
        for (int rank = 1; rank <= 3; rank++) Assert.Equal(AbilityInfo.Of(Ability.Thrusters).Values[rank - 1], times[rank], 0.1);
        Assert.True(SlipsFrom(300, 0, Map(), out _).Tumbling);
        Assert.False(SlipsFrom(300, 1, Map(), out _).Tumbling);
    }

    [Fact]
    public void Glides_to_a_window_nearby()
    {
        var pet = SlipsFrom(700, 3, Map(Win(2, 640, 600, 1000, 900)), out _);
        Assert.Equal((600, 2), (pet.Y, (int)pet.SupportWindow));
    }

    [Theory]
    [InlineData(300, true)] [InlineData(800, true)] [InlineData(850, false)] [InlineData(1000, false)]
    public void Glides_straight_down_when_its_owner_lets_go_of_it_high_enough(double y, bool glides)
    {
        var map = Map(Win(1, 700, 900, 1100, 1032)); // it does not steer to this one
        var pet = PutDown(600, y, With(Ability.Thrusters), map);
        bool glided = false;
        Assert.True(RunUntil(pet, map, () => { glided |= pet.Action == PetAction.Glide; return pet.Action == PetAction.Land; }, 10));
        Assert.Equal((glides, 600, 1032), (glided, pet.X, pet.Y));
        // The height counts down to what it lands on.
        var above = PutDown(900, 750, With(Ability.Thrusters), map);
        Assert.False(RunUntil(above, map, () => above.Action == PetAction.Glide, 3));
        Assert.Equal(900, above.Y);
    }

    [Theory]
    [InlineData(500, true)] [InlineData(150, false)]
    public void Glides_when_it_jumps_down_from_a_high_edge(double height, bool glides)
    {
        var map = Map(Win(1, 700, 1032 - height, 1100, 1032));
        for (int seed = 1; seed <= 5; seed++)
        {
            var pet = NewPet(900, 1032 - height, With(Ability.Thrusters, 3), Walker with { EdgeHopChance = 1 }, seed);
            Assert.True(RunUntil(pet, map, () => pet.Action == PetAction.Jump));
            bool glided = false;
            Assert.True(RunUntil(pet, map, () => { glided |= pet.Action == PetAction.Glide; return pet.Action == PetAction.Land; }, 10));
            Assert.Equal((glides, 1032, false), (glided, pet.Y, pet.Tumbling));
        }
    }

    [Fact]
    public void Does_not_glide_in_its_jumps_on_windows()
    {
        var map = Map(Win(1, 700, 900, 1000, 1032), Win(2, 1000, 600, 1300, 1032));
        var pet = NewPet(400, 1032, With(Ability.Thrusters, 3), Walker);
        bool jumped = false;
        Assert.False(RunUntil(pet, map, () => { jumped |= pet.Action == PetAction.Climb; return pet.Action == PetAction.Glide; }, 120));
        Assert.True(jumped);
    }

    [Fact]
    public void Its_boots_come_before_its_thrusters_close_under_a_window()
    {
        var map = Map(Win(1, 500, 100, 1300, 300));
        var abilities = new Abilities([0, 0, 0, 0, 3, 3]);
        var pet = PutDown(900, 480, abilities, map);
        Assert.True(RunUntil(pet, map, () => { Assert.NotEqual(PetAction.Glide, pet.Action); return pet.UpsideDown; }, 1));
        Assert.True(RunUntil(pet, map, () => pet.Action == PetAction.Glide, 60)); // and then it comes down
        Assert.True(RunUntil(pet, map, () => pet.Action == PetAction.Land, 8));
    }

    [Fact]
    public void Hurries_down_after_a_thief()
    {
        var map = Map(Win(1, 700, 400, 1100, 700));
        var pet = NewPet(900, 400, new Abilities([1, 0, 0, 0, 3, 0]));
        RunUntil(pet, map, () => false, 3);
        pet.Chase = 1500;
        Assert.True(RunUntil(pet, map, () => { Assert.NotEqual(PetAction.Glide, pet.Action); return pet.Action == PetAction.Land; }, 8));
        Assert.Equal(1032, pet.Y);
    }

    // ---- Magnetic boots ----

    [Theory]
    [InlineData(1)] [InlineData(2)] [InlineData(3)]
    public void Walks_under_a_window_then_drops_on_its_feet(int rank)
    {
        var map = Map(Win(1, 500, 300, 1300, 700));
        for (int seed = 1; seed <= 10; seed++)
        {
            var pet = NewPet(300, 1032, With(Ability.MagneticBoots, rank), seed: seed);
            Assert.True(RunUntil(pet, map, () => pet.Action == PetAction.Flip));
            int facing = pet.Facing;
            Assert.True(RunUntil(pet, map, () => pet.UpsideDown, 1));
            Assert.Equal((700, 1, -facing), (pet.Y, (int)pet.SupportWindow, pet.Facing));

            double x = pet.X, time = 0;
            var before = pet.Action;
            Assert.True(RunUntil(pet, map, () =>
            {
                if (before == PetAction.HangWalk && pet.Action != before) Assert.InRange(pet.Stride, 0, 0.07); // left foot in front
                before = pet.Action;
                if (pet.UpsideDown)
                {
                    Assert.InRange(Math.Abs(pet.X - x), 0, Tuning.WalkSpeed * AbilityInfo.Of(Ability.MagneticBoots).Values[rank - 1] * Tick + 0.001);
                    Assert.InRange(pet.X, 500 + Tuning.HalfWidth, 1300 - Tuning.HalfWidth);
                    (x, time, facing) = (pet.X, time + Tick, pet.Facing);
                }
                return !pet.UpsideDown;
            }, 60));
            Assert.InRange(time, 9, 40);
            Assert.Equal((PetAction.Fall, true, -facing), (pet.Action, pet.FromCeiling, pet.Facing));
            Assert.Equal(700 + Tuning.Height, pet.Y, 0.001);
            Assert.True(RunUntil(pet, map, () => { Assert.False(pet.Tumbling); return pet.Action == PetAction.Land; }, 3));
            Assert.False(pet.FromCeiling);
        }
    }

    [Fact]
    public void Follows_a_slow_window_from_under_and_loses_a_fast_one()
    {
        var pet = NewPet(300, 1032, With(Ability.MagneticBoots), Walker with { MinHang = 60, MaxHang = 60 });
        Assert.True(RunUntil(pet, Map(Win(1, 500, 300, 1300, 700)), () => pet.UpsideDown));
        double offset = pet.X - 500;
        for (int i = 1; i <= 30; i++) pet.Step(Tick, Map(Win(1, 500 + i * 4, 300 - i * 2, 1300 + i * 4, 700 - i * 2)));
        Assert.Equal((true, 640), (pet.UpsideDown, pet.Y));
        Assert.Equal(offset, pet.X - 620, 3);
        for (int i = 1; i <= 8; i++) pet.Step(Tick, Map(Win(1, 620 + i * 80, 240, 1420 + i * 80, 640)));
        Assert.Equal((false, PetAction.Fall), (pet.UpsideDown, pet.Action));
    }

    [Fact]
    public void Can_be_picked_up_from_under_a_window()
    {
        var pet = NewPet(300, 1032, With(Ability.MagneticBoots));
        var map = Map(Win(1, 500, 300, 1300, 700));
        Assert.True(RunUntil(pet, map, () => pet.UpsideDown));
        pet.PickUp();
        pet.CarryTo(200, 900);
        Assert.False(pet.UpsideDown);
        pet.Release();
        Assert.True(RunUntil(pet, map, () => pet.Action == PetAction.Land, 3));
        Assert.Equal(1032, pet.Y);
    }

    [Fact]
    public void Comes_down_for_a_fight()
    {
        var tuning = Walker with { MinHang = 1000, MaxHang = 1000 };
        var progress = new Progress(new ProgressTuning(), new SavedProgress { Level = 25 });
        var inventory = new Inventory(ItemTuning.Nothing, new SavedGear { Abilities = [0, 0, 0, 0, 0, 1] });
        var pet = new Pet(tuning, new Random(1), 300, 1032, inventory.Abilities);
        var combat = new Combat(new CombatTuning { MinCalm = 30, MaxCalm = 30 }, progress, inventory, new Random(1));
        var map = Map(Win(1, 400, 300, 1500, 700));
        bool hung = false;
        double time = 0;
        for (; time < 60 && !combat.Fighting; time += Tick)
        {
            pet.Step(Tick, map);
            combat.Step(Tick, pet, Area);
            hung |= pet.UpsideDown;
        }
        Assert.True(hung);
        Assert.InRange(time, 29, 35);
    }

    // ---- Put down by its owner ----

    /// <summary>The usual chances would say no to everything.</summary>
    private static readonly PetTuning Never = Tuning with { HighWindowChance = 0, CeilingChance = 0 };

    private static Pet PutDown(double x, double y, Abilities abilities, DesktopMap map, int seed = 1, PetTuning? tuning = null)
    {
        var pet = NewPet(100, 1032, abilities, tuning ?? Never, seed);
        RunUntil(pet, map, () => false, 1);
        pet.PickUp();
        pet.CarryTo(x, y);
        pet.Release();
        return pet;
    }

    [Theory]
    [InlineData(540)] [InlineData(900)] [InlineData(1260)]
    public void Hangs_at_once_under_the_window_where_its_owner_puts_it(double x)
    {
        var map = Map(Win(1, 500, 300, 1300, 700));
        for (int seed = 1; seed <= 10; seed++)
        {
            var pet = PutDown(x, 1000, With(Ability.MagneticBoots), map, seed);
            Assert.True(RunUntil(pet, map, () => pet.UpsideDown, 2));
            Assert.Equal(x, pet.X, 3);
            // Once. Then its own walk goes on, with the usual wait.
            Assert.True(RunUntil(pet, map, () => pet.Action == PetAction.Land, 60));
            Assert.False(RunUntil(pet, map, () => pet.UpsideDown, 60));
        }
        var alone = NewPet(x, 1032, With(Ability.MagneticBoots), Never);
        Assert.False(RunUntil(alone, map, () => alone.UpsideDown, 60));
    }

    [Theory]
    [InlineData(450)] [InlineData(480)] [InlineData(390)]
    public void Hangs_from_the_hand_of_its_owner_close_under_a_window(double y)
    {
        var map = Map(Win(1, 500, 100, 1300, 300)); // too high from the taskbar
        var pet = PutDown(900, y, With(Ability.MagneticBoots), map);
        Assert.True(RunUntil(pet, map, () => { Assert.NotEqual(PetAction.Land, pet.Action); return pet.UpsideDown; }, 1));
        Assert.Equal(300, pet.Y);
        var far = PutDown(900, 700, With(Ability.MagneticBoots), map);
        Assert.False(RunUntil(far, map, () => far.UpsideDown, 30));
    }

    [Theory]
    [InlineData(Ability.DoubleJump, 540, 500)] [InlineData(Ability.DoubleJump, 540, 800)] [InlineData(Ability.DoubleJump, 540, 1500)]
    [InlineData(Ability.GrapplingHook, 850, 500)] [InlineData(Ability.GrapplingHook, 850, 800)] [InlineData(Ability.GrapplingHook, 850, 1500)]
    public void Gets_onto_the_high_window_where_its_owner_puts_it(Ability ability, double height, double x)
    {
        var map = Map(Win(1, 700, 1032 - height, 1300, 1032 - height + 250));
        for (int seed = 1; seed <= 10; seed++)
        {
            var pet = PutDown(x, 1000, With(ability, 3), map, seed);
            Assert.True(RunUntil(pet, map, () => pet.Action == PetAction.Climb, 15));
            Assert.Equal(x < 1000, pet.X < 1000); // by the nearest edge
        }
        var alone = NewPet(x, 1032, With(ability, 3), Never);
        Assert.False(RunUntil(alone, map, () => alone.Y < 1000, 60));
        var none = PutDown(x, 1000, new Abilities(), map);
        Assert.False(RunUntil(none, map, () => none.Y < 1000 && none.Action != PetAction.Fall, 60));
    }

    [Fact]
    public void Walks_under_a_window_in_front_of_the_ones_behind()
    {
        // The one behind shows under the first one, down to the taskbar for the second map.
        foreach (double bottom in new[] { 740.0, 1032 })
        {
            var map = Map(Win(1, 500, 300, 1300, 650), Win(2, 700, 400, 1000, bottom));
            var tuning = Never with { MinHang = 30, MaxHang = 30 };
            var pet = PutDown(850, 1000, With(Ability.MagneticBoots, 3), map, tuning: tuning);
            Assert.True(RunUntil(pet, map, () => pet.UpsideDown, 2));
            double left = pet.X, right = pet.X;
            RunUntil(pet, map, () => { (left, right) = (Math.Min(left, pet.X), Math.Max(right, pet.X)); return !pet.UpsideDown; });
            Assert.True(right - left > 300, $"Only from {left:F0} to {right:F0}.");
            Assert.True(RunUntil(pet, map, () => pet.Action == PetAction.Walk && pet.Y == 1032, 15));
        }
        // But never through one that is in front of it.
        var hidden = Map(Win(2, 700, 700, 1000, 800), Win(1, 500, 300, 1300, 650));
        var under = PutDown(850, 1000, With(Ability.MagneticBoots, 3), hidden);
        Assert.True(RunUntil(under, hidden, () => under.UpsideDown || under.Action == PetAction.Walk, 30));
        Assert.NotEqual(650, under.Y);
    }

    [Fact]
    public void Forgets_where_it_was_put_when_a_fight_begins()
    {
        var map = Map(Win(1, 700, 300, 1300, 500));
        var pet = PutDown(500, 1000, With(Ability.GrapplingHook, 3), map);
        RunUntil(pet, map, () => pet.Action == PetAction.Walk, 10);
        Assert.True(RunUntil(pet, map, () => { pet.Guard(1); return pet.Ready; }, 5));
        pet.StandDown();
        Assert.False(RunUntil(pet, map, () => pet.Y < 1000, 60));
    }
}
