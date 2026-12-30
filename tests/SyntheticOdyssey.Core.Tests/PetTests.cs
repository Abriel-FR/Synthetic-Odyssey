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
