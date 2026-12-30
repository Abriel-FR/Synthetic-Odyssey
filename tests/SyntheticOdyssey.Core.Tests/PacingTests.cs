namespace SyntheticOdyssey.Core.Tests;

/// <summary>Plays for weeks, so it has its own class: classes run at the same time.</summary>
public class PacingTests
{
    [Fact]
    public void Level_30_takes_three_to_four_weeks_of_eight_hours_a_day()
    {
        var game = new CombatTests.Game(new CombatTuning());
        int days = 0;
        for (; game.Progress.Level < 30; days++)
        {
            Assert.True(days < 40);
            game.Run(8 * 3600);
            game.Progress.ComeBack(TimeSpan.FromHours(16));
        }
        Assert.InRange(days, 21, 28);
    }
}
