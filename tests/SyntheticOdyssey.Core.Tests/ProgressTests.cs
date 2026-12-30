namespace SyntheticOdyssey.Core.Tests;

public class ProgressTests
{
    private static readonly ProgressTuning Tuning = new();
    private static Progress At(int level, int xp = 0) => new(Tuning, new SavedProgress { Level = level, Xp = xp });

    [Fact]
    public void Every_level_raises_the_five_stats()
    {
        for (int level = 1; level < 100; level++)
        {
            PetStats now = Tuning.StatsAt(level), next = Tuning.StatsAt(level + 1);
            Assert.True(next.Health > now.Health && next.Attack > now.Attack && next.Defense > now.Defense && next.Speed > now.Speed && next.Luck > now.Luck);
            Assert.True(Tuning.XpToNext(level + 1) > Tuning.XpToNext(level));
        }
    }

    [Fact]
    public void Keeps_the_experience_left_after_a_level()
    {
        var progress = At(1, xp: 45);
        progress.Gain(10);
        Assert.Equal((2, 5), (progress.Level, progress.Xp));
        progress.Gain(progress.XpToNext + Tuning.XpToNext(3) + 7);
        Assert.Equal(new SavedProgress { Level = 4, Xp = 2 + 10 }, progress.Saved);
    }

    [Theory]
    [InlineData(1, 60)] [InlineData(8, 480)] [InlineData(100, 480)]
    public void Earns_a_little_while_away_up_to_a_limit(double hours, int xp)
    {
        var progress = At(20);
        var report = progress.ComeBack(TimeSpan.FromHours(hours))!;
        Assert.Equal((xp, xp, 20, 20), (report.Xp, progress.Xp, report.LevelBefore, report.LevelAfter));
        Assert.Equal((hours, Math.Min(hours, 8)), (report.Away.TotalHours, report.Counted.TotalHours));
    }

    [Theory]
    [InlineData(5)] [InlineData(-600)]
    public void Earns_nothing_for_a_short_break_or_a_clock_set_back(double minutes)
    {
        var progress = At(3, xp: 1);
        Assert.Null(progress.ComeBack(TimeSpan.FromMinutes(minutes)));
        Assert.Equal((3, 1), (progress.Level, progress.Xp));
    }
}
