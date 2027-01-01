namespace SyntheticOdyssey.Core;

/// <summary>Numbers of the fights: seconds, health points, and pixels at 100 % display scale.</summary>
public sealed record CombatTuning
{
    /// <summary>Quiet time between the end of a fight, or of a reboot, and the next fight.</summary>
    public double MinCalm { get; init; } = 40;
    public double MaxCalm { get; init; } = 60;

    /// <summary>The glitches give up after this time: a fight is never long.</summary>
    public double TimeLimit { get; init; } = 15;

    /// <summary>Damage of one click of the owner, compared with one blow of the pet.</summary>
    public double ClickPower { get; init; } = 0.6;

    /// <summary>Credits dropped by a glitch that came alone, and by each one of a pair. A boss and a rival leave theirs in the reward.</summary>
    public int MinCredits { get; init; } = 1;
    public int MaxCredits { get; init; } = 3;
    public int PairCredits { get; init; } = 1;

    /// <summary>
    /// After a defeat the next glitches are weaker, and each fight won brings a part of their strength back. Defeats in a row
    /// add up to MaxRelief. Waves, bosses and duels do not change.
    /// </summary>
    public double ReliefPerDefeat { get; init; } = 0.12;
    public double MaxRelief { get; init; } = 0.36;
    public double ReliefLostPerWin { get; init; } = 0.03;

    // Unique weapons.
    /// <summary>Afterimage: a ghost blade follows each hit, this long after and with this part of its damage. It does not stun.</summary>
    public double GhostDelay { get; init; } = 0.2;
    public double GhostPower { get; init; } = 0.25;
    /// <summary>Supernova: what each hit in a row on the same enemy adds, and the most it can add.</summary>
    public double HeatPerHit { get; init; } = 0.05;
    public double MaxHeat { get; init; } = 0.5;
    /// <summary>Thunderclap: one punch out of this many stuns the enemies around.</summary>
    public int ThunderEvery { get; init; } = 6;
    public double ThunderStun { get; init; } = 0.6;
    /// <summary>Last Word: part of its health under which it finishes an enemy off, and the same for a boss or a rival.</summary>
    public double FinishBelow { get; init; } = 0.18;
    public double FinishBigBelow { get; init; } = 0.08;
    /// <summary>Twin Leeches: part of the health of the pet that each cut repairs.</summary>
    public double LeechPart { get; init; } = 0.008;

    /// <summary>Rest after a blow of the pet at level 1. Each point of speed makes it strike a little more often.</summary>
    public double MinStrikeRest { get; init; } = 0.3;
    public double MaxStrikeRest { get; init; } = 0.5;
    public double StrikesPerSpeed { get; init; } = 0.005;
    /// <summary>How much farther than the place of a glitch the pet can hit it.</summary>
    public double PetReach { get; init; } = 24;
    /// <summary>The same for the cannon, which fires while the glitches still come.</summary>
    public double CannonReach { get; init; } = 120;
    /// <summary>How far from the pet its skills hit.</summary>
    public double SkillReach { get; init; } = 320;

    /// <summary>Chance that a blow is a charged one, when the enemy can take more than a quick one.</summary>
    public double ChargedChance { get; init; } = 0.25;
    /// <summary>Blows before each special attack. They count from one fight to the next.</summary>
    public int BlowsPerSpecial { get; init; } = 4;
    /// <summary>Chance to dodge an attack that comes while it does nothing else, and what each point of speed adds.</summary>
    public double DodgeChance { get; init; } = 0.35;
    public double DodgePerSpeed { get; init; } = 0.002;
    public double MaxDodgeChance { get; init; } = 0.6;

    /// <summary>Health under which it uses Barrier and Nano Repair.</summary>
    public double BarrierBelow { get; init; } = 0.6;
    public double RepairBelow { get; init; } = 0.6;
    /// <summary>
    /// Between fights, the delay of a skill passes this many times slower. Otherwise every skill would be ready
    /// for every fight, and the better delays of the rare modules would change nothing.
    /// </summary>
    public double CalmRecharge { get; init; } = 0.35;

    /// <summary>This much defense halves the damage the pet takes, twice as much leaves a third of it, and so on.</summary>
    public double HalvingDefense { get; init; } = 50;

    /// <summary>
    /// How much the equipment of the pet strengthens the glitches: 0 for not at all, and a total of 1 would make it useless.
    /// Most of it is damage, because fights must not get longer.
    /// </summary>
    public double HealthPerGear { get; init; } = 0.3;
    public double DamagePerGear { get; init; } = 0.65;

    /// <summary>Part of the extra damage of a rare attack skill that goes to the health of the glitches when it is ready. Below 1, it stays an advantage.</summary>
    public double HealthPerSkill { get; init; } = 0.85;

    /// <summary>Glitches come in pairs more often as the pet grows.</summary>
    public double PairChance { get; init; } = 0.3;
    public double PairChancePerLevel { get; init; } = 0.003;
    public double MaxPairChance { get; init; } = 0.4;

    // Health and damage of the glitches at level 1. They grow with the level like the stats of the pet, so that
    // glitches hit harder and harder but fights stay as short.
    public int MinHealth { get; init; } = 44;
    public int MaxHealth { get; init; } = 77;

    /// <summary>Glitches that come in pairs are weaker.</summary>
    public int MinPairHealth { get; init; } = 23;
    public int MaxPairHealth { get; init; } = 44;

    /// <summary>Health and damage of the glitches of a wave, compared with those of any other pair. The pet fights all of them in a row.</summary>
    public double WaveHealth { get; init; } = 0.77;
    public double WaveDamage { get; init; } = 0.78;

    // A boss: the pet needs its owner, who clicks its weak spots. They light up one at a time, each at another place.
    public double BossSize { get; init; } = 2.2;
    public double BossHealth { get; init; } = 4.3;
    public double BossDamage { get; init; } = 0.5;
    /// <summary>How much farther than a normal glitch of its kind it fights, for each time its size is added to it.</summary>
    public double BossStandoff { get; init; } = 0.6;
    public int WeakSpots { get; init; } = 4;
    public double WeakSpotLength { get; init; } = 1.8;
    public double WeakSpotRest { get; init; } = 0.7;
    /// <summary>Damage of a click on a weak spot, compared with one blow of the pet. Every few of them also stun it.</summary>
    public double WeakSpotPower { get; init; } = 2.6;
    public int WeakSpotsPerStun { get; init; } = 3;
    public double WeakSpotStun { get; init; } = 1.5;
    public int BossXp { get; init; } = 20;

    // A duel: the rival takes its time before each blow, so that the owner can parry it with a click.
    public double RivalHealth { get; init; } = 2.4;
    public double RivalDamage { get; init; } = 1.1;
    public double RivalStandoff { get; init; } = 220;
    /// <summary>It stays where it is as long as it is not nearer to the pet than its place by more than this. Farther, the limit is <see cref="PetReach"/>: neither could hit.</summary>
    public double RivalComfort { get; init; } = 60;
    /// <summary>It stops this near to its place.</summary>
    public double RivalStop { get; init; } = 5;
    public double RivalSpeed { get; init; } = 110;
    public double RivalBackSpeed { get; init; } = 65;
    /// <summary>Time it takes to reach its speed.</summary>
    public double RivalStart { get; init; } = 0.2;
    /// <summary>Farther than this from its place, it vanishes and comes back there.</summary>
    public double RivalFar { get; init; } = 400;
    /// <summary>With less room than this between the pet and the edge of the screen, it goes to the other side.</summary>
    public double RivalRoom { get; init; } = 150;
    public double RivalHalfWidth { get; init; } = 45;
    /// <summary>One pixel at 100 % display scale.</summary>
    internal double Pixel { get; init; } = 1;
    /// <summary>A click this long before the hit parries it. Earlier, it is wasted.</summary>
    public double ParryLength { get; init; } = 0.3;
    public double ParryPower { get; init; } = 1.3;
    public double ParryStun { get; init; } = 1;
    public int RivalXp { get; init; } = 15;

    /// <summary>Boss and rival leave after this time.</summary>
    public double ChallengeLimit { get; init; } = 30;

    public int MinDamage { get; init; } = 9;
    public int MaxDamage { get; init; } = 19;
    public double PairDamage { get; init; } = 0.6;
    public double MinAttackDelay { get; init; } = 0.52;
    public double MaxAttackDelay { get; init; } = 1.72;

    /// <summary>How much more often glitches attack with each level of the pet.</summary>
    public double AttacksPerLevel { get; init; } = 0.002;

    public double SpawnDistance { get; init; } = 350;
    public double GlitchSpeed { get; init; } = 210;

    /// <summary>
    /// Distance from the pet at which each kind of glitch fights, in the order of the kinds: its attack then reaches the pet,
    /// and the blade of the pet reaches it. Then the room between two glitches on the same side.
    /// </summary>
    public IReadOnlyList<double> Standoffs { get; init; } = [149, 169, 165, 141, 206, 165];
    public double PairGap { get; init; } = 90;

    /// <summary>Time the pet stays switched off after a defeat, and how much of it one click saves.</summary>
    public double MinReboot { get; init; } = 120;
    public double MaxReboot { get; init; } = 180;
    public double RebootHelp { get; init; } = 15;

    public CombatTuning ScaledBy(double scale) => this with
    {
        PetReach = PetReach * scale,
        CannonReach = CannonReach * scale,
        SkillReach = SkillReach * scale,
        SpawnDistance = SpawnDistance * scale,
        GlitchSpeed = GlitchSpeed * scale,
        Standoffs = [.. Standoffs.Select(distance => distance * scale)],
        PairGap = PairGap * scale,
        RivalStandoff = RivalStandoff * scale,
        RivalComfort = RivalComfort * scale,
        RivalStop = RivalStop * scale,
        RivalSpeed = RivalSpeed * scale,
        RivalBackSpeed = RivalBackSpeed * scale,
        RivalFar = RivalFar * scale,
        RivalRoom = RivalRoom * scale,
        RivalHalfWidth = RivalHalfWidth * scale,
        Pixel = Pixel * scale,
    };
}
