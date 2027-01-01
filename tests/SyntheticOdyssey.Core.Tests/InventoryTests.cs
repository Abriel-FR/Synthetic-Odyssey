namespace SyntheticOdyssey.Core.Tests;

public class InventoryTests
{
    private static readonly ItemTuning Tuning = new();

    private static Item Make(Slot slot, string look, Rarity rarity = Rarity.Common, int upgrade = 0) => new(Tuning, slot, Looks.Find(look, slot)!, rarity, upgrade);

    internal static Inventory Wearing(string set, Rarity rarity, WeaponType weapon = WeaponType.Blade, Skill skill = Skill.Barrier) => new(Tuning, new SavedGear
    {
        Worn = [.. Enumerable.Range(0, 5).Select(slot => new SavedItem { Slot = slot, Look = set, Rarity = (int)rarity, WeaponType = (int)weapon, Skill = (int)skill })],
    });

    [Fact]
    public void Starts_with_the_white_armor_and_the_sword()
    {
        var inventory = new Inventory(Tuning);
        Assert.Equal(Outfit.Base, inventory.Outfit);
        Assert.Equal((5, 0, 0, 0), (inventory.MainSet.Pieces, inventory.Bag.Count, inventory.Scrap, inventory.Cores));
        Assert.Equal(new PetStats(100 + 40 + 7, 8, 14, 7, 5), inventory.Total(new PetStats(100, 0, 0, 0, 0)));
    }

    [Fact]
    public void Every_rarity_and_upgrade_is_stronger()
    {
        foreach (var slot in Enum.GetValues<Slot>())
            foreach (var look in Looks.All.Where(l => Looks.Find(l.Id, slot) is not null))
                for (int upgrade = 0; upgrade <= ItemTuning.MaxUpgrade; upgrade++)
                {
                    var powers = Enum.GetValues<Rarity>().Where(rarity => rarity != Rarity.Unique).Select(rarity => Make(slot, look.Id, rarity, upgrade).Power).ToList();
                    Assert.Equal(powers.Distinct().Order(), powers);
                    if (upgrade > 0) Assert.True(powers[0] >= Make(slot, look.Id, Rarity.Common, upgrade - 1).Power);
                }
    }

    [Fact]
    public void Puts_on_a_stronger_piece_by_itself()
    {
        var inventory = new Inventory(Tuning);
        var before = inventory[Slot.Weapon];
        var outfit = inventory.Outfit;
        var blade = Make(Slot.Weapon, "salvage", Rarity.Rare);
        Assert.True(inventory.Receive(0, 0, blade).Equipped);
        Assert.Same(blade, inventory[Slot.Weapon]);
        Assert.Same(before, Assert.Single(inventory.Bag));
        Assert.NotSame(outfit, inventory.Outfit);
        Assert.Equal("salvage", inventory.Outfit.Weapon);

        outfit = inventory.Outfit;
        Assert.False(inventory.Receive(0, 0, Make(Slot.Weapon, "base")).Equipped);
        Assert.True(inventory.Receive(0, 0, Make(Slot.Module, "military", Rarity.Rare)).Equipped);
        Assert.Same(outfit, inventory.Outfit); // the module does not show
    }

    [Fact]
    public void A_piece_equipped_by_the_owner_stays()
    {
        var inventory = new Inventory(Tuning);
        var weak = Make(Slot.Helmet, "base");
        inventory.Receive(0, 0, weak);
        inventory.Equip(weak);
        Assert.True(weak.Locked);
        Assert.False(inventory.Receive(0, 0, Make(Slot.Helmet, "oni", Rarity.Legendary)).Equipped);
        inventory.ToggleLock(weak);
        Assert.True(inventory.Receive(0, 0, Make(Slot.Helmet, "oni", Rarity.Legendary)).Equipped);
    }

    [Fact]
    public void Recycles_the_weakest_piece_when_the_bag_is_full()
    {
        var inventory = new Inventory(Tuning);
        inventory.ToggleLock(inventory[Slot.Legs]);
        for (int i = 0; i < Inventory.Capacity; i++) Assert.Null(inventory.Receive(0, 0, Make(Slot.Legs, "loader", Rarity.Rare)).Recycled);
        inventory.ToggleLock(inventory.Bag[5]);

        var common = Make(Slot.Legs, "base");
        Assert.Same(common, inventory.Receive(0, 0, common).Recycled);
        Assert.Equal((20, 6), (inventory.Bag.Count, inventory.Scrap));

        var legendary = Make(Slot.Legs, "base", Rarity.Legendary);
        var recycled = inventory.Receive(0, 0, legendary).Recycled;
        Assert.False(recycled!.Locked);
        Assert.Equal((20, 20), (inventory.Bag.Count, inventory.Scrap));
        Assert.Contains(legendary, inventory.Bag);
    }

    [Fact]
    public void Never_loses_a_legendary_piece()
    {
        var inventory = new Inventory(Tuning);
        inventory.ToggleLock(inventory[Slot.Legs]);
        for (int i = 0; i < 25; i++) Assert.Null(inventory.Receive(0, 0, Make(Slot.Legs, "loader", Rarity.Legendary)).Recycled);
        Assert.Equal(25, inventory.Bag.Count);
        var rare = Make(Slot.Legs, "loader", Rarity.Rare);
        Assert.Same(rare, inventory.Receive(0, 0, rare).Recycled);
    }

    [Theory]
    [InlineData(Rarity.Common, 6, 0)] [InlineData(Rarity.Rare, 14, 0)] [InlineData(Rarity.VeryRare, 0, 1)] [InlineData(Rarity.Legendary, 0, 3)]
    public void Recycling_gives_scrap_or_cores(Rarity rarity, int scrap, int cores)
    {
        var inventory = new Inventory(Tuning);
        inventory.ToggleLock(inventory[Slot.Torso]);
        var item = Make(Slot.Torso, "officer", rarity);
        inventory.Receive(0, 0, item);
        inventory.ToggleLock(item);
        inventory.Recycle(item);
        Assert.Single(inventory.Bag); // locked
        inventory.ToggleLock(item);
        inventory.Recycle(item);
        inventory.Recycle(item); // too late
        inventory.Recycle(inventory[Slot.Torso]); // worn
        Assert.Equal((0, scrap, cores), (inventory.Bag.Count, inventory.Scrap, inventory.Cores));
    }

    [Fact]
    public void Upgrades_cost_scrap_up_to_five()
    {
        var inventory = new Inventory(Tuning);
        var blade = inventory[Slot.Weapon];
        inventory.Receive(149, 0);
        for (int i = 0; i < 6; i++) inventory.Upgrade(blade);
        Assert.Equal((4, 49), (blade.Upgrade, inventory.Scrap));
        inventory.Receive(100, 0);
        for (int i = 0; i < 6; i++) inventory.Upgrade(blade);
        Assert.Equal((5, 99), (blade.Upgrade, inventory.Scrap));
        Assert.Equal(12, blade.Stats.Attack);
    }

    [Fact]
    public void Gives_back_what_was_saved()
    {
        var inventory = new Inventory(Tuning);
        inventory.Receive(500, 7, Make(Slot.Torso, "reactor", Rarity.VeryRare));
        inventory.Receive(0, 0, Make(Slot.Module, "prototype", Rarity.Legendary));
        inventory.Receive(0, 0, Make(Slot.Legs, "base"));
        inventory.Upgrade(inventory[Slot.Torso]);
        inventory.ToggleLock(inventory.Bag[0]);
        var again = new Inventory(Tuning, inventory.Saved);
        Assert.Equivalent(inventory.Saved, again.Saved, strict: true);
        Assert.Equal(inventory.Outfit, again.Outfit);
    }

    [Fact]
    public void Remembers_weapon_types_and_skills()
    {
        var inventory = Wearing(Looks.Military, Rarity.Rare, WeaponType.Axe, Skill.RailBeam);
        var again = new Inventory(Tuning, inventory.Saved);
        Assert.Equal(("Military Axe", WeaponType.Axe, Skill.RailBeam), (again[Slot.Weapon].Name, again.Outfit.WeaponType, again[Slot.Module].Skill));
        Assert.Null(again[Slot.Helmet].Weapon);
        Assert.Null(again[Slot.Helmet].Skill);
    }

    [Fact]
    public void A_save_from_before_the_skills_gets_blades_and_always_the_same_skills()
    {
        var old = new SavedGear { Bag = [.. new[] { "base", "salvage", "military", "prototype" }.SelectMany(look => new[] { new SavedItem { Slot = 3, Look = look }, new SavedItem { Slot = 4, Look = look, Rarity = 1 } })] };
        var bag = new Inventory(Tuning, old).Bag;
        Assert.Equal(8, bag.Count);
        Assert.All(bag.Where(item => item.Slot == Slot.Weapon), item => Assert.Equal(WeaponType.Blade, item.Weapon!.Type));
        Assert.True(bag.Select(item => item.Skill).OfType<Skill>().Distinct().Count() > 1);
        Assert.Equal(bag.Select(item => item.Skill), new Inventory(Tuning, old).Bag.Select(item => item.Skill));
    }

    [Fact]
    public void Leaves_out_what_it_does_not_know()
    {
        var inventory = new Inventory(Tuning, new SavedGear
        {
            Scrap = -4,
            Worn = [null, new SavedItem { Slot = 3, Look = "future" }, new SavedItem { Slot = 0, Look = "reactor" }, new SavedItem { Slot = 9, Look = "base" }],
            Bag = [new SavedItem { Slot = 1, Look = "salvage", Upgrade = 99 }, new SavedItem { Slot = 1, Look = "salvage", Rarity = 12 }, new SavedItem(), new SavedItem { Slot = 3, Look = "base", WeaponType = 8 }, new SavedItem { Slot = 4, Look = "base", Skill = 9 }],
        });
        Assert.Equal((Outfit.Base, 0, 5), (inventory.Outfit, inventory.Scrap, Assert.Single(inventory.Bag).Upgrade));
    }
}
