namespace SyntheticOdyssey.Core;

/// <summary>Bonuses that last for a while. The numbers are in the save: never change them.</summary>
public enum BoostKind { Overclock = 0, Plating = 1, LuckySignal = 2, DataStream = 3 }

/// <param name="Text">What it does, for the shop.</param>
/// <param name="Part">Part of the stat, or of the experience, that it adds.</param>
public sealed record BoostInfo(string Name, string Text, double Part)
{
    /// <summary>Lucky Signal adds this much luck at any level.</summary>
    internal const int Luck = 50;

    /// <summary>In the order of the kinds.</summary>
    public static readonly IReadOnlyList<BoostInfo> All =
    [
        new("Overclock", "+15% attack", 0.15),
        new("Plating", "+20% health", 0.2),
        new("Lucky Signal", $"+{Luck} luck", 0),
        new("Data Stream", "+50% experience", 0.5),
    ];

    public static BoostInfo Of(BoostKind kind) => All[(int)kind];
}

/// <summary>Numbers of the merchant: seconds, and credits.</summary>
public sealed record ShopTuning
{
    public double Stay { get; init; } = 10 * 60;
    /// <summary>When its time is over, it still waits this long for an owner who looks at its shop.</summary>
    public double Patience { get; init; } = 2 * 60;

    /// <summary>In the order of the rarities. Nothing Common: the pet finds plenty of it.</summary>
    public IReadOnlyList<double> RarityWeights { get; init; } = [0, 64, 28, 7.5, 0.5];
    public IReadOnlyList<int> ItemPrices { get; init; } = [15, 60, 220, 700, 2500];

    public int MinCores { get; init; } = 1;
    public int MaxCores { get; init; } = 3;
    public int CorePrice { get; init; } = 100;

    public double BoostLength { get; init; } = 3600;
    public int BoostPrice { get; init; } = 80;
}

/// <summary>One thing to buy: an item, some cores or a boost.</summary>
public sealed class Offer
{
    internal Offer(int price) => Price = price;

    public int Price { get; }
    public Item? Item { get; internal init; }
    public int Cores { get; internal init; }
    public BoostKind? Boost { get; internal init; }
    public bool Sold { get; internal set; }
}

/// <summary>Waits on the taskbar with something to sell, and buys the pieces of the bag. The first click opens its shop.</summary>
public sealed class MerchantEvent : GameEvent
{
    // The moments of its pictures, at 24 a second. It touches the ground at LandTime while it comes, and leaves it at LiftTime while it goes.
    public const double LandTime = 0.9, LiftTime = 0.55;

    /// <summary>The module of its shop takes this long to open, and to close. Less than <see cref="LiftTime"/>, so it can close while it goes.</summary>
    public const double ModuleLength = 0.4;

    /// <summary>For how long it is happy after a trade.</summary>
    public const double TradeLength = 1;

    private readonly ShopTuning _tuning;
    private readonly Inventory _inventory;

    internal MerchantEvent(ShopTuning tuning, Loot loot, Inventory inventory, Random random, double x, double y) : base(EventKind.Merchant, x, y, tuning.Stay)
    {
        (_tuning, _inventory) = (tuning, inventory);
        int cores = random.Next(tuning.MinCores, tuning.MaxCores + 1);
        List<Offer> offers =
        [
            ForItem(),
            ForItem(),
            new(cores * tuning.CorePrice) { Cores = cores },
            new(tuning.BoostPrice) { Boost = (BoostKind)random.Next(BoostInfo.All.Count) },
        ];
        if (random.Next(2) == 0) offers.RemoveAt(random.Next(offers.Count));
        Offers = offers;

        Offer ForItem()
        {
            var item = loot.RollFor(tuning.RarityWeights);
            return new Offer(tuning.ItemPrices[(int)item.Rarity]) { Item = item };
        }
    }

    /// <summary>Its shop cannot open before it has landed and stands up.</summary>
    public override double AppearTime => 39 / 24.0;
    public override double LeaveTime => 34 / 24.0;

    /// <summary>Three or four, with at least one item.</summary>
    public IReadOnlyList<Offer> Offers { get; }

    /// <summary>The shop is on the screen. The display says it, and the merchant waits a little for the owner.</summary>
    public bool Browsing { get; set; }

    /// <summary>Seconds before it goes away.</summary>
    public double TimeLeft => Math.Max(0, StayFor);

    /// <summary>Seconds since it last sold or bought something.</summary>
    public double TradedAgo { get; private set; } = double.PositiveInfinity;

    private protected override bool Expired => base.Expired && (!Browsing || StayFor <= -_tuning.Patience);

    public bool CanBuy(Offer offer) => Open && !offer.Sold && Offers.Contains(offer) && _inventory.Credits >= offer.Price;

    /// <summary>Null when it cannot be bought. In a full bag, the pet recycles its weakest piece to make room, never the one it just bought.</summary>
    public Find? Buy(Offer offer)
    {
        if (!CanBuy(offer) || !_inventory.Pay(offer.Price)) return null;
        offer.Sold = true;
        TradedAgo = 0;
        if (offer.Boost is { } boost) _inventory.Boost(boost, _tuning.BoostLength);
        return _inventory.Receive(0, offer.Cores, offer.Item, keep: true);
    }

    /// <summary>Buys a piece of the bag for its <see cref="Item.SellPrice"/>. False when it is locked or worn.</summary>
    public bool Sell(Item item)
    {
        if (!Open || !_inventory.Sell(item)) return false;
        TradedAgo = 0;
        return true;
    }

    private bool Open => Phase == EventPhase.Running;

    internal override void Click(Pet pet)
    {
        if (Phase == EventPhase.Waiting) Begin(EventPhase.Running);
    }

    private protected override void Update(double seconds, Pet pet, Combat combat, DesktopMap map)
    {
        Y = map.Ground;
        TradedAgo += seconds;
        if (Open && Expired) Begin(EventPhase.Leave);
    }
}
