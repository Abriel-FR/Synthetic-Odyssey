namespace SyntheticOdyssey.Core;

/// <summary>Where a piece goes on the pet. The numbers are in the save: never change them.</summary>
public enum Slot { Helmet = 0, Torso = 1, Legs = 2, Weapon = 3, Module = 4 }

/// <summary>The numbers are in the save: never change them.</summary>
public enum Rarity
{
    Common = 0, Rare = 1, VeryRare = 2, Legendary = 3,
    /// <summary>Only the pieces of <see cref="Looks.Uniques"/>, and they have no other rarity.</summary>
    Unique = 4,
}

/// <summary>Every piece that exists, and what it is worth.</summary>
/// <param name="Set">False for the mismatched pieces, which only exist for one slot.</param>
/// <param name="Unique">The type of a unique weapon, or null for all the other pieces.</param>
/// <param name="Effect">What a unique weapon does in a fight, for the page of the pet.</param>
public sealed record Look(string Id, string Name, bool Set, Slot? Only, PetStats Stats, double Strength, WeaponType? Unique = null, string Effect = "");

/// <summary>Numbers of the equipment: what each piece gives, and what it costs to upgrade.</summary>
public sealed record ItemTuning
{
    public const int MaxUpgrade = 5;

    /// <summary>A pet that nothing equips. For tests, and to see a defeat.</summary>
    public static readonly ItemTuning Nothing = new() { Strength = 0, SetBonus = 0 };

    /// <summary>Multiplies the stats of all the equipment.</summary>
    public double Strength { get; init; } = 1;

    /// <summary>Part of one stat added by five pieces of the same set.</summary>
    public double SetBonus { get; init; } = 0.05;

    public double PerUpgrade { get; init; } = 0.1;
    public int UpgradeCost { get; init; } = 10;

    /// <summary>In the order of the rarities.</summary>
    public IReadOnlyList<double> RarityStrength { get; init; } = [1, 1.4, 1.9, 2.6, 1]; // the stats of a unique piece are its own
    public IReadOnlyList<int> RecycledScrap { get; init; } = [6, 14, 0, 0, 0];
    public IReadOnlyList<int> RecycledCores { get; init; } = [0, 0, 1, 3, 8];

    /// <summary>Credits that the merchant pays, and the part that each upgrade adds.</summary>
    public IReadOnlyList<int> SellPrices { get; init; } = [4, 10, 35, 110, 400];
    public double SellPerUpgrade { get; init; } = 0.1;
}

/// <summary>The catalogue of the pieces.</summary>
public static class Looks
{
    public const string Base = "base", Salvage = "salvage", Military = "military", Prototype = "prototype";

    private static readonly PetStats[] SetPieces =
    [
        new(0, 0, 5, 0, 3), // helmet
        new(18, 0, 6, 0, 0), // torso
        new(8, 0, 3, 4, 0), // legs
        new(0, 8, 0, 3, 0), // weapon
    ];

    /// <summary>The stats of a set are those of its module: the other pieces have the same in every set.</summary>
    public static readonly IReadOnlyList<Look> All =
    [
        new(Base, "Sentinel", true, null, new(14, 0, 0, 0, 2), 1),
        new(Salvage, "Salvage", true, null, new(0, 0, 0, 1, 7), 1.15),
        new(Military, "Military", true, null, new(0, 6, 2, 0, 0), 1.35),
        new(Prototype, "Prototype", true, null, new(0, 3, 0, 6, 2), 1.6),
        new("drifter", "Drifter Hood", false, Slot.Helmet, new(0, 0, 2, 2, 4), 1.25),
        new("diver", "Deep Diver", false, Slot.Helmet, new(10, 0, 5, 0, 0), 1.25),
        new("oni", "Oni Crest", false, Slot.Helmet, new(0, 5, 3, 0, 0), 1.25),
        new("courier", "Courier Jacket", false, Slot.Torso, new(10, 0, 4, 4, 0), 1.25),
        new("reactor", "Reactor Cage", false, Slot.Torso, new(14, 4, 3, 0, 0), 1.25),
        new("officer", "Officer Cape", false, Slot.Torso, new(12, 0, 5, 0, 3), 1.25),
        new("cargos", "Street Cargos", false, Slot.Legs, new(8, 0, 3, 0, 4), 1.25),
        new("loader", "Loader Boots", false, Slot.Legs, new(12, 0, 6, 0, 0), 1.25),
        new("duelist", "Duelist Sash", false, Slot.Legs, new(4, 3, 1, 4, 0), 1.25),
    ];

    /// <summary>One for each type of weapon, in their order. About the stats of a legendary weapon, each with its own mix, and an effect.</summary>
    public static readonly IReadOnlyList<Look> Uniques =
    [
        Unique("afterimage", "Afterimage", WeaponType.Blade, new(0, 34, 0, 16, 5), "A ghost blade follows each attack and hits for 25% of its damage"),
        Unique("supernova", "Supernova", WeaponType.Cannon, new(0, 36, 0, 0, 12), "Each shot on the same enemy hits harder, up to +50%"),
        Unique("thunderclap", "Thunderclap", WeaponType.Fists, new(14, 33, 6, 0, 0), "Every sixth punch stuns the enemies around"),
        Unique("lastword", "Last Word", WeaponType.Axe, new(8, 37, 0, 0, 0), "Finishes off an enemy that is almost beaten"),
        Unique("twinleeches", "Twin Leeches", WeaponType.Daggers, new(0, 30, 0, 24, 8), "Every cut repairs the pet"),
    ];

    private static Look Unique(string id, string name, WeaponType type, PetStats stats, string effect) => new(id, name, false, Slot.Weapon, stats, 1, type, effect);

    /// <summary>The look with this name when it exists for this slot.</summary>
    public static Look? Find(string? id, Slot slot) => All.Concat(Uniques).FirstOrDefault(look => look.Id == id && (look.Only is null || look.Only == slot));

    internal static PetStats StatsOf(Look look, Slot slot) => look.Set && slot != Slot.Module ? SetPieces[(int)slot] : look.Stats;
}

/// <summary>A piece of equipment. Only <see cref="Inventory"/> changes it.</summary>
public sealed class Item
{
    private readonly ItemTuning _tuning;

    /// <param name="look">One of <see cref="Looks.All"/> or <see cref="Looks.Uniques"/> that exists for this slot.</param>
    /// <param name="weaponType">Only counts for a weapon. A unique one has its own.</param>
    /// <param name="skill">Only counts for a module.</param>
    public Item(ItemTuning tuning, Slot slot, Look look, Rarity rarity, int upgrade = 0, WeaponType weaponType = WeaponType.Blade, Skill skill = default)
    {
        if (look.Only is { } only && only != slot) throw new ArgumentException($"There is no {slot} \"{look.Id}\".");
        if (look.Unique is null == (rarity == Rarity.Unique)) throw new ArgumentException($"\"{look.Id}\" cannot be {rarity}.");
        _tuning = tuning;
        (Slot, Look, Rarity, Upgrade) = (slot, look, rarity, upgrade);
        if (slot == Slot.Weapon) Weapon = Weapon.Of(look.Unique ?? weaponType);
        if (slot == Slot.Module) Skill = skill;
        Stats = StatsAt(upgrade);
    }

    public Slot Slot { get; }
    public Look Look { get; }
    public Rarity Rarity { get; }

    /// <summary>How it fights, or null when it is not a weapon.</summary>
    public Weapon? Weapon { get; }

    /// <summary>What it does in a fight, or null when it is not a module.</summary>
    public Skill? Skill { get; }

    /// <summary>From 0 to <see cref="ItemTuning.MaxUpgrade"/>.</summary>
    public int Upgrade { get; private set; }

    /// <summary>The pet neither replaces it nor recycles it by itself.</summary>
    public bool Locked { get; internal set; }

    /// <summary>The owner has not looked at it yet.</summary>
    public bool IsNew { get; internal set; }

    public PetStats Stats { get; private set; }

    public string Name => !Look.Set ? Look.Name : Look.Name + Slot switch
    {
        Slot.Helmet => " Helmet", Slot.Torso => " Torso", Slot.Legs => " Legs", Slot.Weapon => " " + Weapon!.Name, _ => " Module",
    };

    /// <summary>
    /// How the pet compares two pieces: about what each stat is worth in a fight, and a little more for luck. When every stat
    /// counted the same, some pets gave up their attack for luck, and then lost one fight in three.
    /// </summary>
    public double Power => Stats.Health * 0.3 + Stats.Attack + Stats.Defense * 0.4 + Stats.Speed * 0.3 + Stats.Luck * 0.4;

    public bool FullyUpgraded => Upgrade >= ItemTuning.MaxUpgrade;
    public int UpgradeCost => _tuning.UpgradeCost * ((int)Rarity + 1) * (Upgrade + 1);
    public int RecycledScrap => _tuning.RecycledScrap[(int)Rarity];
    public int RecycledCores => _tuning.RecycledCores[(int)Rarity];

    /// <summary>Credits that the merchant pays for it.</summary>
    public int SellPrice => (int)Math.Round(_tuning.SellPrices[(int)Rarity] * (1 + _tuning.SellPerUpgrade * Upgrade));

    public PetStats StatsAt(int upgrade)
    {
        double factor = _tuning.Strength * Look.Strength * _tuning.RarityStrength[(int)Rarity] * (1 + _tuning.PerUpgrade * upgrade);
        return Looks.StatsOf(Look, Slot).Times(factor);
    }

    internal void RaiseUpgrade() => Stats = StatsAt(++Upgrade);
}
