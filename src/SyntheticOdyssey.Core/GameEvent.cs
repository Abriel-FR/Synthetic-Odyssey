namespace SyntheticOdyssey.Core;

/// <summary>What can happen now and then. The owner helps, or ignores it and loses nothing.</summary>
public enum EventKind
{
    /// <summary>A cache floats too high for the pet: the owner places windows like stairs.</summary>
    Stairs,
    /// <summary>A click on a rift lets several weak glitches out, more than the pet can beat alone.</summary>
    Wave,
    /// <summary>A chest that opens when it is clicked in rhythm.</summary>
    Chest,
    /// <summary>A glitch that carries a stolen bag. It drops it when it is clicked enough.</summary>
    Thief,
    /// <summary>A click on a big rift lets a giant glitch out. The owner clicks its weak spots.</summary>
    Boss,
    /// <summary>A rival pet waits for a duel. The owner parries its blows with a click at the right time.</summary>
    Duel,
    /// <summary>A smuggler in a long coat that buys and sells. A click opens its shop.</summary>
    Merchant,
}

/// <summary>Waiting is until the owner begins. Won and Leave are the two ends, and only the first one gives the reward.</summary>
public enum EventPhase { Appear, Waiting, Running, Won, Leave }

/// <summary>An event, and the thing that stands for it on the screen. X is its center and Y its lowest point.</summary>
public abstract class GameEvent
{
    // For pictures played at 24 a second.
    public const double AppearLength = 14 / 24.0, WonLength = 48 / 24.0, LeaveLength = 14 / 24.0;

    /// <summary>How long this one takes to come and to go away.</summary>
    public virtual double AppearTime => AppearLength;
    public virtual double LeaveTime => LeaveLength;

    /// <summary>Size of each one at 100 % display scale, in the order of the kinds.</summary>
    private static readonly (double Width, double Height)[] Sizes = [(70, 70), (110, 150), (90, 75), (90, 105), (130, 170), (90, 150), (110, 140)];

    private protected GameEvent(EventKind kind, double x, double y, double stay) => (Kind, X, Y, StayFor) = (kind, x, y, stay);

    public EventKind Kind { get; }
    public double X { get; private protected set; }
    public double Y { get; private protected set; }
    public EventPhase Phase { get; private set; } = EventPhase.Appear;

    /// <summary>Seconds since the current phase began.</summary>
    public double PhaseTime { get; private protected set; }

    /// <summary>What it gave, once it is won. The pet already has it. A chest that jams gives a little too.</summary>
    public Find? Find { get; private protected set; }

    public static (double Width, double Height) SizeOf(EventKind kind) => Sizes[(int)kind];

    /// <summary>It is won or going away: nothing more can be done with it.</summary>
    public bool Over => Phase is EventPhase.Won or EventPhase.Leave;

    /// <summary>The owner needs both hands: no new fight begins meanwhile.</summary>
    internal virtual bool Busy => false;

    internal bool Gone => Phase == EventPhase.Won && PhaseTime > WonLength || Phase == EventPhase.Leave && PhaseTime > LeaveTime;
    private protected double StayFor { get; private set; }

    /// <summary>It has waited long enough.</summary>
    private protected virtual bool Expired => StayFor <= 0;

    internal void Step(double seconds, Pet pet, Combat combat, DesktopMap map)
    {
        PhaseTime += seconds;
        StayFor -= seconds;
        if (Phase == EventPhase.Appear && PhaseTime > AppearTime) Begin(EventPhase.Waiting);
        if (Phase == EventPhase.Waiting && Expired) Begin(EventPhase.Leave);
        Update(seconds, pet, combat, map);
        if (Over) Leave(pet);
    }

    internal virtual void Click(Pet pet) { }

    /// <summary>What it does, in every phase.</summary>
    private protected abstract void Update(double seconds, Pet pet, Combat combat, DesktopMap map);

    /// <summary>Leaves the pet as it was before the event.</summary>
    private protected virtual void Leave(Pet pet) { }

    private protected void Win(Find find)
    {
        Find = find;
        Begin(EventPhase.Won);
    }

    private protected void Begin(EventPhase phase)
    {
        Phase = phase;
        PhaseTime = 0;
    }
}

/// <summary>The pet climbs to the cache by itself as soon as the windows make a way up.</summary>
public sealed class StairsEvent : GameEvent
{
    private readonly EventTuning _tuning;
    private readonly Loot _loot;
    private readonly double _center;
    private bool _wasCarried;

    /// <param name="center">From its lowest point to its center, which is what the pet must touch.</param>
    internal StairsEvent(EventTuning tuning, Loot loot, double x, double y, double center, double stay) : base(EventKind.Stairs, x, y, stay) =>
        (_tuning, _loot, _center) = (tuning, loot, center);

    /// <summary>The windows make a way up, and the pet follows it.</summary>
    public bool OnItsWay { get; private set; }

    private protected override bool Expired => base.Expired && (!OnItsWay || StayFor <= -_tuning.CachePatience);

    private protected override void Update(double seconds, Pet pet, Combat combat, DesktopMap map)
    {
        if (Phase != EventPhase.Waiting) return;
        // It must climb: a pet that was dropped up there has to start again from the taskbar.
        if (pet.Action == PetAction.Carried) _wasCarried = true;
        else if (pet.SupportWindow == 0 && pet.Y >= map.Ground) _wasCarried = false;

        var place = (X, Y - _center);
        if (pet.Goal != place) pet.Goal = place;
        OnItsWay = pet.HasRoute && !_wasCarried;
        if (!_wasCarried && pet.Powered && pet.Touches(place)) Win(_loot.Give(_tuning.Reward));
    }

    private protected override void Leave(Pet pet)
    {
        pet.Goal = null;
        OnItsWay = false;
        if (Phase == EventPhase.Won && PhaseTime == 0) pet.Celebrate();
    }
}

/// <summary>Runs from the click to the end of the last fight.</summary>
public sealed class WaveEvent : GameEvent
{
    private readonly EventTuning _tuning;
    private readonly Loot _loot;
    private bool _started;

    internal WaveEvent(EventTuning tuning, Loot loot, double x, double y, double stay) : base(EventKind.Wave, x, y, stay) => (_tuning, _loot) = (tuning, loot);

    public int Fights => _tuning.WaveFights;

    /// <summary>Fights already won.</summary>
    public int FightsWon { get; private set; }

    /// <summary>Does nothing while the pet is switched off.</summary>
    internal override void Click(Pet pet)
    {
        if (Phase == EventPhase.Waiting && pet.Powered) Begin(EventPhase.Running);
    }

    private protected override void Update(double seconds, Pet pet, Combat combat, DesktopMap map)
    {
        Y = map.Ground;
        if (Phase != EventPhase.Running) return;
        if (!_started)
        {
            _started = combat.StartWave(Fights, X, Y); // after the fight that is going on
            return;
        }
        if (combat.WaveLeft > 0) FightsWon = Fights - combat.WaveLeft;
        else if (combat.WaveWon)
        {
            FightsWon = Fights;
            Win(_loot.Give(_tuning.Reward));
        }
        else Begin(EventPhase.Leave);
    }
}

/// <summary>The first click starts the beats. Each mistake leaves less inside, and too many jam its lock.</summary>
public sealed class ChestEvent : GameEvent
{
    /// <summary>How long the jammed lock shows before the chest goes away.</summary>
    public const double JamLength = 1;
    /// <summary>The click that starts it may be a double one. No ring is on its way yet.</summary>
    private const double DoubleClick = 0.5;
    private const double OpenDelay = 0.4;

    private readonly EventTuning _tuning;
    private readonly Loot _loot;
    private readonly double[] _beats;
    private readonly List<bool> _results = [];
    private bool _tried, _ignored; // the next beat already has a wrong click, the last one had none at all

    internal ChestEvent(EventTuning tuning, Loot loot, Random random, double x, double y, double stay) : base(EventKind.Chest, x, y, stay)
    {
        (_tuning, _loot) = (tuning, loot);
        double[] gaps = [.. tuning.BeatGaps];
        random.Shuffle(gaps);
        _beats = new double[gaps.Length + 1];
        _beats[0] = tuning.FirstBeat;
        for (int i = 0; i < gaps.Length; i++) _beats[i + 1] = _beats[i] + gaps[i];
    }

    /// <summary>When to click, on the clock of <see cref="GameEvent.PhaseTime"/> while it runs.</summary>
    public IReadOnlyList<double> Beats => _beats;

    /// <summary>Whether each beat that is over was clicked in time.</summary>
    public IReadOnlyList<bool> Results => _results;
    public int Hits => _results.Count(hit => hit);

    /// <summary>Every click beside the rhythm and every beat without a click. A click just before or after its beat is one mistake, not two.</summary>
    public int Mistakes { get; private set; }

    /// <summary>With this many mistakes the lock jams: the chest stays closed, and only a little scrap falls out.</summary>
    public int MaxMistakes => _tuning.ChestShares.Count;
    public bool Jammed => Mistakes >= MaxMistakes;

    /// <summary>Seconds since the last mistake.</summary>
    public double MistakeAgo { get; private set; } = double.PositiveInfinity;

    /// <summary>Seconds since the lock jammed. The chest goes away after <see cref="JamLength"/>.</summary>
    public double JammedFor { get; private set; }

    internal override bool Busy => Phase == EventPhase.Running;

    internal override void Click(Pet pet)
    {
        if (Phase == EventPhase.Waiting) Begin(EventPhase.Running);
        if (Phase != EventPhase.Running || Jammed || PhaseTime < DoubleClick) return;

        int next = _results.Count;
        double toNext = next < _beats.Length ? _beats[next] - PhaseTime : double.MaxValue;
        if (Math.Abs(toNext) <= _tuning.BeatTolerance)
        {
            End(true);
            return;
        }
        bool nearNext = next == 0 || toNext < PhaseTime - _beats[next - 1];
        if (!nearNext && _ignored)
        {
            _ignored = false; // the late click of the beat that was just counted as missed
            return;
        }
        _tried |= nearNext;
        Fail();
    }

    private protected override void Update(double seconds, Pet pet, Combat combat, DesktopMap map)
    {
        Y = map.Ground;
        MistakeAgo += seconds;
        if (Phase != EventPhase.Running) return;
        while (!Jammed && _results.Count < _beats.Length && PhaseTime > _beats[_results.Count] + _tuning.BeatTolerance) End(false);
        if (Jammed)
        {
            JammedFor += seconds;
            if (JammedFor > JamLength) Begin(EventPhase.Leave);
        }
        else if (PhaseTime > _beats[^1] + _tuning.BeatTolerance + OpenDelay) Win(_loot.Give(_tuning.ChestReward, _tuning.ChestShares[Mistakes]));
    }

    private void End(bool hit)
    {
        _results.Add(hit);
        _ignored = !hit && !_tried;
        _tried = false;
        if (_ignored) Fail();
    }

    private void Fail()
    {
        Mistakes++;
        MistakeAgo = 0;
        if (Jammed) Find = _loot.Give(_tuning.JamReward);
    }
}

/// <summary>Strolls on the taskbar, then runs from the first click until it is caught or gets away.</summary>
public sealed class ThiefEvent : GameEvent
{
    private readonly EventTuning _tuning;
    private readonly Loot _loot;
    private readonly Inventory _inventory;
    private readonly Random _random;
    private readonly double _halfWidth;
    private double _moveFor;

    internal ThiefEvent(EventTuning tuning, Loot loot, Inventory inventory, Random random, double x, double y, double halfWidth, double stay) : base(EventKind.Thief, x, y, stay) =>
        (_tuning, _loot, _inventory, _random, _halfWidth, Health) = (tuning, loot, inventory, random, halfWidth, tuning.ThiefHealth);

    /// <summary>Clicks left before it drops its bag.</summary>
    public int Health { get; private set; }
    public int Facing { get; private set; } = 1;
    public bool Moving { get; private set; }

    /// <summary>Seconds since the last click that touched it. Each one makes it drop a piece of scrap, which the pet already has.</summary>
    public double HitAgo { get; private set; } = double.PositiveInfinity;

    /// <summary>Seconds since the pet last tackled it with its dash, which counts as a click.</summary>
    public double TackledAgo { get; private set; } = double.PositiveInfinity;

    /// <summary>It runs away from a click, too fast to be clicked again.</summary>
    public bool Dashing => HitAgo < _tuning.DashLength;

    internal override bool Busy => Phase == EventPhase.Running;

    internal override void Click(Pet pet)
    {
        if (Phase is not (EventPhase.Waiting or EventPhase.Running) || Dashing) return;
        if (Phase == EventPhase.Waiting) Begin(EventPhase.Running);
        TakeHit();
    }

    private protected override void Leave(Pet pet) => pet.Chase = null;

    private void TakeHit()
    {
        HitAgo = 0;
        Health--;
        _inventory.Receive(1, 0);
        if (Health == 0) Win(_loot.Give(_tuning.Reward));
        else
        {
            if (_random.Next(2) == 0) Facing = -Facing;
            _moveFor = Between(0.5, 1.4);
            Moving = true;
        }
    }

    private protected override void Update(double seconds, Pet pet, Combat combat, DesktopMap map)
    {
        HitAgo += seconds;
        TackledAgo += seconds;
        Y = map.Ground;
        if (Phase == EventPhase.Running && !Dashing && pet.Tackles(X, _halfWidth))
        {
            TackledAgo = 0;
            TakeHit();
        }
        if (Phase == EventPhase.Running && PhaseTime > _tuning.ChaseLength) Begin(EventPhase.Leave);
        if (Phase is not (EventPhase.Waiting or EventPhase.Running))
        {
            Moving = false;
            return;
        }

        bool runs = Phase == EventPhase.Running;
        if ((_moveFor -= seconds) <= 0)
        {
            Moving = runs || !Moving;
            _moveFor = runs ? Between(0.5, 1.4) : Between(2, 6);
            if (_random.Next(2) == 0) Facing = -Facing;
        }
        if (Moving) X += Facing * (Dashing ? _tuning.DashSpeed : runs ? _tuning.RunSpeed : _tuning.StrollSpeed) * seconds;
        double left = map.Area.Left + _halfWidth, right = map.Area.Right - _halfWidth;
        if (X <= left) (X, Facing) = (left, 1);
        else if (X >= right) (X, Facing) = (right, -1);
        if (runs) pet.Chase = X;
    }

    private double Between(double min, double max) => min + _random.NextDouble() * (max - min);
}

/// <summary>An event that is one long fight, against an enemy that waits for the owner's click on the taskbar.</summary>
public abstract class ChallengeEvent : GameEvent
{
    private readonly Loot _loot;
    private readonly Reward _reward;
    private bool _asked;

    private protected ChallengeEvent(EventKind kind, Loot loot, Reward reward, double x, double y, double stay) : base(kind, x, y, stay) => (_loot, _reward) = (loot, reward);

    /// <summary>The enemy is out and fights: it is one of the glitches of the fight, and nothing is left here.</summary>
    public bool InFight { get; private set; }

    /// <summary>Does nothing while the pet is switched off.</summary>
    internal override void Click(Pet pet)
    {
        if (Phase == EventPhase.Waiting && pet.Powered) Begin(EventPhase.Running);
    }

    private protected abstract bool Challenge(Combat combat);

    private protected override void Update(double seconds, Pet pet, Combat combat, DesktopMap map)
    {
        if (!InFight && !Over) Y = map.Ground;
        if (Phase != EventPhase.Running) return;
        if (!_asked || !InFight && combat.Challenged)
        {
            if (pet.SupportWindow != 0 && !combat.Fighting) pet.DropDown(); // a fight on the ground looks better
            else _asked = _asked || Challenge(combat); // after the fight that is going on
            InFight = combat is { Challenged: true, Fighting: true };
            return;
        }
        if (combat.Glitches.Count > 0) (X, Y) = (combat.Glitches[^1].X, combat.Glitches[^1].Y);
        if (combat.Challenged) return;
        if (combat.ChallengeWon) Win(_loot.Give(_reward));
        else Begin(EventPhase.Leave);
    }
}

/// <summary>A giant glitch comes out of a rift.</summary>
public sealed class BossEvent : ChallengeEvent
{
    internal BossEvent(EventTuning tuning, Loot loot, double x, double y, double stay) : base(EventKind.Boss, loot, tuning.BossReward, x, y, stay) { }

    private protected override bool Challenge(Combat combat) => combat.StartBoss(X, Y);
}

/// <summary>A pet from the other side, with a look of its own.</summary>
public sealed class DuelEvent : ChallengeEvent
{
    internal DuelEvent(EventTuning tuning, Loot loot, Random random, double x, double y, double stay) : base(EventKind.Duel, loot, tuning.Reward, x, y, stay) =>
        Outfit = new Outfit(Any(Slot.Helmet, random), Any(Slot.Torso, random), Any(Slot.Legs, random), Any(Slot.Weapon, random), (WeaponType)random.Next(Weapon.All.Count));

    /// <summary>Known as soon as it comes, because its pictures take a few seconds to put together.</summary>
    public Outfit Outfit { get; }

    private protected override bool Challenge(Combat combat) => combat.StartDuel(Outfit, X, Y);

    private static string Any(Slot slot, Random random)
    {
        var looks = Looks.All.Where(look => look.Only is null || look.Only == slot).ToList();
        return looks[random.Next(looks.Count)].Id;
    }
}
