namespace SyntheticOdyssey.Core.Tests;

public class PetMoodTests
{
    private const double Tick = 1 / 30.0;
    private static readonly PetTuning Tuning = new();
    private static readonly Box Area = new(0, 0, 1920, 1032);

    private readonly PetMood _mood = new(new Random(1));

    private HashSet<Emote> Run(Pet pet, double seconds, Func<int, DesktopMap> map)
    {
        var seen = new HashSet<Emote>();
        for (int i = 0; i * Tick < seconds; i++)
        {
            pet.Step(Tick, map(i));
            _mood.Step(Tick, pet);
            seen.Add(_mood.Emote);
        }
        return seen;
    }

    private static DesktopMap Map(params DesktopWindow[] windows) => new(Area, windows, Tuning.Height);

    [Fact]
    public void A_long_fall_surprises_then_dazes()
    {
        var seen = Run(new Pet(Tuning, new Random(1), 500, 100), 2, _ => Map());
        Assert.Contains(Emote.Alert, seen);
        Assert.Contains(Emote.Dizzy, seen);
    }

    [Fact]
    public void Sweats_only_while_holding_on()
    {
        var pet = new Pet(Tuning, new Random(1), 500, 500);
        DesktopMap Moving(int i) => Map(new DesktopWindow(1, new Box(300 + i * 5, 500, 900 + i * 5, 700)));
        Run(pet, 0.5, _ => Moving(0));
        Assert.Contains(Emote.Sweat, Run(pet, 1, Moving));
        Run(pet, 1, _ => Moving(30));
        Assert.NotEqual(Emote.Sweat, _mood.Emote);
    }

    [Fact]
    public void Shows_small_emotes_now_and_then_but_stays_quiet_most_of_the_time()
    {
        var pet = new Pet(Tuning, new Random(1), 500, 1032);
        int shown = 0, total = 0;
        var seen = new HashSet<Emote>();
        Run(pet, 5, _ => Map());
        for (; total < 30 * 1800; total++)
        {
            Run(pet, Tick / 2, _ => Map());
            seen.Add(_mood.Emote);
            if (_mood.Emote != Emote.None) shown++;
        }
        Assert.Superset(new HashSet<Emote> { Emote.Music, Emote.Question, Emote.Sleep, Emote.Heart }, seen);
        Assert.InRange(shown / (double)total, 0.01, 0.1);
    }
}
