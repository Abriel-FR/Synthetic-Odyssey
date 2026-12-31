using Game = SyntheticOdyssey.Core.Tests.CombatTests.Game;

namespace SyntheticOdyssey.Core.Tests;

public class PropsTests
{
    private const double Tick = 1 / 60.0, Ground = 1032;
    private static readonly CombatTuning NoFight = new() { MinCalm = 1e9, MaxCalm = 1e9 };
    private static readonly PropTuning Early = new() { MaxFirstDelay = 0 };
    private static readonly PropTuning PetStaysOut = Early with { MinPetBreak = 1e9, MaxPetBreak = 1e9 };

    /// <summary>A game with its props, 60 times a second.</summary>
    private sealed class Yard
    {
        public Game Game { get; }
        public Props Props { get; }

        public Yard(CombatTuning? combat = null, PropTuning? tuning = null, int seed = 1, int level = 1, double scale = 1, DesktopMap? map = null)
        {
            Game = new Game(combat ?? NoFight, seed, level: level);
            if (map is not null) Game.Map = map;
            Props = new Props(tuning ?? PetStaysOut, scale, Game.Progress, Game.Inventory, new Random(seed));
        }

        public Prop Throwable => Props.All.First(p => p.Info.Throwable && p.Usable);
        public Prop Big => Props.All.First(p => !p.Info.Throwable && p.Usable);

        public void Step(double seconds = Tick)
        {
            Game.Pet.Step(seconds, Game.Map);
            Game.Combat.Step(seconds, Game.Pet, Game.Map.Area);
            Props.Step(seconds, Game.Pet, Game.Combat, Game.Map);
        }

        public void Run(double seconds, double tick = Tick)
        {
            for (double t = 0; t < seconds; t += tick) Step(tick);
        }

        public void RunUntil(Func<bool> done, double limit = 400)
        {
            for (double t = 0; !done(); t += Tick)
            {
                Assert.True(t < limit, "It never happened.");
                Step();
            }
        }

        /// <summary>Holds it at a place, then lets it go at this speed, as a hand would.</summary>
        public void Throw(Prop prop, double x, double y, double speedX, double speedY)
        {
            Assert.True(Props.Grab(prop));
            for (int i = -10; i <= 0; i++)
            {
                Props.CarryTo(x + speedX * i * Tick, y + speedY * i * Tick);
                Step();
            }
            Props.Release();
        }
    }

    [Fact]
    public void Seven_props_for_each_place_in_the_order_of_the_kinds()
    {
        Assert.Equal(Enum.GetValues<PropKind>(), PropInfo.All.Select(info => info.Kind));
        foreach (var place in Enum.GetValues<Place>()) Assert.Equal(7, PropInfo.All.Count(info => info.Place == place));
        Assert.Equal(10, PropInfo.All.Count(info => info.Throwable));
    }

    [Fact]
    public void One_prop_to_break_and_two_to_throw_stand_on_the_taskbar_away_from_everything()
    {
        for (int seed = 0; seed < 50; seed++)
        {
            var window = new DesktopWindow(7, new Box(1200, 700, 1700, 1000));
            var yard = new Yard(seed: seed, map: new DesktopMap(new Box(0, 0, 1920, Ground), [window], 150));
            yard.Step();
            Assert.Equal([false, true, true], yard.Props.All.Select(p => p.Info.Throwable));
            foreach (var prop in yard.Props.All)
            {
                Assert.Equal(Ground, prop.Y);
                Assert.InRange(prop.X, prop.Width / 2, 1920 - prop.Width / 2);
                Assert.True(Math.Abs(prop.X - yard.Game.Pet.X) > 150);
                Assert.False(new Box(prop.X - prop.Width / 2, Ground - prop.Height, prop.X + prop.Width / 2, Ground).Overlaps(window.Bounds));
                Assert.DoesNotContain(yard.Props.All, p => p != prop && Math.Abs(p.X - prop.X) < (p.Width + prop.Width) / 2);
            }
        }
    }

    [Fact]
    public void Without_room_they_come_later()
    {
        var full = new DesktopMap(new Box(0, 0, 1920, Ground), [new(7, new Box(0, 700, 1920, Ground))], 150);
        var yard = new Yard(map: full);
        yard.Run(20);
        Assert.Empty(yard.Props.All);
        yard.Game.Map = new DesktopMap(full.Area, [], 150);
        yard.Run(6);
        Assert.Equal(3, yard.Props.All.Count);
    }

    [Theory]
    [InlineData(1, Place.Scrapyard)]
    [InlineData(9, Place.Scrapyard)]
    [InlineData(10, Place.NeonAlley)]
    [InlineData(20, Place.Laboratory)]
    [InlineData(60, Place.Laboratory)]
    public void The_place_follows_the_level(int level, Place place)
    {
        var yard = new Yard(level: level);
        yard.Step();
        Assert.All(yard.Props.All, p => Assert.Equal(place, p.Info.Place));
    }

    [Fact]
    public void A_new_place_replaces_all_the_props()
    {
        var yard = new Yard(level: 9);
        yard.Run(1);
        yard.Game.Progress.Gain(yard.Game.Progress.XpToNext);
        yard.Run(2);
        Assert.Equal(3, yard.Props.All.Count);
        Assert.All(yard.Props.All, p => Assert.Equal(Place.NeonAlley, p.Info.Place));
        Assert.Equal(0, yard.Game.Inventory.Scrap);
    }

    [Fact]
    public void Props_change_after_20_to_30_minutes()
    {
        var yard = new Yard();
        yard.Run(1);
        var first = yard.Props.All.ToList();
        yard.Run(19 * 60, 0.25);
        Assert.Equal(first, yard.Props.All);
        yard.Run(12 * 60, 0.25);
        Assert.Equal(3, yard.Props.All.Count);
        Assert.DoesNotContain(yard.Props.All, first.Contains);
        Assert.Equal(0, yard.Game.Inventory.Scrap);
    }

    [Fact]
    public void Three_clicks_break_a_prop_which_gives_scrap_once_and_is_replaced_minutes_later()
    {
        var yard = new Yard();
        yard.Run(1);
        var prop = yard.Big;
        yard.Props.Click(prop);
        Assert.Equal(PropAction.Hit, prop.Action);
        yard.Props.Click(prop);
        Assert.Equal(0, yard.Game.Inventory.Scrap);
        yard.Props.Click(prop);
        yard.Props.Click(prop);
        Assert.Equal(PropAction.Break, prop.Action);
        Assert.InRange(prop.Scrap, 1, 3);
        Assert.Equal(prop.Scrap, yard.Game.Inventory.Scrap);
        yard.Run(5 * 60);
        Assert.Equal(2, yard.Props.All.Count);
        yard.Run(7.5 * 60);
        Assert.NotEqual(prop.Info, yard.Big.Info);
    }

    [Fact]
    public void Only_the_small_ones_can_be_grabbed_one_at_a_time()
    {
        var yard = new Yard();
        yard.Run(1);
        Assert.False(yard.Props.Grab(yard.Big));
        Assert.True(yard.Props.Grab(yard.Throwable));
        Assert.False(yard.Props.Grab(yard.Throwable));
    }

    [Fact]
    public void Put_down_gently_it_stays_whole_at_its_new_place()
    {
        var yard = new Yard();
        yard.Run(1);
        var prop = yard.Throwable;
        yard.Throw(prop, 1000, Ground - 50, 0, 0);
        yard.RunUntil(() => prop.Action == PropAction.Rest, 2);
        Assert.Equal((1000, Ground, 3), (prop.X, prop.Y, prop.Health));
    }

    [Fact]
    public void A_hand_that_stops_before_it_lets_go_does_not_throw()
    {
        var yard = new Yard();
        yard.Run(1);
        var prop = yard.Throwable;
        yard.Props.Grab(prop);
        for (int i = 0; i < 10; i++)
        {
            yard.Props.CarryTo(500 + i * 15, 900);
            yard.Step();
        }
        yard.Run(0.2);
        yard.Props.Release();
        yard.Run(0.3);
        Assert.Equal(635, prop.X, 3);
    }

    [Fact]
    public void Dropped_from_high_it_breaks_and_gives_scrap()
    {
        var yard = new Yard();
        yard.Run(1);
        var prop = yard.Throwable;
        yard.Throw(prop, 1000, 500, 0, 0);
        yard.RunUntil(() => prop.Action == PropAction.Break, 3);
        Assert.Equal(prop.Scrap, yard.Game.Inventory.Scrap);
    }

    [Fact]
    public void It_bounces_on_the_side_of_the_screen()
    {
        var yard = new Yard();
        yard.Run(1);
        var prop = yard.Throwable;
        yard.Throw(prop, 1850, 900, 800, -300);
        yard.RunUntil(() => prop.Action != PropAction.Fly, 5);
        Assert.InRange(prop.X, 1500, 1920 - prop.Width / 2 - 1);
    }

    private static (Yard Yard, Glitch Glitch) InFight()
    {
        // The pet does not strike, so that only the throw counts.
        var calm = new CombatTuning { MinCalm = 5, MaxCalm = 5, PetReach = -1e6, CannonReach = -1e6, SkillReach = -1e6, PairChance = 0, MaxPairChance = 0, MinAttackDelay = 100, MaxAttackDelay = 100, MinHealth = 77 };
        var yard = new Yard(calm);
        yard.RunUntil(() => yard.Game.Combat.Fighting && yard.Game.Combat.Glitches[0].Action == GlitchAction.Hover);
        yard.Run(2);
        return (yard, yard.Game.Combat.Glitches[0]);
    }

    [Theory]
    [InlineData(1 / 60.0)]
    [InlineData(0.25)]
    public void Thrown_at_a_glitch_it_is_worth_three_blows_and_stuns_for_three_seconds(double tick)
    {
        var (yard, glitch) = InFight();
        var prop = yard.Throwable;
        int before = glitch.Health, attack = yard.Game.Inventory.Total(yard.Game.Progress.Stats).Attack;
        yard.Throw(prop, glitch.X - 200, glitch.Y - 80, 800, -100);
        for (int i = 0; i < 60 && prop.Action == PropAction.Fly; i++) yard.Step(tick);
        Assert.Equal(PropAction.Break, prop.Action);
        Assert.Equal(before - 3 * attack, glitch.Health);
        Assert.InRange(glitch.StunnedFor, 2.7, 3);
        Assert.Equal(prop.Scrap, yard.Game.Inventory.Scrap);
        yard.RunUntil(() => prop.Y == Ground, 3); // it was broken in the air
    }

    [Fact]
    public void Thrown_above_a_glitch_it_misses()
    {
        var (yard, glitch) = InFight();
        int before = glitch.Health;
        var prop = yard.Throwable;
        yard.Throw(prop, glitch.X - 200, glitch.Y - 500, 800, -500);
        yard.RunUntil(() => prop.Action != PropAction.Fly, 5);
        Assert.Equal(before, glitch.Health);
    }

    [Fact]
    public void A_throw_can_win_the_fight()
    {
        var (yard, glitch) = InFight();
        while (glitch.Health > 10) yard.Game.Combat.Click(glitch, yard.Game.Pet);
        int wins = 0;
        yard.Game.Combat.Won += () => wins++;
        yard.Throw(yard.Throwable, glitch.X - 200, glitch.Y - 80, 800, -100);
        yard.RunUntil(() => wins == 1, 2);
        Assert.False(yard.Game.Combat.Fighting);
    }

    [Fact]
    public void Props_do_not_leave_during_a_fight()
    {
        var (yard, _) = InFight();
        var before = yard.Props.All.ToList();
        for (int i = 0; i < 9; i++) yard.Game.Progress.Gain(yard.Game.Progress.XpToNext);
        yard.Run(1);
        Assert.True(yard.Game.Combat.Fighting);
        Assert.Equal(before, yard.Props.All);
    }

    [Fact]
    public void The_pet_breaks_one_now_and_then_but_leaves_the_ones_to_throw()
    {
        foreach (var weapon in Enum.GetValues<WeaponType>())
        {
            var gear = new Inventory(ItemTuning.Nothing, new SavedGear { Worn = [new SavedItem { Slot = (int)Slot.Weapon, Look = Looks.Base, WeaponType = (int)weapon }] });
            Assert.Equal(weapon, gear.Weapon.Type);
            var game = new Game(NoFight, seed: 3, gear: gear);
            var props = new Props(Early with { MinPetBreak = 1, MaxPetBreak = 1 }, 1, game.Progress, gear, new Random(3));
            bool struck = false;
            for (double t = 0; gear.Scrap == 0; t += Tick)
            {
                Assert.True(t < 3600, "It never broke one.");
                game.Pet.Step(Tick, game.Map);
                game.Combat.Step(Tick, game.Pet, game.Map.Area);
                props.Step(Tick, game.Pet, game.Combat, game.Map);
                struck |= game.Pet.Action == PetAction.Strike;
            }
            Assert.True(struck);
            Assert.False(props.All.Single(p => p.Action == PropAction.Break).Info.Throwable);
            for (int i = 0; i < 300; i++)
            {
                game.Pet.Step(Tick, game.Map);
                props.Step(Tick, game.Pet, game.Combat, game.Map);
            }
            Assert.False(game.Pet.InFight);
        }
    }

    [Fact]
    public void Picked_up_while_it_breaks_a_prop_the_pet_gives_up()
    {
        var yard = new Yard(tuning: Early with { MinPetBreak = 1, MaxPetBreak = 1 });
        yard.RunUntil(() => yard.Game.Pet.Action == PetAction.Strike, 3600);
        yard.Game.Pet.PickUp();
        yard.Step();
        yard.Game.Pet.CarryTo(yard.Game.Pet.X, 700);
        yard.Game.Pet.Release();
        yard.RunUntil(() => yard.Game.Pet.Action is PetAction.Idle or PetAction.Walk, 10);
    }

    [Fact]
    public void Even_broken_at_once_the_props_give_only_a_little_scrap()
    {
        var yard = new Yard();
        for (int i = 0; i < 8 * 3600 * 4; i++)
        {
            yard.Step(0.25);
            foreach (var prop in yard.Props.All) yard.Props.Click(prop);
        }
        // The searches of the pet bring an estimated 400 to 500 in the same 8 hours.
        Assert.InRange(yard.Game.Inventory.Scrap, 200, 400);
    }

    [Fact]
    public void Sizes_and_speeds_follow_the_display_scale()
    {
        var yard = new Yard(scale: 1.5);
        yard.Step();
        Assert.All(yard.Props.All, p => Assert.Equal((p.Info.Width * 1.5, p.Info.Height * 1.5), (p.Width, p.Height)));
        Assert.Equal(1.5 * new PropTuning().Gravity, new PropTuning().ScaledBy(1.5).Gravity);
    }
}
