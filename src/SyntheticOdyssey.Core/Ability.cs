using System.Globalization;

namespace SyntheticOdyssey.Core;

/// <summary>What the pet can learn. The numbers are in the save: never change them.</summary>
public enum Ability { Dash = 0, Parry = 1, DoubleJump = 2, GrapplingHook = 3, Thrusters = 4, MagneticBoots = 5 }

/// <summary>
/// Every number of the abilities to unlock. The level of the pet makes one available, then cores unlock it and improve it.
/// </summary>
/// <param name="Level">From which level it can be unlocked.</param>
/// <param name="Cores">Price of the first rank. The second one costs twice that, and the third one three times.</param>
/// <param name="Values">What each rank gives, in the unit of <paramref name="Effect"/>. Pixels are at 100 % display scale.</param>
/// <param name="Effect">Says what a rank gives, with the value in the place of {0}.</param>
public sealed record AbilityInfo(Ability Ability, string Name, int Level, int Cores, IReadOnlyList<double> Values, string Text, string Effect)
{
    public const int MaxRank = 3;

    /// <summary>In the order in which they become available.</summary>
    public static readonly IReadOnlyList<AbilityInfo> All =
    [
        new(Ability.Dash, "Dash", 5, 4, [9, 7, 5], "Moves in a flash, and tackles a thief that runs away.", "Ready again after {0} s"),
        new(Ability.Parry, "Parry", 8, 5, [0.12, 0.18, 0.25], "Has a chance to block the whole attack of an enemy.", "Blocks {0:P0} of the attacks"),
        new(Ability.DoubleJump, "Double Jump", 12, 6, [430, 490, 550], "Jumps again in the air, to get onto higher windows.", "Reaches windows {0} px high"),
        new(Ability.GrapplingHook, "Grappling Hook", 16, 8, [600, 750, 900], "Throws a cable to the edge of a high window and pulls itself up.", "Reaches windows {0} px high"),
        new(Ability.Thrusters, "Thrusters", 20, 10, [1.5, 2.5, 4], "Glides down when a window slips away under its feet.", "Flies for {0} s"),
        new(Ability.MagneticBoots, "Magnetic Boots", 25, 12, [1, 1.4, 1.8], "Walks upside down under the windows.", "Walks at {0:P0} of its speed"),
    ];

    private static readonly NumberFormatInfo Numbers = new() { PercentPositivePattern = 1 }; // 12%, whatever the language of the PC

    public static AbilityInfo Of(Ability ability) => All.First(info => info.Ability == ability);

    /// <summary>Cores to go from the rank before to this one, from 1 to <see cref="MaxRank"/>.</summary>
    public int CostOf(int rank) => Cores * rank;

    /// <summary>What this rank gives, for the menu.</summary>
    public string RankText(int rank) => string.Format(Numbers, Effect, Values[rank - 1]);
}

/// <summary>The abilities of a pet, each one with its rank. <see cref="Inventory"/> has the cores that raise them.</summary>
public sealed class Abilities
{
    private readonly int[] _ranks = new int[AbilityInfo.All.Count];

    /// <param name="saved">The ranks in the order of the numbers of the abilities, or null for a new pet.</param>
    public Abilities(IReadOnlyList<int>? saved = null)
    {
        for (int i = 0; i < _ranks.Length && i < saved?.Count; i++) _ranks[i] = Math.Clamp(saved[i], 0, AbilityInfo.MaxRank);
    }

    /// <summary>0 until it is unlocked, then up to <see cref="AbilityInfo.MaxRank"/>.</summary>
    public int RankOf(Ability ability) => _ranks[(int)ability];
    public bool Has(Ability ability) => RankOf(ability) > 0;

    /// <summary>What it gives at its current rank, or 0 until it is unlocked.</summary>
    public double ValueOf(Ability ability) => Has(ability) ? AbilityInfo.Of(ability).Values[RankOf(ability) - 1] : 0;

    internal void Raise(Ability ability) => _ranks[(int)ability]++;
    internal void Lower(Ability ability) => _ranks[(int)ability]--;
    internal List<int> Saved => [.. _ranks];
}
