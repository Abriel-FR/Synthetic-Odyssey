using Game = SyntheticOdyssey.Core.Tests.CombatTests.Game;

namespace SyntheticOdyssey.Core.Tests;

public class MerchantTests
{
    private const double Tick = 1 / 30.0;
    private static readonly CombatTuning NoFight = new() { MinCalm = 1e9, MaxCalm = 1e9 };

    private sealed class Shop
    {
        public Game Game { get; }
        public Events Events { get; }
        public MerchantEvent Merchant { get; }
        public Inventory Inventory => Game.Inventory;
        private readonly Props _props;

        /// <param name="open">The owner clicked the merchant.</param>
        public Shop(int seed = 1, int credits = 0, int level = 1, bool open = true, bool landed = true)
        {
            var random = new Random(seed);
            Game = new Game(NoFight, seed, level: level, gear: new Inventory(new ItemTuning(), new SavedGear { Credits = credits }));
            _props = new Props(new PropTuning(), 1, Game.Progress, Inventory, random);
            Events = new Events(new EventTuning(), 1, new Loot(new LootTuning(), Game.Progress, Inventory, random), Inventory, random);
            Events.Call(EventKind.Merchant);
            RunUntil(() => landed ? Events.Current?.Phase == EventPhase.Waiting : Events.Current is not null, 120);
            Merchant = Assert.IsType<MerchantEvent>(Events.Current);
            if (open) Events.Click(Game.Pet);
        }

        public void Step()
        {
            Game.Step();
            _props.Step(Tick, Game.Pet, Game.Combat, Game.Map);
            Events.Step(Tick, Game.Pet, Game.Combat, _props, Game.Map);
        }

        public double RunUntil(Func<bool> done, double limit)
        {
            double time = 0;
            for (; !done(); time += Tick)
            {
                Assert.True(time < limit, "It never happened.");
                Step();
            }
            return time;
        }
    }

    [Fact]
    public void Sells_three_or_four_things_with_at_least_one_item()
    {
        var shops = Enumerable.Range(0, 200).Select(seed => new Shop(seed).Merchant.Offers).ToList();
        Assert.Equal([3, 4], shops.Select(offers => offers.Count).Distinct().Order());
        Assert.All(shops, offers =>
        {
            Assert.InRange(offers.Count(offer => offer.Item is not null), 1, 2);
            Assert.All(offers, offer =>
            {
                Assert.Equal(1, (offer.Item is null ? 0 : 1) + (offer.Cores > 0 ? 1 : 0) + (offer.Boost is null ? 0 : 1));
                Assert.InRange(offer.Price, 60, 2500);
                if (offer.Item is not { } item) return;
                Assert.NotEqual(Rarity.Common, item.Rarity);
                Assert.True(offer.Price > item.SellPrice);
            });
        });
        Assert.Equal(4, shops.SelectMany(offers => offers).Select(offer => offer.Boost).OfType<BoostKind>().Distinct().Count());
    }

    [Fact]
    public void Sells_each_thing_once_for_its_price()
    {
        for (int seed = 0; seed < 20; seed++)
        {
            var shop = new Shop(seed, credits: 10000);
            int spent = 0;
            foreach (var offer in shop.Merchant.Offers)
            {
                int cores = shop.Inventory.Cores;
                var find = shop.Merchant.Buy(offer)!;
                spent += offer.Price;
                Assert.Equal((offer.Item, offer.Cores), (find.Item, find.Cores));
                Assert.Equal(cores + offer.Cores, shop.Inventory.Cores);
                if (offer.Item is { } item) Assert.True(shop.Inventory.Bag.Contains(item) || find.Equipped);
                if (offer.Boost is { } boost) Assert.Equal(3600, shop.Inventory.BoostLeft(boost));
                Assert.Equal((true, false, 0), (offer.Sold, shop.Merchant.CanBuy(offer), shop.Merchant.TradedAgo));
                Assert.Null(shop.Merchant.Buy(offer));
            }
            Assert.Equal(10000 - spent, shop.Inventory.Credits);
        }
    }

    [Fact]
    public void Gives_nothing_without_enough_credits_or_before_the_first_click()
    {
        var poor = new Shop(credits: 59);
        Assert.All(poor.Merchant.Offers, offer => Assert.Null(poor.Merchant.Buy(offer)));
        Assert.Equal(59, poor.Inventory.Credits);

        var closed = new Shop(credits: 10000, open: false);
        Assert.Null(closed.Merchant.Buy(closed.Merchant.Offers[0]));
        var other = new Shop(2, credits: 10000);
        Assert.Null(other.Merchant.Buy(closed.Merchant.Offers[0]));
    }

    [Fact]
    public void Buys_what_is_in_the_bag_but_nothing_locked_or_worn()
    {
        var shop = new Shop();
        shop.Inventory.ToggleLock(shop.Inventory[Slot.Helmet]);
        var helmet = new Item(shop.Inventory.Tuning, Slot.Helmet, Looks.Find("oni", Slot.Helmet)!, Rarity.VeryRare);
        shop.Inventory.Receive(0, 0, helmet);
        shop.Inventory.ToggleLock(helmet);
        Assert.False(shop.Merchant.Sell(helmet));
        Assert.False(shop.Merchant.Sell(shop.Inventory[Slot.Legs]));
        shop.Inventory.ToggleLock(helmet);
        Assert.True(shop.Merchant.Sell(helmet));
        Assert.False(shop.Merchant.Sell(helmet));
        Assert.Equal((35, 0), (shop.Inventory.Credits, shop.Inventory.Bag.Count));
    }

    [Fact]
    public void A_full_bag_never_loses_what_was_just_bought()
    {
        for (int seed = 0; seed < 20; seed++)
        {
            var shop = new Shop(seed, credits: 10000);
            foreach (var slot in Enum.GetValues<Slot>()) shop.Inventory.ToggleLock(shop.Inventory[slot]);
            var strong = Looks.Find(Looks.Prototype, Slot.Torso)!;
            for (int i = 0; i < Inventory.Capacity; i++) shop.Inventory.Receive(0, 0, new Item(shop.Inventory.Tuning, Slot.Torso, strong, Rarity.VeryRare));
            var offer = shop.Merchant.Offers.First(offer => offer.Item is not null);
            var find = shop.Merchant.Buy(offer)!;
            Assert.Contains(offer.Item, shop.Inventory.Bag);
            Assert.NotNull(find.Recycled);
            Assert.Equal(Inventory.Capacity, shop.Inventory.Bag.Count);
        }
    }

    [Fact]
    public void Leaves_after_ten_minutes_and_waits_a_little_for_an_open_shop()
    {
        Assert.InRange(new Shop() is var shop ? shop.RunUntil(() => shop.Merchant.Over, 700) : 0, 590, 601);
        Assert.InRange(new Shop(open: false) is var ignored ? ignored.RunUntil(() => ignored.Merchant.Over, 700) : 0, 590, 601);

        var open = new Shop(credits: 10000);
        open.Merchant.Browsing = true;
        Assert.InRange(open.RunUntil(() => open.Merchant.Over, 800), 710, 721);
        Assert.Null(open.Merchant.Buy(open.Merchant.Offers[0]));

        var closes = new Shop();
        closes.Merchant.Browsing = true;
        closes.RunUntil(() => closes.Merchant.TimeLeft == 0, 700);
        closes.Merchant.Browsing = false;
        Assert.InRange(closes.RunUntil(() => closes.Merchant.Over, 5), 0, 0.1);
        closes.RunUntil(() => closes.Events.Current is null, 5);
    }

    [Fact]
    public void Its_shop_opens_only_once_it_has_arrived()
    {
        var shop = new Shop(open: false, landed: false);
        double time = 0;
        for (; shop.Merchant.Phase != EventPhase.Running; time += Tick)
        {
            Assert.True(time < 5);
            shop.Events.Click(shop.Game.Pet);
            shop.Step();
        }
        Assert.InRange(time, 1.55, 1.75);
        shop.RunUntil(() => shop.Merchant.Over, 700);
        Assert.InRange(shop.RunUntil(() => shop.Events.Current is null, 5), 1.35, 1.5);
    }

    [Fact]
    public void Boosts_help_then_wear_off_and_are_saved()
    {
        var inventory = new Inventory(ItemTuning.Nothing);
        var own = new PetStats(100, 100, 100, 100, 100);
        foreach (var kind in Enum.GetValues<BoostKind>()) inventory.Boost(kind, 10);
        Assert.Equal(new PetStats(120, 115, 100, 100, 150), inventory.Total(own));
        Assert.Equal(own, inventory.WithoutBoosts(own));
        Assert.Equal(1.5, inventory.Learning);
        inventory.PassTime(4);
        inventory.Boost(BoostKind.Plating, 10);

        var again = new Inventory(ItemTuning.Nothing, inventory.Saved);
        Assert.Equal((6, 16), (again.BoostLeft(BoostKind.Overclock), again.BoostLeft(BoostKind.Plating)));
        int version = again.Version;
        again.PassTime(6);
        Assert.True(again.Version > version);
        Assert.Equal((new PetStats(120, 100, 100, 100, 100), 1.0), (again.Total(own), again.Learning));

        var broken = new Inventory(ItemTuning.Nothing, new SavedGear { Credits = -5, Boosts = [-1, double.NaN, 1e300, 5, 5, 5] });
        Assert.Equal((0, 0), (broken.Credits, broken.BoostLeft(BoostKind.Overclock)));
        Assert.InRange(broken.BoostLeft(BoostKind.LuckySignal), 1, 24 * 3600);
    }

    [Fact]
    public void Data_stream_gives_half_more_experience()
    {
        var game = new Game(new CombatTuning { MinCalm = 1, MaxCalm = 1, PairChance = 0, MaxPairChance = 0 }, health: 1000);
        game.Inventory.Boost(BoostKind.DataStream, 1000);
        game.RunUntil(() => game.Combat.Fighting);
        game.RunUntil(() => !game.Combat.Fighting);
        Assert.Equal(9, game.Progress.Xp);
    }

    [Theory]
    [InlineData(0, 1, 3)] [InlineData(1, 2, 2)]
    public void Beaten_glitches_drop_credits(double pairChance, int least, int most)
    {
        var game = new Game(new CombatTuning { MinCalm = 1, MaxCalm = 1, PairChance = pairChance, MaxPairChance = 1, PairChancePerLevel = 0 }, health: 1000);
        game.RunUntil(() => game.Combat.Fighting);
        game.RunUntil(() => !game.Combat.Fighting);
        Assert.InRange(game.Inventory.Credits, least, most);
    }
}
