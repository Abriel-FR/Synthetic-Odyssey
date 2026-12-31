namespace SyntheticOdyssey.Core;

/// <summary>Numbers of the loot: how often the pet finds something, and what.</summary>
public sealed record LootTuning
{
    /// <summary>Seconds between two treasures it digs up. The time only runs while the pet is there.</summary>
    public double MinDigDelay { get; init; } = 480;
    public double MaxDigDelay { get; init; } = 720;

    public int MinScrap { get; init; } = 3;
    public int MaxScrap { get; init; } = 8;
    public double DigItemChance { get; init; } = 0.2;
    public double DigCoreChance { get; init; } = 0.05;

    /// <summary>For each glitch beaten.</summary>
    public double GlitchItemChance { get; init; } = 0.015;

    /// <summary>Part added to the chance of an item by each point of luck, and to the weight of each rarity.</summary>
    public double ItemsPerLuck { get; init; } = 0.005;
    public IReadOnlyList<double> RarityWeights { get; init; } = [60, 28, 10, 2];
    public IReadOnlyList<double> RarityPerLuck { get; init; } = [0, 0.005, 0.01, 0.015];

    /// <summary>Chance of each set compared with the others, and level from which it appears.</summary>
    public IReadOnlyDictionary<string, (double Weight, int Level)> Sets { get; init; } = new Dictionary<string, (double, int)>
    {
        [Looks.Base] = (30, 1), [Looks.Salvage] = (22, 1), [Looks.Military] = (35, 10), [Looks.Prototype] = (30, 20),
    };

    /// <summary>The same for each mismatched piece.</summary>
    public double LooseWeight { get; init; } = 8;

    /// <summary>Time without the pet.</summary>
    public double AwayScrapPerHour { get; init; } = 4;
    public double AwayItemsPerHour { get; init; } = 0.25;
}

/// <summary>Finds treasures: the pet digs now and then, and glitches sometimes leave an item.</summary>
public sealed class Loot
{
    private readonly LootTuning _tuning;
    private readonly Progress _progress;
    private readonly Inventory _inventory;
    private readonly Random _random;
    private double _digIn;
    private bool _found;

    public Loot(LootTuning tuning, Progress progress, Inventory inventory, Random random)
    {
        (_tuning, _progress, _inventory, _random) = (tuning, progress, inventory, random);
        _digIn = NextDig();
    }

    /// <summary>Something was found, and is already in the inventory.</summary>
    public event Action<Find>? Found;

    public void Step(double seconds, Pet pet)
    {
        if (pet.Action == PetAction.Dig)
        {
            if (_found || pet.ActionTime < Pet.DigFindTime) return;
            _found = true;
            _digIn = NextDig();
            var item = Lucky(_tuning.DigItemChance) ? Roll() : null;
            Found?.Invoke(_inventory.Receive(_random.Next(_tuning.MinScrap, _tuning.MaxScrap + 1), _random.NextDouble() < _tuning.DigCoreChance ? 1 : 0, item));
            return;
        }
        // When something interrupts it, it digs again as soon as it can.
        if ((_digIn -= seconds) > 0 || !pet.Powered || pet.Action != PetAction.Idle || pet.ActionTime < 1) return;
        _found = false;
        pet.Dig();
    }

    /// <summary>A glitch was beaten.</summary>
    public void GlitchBeaten()
    {
        if (Lucky(_tuning.GlitchItemChance)) Found?.Invoke(_inventory.Receive(0, 0, Roll()));
    }

    /// <summary>What it found without the owner.</summary>
    /// <param name="counted">The time that earns something.</param>
    public IReadOnlyList<Find> ComeBack(TimeSpan counted)
    {
        var finds = new List<Find>();
        if (Whole(_tuning.AwayScrapPerHour) is > 0 and var scrap) finds.Add(_inventory.Receive(scrap, 0));
        for (int items = Whole(_tuning.AwayItemsPerHour); items > 0; items--) finds.Add(_inventory.Receive(0, 0, Roll()));
        return finds;

        // Rounded up or down at random, so that many short breaks earn as much as a long one.
        int Whole(double perHour) => (int)(counted.TotalHours * perHour + _random.NextDouble());
    }

    private int Luck => _inventory.Total(_progress.Stats).Luck;

    private bool Lucky(double chance) => _random.NextDouble() < chance * (1 + Luck * _tuning.ItemsPerLuck);

    private Item Roll()
    {
        var slot = (Slot)_random.Next(5);
        int luck = Luck;
        var rarity = (Rarity)Pick([.. _tuning.RarityWeights.Select((weight, i) => weight * (1 + luck * _tuning.RarityPerLuck[i]))]);
        int look = Pick([.. Looks.All.Select(l => WeightOf(l, slot))]);
        return new Item(_inventory.Tuning, slot, Looks.All[look], rarity);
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

    private double NextDig() => _tuning.MinDigDelay + _random.NextDouble() * (_tuning.MaxDigDelay - _tuning.MinDigDelay);
}
