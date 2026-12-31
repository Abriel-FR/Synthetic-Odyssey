namespace SyntheticOdyssey.Core;

/// <summary>
/// One attack of a glitch. Every kind has a plain one, and one of its own that makes it dangerous in its own way.
/// Both play the pictures of the attack animation of that kind.
/// </summary>
public sealed class GlitchAttack
{
    private const double FrameRate = 24;
    /// <summary>The attack animations have 26 pictures, and this one hits.</summary>
    private const int HitFrame = 13, LastFrame = 26;
    /// <summary>From the moment the pet sees the attack coming to the hit.</summary>
    private const double Lead = 0.19;

    private readonly Timeline _timeline;
    private readonly int _lastFrame = LastFrame;

    private GlitchAttack(double power, params Timeline.Part[] parts)
    {
        Power = power;
        _timeline = new Timeline([HitFrame], parts);
        WindUp = Hits[0] - Lead;
    }

    /// <summary>The quick blow of a weapon, made by a rival: it holds its weapon up for a while, so that the owner can parry.</summary>
    /// <param name="lead">Seconds from its start to its first hit.</param>
    private GlitchAttack(Weapon weapon, double lead)
    {
        _timeline = weapon.Quick.Telegraphed(weapon.HoldFrame, lead - weapon.Quick.Hits[0]);
        _lastFrame = Blow.LastFrame + 1;
        Power = 1.0 / Hits.Count;
        WindUp = Hits[0] - Lead;
    }

    /// <summary>Damage of each hit, compared with the plain attack.</summary>
    public double Power { get; }

    /// <summary>When it hits, in seconds from the start of the wind up.</summary>
    public IReadOnlyList<double> Hits => _timeline.Hits;
    public double Length => _timeline.Length;

    /// <summary>Seconds of preparation. The pet can dodge at the end of it, and a stun before cancels everything.</summary>
    public double WindUp { get; }

    /// <summary>How much easier than a plain attack it is to dodge.</summary>
    public double DodgeEase { get; private init; } = 1;

    /// <summary>All its hits miss when the first one does.</summary>
    public bool Linked { get; private init; }

    /// <summary>Seconds during which a hit leaves the pet unable to begin anything.</summary>
    public double Pin { get; private init; }

    /// <summary>Part of its full health that each hit gives back to the glitch.</summary>
    public double Drain { get; private init; }

    /// <summary>The picture of the attack animation to show this long after the start of the wind up.</summary>
    public int FrameAt(double seconds) => Math.Clamp((int)(_timeline.FrameAt(seconds) + 1e-6), 0, _lastFrame - 1);

    public static readonly GlitchAttack Plain = new(1, Play(0, LastFrame));

    private static readonly GlitchAttack[] Own =
    [
        // Drone: charges its eye for long, then burns the pet with a beam that does not stop at once.
        new(0.55, Play(0, 10), Hold(10, 0.6), Play(10, 16), Play(12, 16), Play(12, LastFrame)) { Linked = true },
        // Jellyfish: stays plugged into the pet, and each shock repairs it.
        new(0.28, Play(0, 18), Play(12, 18), Play(12, 18), Play(12, LastFrame)) { Linked = true, Drain = 0.04 },
        // Spider: plants its legs and pins the pet to the ground.
        new(1.2, Play(0, 10), Hold(10, 0.25), Play(10, 18), Hold(18, 0.4), Play(18, LastFrame)) { Pin = 1 },
        // Hound: three bites in a row. A dodge does not last long enough for the third one.
        new(0.48, Play(0, 16), Play(10, 16), Play(10, LastFrame)),
        // Brute: rises slowly, then slams the ground. Easy to see coming, terrible when it lands.
        new(1.7, Play(0, 10), Hold(10, 0.7), Play(10, LastFrame)) { DodgeEase = 1.5, Pin = 0.5 },
        // Stalker: a false start, to make the pet dodge too early.
        new(1.35, Play(0, 10), Play(10, 6), Hold(6, 0.2), Play(6, LastFrame)) { DodgeEase = 0.4 },
    ];

    /// <summary>For each weapon, the same blow after a short, a medium or a long preparation: its rhythm cannot be guessed.</summary>
    private static readonly GlitchAttack[][] Rivals = [.. Weapon.All.Select(weapon => (GlitchAttack[])[new(weapon, 0.85), new(weapon, 1.1), new(weapon, 1.4)])];

    internal static GlitchAttack OfRival(WeaponType weapon, Random random) => Rivals[(int)weapon][random.Next(3)];

    /// <summary>The attack that only this kind has.</summary>
    public static GlitchAttack Of(GlitchKind kind) => Own[(int)kind];

    private static Timeline.Part Play(int from, int to) => Timeline.Play(from, to, FrameRate);
    private static Timeline.Part Hold(int frame, double seconds) => Timeline.Hold(frame, seconds);
}
