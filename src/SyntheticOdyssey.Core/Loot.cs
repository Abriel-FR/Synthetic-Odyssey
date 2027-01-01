namespace SyntheticOdyssey.Core;

/// <summary>Numbers of the loot: how often the pet finds something, and what.</summary>
public sealed record LootTuning
{
    /// <summary>Fights to win before it searches what is left of the enemy.</summary>
    public int MinWins { get; init; } = 2;
    public int MaxWins { get; init; } = 3;

    /// <summary>What one search gives.</summary>
    public int MinScrap { get; init; } = 1;
    public int MaxScrap { get; init; } = 4;
    public double ItemChance { get; init; } = 0.35;
    public double CoreChance { get; init; } = 0.015;

    /// <summary>Chance that an item found in a search is a unique weapon. The events give them more often.</summary>
    public double UniqueChance { get; init; } = 0.0003;

    /// <summary>Part added to the chance of an item by each point of luck, and to the weight of each rarity.</summary>
    public double ItemsPerLuck { get; init; } = 0.005;
    public IReadOnlyList<double> RarityWeights { get; init; } = [73, 21, 5, 1];
    public IReadOnlyList<double> RarityPerLuck { get; init; } = [0, 0.005, 0.01, 0.015];

    /// <summary>Chance of each set compared with the others, and level from which it appears.</summary>
    public IReadOnlyDictionary<string, (double Weight, int Level)> Sets { get; init; } = new Dictionary<string, (double, int)>
    {
        [Looks.Base] = (30, 1), [Looks.Salvage] = (22, 1), [Looks.Military] = (35, 10), [Looks.Prototype] = (30, 20),
    };

    /// <summary>The same for each mismatched piece.</summary>
    public double LooseWeight { get; init; } = 8;

    /// <summary>Time without the pet.</summary>
    public double AwayScrapPerHour { get; init; } = 8;
    public double AwayItemsPerHour { get; init; } = 1;
    public double AwayCreditsPerHour { get; init; } = 20;
}

/// <summary>What an event gives when it goes well.</summary>
/// <param name="ExtraLuck">Added to the luck of the pet for the rarity of the item.</param>
/// <param name="UniqueChance">Chance of a unique weapon instead of the item.</param>
public sealed record Reward(int MinScrap, int MaxScrap, double ItemChance, double CoreChance, int ExtraLuck, int MinCredits = 0, int MaxCredits = 0, double UniqueChance = 0);

/// <summary>Finds treasures: the pet searches the remains of the glitches it beats.</summary>
public sealed class Loot
{
    private readonly LootTuning _tuning;
    private readonly Progress _progress;
    private readonly Inventory _inventory;
    private readonly Random _random;
    private int _winsLeft;
    private bool _found;

    public Loot(LootTuning tuning, Progress progress, Inventory inventory, Random random)
    {
        (_tuning, _progress, _inventory, _random) = (tuning, progress, inventory, random);
        _winsLeft = NextWins();
    }

    /// <summary>Something was found, and is already in the inventory.</summary>
    public event Action<Find>? Found;

    public void Step(Pet pet)
    {
        if (pet.Action == PetAction.Dig)
        {
            if (_found || pet.ActionTime < Pet.DigFindTime) return;
            _found = true;
            _winsLeft = NextWins();
            var item = !Lucky(_tuning.ItemChance) ? null : Lucky(_tuning.UniqueChance) ? RollUnique() : Roll();
            Found?.Invoke(_inventory.Receive(_random.Next(_tuning.MinScrap, _tuning.MaxScrap + 1), _random.NextDouble() < _tuning.CoreChance ? 1 : 0, item));
            return;
        }
        // When something interrupts it, it searches again as soon as it can.
        if (_winsLeft > 0 || !pet.Powered || pet.Action != PetAction.Idle || pet.ActionTime < 1) return;
        _found = false;
        pet.Dig();
    }

    public void FightWon() => _winsLeft--;

    /// <summary>The reward of an event.</summary>
    /// <param name="share">Part of it that was earned, from 0 to 1. The odds of the high rarities follow it. There is always some scrap.</param>
    public Find Give(Reward reward, double share = 1)
    {
        int scrap = Math.Max(1, (int)Math.Round(_random.Next(reward.MinScrap, reward.MaxScrap + 1) * share));
        int credits = (int)Math.Round(_random.Next(reward.MinCredits, reward.MaxCredits + 1) * share);
        var item = _random.NextDouble() < reward.UniqueChance * share ? RollUnique()
            : _random.NextDouble() < reward.ItemChance * share ? Roll((int)(reward.ExtraLuck * share)) : null;
        var find = _inventory.Receive(scrap, _random.NextDouble() < reward.CoreChance * share ? 1 : 0, item, credits);
        Found?.Invoke(find);
        return find;
    }

    /// <summary>What it found without the owner.</summary>
    /// <param name="counted">The time that earns something.</param>
    public IReadOnlyList<Find> ComeBack(TimeSpan counted)
    {
        var finds = new List<Find>();
        int scrap = Whole(_tuning.AwayScrapPerHour), credits = Whole(_tuning.AwayCreditsPerHour);
        if (scrap + credits > 0) finds.Add(_inventory.Receive(scrap, 0, credits: credits));
        for (int items = Whole(_tuning.AwayItemsPerHour); items > 0; items--) finds.Add(_inventory.Receive(0, 0, Roll()));
        return finds;

        // Rounded up or down at random, so that many short breaks earn as much as a long one.
        int Whole(double perHour) => (int)(counted.TotalHours * perHour + _random.NextDouble());
    }

    private int Luck => _inventory.Total(_progress.Stats).Luck;

    private bool Lucky(double chance) => _random.NextDouble() < chance * (1 + Luck * _tuning.ItemsPerLuck);

    /// <summary>One that the pet does not have yet, as long as there is one.</summary>
    private Item RollUnique()
    {
        var owned = _inventory.Worn.Concat(_inventory.Bag).Select(item => item.Look).ToHashSet();
        var looks = Looks.Uniques.Where(look => !owned.Contains(look)).ToList();
        if (looks.Count == 0) looks.AddRange(Looks.Uniques);
        return new Item(_inventory.Tuning, Slot.Weapon, looks[_random.Next(looks.Count)], Rarity.Unique);
    }

    /// <summary>Something for the merchant to sell.</summary>
    /// <param name="weights">Chance of each rarity compared with the others. Luck does not change it.</param>
    internal Item RollFor(IReadOnlyList<double> weights) =>
        (Rarity)Pick([.. weights]) is var rarity && rarity == Rarity.Unique ? RollUnique() : Roll(rarity);

    private Item Roll(int extraLuck = 0)
    {
        int luck = Luck + extraLuck;
        return Roll((Rarity)Pick([.. _tuning.RarityWeights.Select((weight, i) => weight * (1 + luck * _tuning.RarityPerLuck[i]))]));
    }

    private Item Roll(Rarity rarity)
    {
        var slot = (Slot)_random.Next(5);
        int look = Pick([.. Looks.All.Select(l => WeightOf(l, slot))]);
        return new Item(_inventory.Tuning, slot, Looks.All[look], rarity, 0, (WeaponType)_random.Next(Weapon.All.Count), (Skill)_random.Next(Enum.GetValues<Skill>().Length));
    }

    private double WeightOf(Look look, Slot slot)
    {
        if (!look.Set) return look.Only == slot ? _tuning.LooseWeight : 0;
        return _tuning.Sets.TryGetValue(look.Id, out var set) && _progress.Level >= set.Level ? set.Weight : 0;
    }

    private int Pick(double[] weights)
    {
        double at = _random.NextDouble() * weights.Sum();
        for (int i = 0; i < weights.Length; i++)
            if (weights[i] > 0 && (at -= weights[i]) < 0) return i;
        return Array.FindLastIndex(weights, weight => weight > 0);
    }

    private int NextWins() => _random.Next(_tuning.MinWins, _tuning.MaxWins + 1);
}
