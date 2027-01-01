namespace SyntheticOdyssey.Core;

/// <summary>
/// What the pet visibly wears, always complete. Each name is a set ("base", "salvage", "military", "prototype"),
/// or a piece that belongs to no set: heads "drifter", "diver", "oni"; torsos "courier", "reactor", "officer";
/// legs "cargos", "loader", "duelist". The module, the rarity and the upgrades do not show.
/// </summary>
/// <param name="Weapon">The style of the weapon, or the name of a unique one: "afterimage", "supernova", "thunderclap", "lastword", "twinleeches".</param>
public sealed record Outfit(string Helmet, string Torso, string Legs, string Weapon, WeaponType WeaponType = WeaponType.Blade)
{
    public static readonly Outfit Base = new("base", "base", "base", "base");
}
