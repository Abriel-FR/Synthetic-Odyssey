namespace SyntheticOdyssey.Core.Tests;

public class CombatTests
{
    private static readonly Box Area = new(0, 0, 1920, 1032);
    private static readonly DesktopMap Taskbar = new(Area, [], new PetTuning().Height);
    private static readonly CombatTuning Quick = new() { MinCalm = 1, MaxCalm = 1 };
    private const double Tick = 1 / 30.0;

    private sealed class Game
    {
        public Pet Pet { get; }
        public Combat Combat { get; }
        public DesktopMap Map { get; set; } = Taskbar;
        public double Time { get; private set; }

        public Game(CombatTuning? tuning = null, int seed = 1, double x = 900, double y = 1032)
        {
            var random = new Random(seed);
            Pet = new Pet(new PetTuning(), random, x, y);
            Combat = new Combat(tuning ?? Quick, random);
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
    public void Glitches_come_every_one_to_three_minutes()
    {
        var game = new Game(new CombatTuning());
        for (int i = 0; i < 30; i++)
        {
            double wait = game.RunUntil(() => game.Combat.Fighting);
            if (i > 0) Assert.InRange(wait, 59, 200); // it may be in the air when the time comes
            game.RunUntil(() => !game.Combat.Fighting);
            if (!game.Pet.Powered) game.RunUntil(() => game.Pet.Powered);
        }
    }

    [Fact]
    public void Fights_are_short_and_mostly_won_without_help()
    {
        int won = 0;
        const int fights = 1000;
        for (int seed = 0; seed < fights; seed++)
        {
            var game = new Game(seed: seed);
            game.RunUntil(() => game.Combat.Fighting);
            Assert.InRange(game.Combat.Glitches.Count, 1, 2);
            double length = game.RunUntil(() => !game.Combat.Fighting);
            Assert.InRange(length, 3, 15.1);
            if (game.Pet.Action == PetAction.Celebrate)
            {
                won++;
                Assert.True(length >= 4.9, $"Won in {length:0.0} s");
            }
        }
        Assert.InRange(won, fights * 0.8, fights * 0.93);
    }

    [Fact]
    public void A_click_is_worth_one_blow()
    {
        var game = new Game(Quick with { PairChance = 0, MinHealth = 30, MaxHealth = 30 });
        game.RunUntil(() => game.Combat.Fighting);
        var glitch = Assert.Single(game.Combat.Glitches);

        game.Combat.Click(glitch, game.Pet);
        Assert.Equal(20, glitch.Health);
        Assert.Equal(0, glitch.HitAgo);
        game.RunUntil(() => glitch.Health < 20);
        Assert.Equal(PetAction.Strike, game.Pet.Action);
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
        var game = new Game(Quick with { PetHealth = 1 });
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
        var game = new Game(Quick with { PetHealth = 1 });
        game.RunUntil(() => !game.Pet.Powered);
        for (int i = 0; i < 12; i++) game.Combat.HelpReboot();
        Assert.True(game.RunUntil(() => game.Pet.Powered) < 1);
    }

    [Fact]
    public void Stays_off_when_carried_and_dropped()
    {
        var game = new Game(Quick with { PetHealth = 1 });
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
        var window = new DesktopMap(Area, [new DesktopWindow(1, new Box(600, 500, 1300, 700))], 88);
        var game = new Game(Quick with { PairChance = 0, PetHealth = 1000, TimeLimit = 60 }, y: 400) { Map = window };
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
        var game = new Game(Quick with { PairChance = 1, PetHealth = 1000 }, x: x);
        game.RunUntil(() => game.Combat.Fighting);
        game.RunUntil(() =>
        {
            Assert.All(game.Combat.Glitches, g => Assert.InRange(g.X, Area.Left, Area.Right));
            return !game.Combat.Fighting;
        });
        Assert.Equal(PetAction.Celebrate, game.Pet.Action);
    }
}
