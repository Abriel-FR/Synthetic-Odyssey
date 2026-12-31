namespace SyntheticOdyssey.Core;

/// <summary>
/// What the pet visibly wears, always complete. Each name is a set ("base", "salvage", "military", "prototype"),
/// or a piece that belongs to no set: heads "drifter", "diver", "oni"; torsos "courier", "reactor", "officer";
/// legs "cargos", "loader", "duelist". The module, the rarity and the upgrades do not show.
/// </summary>
public sealed record Outfit(string Helmet, string Torso, string Legs, string Weapon)
{
    public static readonly Outfit Base = new("base", "base", "base", "base");
}
