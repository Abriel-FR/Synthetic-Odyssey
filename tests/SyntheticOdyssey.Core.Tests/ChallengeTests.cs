using Game = SyntheticOdyssey.Core.Tests.CombatTests.Game;

namespace SyntheticOdyssey.Core.Tests;

public class ChallengeTests
{
    private static readonly CombatTuning NoOther = new() { MinCalm = 1e9, MaxCalm = 1e9 };

    /// <param name="skill">Part of the weak spots, or of the blows of the rival, that the owner clicks in time.</param>
    private static (double Won, double Seconds) Play(bool boss, int level, Rarity rarity, double skill)
    {
        var results = Enumerable.Range(0, 200).AsParallel().Select(seed =>
        {
            var random = new Random(seed);
            var game = new Game(NoOther, seed, level: level, gear: InventoryTests.Wearing(Looks.Base, rarity, (WeaponType)(seed % 5), (Skill)(seed / 5 % 5)));
            game.Run(5);
            var combat = game.Combat;
            Assert.True(boss ? combat.StartBoss(300, 1032) : combat.StartDuel(Outfit.Base with { WeaponType = (WeaponType)random.Next(5) }, 300, 1032));
            game.RunUntil(() => combat.Fighting);
            var enemy = combat.Glitches[0];
            bool tries = false, ready = false;
            double seconds = game.RunUntil(() =>
            {
                bool now = boss ? combat.WeakSpot is not null && combat.WeakSpotTime > 0.8 : combat.CanParry(enemy) && enemy.HitIn < 0.2;
                if (now && !ready) tries = random.NextDouble() < skill;
                ready = now;
                if (now && tries)
                {
                    tries = false;
                    if (boss) combat.HitWeakSpot(game.Pet);
                    else combat.Click(enemy, game.Pet);
                }
                return !combat.Fighting;
            });
            return (combat.ChallengeWon, seconds);
        }).ToList();
        return (results.Average(r => r.ChallengeWon ? 1 : 0), results.Average(r => r.seconds));
    }

    [Theory]
    [InlineData(true, 1, Rarity.Common)] [InlineData(true, 30, Rarity.VeryRare)] [InlineData(false, 1, Rarity.Common)] [InlineData(false, 30, Rarity.VeryRare)]
    public void The_pet_often_loses_alone_and_wins_with_good_help(bool boss, int level, Rarity rarity)
    {
        Assert.InRange(Play(boss, level, rarity, 0).Won, 0.03, 0.4);
        Assert.InRange(Play(boss, level, rarity, 0.5).Won, 0.6, 0.95);
        var (won, seconds) = Play(boss, level, rarity, 0.8);
        Assert.InRange(won, 0.85, 1);
        Assert.InRange(seconds, 11, 20);
    }

    /// <summary>An enemy that neither falls nor kills, on its place next to the pet.</summary>
    private static (Game Game, Glitch Enemy) Face(bool boss, WeaponType weapon = WeaponType.Blade, CombatTuning? tuning = null)
    {
        var game = new Game((tuning ?? NoOther) with { BossHealth = 1000, RivalHealth = 1000, MinDamage = 1, MaxDamage = 1, MaxDodgeChance = 0, ChallengeLimit = 300 }, health: 100000);
        game.Run(5);
        Assert.True(boss ? game.Combat.StartBoss(300, 1032) : game.Combat.StartDuel(Outfit.Base with { WeaponType = weapon }, 300, 1032));
        Assert.False(game.Combat.StartBoss(300, 1032));
        Assert.False(game.Combat.StartWave(3, 300, 1032));
        game.RunUntil(() => game.Combat.Fighting);
        return (game, game.Combat.Glitches[0]);
    }

    // The pet strikes too, so only what one click changes is measured.
    private static int DamageOf(Glitch enemy, Action click)
    {
        int before = enemy.Health;
        click();
        return before - enemy.Health;
    }

    [Fact]
    public void Only_the_lit_weak_spot_of_a_boss_can_be_clicked()
    {
        var (game, boss) = Face(boss: true);
        Assert.Equal(2.2, boss.Size);
        int last = -1, stuns = 0;
        for (int i = 1; i <= 12; i++)
        {
            game.RunUntil(() => game.Combat.WeakSpot is not null, 30);
            int spot = game.Combat.WeakSpot!.Value;
            Assert.InRange(spot, 0, 3);
            Assert.NotEqual(last, spot);
            last = spot;
            Assert.Equal(0, DamageOf(boss, () => game.Combat.Click(boss, game.Pet)));
            Assert.Equal(26, DamageOf(boss, () => game.Combat.HitWeakSpot(game.Pet)));
            Assert.Equal(0, DamageOf(boss, () => game.Combat.HitWeakSpot(game.Pet)));
            Assert.Equal((i, i % 3 == 0), (game.Combat.WeakSpotsHit, boss.StunnedFor > 0));
            if (boss.StunnedFor > 0) stuns++;
        }
        Assert.Equal(4, stuns);
    }

    [Fact]
    public void A_boss_attacks_between_two_weak_spots_and_never_while_one_is_lit()
    {
        var (game, boss) = Face(boss: true);
        int attacks = 0, spots = 0;
        bool attacked = false, lit = false;
        for (double end = game.Time + 120; game.Time < end;)
        {
            game.Step();
            bool attacking = boss.Action is GlitchAction.WindUp or GlitchAction.Strike, shown = game.Combat.WeakSpot is not null;
            Assert.False(attacking && shown);
            if (attacking && !attacked) attacks++;
            if (shown && !lit) spots++;
            (attacked, lit) = (attacking, shown);
        }
        Assert.InRange(spots, 20, 50);
        Assert.InRange(attacks, spots * 0.7, spots * 1.5);
    }

    [Theory]
    [InlineData(WeaponType.Blade)] [InlineData(WeaponType.Cannon)] [InlineData(WeaponType.Fists)] [InlineData(WeaponType.Axe)] [InlineData(WeaponType.Daggers)]
    public void A_click_just_before_the_blow_of_a_rival_parries_it(WeaponType weapon)
    {
        var (game, rival) = Face(boss: false, weapon);
        for (int i = 0; i < 6; i++)
        {
            game.RunUntil(() => rival.Action == GlitchAction.WindUp, 30);
            Assert.InRange(rival.HitIn!.Value, 0.8, 1.41); // time to see it come
            game.RunUntil(() => game.Combat.CanParry(rival), 3);
            Assert.InRange(rival.HitIn!.Value, 0.25, 0.3);
            Assert.InRange(rival.AttackFrame, 0, Blow.LastFrame);
            int health = game.Combat.PetHealth;
            Assert.Equal(13, DamageOf(rival, () => game.Combat.Click(rival, game.Pet)));
            Assert.Equal((GlitchAction.Hover, 0.0, 1.0), (rival.Action, game.Combat.ParriedAgo, rival.StunnedFor));
            game.Run(0.9);
            Assert.Equal(health, game.Combat.PetHealth);
        }
    }

    /// <summary>Steps the game, and checks that the rival only ever moves by walking, or while it has vanished.</summary>
    /// <returns>How far it walked, and how many times it vanished.</returns>
    private static (double Walked, int Blinks) Watch(Game game, Glitch rival, double seconds, Action? during = null)
    {
        var (total, blinks, speed) = (0.0, 0, 0.0);
        for (double end = game.Time + seconds; game.Time < end && game.Combat.Fighting;)
        {
            var (x, y, walked, facing, moving, blink) = (rival.X, rival.Y, rival.Walked, rival.Facing, rival.Moving, rival.BlinkTime);
            var (stunned, hurt) = (rival.StunnedFor > 0, rival.HitAgo < Glitch.FlinchLength - 0.04);
            during?.Invoke();
            game.Step();
            double moved = rival.X - x;
            if (blink is null && rival.BlinkTime is not null) blinks++;
            if (rival.BlinkTime is not null) Assert.Equal((GlitchAction.Hover, false, null), (rival.Action, rival.Moving, rival.HitIn));
            if (blink < 0.25 && rival.BlinkTime >= 0.25) continue; // nobody sees it
            Assert.Equal(y, rival.Y);
            total += Math.Abs(moved);
            Assert.Equal(moved * rival.Facing, rival.Walked - walked, 6);
            double now = (rival.Walked - walked) * 30;
            if (rival.Moving) Assert.InRange(now - speed, -19, 19); // no sudden start or stop
            speed = now;
            if (moved == 0) continue;
            Assert.True(rival.Moving);
            Assert.Equal((GlitchAction.Hover, facing, false, false), (rival.Action, rival.Facing, stunned, hurt));
            Assert.InRange(now, -65.01, 110.01);
        }
        return (total, blinks);
    }

    [Theory]
    [InlineData(500, 900, 0)] [InlineData(1400, 900, 0)] [InlineData(860, 900, 0)] [InlineData(100, 1800, 1)] [InlineData(60, 130, 1)] [InlineData(1870, 1850, 1)]
    public void A_rival_walks_to_the_pet_or_vanishes_then_stays_there(double from, double petX, int blinks)
    {
        for (int seed = 0; seed < 15; seed++)
        {
            var game = new Game(NoOther with { RivalHealth = 1000, MinDamage = 1, MaxDamage = 1, ChallengeLimit = 60 }, seed, x: petX, health: 100000);
            Assert.True(game.Combat.StartDuel(Outfit.Base with { WeaponType = (WeaponType)(seed % 5) }, from, 1032));
            game.RunUntil(() => game.Combat.Fighting);
            var rival = game.Combat.Glitches[0];
            var (walked, vanished) = Watch(game, rival, 12);
            Assert.Equal((blinks, blinks == 0), (vanished, walked > 0));
            Assert.InRange(Math.Abs(rival.X - game.Pet.X), 160, 244);
            Assert.InRange(rival.X, 40, 1880);
            int health = game.Combat.PetHealth;
            Assert.Equal((0, 0), Watch(game, rival, 20)); // attacks, blows and dodges do not move anyone
            Assert.True(game.Combat.PetHealth < health);
        }
    }

    [Fact]
    public void A_rival_waits_while_the_pet_is_carried_and_lets_it_move_a_little()
    {
        var (game, rival) = Face(boss: false);
        Watch(game, rival, 10);
        var pet = game.Pet;
        int side = Math.Sign(rival.X - pet.X);
        Carry(rival.X - side * 175);
        Assert.Equal((0, 0), Watch(game, rival, 5));

        Carry(rival.X - side * 400);
        var (walked, blinks) = Watch(game, rival, 10);
        Assert.InRange(walked, 170, 185);
        Assert.Equal(0, blinks);

        pet.PickUp();
        Assert.Equal((0, 0), Watch(game, rival, 2, () => pet.CarryTo(pet.X > 960 ? 200 : 1700, 700)));
        pet.Release();
        Assert.Equal((0, 1), Watch(game, rival, 10));
        Assert.Equal(220, Math.Abs(rival.X - pet.X), 6);

        void Carry(double x)
        {
            pet.PickUp();
            pet.CarryTo(x, 1032);
            pet.Release();
        }
    }

    [Fact]
    public void The_pet_comes_down_from_a_window_to_go_on_with_its_duel()
    {
        var (game, rival) = Face(boss: false);
        game.Map = new DesktopMap(new Box(0, 0, 1920, 1032), [new DesktopWindow(1, new Box(1200, 500, 1700, 700))], new PetTuning().Height);
        Watch(game, rival, 10);
        game.Pet.PickUp();
        game.Pet.CarryTo(1450, 480);
        game.Pet.Release();
        game.RunUntil(() => game.Pet.SupportWindow == 1, 3);
        Watch(game, rival, 10);
        Assert.Equal((0, 1032.0), ((int)game.Pet.SupportWindow, game.Pet.Y));
        Assert.InRange(Math.Abs(rival.X - game.Pet.X), 160, 244);
    }

    [Fact]
    public void Nothing_touches_a_rival_that_has_vanished()
    {
        var (game, rival) = Face(boss: false);
        game.Pet.PickUp();
        game.Pet.CarryTo(1500, 1032);
        game.Pet.Release();
        game.RunUntil(() => rival.BlinkTime is not null, 5);
        int health = rival.Health;
        while (rival.BlinkTime is not null)
        {
            game.Combat.Click(rival, game.Pet);
            game.Combat.Throw(rival, game.Pet, 3, 1);
            game.Step();
        }
        Assert.Equal((health, 0.0), (rival.Health, rival.StunnedFor));
    }

    [Fact]
    public void A_click_that_is_too_early_wastes_the_parry()
    {
        var (game, rival) = Face(boss: false);
        Assert.Equal(0, DamageOf(rival, () => game.Combat.Click(rival, game.Pet)));
        game.RunUntil(() => rival.Action == GlitchAction.WindUp, 30);
        int health = game.Combat.PetHealth;
        game.Combat.Click(rival, game.Pet);
        Assert.True(rival.ParryMissed);
        Assert.Null(rival.HitIn);
        // Clicking as fast as possible never works.
        game.RunUntil(() =>
        {
            Assert.Equal(0, DamageOf(rival, () => game.Combat.Click(rival, game.Pet)));
            return game.Combat.PetHealth < health;
        }, 3);
        game.RunUntil(() => rival.Action == GlitchAction.WindUp, 30);
        Assert.False(rival.ParryMissed);
    }
}
