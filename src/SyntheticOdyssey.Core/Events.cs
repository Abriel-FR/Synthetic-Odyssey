namespace SyntheticOdyssey.Core;

/// <summary>
/// Makes something happen now and then, one thing at a time. An event that is ignored goes away and costs nothing.
/// Events are not saved: a new wait begins at the next start.
/// </summary>
public sealed class Events
{
    private readonly EventTuning _tuning;
    private readonly double _scale;
    private readonly Loot _loot;
    private readonly Inventory _inventory;
    private readonly Random _random;
    private EventKind? _last, _called;
    private double _nextIn, _age;
    private int _beforeMerchant; // events to come before the next one

    /// <param name="scale">Display scale of the screen: the tuning is for 100 %.</param>
    public Events(EventTuning tuning, double scale, Loot loot, Inventory inventory, Random random)
    {
        (_tuning, _scale, _loot, _inventory, _random) = (tuning.ScaledBy(scale), scale, loot, inventory, random);
        _nextIn = Between(tuning.MinWait, tuning.MaxWait);
        _beforeMerchant = random.Next(tuning.MaxBetweenMerchants + 1);
    }

    /// <summary>The event to draw, also while it goes away, or null.</summary>
    public GameEvent? Current { get; private set; }

    /// <summary>The bubble of the pet shows the picture of the current event. It comes back from time to time until the owner begins.</summary>
    public bool Announcing
    {
        get
        {
            if (Current is not { Phase: EventPhase.Appear or EventPhase.Waiting }) return false;
            return _age < _tuning.BubbleLength || _age % _tuning.ReminderEvery is var now && _age >= _tuning.ReminderEvery && now < _tuning.ReminderLength;
        }
    }

    /// <summary>Something moves: worth more frames.</summary>
    public bool Moving => Current switch
    {
        null => false,
        MerchantEvent merchant => merchant.Phase is EventPhase.Appear or EventPhase.Leave || merchant.TradedAgo < MerchantEvent.TradeLength,
        { Phase: not EventPhase.Waiting } => true,
        ThiefEvent thief => thief.Moving,
        _ => false,
    };

    /// <summary>Makes this kind of event come as soon as it can, to try it.</summary>
    public void Call(EventKind kind)
    {
        _called = kind;
        _nextIn = 0;
    }

    /// <summary>Call it after the pet, the fights, the loot and the props.</summary>
    public void Step(double seconds, Pet pet, Combat combat, Props props, DesktopMap map)
    {
        if (seconds <= 0) return;
        _inventory.PassTime(seconds);
        _nextIn -= seconds;
        _age += seconds;
        if (Current is { } current)
        {
            current.Step(seconds, pet, combat, map);
            if (current.Gone) Current = null;
        }
        else if (_nextIn <= 0 && !combat.Challenged && pet.Action == PetAction.Idle && pet.Powered && !combat.Fighting) Start(pet, props, map);

        combat.Held = Current is { Busy: true };
        // Only what stands still on the taskbar needs its place.
        props.Reserved = Current is { Kind: EventKind.Wave or EventKind.Chest or EventKind.Boss or EventKind.Duel or EventKind.Merchant } thing && GameEvent.SizeOf(thing.Kind).Width * _scale / 2 is var half
            ? (thing.X - half, thing.X + half) : null;
    }

    /// <summary>A click on the thing. Only the cache does not need it.</summary>
    public void Click(Pet pet) => Current?.Click(pet);

    private void Start(Pet pet, Props props, DesktopMap map)
    {
        // When there is no room for the one it chose, another one comes instead.
        var kinds = _called is { } called ? [called] : Enum.GetValues<EventKind>().Where(kind => kind != EventKind.Merchant && kind != _last && _tuning.Weights[(int)kind] > 0).ToList();
        if (_called is null && _beforeMerchant <= 0) kinds.Insert(0, EventKind.Merchant);
        while (kinds.Count > 0 && Current is null)
        {
            var kind = kinds[0] == EventKind.Merchant ? EventKind.Merchant : Pick(kinds);
            kinds.Remove(kind);
            Current = Create(kind, pet, props, map);
        }
        if (Current is not { } started) return;
        if (started.Kind == EventKind.Merchant) _beforeMerchant = _random.Next(_tuning.MinBetweenMerchants, _tuning.MaxBetweenMerchants + 1);
        else
        {
            _last = started.Kind;
            _beforeMerchant--;
        }
        _called = null;
        _age = 0;
        _nextIn = Between(_tuning.MinWait, _tuning.MaxWait);
    }

    private EventKind Pick(List<EventKind> kinds)
    {
        double at = _random.NextDouble() * kinds.Sum(kind => _tuning.Weights[(int)kind]);
        foreach (var kind in kinds)
            if ((at -= _tuning.Weights[(int)kind]) < 0) return kind;
        return kinds[^1];
    }

    /// <summary>Null when there is no room for it.</summary>
    private GameEvent? Create(EventKind kind, Pet pet, Props props, DesktopMap map)
    {
        double stay = Between(_tuning.MinStay, _tuning.MaxStay);
        var (width, height) = GameEvent.SizeOf(kind);
        (width, height) = (width * _scale, height * _scale);
        switch (kind)
        {
            case EventKind.Stairs:
                return FindHeight(pet, map, height) is var (cacheX, cacheY) ? new StairsEvent(_tuning, _loot, cacheX, cacheY + height / 2, height / 2, stay) : null;
            case EventKind.Wave:
                return FindRoom(width, height, pet, props, map) is { } rift ? new WaveEvent(_tuning, _loot, rift, map.Ground, stay) : null;
            case EventKind.Chest:
                return FindRoom(width, height, pet, props, map) is { } chest ? new ChestEvent(_tuning, _loot, _random, chest, map.Ground, stay) : null;
            case EventKind.Thief:
                return new ThiefEvent(_tuning, _loot, _inventory, _random, Between(map.Area.Left + width / 2, map.Area.Right - width / 2), map.Ground, width / 2, stay);
            case EventKind.Boss:
                return FindRoom(width, height, pet, props, map) is { } big ? new BossEvent(_tuning, _loot, big, map.Ground, stay) : null;
            case EventKind.Merchant:
                return FindRoom(width, height, pet, props, map) is { } stall ? new MerchantEvent(_tuning.Shop, _loot, _inventory, _random, stall, map.Ground) : null;
            default:
                return FindRoom(width, height, pet, props, map) is { } place ? new DuelEvent(_tuning, _loot, _random, place, map.Ground, stay) : null;
        }
    }

    /// <summary>Center of the cache: too high for one window, but not for the screen, and not where the pet can already go.</summary>
    private (double X, double Y)? FindHeight(Pet pet, DesktopMap map, double height)
    {
        double from = map.Area.Left + _tuning.CacheSideGap, to = map.Area.Right - _tuning.CacheSideGap;
        double most = map.Area.Height - height; // the pet can touch it from under, without its head out of the screen
        if (from >= to || most < _tuning.MinCacheHeight) return null;
        for (int tries = 0; tries < 20; tries++)
        {
            var place = (Between(from, to), map.Ground - Between(_tuning.MinCacheHeight, Math.Min(most, _tuning.MaxCacheHeight)));
            if (!pet.CanReach(place, map)) return place;
        }
        return null;
    }

    /// <summary>A free place on the taskbar: not on a prop, near the pet or in a window.</summary>
    private double? FindRoom(double width, double height, Pet pet, Props props, DesktopMap map)
    {
        double half = width / 2, from = map.Area.Left + half + _tuning.Gap, to = map.Area.Right - half - _tuning.Gap;
        for (int tries = 0; tries < 30 && from < to; tries++)
        {
            double x = Between(from, to);
            var box = new Box(x - half, map.Ground - height, x + half, map.Ground);
            if (Math.Abs(x - pet.X) < half + _tuning.PetGap) continue;
            if (props.All.Any(prop => Math.Abs(prop.X - x) < half + prop.Width / 2 + _tuning.Gap)) continue;
            if (map.Solids.Any(solid => solid.Bounds.Overlaps(box))) continue;
            return x;
        }
        return null;
    }

    private double Between(double min, double max) => min + _random.NextDouble() * (max - min);
}
