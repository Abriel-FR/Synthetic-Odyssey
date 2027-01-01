namespace SyntheticOdyssey.Core;

/// <summary>Something the pet found.</summary>
/// <param name="Equipped">The pet put it on at once.</param>
/// <param name="Recycled">What it recycled because the bag was full. It can be the item itself.</param>
public sealed record Find(int Scrap, int Cores, Item? Item = null, bool Equipped = false, Item? Recycled = null, int Credits = 0);

/// <summary>What the pet wears and carries. It starts with the white armor and the sword, and never has an empty slot.</summary>
public sealed class Inventory
{
    public const int Capacity = 20;

    private static readonly Slot[] Slots = Enum.GetValues<Slot>();
    private readonly Item[] _worn;
    private readonly List<Item> _bag = [];

    /// <summary>Seconds left of each boost, in the order of the kinds.</summary>
    private readonly double[] _boosts = new double[BoostInfo.All.Count];
    private const double MaxBoost = 24 * 3600;

    /// <param name="saved">Null for a new pet. What this version does not know is left out: the rest is kept.</param>
    public Inventory(ItemTuning tuning, SavedGear? saved = null)
    {
        Tuning = tuning;
        var worn = new Item?[Slots.Length];
        foreach (var item in Read(saved?.Worn))
        {
            if (worn[(int)item.Slot] is null) worn[(int)item.Slot] = item;
            else _bag.Add(item);
        }
        _bag.AddRange(Read(saved?.Bag));
        _worn = [.. Slots.Select(slot => worn[(int)slot] ?? new Item(tuning, slot, Looks.All[0], Rarity.Common))];
        Scrap = Math.Max(0, saved?.Scrap ?? 0);
        Cores = Math.Max(0, saved?.Cores ?? 0);
        Credits = Math.Max(0, saved?.Credits ?? 0);
        for (int i = 0; i < _boosts.Length && i < saved?.Boosts?.Count; i++) _boosts[i] = Math.Clamp(saved.Boosts[i], 0, MaxBoost);
        Abilities = new Abilities(saved?.Abilities);
        Outfit = CurrentOutfit;
    }

    public ItemTuning Tuning { get; }
    public Item this[Slot slot] => _worn[(int)slot];
    public IReadOnlyList<Item> Worn => _worn;
    public Weapon Weapon => this[Slot.Weapon].Weapon!;

    /// <summary>The newest first. It holds more than <see cref="Capacity"/> only when everything in it is locked, legendary or unique.</summary>
    public IReadOnlyList<Item> Bag => _bag;

    /// <summary>Upgrades the equipment.</summary>
    public int Scrap { get; private set; }

    /// <summary>Unlocks and improves the abilities.</summary>
    public int Cores { get; private set; }

    /// <summary>What the pet can do with its cores. Give it to the <see cref="Pet"/>, which uses it by itself.</summary>
    public Abilities Abilities { get; }

    /// <summary>To buy from the merchant.</summary>
    public int Credits { get; private set; }

    /// <summary>What shows on the pet. A new object each time that changes, and only then.</summary>
    public Outfit Outfit { get; private set; }

    /// <summary>Goes up each time there is something to save or to display again.</summary>
    public int Version { get; private set; }

    /// <summary>The set of which it wears the most pieces, and how many.</summary>
    public (Look Set, int Pieces) MainSet =>
        Looks.All.Where(look => look.Set).Select(look => (look, _worn.Count(item => item.Look == look))).MaxBy(set => set.Item2);

    /// <summary>What the pet is worth with everything it wears and its boosts.</summary>
    /// <param name="own">Its stats without equipment.</param>
    public PetStats Total(PetStats own)
    {
        var worn = WithoutBoosts(own);
        return new(
            Raised(worn.Health, BoostKind.Plating), Raised(worn.Attack, BoostKind.Overclock), worn.Defense, worn.Speed,
            worn.Luck + (BoostLeft(BoostKind.LuckySignal) > 0 ? BoostInfo.Luck : 0));

        int Raised(int stat, BoostKind kind) => BoostLeft(kind) > 0 ? (int)Math.Round(stat * (1 + BoostInfo.Of(kind).Part)) : stat;
    }

    /// <summary>The same without the boosts. The glitches are measured against it, so that a boost is a real help.</summary>
    public PetStats WithoutBoosts(PetStats own)
    {
        foreach (var item in _worn) own += item.Stats;
        return FullSet is { } set ? own + SetBonus(set, own) : own;
    }

    /// <summary>Seconds that this boost still lasts, or 0.</summary>
    public double BoostLeft(BoostKind kind) => _boosts[(int)kind];

    /// <summary>What a boost multiplies the experience by, or 1.</summary>
    public double Learning => BoostLeft(BoostKind.DataStream) > 0 ? 1 + BoostInfo.Of(BoostKind.DataStream).Part : 1;

    /// <summary>Boosts only wear off while the game runs.</summary>
    public void PassTime(double seconds)
    {
        for (int i = 0; i < _boosts.Length; i++)
        {
            if (_boosts[i] <= 0) continue;
            _boosts[i] = Math.Max(0, _boosts[i] - seconds);
            if (_boosts[i] == 0) Version++;
        }
    }

    /// <summary>Buying one that already runs makes it last longer.</summary>
    public void Boost(BoostKind kind, double seconds)
    {
        _boosts[(int)kind] = Math.Min(MaxBoost, _boosts[(int)kind] + seconds);
        Version++;
    }

    /// <summary>The name of the stat that the full set raises.</summary>
    public static string BonusStat(Look set) => set.Id switch
    {
        Looks.Salvage => "Luck", Looks.Military => "Attack", Looks.Prototype => "Speed", _ => "Health",
    };

    private Look? FullSet => _worn[0].Look is { Set: true } look && Array.TrueForAll(_worn, item => item.Look == look) ? look : null;

    private PetStats SetBonus(Look set, PetStats stats) => (BonusStat(set) switch
    {
        "Luck" => new PetStats(0, 0, 0, 0, stats.Luck),
        "Attack" => new PetStats(0, stats.Attack, 0, 0, 0),
        "Speed" => new PetStats(0, 0, 0, stats.Speed, 0),
        _ => new PetStats(stats.Health, 0, 0, 0, 0),
    }).Times(Tuning.SetBonus);

    /// <summary>Adds what the pet found. It puts on a stronger piece by itself, unless the one it wears is locked.</summary>
    /// <param name="keep">Never recycles this very item, even in a full bag.</param>
    public Find Receive(int scrap, int cores, Item? item = null, int credits = 0, bool keep = false)
    {
        Scrap += scrap;
        Credits += credits;
        Cores += cores;
        Version++;
        if (item is null) return new Find(scrap, cores, Credits: credits);

        item.IsNew = true;
        var worn = this[item.Slot];
        bool equipped = !worn.Locked && item.Power > worn.Power;
        if (equipped) PutOn(item);
        else _bag.Insert(0, item);
        return new Find(scrap, cores, item, equipped, MakeRoom(keep ? item : null), credits);
    }

    /// <summary>The owner's choice: the pet keeps it on until it is unlocked.</summary>
    public void Equip(Item item)
    {
        if (!_bag.Contains(item)) return;
        PutOn(item);
        item.Locked = true;
        item.IsNew = false;
        Version++;
    }

    public void ToggleLock(Item item)
    {
        item.Locked = !item.Locked;
        Version++;
    }

    public void MarkSeen(Item item)
    {
        if (!item.IsNew) return;
        item.IsNew = false;
        Version++;
    }

    public bool CanUpgrade(Item item) => !item.FullyUpgraded && Scrap >= item.UpgradeCost;

    public void Upgrade(Item item)
    {
        if (!CanUpgrade(item)) return;
        Scrap -= item.UpgradeCost;
        item.RaiseUpgrade();
        Version++;
    }

    /// <summary>The ability can be unlocked or improved now.</summary>
    /// <param name="level">Of the pet.</param>
    public bool CanRaise(Ability ability, int level)
    {
        var info = AbilityInfo.Of(ability);
        int rank = Abilities.RankOf(ability);
        return level >= info.Level && rank < AbilityInfo.MaxRank && Cores >= info.CostOf(rank + 1);
    }

    /// <summary>Takes back the last rank of an ability, with all the cores it cost, to use them for another one.</summary>
    public void Lower(Ability ability)
    {
        int rank = Abilities.RankOf(ability);
        if (rank == 0) return;
        Cores += AbilityInfo.Of(ability).CostOf(rank);
        Abilities.Lower(ability);
        Version++;
    }

    /// <summary>Pays for the next rank of an ability. <see cref="Lower"/> gives the cores back.</summary>
    public void Raise(Ability ability, int level)
    {
        if (!CanRaise(ability, level)) return;
        Cores -= AbilityInfo.Of(ability).CostOf(Abilities.RankOf(ability) + 1);
        Abilities.Raise(ability);
        Version++;
    }

    /// <summary>Turns a piece of the bag into scrap or cores. Nothing happens when it is locked or worn.</summary>
    public void Recycle(Item item)
    {
        if (item.Locked || !_bag.Remove(item)) return;
        Scrap += item.RecycledScrap;
        Cores += item.RecycledCores;
        Version++;
    }

    /// <summary>Only the merchant buys. False when the piece is locked or worn.</summary>
    internal bool Sell(Item item)
    {
        if (item.Locked || !_bag.Remove(item)) return false;
        Credits += item.SellPrice;
        Version++;
        return true;
    }

    internal bool Pay(int credits)
    {
        if (Credits < credits) return false;
        Credits -= credits;
        Version++;
        return true;
    }

    public SavedGear Saved => new() { Scrap = Scrap, Cores = Cores, Credits = Credits, Boosts = [.. _boosts], Abilities = Abilities.Saved, Worn = [.. _worn.Select(Save)], Bag = [.. _bag.Select(Save)] };

    /// <summary>The piece it wore takes the place of this one in the bag.</summary>
    private void PutOn(Item item)
    {
        var before = this[item.Slot];
        int place = _bag.IndexOf(item);
        if (place >= 0) _bag[place] = before;
        else _bag.Insert(0, before);
        _worn[(int)item.Slot] = item;
        if (CurrentOutfit is var outfit && outfit != Outfit) Outfit = outfit;
    }

    /// <summary>Recycles the weakest piece of a bag that is too full, never a locked, a legendary or a unique one.</summary>
    private Item? MakeRoom(Item? kept)
    {
        if (_bag.Count <= Capacity) return null;
        var weakest = _bag.Where(item => item != kept && !item.Locked && item.Rarity < Rarity.Legendary).MinBy(item => item.Power);
        if (weakest is not null) Recycle(weakest);
        return weakest;
    }

    private Outfit CurrentOutfit => new(this[Slot.Helmet].Look.Id, this[Slot.Torso].Look.Id, this[Slot.Legs].Look.Id, this[Slot.Weapon].Look.Id, Weapon.Type);

    private static SavedItem Save(Item item) => new()
    {
        Slot = (int)item.Slot, Look = item.Look.Id, Rarity = (int)item.Rarity, Upgrade = item.Upgrade, Locked = item.Locked, New = item.IsNew,
        WeaponType = (int)(item.Weapon?.Type ?? 0), Skill = (int?)item.Skill,
    };

    private IEnumerable<Item> Read(IEnumerable<SavedItem?>? items)
    {
        foreach (var saved in items ?? [])
        {
            if (saved is null || !Enum.IsDefined((Slot)saved.Slot) || !Enum.IsDefined((Rarity)saved.Rarity)) continue;
            if (Looks.Find(saved.Look, (Slot)saved.Slot) is not { } look) continue;
            if (look.Unique is null == ((Rarity)saved.Rarity == Rarity.Unique)) continue;
            // A module from before the skills gets one that depends on what it is, so that it is the same at each launch.
            var skill = (Skill)(saved.Skill ?? (look == Looks.All[0] && saved.Rarity == 0 ? 0 : (look.Name.Length + saved.Rarity) % 5));
            if (!Enum.IsDefined((WeaponType)saved.WeaponType) || !Enum.IsDefined(skill)) continue;
            yield return new Item(Tuning, (Slot)saved.Slot, look, (Rarity)saved.Rarity, Math.Clamp(saved.Upgrade, 0, ItemTuning.MaxUpgrade), (WeaponType)saved.WeaponType, skill)
            {
                Locked = saved.Locked, IsNew = saved.New,
            };
        }
    }
}
