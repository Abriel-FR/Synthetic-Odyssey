using static SyntheticOdyssey.Core.Tests.CombatTests;

namespace SyntheticOdyssey.Core.Tests;

/// <summary>The four attacks and the five skills, one at a time.</summary>
public class AttackTests
{
    private static readonly CombatTuning Plain = new()
    {
        MinCalm = 1, MaxCalm = 1, TimeLimit = 60, PairChance = 0, PairChancePerLevel = 0, MinHealth = 500, MaxHealth = 500,
        ChargedChance = 0, DodgeChance = 0, DodgePerSpeed = 0, BlowsPerSpecial = int.MaxValue,
    };
    /// <summary>Glitches that hit for nearly nothing.</summary>
    private static readonly CombatTuning Harmless = Plain with { MinDamage = 0, MaxDamage = 0 };

    private static Game Start(CombatTuning tuning, WeaponType weapon = WeaponType.Blade, Skill skill = Skill.Barrier, Rarity rarity = Rarity.Common, int? health = 1000)
    {
        var game = new Game(tuning, health: health, gear: InventoryTests.Wearing(Looks.Base, rarity, weapon, skill));
        game.RunUntil(() => game.Combat.Fighting);
        return game;
    }

    private static int AttackOf(Game game) => game.Inventory.Total(game.Progress.Stats).Attack;

    [Fact]
    public void Blows_last_as_long_as_their_pictures()
    {
        foreach (var weapon in Weapon.All)
        {
            foreach (var blow in new[] { weapon.Quick, weapon.Charged, weapon.Counter, weapon.Special })
            {
                Assert.NotEmpty(blow.Hits);
                Assert.Equal(blow.Hits.Order(), blow.Hits);
                Assert.InRange(blow.Hits[^1], 0, blow.Length);
                Assert.InRange(blow.FrameAt(blow.Length / 2), 0, Blow.LastFrame);
                // Every hit falls on a picture where the weapon strikes.
                Assert.All(blow.Hits, hit => Assert.Contains((int)Math.Round(blow.FrameAt(hit + 1e-9)), weapon.Quick.Hits.Select(h => (int)Math.Round(h * Blow.FrameRate))));
            }
            Assert.True(weapon.Counter.Hits[0] < weapon.Quick.Hits[0] && weapon.Quick.Hits[0] < weapon.Charged.Hits[0]);
        }
        Assert.Equal([2, 6, 4, 1, 9], Weapon.All.Select(weapon => weapon.Special.Hits.Count));
    }

    [Theory]
    [InlineData(WeaponType.Blade)] [InlineData(WeaponType.Cannon)] [InlineData(WeaponType.Fists)] [InlineData(WeaponType.Axe)] [InlineData(WeaponType.Daggers)]
    public void Special_attack_comes_after_four_blows(WeaponType type)
    {
        var game = Start(Harmless with { BlowsPerSpecial = 4 }, type, Skill.NanoRepair);
        var kinds = new List<BlowKind>();
        for (int i = 0; i < 10; i++)
        {
            game.RunUntil(() => game.Pet.Action == PetAction.Strike);
            kinds.Add(game.Pet.Blow.Kind);
            int before = game.Combat.Glitches[0].Health;
            var blow = game.Pet.Blow;
            game.RunUntil(() => game.Pet.Action != PetAction.Strike);
            Assert.Equal(blow.Hits.Count * (int)Math.Round(AttackOf(game) * blow.Power, MidpointRounding.AwayFromZero), before - game.Combat.Glitches[0].Health);
            if (blow.Stun > 0) Assert.True(game.Combat.Glitches[0].StunnedFor > 0);
        }
        Assert.Equal([4, 9], kinds.Select((kind, i) => (kind, i)).Where(k => k.kind == BlowKind.Special).Select(k => k.i));
    }

    [Theory]
    [InlineData(WeaponType.Blade, 2)] [InlineData(WeaponType.Axe, 2)] [InlineData(WeaponType.Daggers, 1)]
    public void Some_special_attacks_hit_both_sides(WeaponType type, int enemies)
    {
        var game = Start(Harmless with { PairChance = 1, MaxPairChance = 1, MinPairHealth = 500, MaxPairHealth = 500, BlowsPerSpecial = 0 }, type, Skill.NanoRepair);
        game.RunUntil(() => game.Combat.Glitches.All(glitch => glitch is { Moving: false, Action: GlitchAction.WindUp or GlitchAction.Strike }));
        var before = game.Combat.Glitches.Select(glitch => glitch.Health).ToList();
        game.RunUntil(() => game.Pet.Action != PetAction.Strike);
        game.RunUntil(() => game.Pet.Action == PetAction.Strike);
        before = [.. game.Combat.Glitches.Select(glitch => glitch.Health)];
        game.RunUntil(() => game.Pet.Action != PetAction.Strike);
        Assert.Equal(enemies, game.Combat.Glitches.Where((glitch, i) => glitch.Health < before[i]).Count());
    }

    [Fact]
    public void A_dodge_avoids_the_attack_and_is_followed_by_a_counter()
    {
        var game = Start(Plain with { DodgeChance = 1, MaxDodgeChance = 1 });
        for (int i = 0; i < 5; i++)
        {
            game.RunUntil(() => game.Pet.Action == PetAction.Dodge);
            int health = game.Combat.PetHealth;
            game.RunUntil(() => game.Pet.Action != PetAction.Dodge);
            Assert.Equal(health, game.Combat.PetHealth);
            game.RunUntil(() => game.Pet.Action == PetAction.Strike, limit: 0.2);
            Assert.Equal(BlowKind.Counter, game.Pet.Blow.Kind);
        }
    }

    [Fact]
    public void Charged_blows_hit_harder()
    {
        var game = Start(Harmless with { ChargedChance = 1 }, skill: Skill.NanoRepair);
        var glitch = Assert.Single(game.Combat.Glitches);
        int before = glitch.Health;
        game.RunUntil(() => glitch.Health < before);
        Assert.Equal(BlowKind.Charged, game.Pet.Blow.Kind);
        Assert.Equal((int)Math.Round(AttackOf(game) * 1.8, MidpointRounding.AwayFromZero), before - glitch.Health);
    }

    [Fact]
    public void The_cannon_hits_before_the_enemy_arrives()
    {
        Assert.True(FirstHit(WeaponType.Cannon) && !FirstHit(WeaponType.Blade));

        static bool FirstHit(WeaponType type)
        {
            var game = Start(Harmless, type, Skill.NanoRepair);
            var glitch = Assert.Single(game.Combat.Glitches);
            game.RunUntil(() => glitch.Health < glitch.MaxHealth || glitch is { Moving: false, Action: GlitchAction.Hover, ActionTime: > 0.1 });
            return glitch.Health < glitch.MaxHealth;
        }
    }

    [Theory]
    [InlineData(Skill.Shockwave, 1, 1.2)] [InlineData(Skill.RailBeam, 4, 2.2)] [InlineData(Skill.MissileSwarm, 3, 1.8)]
    public void Attack_skills_do_the_damage_they_announce(Skill skill, int hits, double power)
    {
        // It never strikes, so that only the skill does damage.
        var game = Start(Harmless with { MinStrikeRest = 1e9, MaxStrikeRest = 1e9, TimeLimit = 200, CannonReach = 0 }, skill: skill);
        var glitch = Assert.Single(game.Combat.Glitches);
        game.RunUntil(() => game.Combat.LastSkill is not null);
        double used = game.Time;
        Assert.Equal((PetAction.Skill, skill), (game.Pet.Action, game.Combat.LastSkill!.Skill));
        int before = glitch.Health;
        game.Run(2.5);
        double damage = before - glitch.Health, attack = AttackOf(game);
        double strike = game.Pet.Blow.Hits.Count > 0 && game.Pet.ActionTime < 2.5 ? attack : 0;
        Assert.InRange(damage, attack * power - hits, attack * power + hits + strike);

        var first = game.Combat.LastSkill;
        game.RunUntil(() => game.Combat.LastSkill != first);
        Assert.InRange(game.Time - used, SkillInfo.Of(skill).Delays[0], SkillInfo.Of(skill).Delays[0] + 3);
    }

    [Fact]
    public void Barrier_takes_the_hits_then_breaks()
    {
        var game = Start(Plain, skill: Skill.Barrier, health: 100);
        game.RunUntil(() => game.Combat.Shield > 0);
        Assert.InRange(game.Combat.PetHealth / (double)game.Combat.PetMaxHealth, 0.2, 0.6);
        int health = game.Combat.PetHealth;
        game.RunUntil(() => game.Combat.ShieldHitAgo == 0);
        if (game.Combat.Shield > 0) Assert.Equal(health, game.Combat.PetHealth);
        game.RunUntil(() => game.Combat.Shield == 0, limit: 6.1);
        Assert.InRange(game.Combat.ShieldGoneAgo, 0, 0.05);
    }

    [Fact]
    public void Nano_repair_gives_health_back()
    {
        var game = Start(Plain with { MinAttackDelay = 5, MaxAttackDelay = 5 }, skill: Skill.NanoRepair, rarity: Rarity.Legendary, health: 40);
        game.RunUntil(() => game.Combat.LastSkill is not null);
        int before = game.Combat.PetHealth, max = game.Combat.PetMaxHealth;
        Assert.True(before < max * 0.5);
        int best = before;
        game.RunUntil(() => (best = Math.Max(best, game.Combat.PetHealth)) > 0 && game.Combat.LastSkill!.Time > 2.6);
        Assert.InRange(best - before, 0.40 * max, 0.46 * max + 1);
    }

    [Fact]
    public void A_skill_is_lost_when_the_pet_is_picked_up_too_early()
    {
        var game = Start(Harmless, skill: Skill.Shockwave);
        game.RunUntil(() => game.Pet.Action == PetAction.Skill);
        int before = game.Combat.Glitches[0].Health;
        game.Pet.PickUp();
        game.Run(1);
        Assert.True(game.Combat.LastSkill!.Interrupted);
        Assert.Equal(before, game.Combat.Glitches[0].Health);
    }

    [Fact]
    public void Slow_frames_lose_no_hit()
    {
        var game = Start(Harmless, WeaponType.Daggers, Skill.NanoRepair);
        var glitch = Assert.Single(game.Combat.Glitches);
        game.RunUntil(() => game.Pet.Action == PetAction.Strike);
        int before = glitch.Health;
        var map = game.Map;
        for (int i = 0; i < 4 && game.Pet.Action == PetAction.Strike; i++)
        {
            game.Pet.Step(0.25, map);
            game.Combat.Step(0.25, game.Pet, new Box(0, 0, 1920, 1032));
        }
        Assert.Equal(3 * (int)Math.Round(AttackOf(game) * 0.25, MidpointRounding.AwayFromZero), before - glitch.Health);
    }
}
