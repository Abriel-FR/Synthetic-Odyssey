using Game = SyntheticOdyssey.Core.Tests.CombatTests.Game;

namespace SyntheticOdyssey.Core.Tests;

public class WaveTests
{
    private static readonly CombatTuning NoOther = new() { MinCalm = 1e9, MaxCalm = 1e9 };

    /// <summary>Part of the waves won when the owner clicks this many times a second.</summary>
    private static double PartWon(int level, Rarity rarity, double clicksPerSecond)
    {
        const int waves = 300;
        int won = 0;
        for (int seed = 0; seed < waves; seed++)
        {
            var game = new Game(NoOther, seed, level: level, gear: InventoryTests.Wearing(Looks.Base, rarity, (WeaponType)(seed % 5), (Skill)(seed / 5 % 5)));
            game.Run(5);
            Assert.True(game.Combat.StartWave(3, 300, 1032));
            double clickIn = 1;
            game.RunUntil(() =>
            {
                if (clicksPerSecond > 0 && (clickIn -= 1 / 60.0) <= 0)
                {
                    clickIn = 1 / clicksPerSecond;
                    if (game.Combat.Glitches.FirstOrDefault(g => g.Active && g.Action != GlitchAction.Appear) is { } glitch) game.Combat.Click(glitch, game.Pet);
                }
                return game.Combat.WaveLeft == 0;
            }, 90);
            if (game.Combat.WaveWon) won++;
        }
        return won / (double)waves;
    }

    [Theory]
    [InlineData(1, Rarity.Common)] [InlineData(10, Rarity.Common)] [InlineData(30, Rarity.VeryRare)]
    public void The_pet_often_loses_a_wave_alone_and_wins_it_with_one_click_a_second(int level, Rarity rarity)
    {
        Assert.InRange(PartWon(level, rarity, 0), 0.2, 0.65);
        Assert.InRange(PartWon(level, rarity, 1), 0.85, 0.98);
    }

    [Fact]
    public void A_wave_is_three_short_fights_in_a_row_without_recovery()
    {
        var game = new Game(NoOther with { MinDamage = 3, MaxDamage = 3 }, health: 1000);
        int wins = 0;
        game.Combat.Won += () => wins++;
        game.Run(5);
        Assert.True(game.Combat.StartWave(3, 300, 1032));
        Assert.False(game.Combat.StartWave(3, 300, 1032));
        for (int fight = 0; fight < 3; fight++)
        {
            game.RunUntil(() => game.Combat.Fighting, 15);
            Assert.Equal((3 - fight, 2), (game.Combat.WaveLeft, game.Combat.Glitches.Count(g => g.Active)));
            Assert.All(game.Combat.Glitches.Where(g => g.Active), g => Assert.InRange(g.X, 250, 350));
            int health = game.Combat.PetHealth;
            if (fight == 0) Assert.Equal(1000, health);
            else Assert.True(health < 1000);
            Assert.InRange(game.RunUntil(() => !game.Combat.Fighting), 1, 15.1);
        }
        Assert.Equal((0, true, 3), (game.Combat.WaveLeft, game.Combat.WaveWon, wins));
        game.Run(120);
        Assert.False(game.Combat.Fighting);
    }

    [Fact]
    public void A_lost_wave_stops_at_once_and_costs_nothing()
    {
        var game = new Game(NoOther with { MinDamage = 500, MaxDamage = 500 });
        game.Run(5);
        game.Combat.StartWave(3, 300, 1032);
        game.RunUntil(() => !game.Pet.Powered, 60);
        Assert.Equal((0, false), (game.Combat.WaveLeft, game.Combat.WaveWon));
        game.RunUntil(() => game.Pet.Powered, 200);
        game.Run(60);
        Assert.False(game.Combat.Fighting);
    }

    [Fact]
    public void Glitches_that_are_not_beaten_in_time_end_the_wave()
    {
        var game = new Game(NoOther with { MinPairHealth = 5000, MaxPairHealth = 5000 }, health: 100000);
        game.Run(5);
        game.Combat.StartWave(3, 300, 1032);
        game.RunUntil(() => game.Combat.WaveLeft == 0, 60);
        Assert.False(game.Combat.WaveWon);
    }

    [Fact]
    public void Held_no_other_fight_begins()
    {
        var game = new Game(new CombatTuning { MinCalm = 5, MaxCalm = 5 });
        game.Combat.Held = true;
        game.Run(60);
        Assert.False(game.Combat.Fighting);
        game.Combat.Held = false;
        game.RunUntil(() => game.Combat.Fighting, 30);
    }
}
