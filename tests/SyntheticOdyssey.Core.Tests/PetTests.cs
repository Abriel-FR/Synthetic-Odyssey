namespace SyntheticOdyssey.Core.Tests;

public class PetTests
{
    private static readonly Box Area = new(0, 0, 1920, 1032);
    private static readonly PetTuning Tuning = new();
    private const double Tick = 1 / 30.0;

    private static DesktopMap Map(params DesktopWindow[] frontToBack) => new(Area, frontToBack, Tuning.Height);
    private static DesktopWindow Win(int id, double left, double top, double right, double bottom) => new(id, new Box(left, top, right, bottom));
    private static Pet NewPet(double x, double y, PetTuning? tuning = null, int seed = 1) => new(tuning ?? Tuning, new Random(seed), x, y);

    private static void Run(Pet pet, DesktopMap map, double seconds, Action? check = null)
    {
        for (double t = 0; t < seconds; t += Tick) { pet.Step(Tick, map); check?.Invoke(); }
    }

    private static Box BodyOf(Pet pet) => new(pet.X - Tuning.HalfWidth, pet.Y - Tuning.Height, pet.X + Tuning.HalfWidth, pet.Y);

    [Fact]
    public void Lands_on_the_taskbar_and_stays_on_it()
    {
        var pet = NewPet(500, 100);
        var map = Map();
        Run(pet, map, 3);
        Run(pet, map, 120, () =>
        {
            Assert.Equal(Area.Bottom, pet.Y);
            Assert.InRange(pet.X, Tuning.HalfWidth, Area.Right - Tuning.HalfWidth);
        });
    }

    [Fact]
    public void Lands_on_top_of_a_window()
    {
        var pet = NewPet(500, 200);
        Run(pet, Map(Win(1, 300, 600, 900, 900)), 1.5);
        Assert.Equal(600, pet.Y);
        Assert.Equal(1, pet.SupportWindow);
    }

    [Theory]
    [InlineData(1)] [InlineData(2)] [InlineData(3)] [InlineData(4)] [InlineData(5)]
    public void Never_enters_a_window(int seed)
    {
        var map = Map(Win(1, 300, 850, 600, 1032), Win(2, 550, 650, 900, 1032), Win(3, 1100, 500, 1500, 900), Win(4, 1200, 400, 1700, 700));
        var pet = NewPet(100, 1000, Tuning with { MaxRest = 2.1 }, seed);
        Run(pet, map, 600, () => Assert.DoesNotContain(map.Solids, s => s.Bounds.Overlaps(BodyOf(pet), 0.5)));
    }

    [Fact]
    public void Does_not_enter_a_window_when_it_stops_for_a_fight()
    {
        var map = Map(Win(1, 700, 850, 1100, 1032));
        for (int start = 480; start < 620; start += 4)
        {
            var pet = NewPet(start, 1032, Tuning with { MinRest = 0, MaxRest = 0.05, MinWalk = 1000, MaxWalk = 1001 });
            Run(pet, map, 30, () =>
            {
                if (pet.X > 700 - Tuning.LeapDistance - 6 && pet.Action == PetAction.Walk || pet.Action == PetAction.Guard) pet.Guard(1);
                Assert.DoesNotContain(map.Solids, s => s.Bounds.Overlaps(BodyOf(pet), 0.5));
            });
        }
    }

    [Fact]
    public void Jumps_onto_a_low_window_but_turns_back_at_a_high_one()
    {
        var walker = Tuning with { MinWalk = 1000, MaxWalk = 1001, EdgeHopChance = 0 };
        var low = NewPet(500, 1032, walker);
        var high = NewPet(500, 1032, walker);
        bool reachedTop = false;
        Run(low, Map(Win(1, 700, 850, 1100, 1032)), 120, () => reachedTop |= low.SupportWindow == 1);
        Assert.True(reachedTop);
        Run(high, Map(Win(1, 700, 400, 1100, 1032)), 120, () => Assert.Equal(1032, high.Y));
        Assert.True(high.X < 700);
    }

    [Theory]
    [InlineData(1, 500)] [InlineData(-1, 1300)]
    public void Climbs_by_the_edge_of_a_higher_window(int side, double x)
    {
        var walker = Tuning with { MinRest = 0, MaxRest = 0.1, MinWalk = 1000, MaxWalk = 1001, EdgeHopChance = 0 };
        var map = Map(Win(1, 700, 780, 1100, 1032));
        for (int seed = 1; seed <= 20; seed++)
        {
            var pet = NewPet(x, 1032, walker, seed);
            bool reached = false, climbed = false;
            for (double t = 0; t < 120 && !climbed; t += Tick)
            {
                pet.Step(Tick, map);
                reached |= pet.ReachesForEdge;
                climbed = pet.Action == PetAction.Climb;
            }
            Assert.True(reached && climbed);
            Assert.Equal((780, 1, side), (pet.Y, (int)pet.SupportWindow, pet.Facing));
            Run(pet, map, Pet.ClimbLength + 0.1);
            Assert.InRange(pet.X, 700, 1100);
            Assert.Equal(780, pet.Y);
            Assert.NotEqual(PetAction.Climb, pet.Action);
        }
    }

    [Fact]
    public void Falls_back_when_the_window_it_reaches_for_closes()
    {
        var pet = NewPet(500, 1032, Tuning with { MinWalk = 1000, MaxWalk = 1001 });
        var map = Map(Win(1, 700, 780, 1100, 1032));
        for (int i = 0; i < 6000 && !pet.ReachesForEdge; i++) pet.Step(Tick, map);
        Assert.True(pet.ReachesForEdge);
        Run(pet, Map(), 5);
        Assert.Equal((1032, 0), (pet.Y, (int)pet.SupportWindow));
    }

    [Fact]
    public void Steps_where_the_pictures_follow_each_other()
    {
        var pet = NewPet(500, 1032, Tuning with { MinRest = 0.1, MaxRest = 0.5, MinWalk = 1, MaxWalk = 5 });
        var map = Map();
        Run(pet, map, 2);
        int turns = 0;
        for (int i = 0; i < 100000; i++)
        {
            var (before, facing, x) = (pet.Action, pet.Facing, pet.X);
            pet.Step(Tick, map);
            Assert.InRange(Math.Abs(pet.X - x), 0, 13);
            if (before == PetAction.Walk && pet.Action == PetAction.Idle) Assert.InRange(pet.Stride, 0, 0.05);
            if (before == PetAction.Walk && pet.Action == PetAction.Turn)
            {
                turns++;
                Assert.False(pet.Pivoting);
                Assert.InRange(pet.Stride, facing > 0 ? 0 : 0.5, facing > 0 ? 0.05 : 0.55);
            }
            if (before != PetAction.Turn) Assert.Equal(facing, pet.Facing);
        }
        Assert.True(turns > 3);
    }

    [Fact]
    public void Falls_without_harm_when_the_window_closes()
    {
        var pet = NewPet(500, 300);
        Run(pet, Map(Win(1, 300, 400, 900, 700)), 1);
        Assert.Equal(1, pet.SupportWindow);

        bool tumbled = false;
        Run(pet, Map(), 4, () => tumbled |= pet.Tumbling);
        Assert.True(tumbled);
        Assert.Equal(Area.Bottom, pet.Y);
        Assert.Contains(pet.Action, new[] { PetAction.Idle, PetAction.Walk });
    }

    [Fact]
    public void Holds_on_to_a_slow_window()
    {
        var pet = NewPet(500, 500);
        Run(pet, Map(Win(1, 300, 500, 900, 700)), 0.3);
        double offset = pet.X - 300;
        for (int i = 1; i <= 30; i++)
            pet.Step(Tick, Map(Win(1, 300 + i * 5, 500 - i * 2, 900 + i * 5, 700 - i * 2)));

        Assert.Equal(PetAction.HoldOn, pet.Action);
        Assert.Equal(440, pet.Y);
        Assert.Equal(offset, pet.X - 450, 3);

        Run(pet, Map(Win(1, 450, 440, 1050, 640)), 0.6);
        Assert.NotEqual(PetAction.HoldOn, pet.Action);
    }

    [Fact]
    public void Falls_off_a_fast_window()
    {
        var pet = NewPet(500, 500);
        Run(pet, Map(Win(1, 300, 500, 900, 700)), 0.3);
        for (int i = 1; i <= 8; i++)
            pet.Step(Tick, Map(Win(1, 300 + i * 80, 500, 900 + i * 80, 700)));
        Assert.Equal(PetAction.Fall, pet.Action);
        Assert.Equal(0, pet.SupportWindow);
    }

    [Fact]
    public void Walks_in_front_of_a_full_height_window()
    {
        var map = Map(Win(1, 0, 0, 1920, 1032), Win(2, 300, 600, 900, 900));
        Assert.Empty(map.Solids);
    }

    [Fact]
    public void Hidden_part_of_a_window_is_not_solid()
    {
        var map = Map(Win(1, 500, 300, 900, 800), Win(2, 300, 500, 700, 700));
        var behind = Assert.Single(map.Solids, s => s.WindowId == 2);
        Assert.Equal(new Box(300, 500, 500, 700), behind.Bounds);
    }

    [Fact]
    public void Walks_out_when_a_window_opens_over_it()
    {
        var pet = NewPet(800, 1032);
        Run(pet, Map(), 1);
        var map = Map(Win(1, 600, 500, 1300, 1032));
        Run(pet, map, 30, () => Assert.Equal(1032, pet.Y));
        Assert.DoesNotContain(map.Solids, s => s.Bounds.Overlaps(BodyOf(pet), 0.5));
    }

    [Fact]
    public void Can_be_carried_and_dropped()
    {
        var pet = NewPet(800, 1032);
        var map = Map(Win(1, 200, 500, 600, 700));
        Run(pet, map, 1);
        pet.PickUp();
        pet.CarryTo(400, 450);
        Run(pet, map, 1);
        Assert.Equal((400, 450), (pet.X, pet.Y));
        pet.Release();
        Run(pet, map, 0.5);
        Assert.Equal(500, pet.Y);
    }
}
