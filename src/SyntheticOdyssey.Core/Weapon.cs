namespace SyntheticOdyssey.Core;

/// <summary>The numbers are in the save: never change them.</summary>
public enum WeaponType { Blade = 0, Cannon = 1, Fists = 2, Axe = 3, Daggers = 4 }

public enum BlowKind { Quick, Charged, Counter, Special }

/// <summary>
/// One attack of a weapon. It plays the pictures of that weapon's attack in its own order: a charged blow holds one of them,
/// a special attack repeats some of them. So every attack only needs one animation for each weapon.
/// </summary>
public sealed class Blow
{
    /// <summary>The attack animations have 31 pictures. After picture 24 the pet is free again, and the others play while it guards.</summary>
    public const double FrameRate = 30;
    public const int LastFrame = 24;

    private readonly IReadOnlyList<int> _hitFrames;
    private readonly Timeline _timeline;

    internal Blow(BlowKind kind, double power, IReadOnlyList<int> hitFrames, Timeline.Part[] parts, double stun = 0, bool hitsAll = false) =>
        (Kind, Power, Stun, HitsAll, _hitFrames, _timeline) = (kind, power, stun, hitsAll, hitFrames, new Timeline(hitFrames, parts));

    public BlowKind Kind { get; }

    /// <summary>Damage of each hit, compared with the attack of the pet.</summary>
    public double Power { get; }

    /// <summary>When it hits, in seconds from its start at normal speed.</summary>
    public IReadOnlyList<double> Hits => _timeline.Hits;
    public double Length => _timeline.Length;

    /// <summary>Seconds during which the last hit leaves an enemy unable to do anything.</summary>
    public double Stun { get; }

    /// <summary>Hits every enemy around the pet, instead of one.</summary>
    public bool HitsAll { get; }

    /// <summary>The picture to show this long after its start, at normal speed.</summary>
    public double FrameAt(double seconds) => _timeline.FrameAt(seconds);

    /// <summary>The whole animation, held at one picture for a while.</summary>
    internal Timeline Telegraphed(int frame, double seconds) =>
        new(_hitFrames, [Timeline.Play(0, frame, FrameRate), Timeline.Hold(frame, seconds), Timeline.Play(frame, LastFrame, FrameRate)]);
}

/// <summary>How a type of weapon fights. Over time they are all worth about the same.</summary>
public sealed class Weapon
{
    private const double ChargeTime = 0.55, ChargedPower = 1.8, CounterPower = 1.3;

    private Weapon(WeaponType type, string name, string specialName, string specialText, double rate, double power, int[] hits, int hold, Blow special)
    {
        (Type, Name, SpecialName, SpecialText, Rate, Special, HoldFrame) = (type, name, specialName, specialText, rate, special, hold);
        Quick = new Blow(BlowKind.Quick, power, hits, [Play(0, Blow.LastFrame)]);
        Charged = new Blow(BlowKind.Charged, power * ChargedPower, hits, [Play(0, hold), Hold(hold, ChargeTime), Play(hold, Blow.LastFrame)]);
        Counter = new Blow(BlowKind.Counter, power * CounterPower, hits, [Play(hold, Blow.LastFrame)]);
    }

    public WeaponType Type { get; }

    /// <summary>As in the name of the items.</summary>
    public string Name { get; }
    public string SpecialName { get; }
    public string SpecialText { get; }

    /// <summary>Speed of its blows and of the rests between them.</summary>
    public double Rate { get; }

    /// <summary>The picture where it is up, ready to hit.</summary>
    internal int HoldFrame { get; }

    public Blow Quick { get; }
    public Blow Charged { get; }

    /// <summary>Follows a dodge, without the start of the move.</summary>
    public Blow Counter { get; }
    public Blow Special { get; }

    // The hits are where the approved animations show them: the cannon and the fists hit twice, the daggers three times.
    private static readonly int[] BladeHits = [11], CannonHits = [13, 21], FistHits = [7, 15], AxeHits = [13], DaggerHits = [6, 10, 16];

    /// <summary>In the order of the types.</summary>
    public static readonly IReadOnlyList<Weapon> All =
    [
        new(WeaponType.Blade, "Blade", "Cyclone", "Two wide cuts that hit every enemy around", rate: 1, power: 1, BladeHits, hold: 7,
            new Blow(BlowKind.Special, 0.9, BladeHits, [Play(0, 16), Play(5, Blow.LastFrame)], hitsAll: true)),
        new(WeaponType.Cannon, "Cannon", "Barrage", "Six shots in a row, from far away", rate: 1, power: 0.5, CannonHits, hold: 10,
            new Blow(BlowKind.Special, 0.4, CannonHits, [Play(0, 22), Play(10, 22), Play(10, Blow.LastFrame)])),
        new(WeaponType.Fists, "Fists", "Knockout", "Four punches, and the last one stuns", rate: 1.1, power: 0.45, FistHits, hold: 5,
            new Blow(BlowKind.Special, 0.45, FistHits, [Play(0, 18), Play(4, Blow.LastFrame)], stun: 1.2)),
        new(WeaponType.Axe, "Axe", "Quake", "Splits the ground: hits and stuns every enemy around", rate: 0.75, power: 1.35, AxeHits, hold: 10,
            new Blow(BlowKind.Special, 1.8, AxeHits, [Play(0, 10), Hold(10, 0.3), Play(10, Blow.LastFrame)], stun: 1.2, hitsAll: true)),
        new(WeaponType.Daggers, "Daggers", "Flurry", "Nine cuts too fast to follow", rate: 1.4, power: 0.25, DaggerHits, hold: 3,
            new Blow(BlowKind.Special, 0.22, DaggerHits, [Play(0, 18), Play(4, 18), Play(4, Blow.LastFrame)])),
    ];

    public static Weapon Of(WeaponType type) => All[(int)type];

    private static Timeline.Part Play(int from, int to) => Timeline.Play(from, to, Blow.FrameRate);
    private static Timeline.Part Hold(int frame, double seconds) => Timeline.Hold(frame, seconds);
}
