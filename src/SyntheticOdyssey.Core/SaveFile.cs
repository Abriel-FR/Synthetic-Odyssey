using System.Text.Json;
using System.Text.Json.Serialization;

namespace SyntheticOdyssey.Core;

// Settings and SaveData use "set" and not "init": with "init", the generated JSON reader replaces the default
// of a value missing from an older save by 0 or null.

/// <summary>What the owner chooses. Starting with Windows is not here: Windows itself remembers it.</summary>
public sealed record Settings
{
    public const int MaxNameLength = 20;

    public string PetName { get; set; } = "Ody";

    /// <summary>Windows name of the screen the pet lives on, or empty for the main one.</summary>
    public string Screen { get; set; } = "";

    public bool Sounds { get; set; }
}

public sealed record SavedProgress
{
    public int Level { get; set; } = 1;
    public int Xp { get; set; }
}

/// <summary>What the pet wears and carries. <see cref="Inventory"/> checks it, so that one unknown piece does not lose the whole save.</summary>
public sealed record SavedGear
{
    public int Scrap { get; set; }
    public int Cores { get; set; }
    public int Credits { get; set; }

    /// <summary>Seconds left of each boost. Null in a save from before the merchant.</summary>
    public List<double>? Boosts { get; set; }

    /// <summary>Rank of each ability. Null in a save from before them.</summary>
    public List<int>? Abilities { get; set; }
    public List<SavedItem?>? Worn { get; set; }
    public List<SavedItem?>? Bag { get; set; }
}

public sealed record SavedItem
{
    public int Slot { get; set; }
    public string? Look { get; set; }
    public int Rarity { get; set; }
    public int Upgrade { get; set; }

    /// <summary>Of a weapon. A save from before the other types only has blades.</summary>
    public int WeaponType { get; set; }

    /// <summary>Of a module. Null for another piece, and in a save from before the skills.</summary>
    public int? Skill { get; set; }
    public bool Locked { get; set; }
    public bool New { get; set; }
}

/// <summary>A place on the screen, in pixels.</summary>
public sealed record SavedPlace
{
    public double Left { get; set; }
    public double Top { get; set; }
}

/// <summary>Everything kept between two launches.</summary>
public sealed record SaveData
{
    public int Version { get; set; } = 1;
    public Settings Settings { get; set; } = new();

    /// <summary>Where the pet was, from 0 (left of the screen) to 1 (right).</summary>
    public double PetPosition { get; set; } = 0.5;

    public SavedProgress Progress { get; set; } = new();

    /// <summary>Null in a save from before the loot: the pet then starts with its first equipment.</summary>
    public SavedGear? Gear { get; set; }

    /// <summary>When the pet was last running, or null in a save from before the levels.</summary>
    public DateTimeOffset? LastSeen { get; set; }

    /// <summary>Where the owner dragged the stats, or null to open them above the pet.</summary>
    public SavedPlace? StatsPlace { get; set; }

    /// <summary>The same settings with a new pet: level 1, first equipment, nothing in the bag.</summary>
    public SaveData StartOver() => this with { Progress = new SavedProgress(), Gear = null, LastSeen = null };

    internal bool IsValid =>
        Settings is { PetName: not null, Screen: not null }
        && PetPosition is >= 0 and <= 1
        && Progress is { Level: >= 1 and <= 1000, Xp: >= 0 and <= 1_000_000_000 };
}

/// <summary>
/// The save on disk. A crash or a power cut while writing never damages it: the new save is complete on the disk
/// before it takes the place of the old one, which stays as save.backup.json.
/// </summary>
public sealed class SaveFile(string folder)
{
    public string FilePath { get; } = Path.Combine(folder, "save.json");
    private string BackupPath { get; } = Path.Combine(folder, "save.backup.json");

    /// <summary>
    /// The save, or null when there is none. An unreadable save is set aside as save.broken.json
    /// instead of being overwritten, and the backup is used.
    /// </summary>
    public SaveData? Load()
    {
        if (!File.Exists(FilePath)) return null;
        if (Read(FilePath) is { } data) return data;
        File.Copy(FilePath, Path.Combine(folder, "save.broken.json"), overwrite: true);
        var backup = File.Exists(BackupPath) ? Read(BackupPath) : null;
        // At once: without a save, a game that stops before its next one would start again from level 1.
        if (backup is null) File.Delete(FilePath);
        else File.Move(WriteDraft(backup), FilePath, overwrite: true);
        return backup;
    }

    private static SaveData? Read(string path)
    {
        try
        {
            var data = JsonSerializer.Deserialize(File.ReadAllText(path), SaveJson.Default.SaveData);
            return data is { IsValid: true } ? data : null;
        }
        catch (JsonException) { return null; }
    }

    public void Write(SaveData data)
    {
        Directory.CreateDirectory(folder);
        string draft = WriteDraft(data);
        if (File.Exists(FilePath)) File.Copy(FilePath, BackupPath, overwrite: true);
        File.Move(draft, FilePath, overwrite: true);
    }

    /// <summary>Writes the save of a pet that starts over, and keeps the one before as save.before-reset.json.</summary>
    public void Reset(SaveData data)
    {
        if (File.Exists(FilePath)) File.Copy(FilePath, Path.Combine(folder, "save.before-reset.json"), overwrite: true);
        Write(data);
    }

    private string WriteDraft(SaveData data)
    {
        string draft = FilePath + ".tmp";
        using var stream = File.Create(draft);
        JsonSerializer.Serialize(stream, data, SaveJson.Default.SaveData);
        stream.Flush(flushToDisk: true); // otherwise a power cut could leave an empty file under the final name
        return draft;
    }
}

[JsonSourceGenerationOptions(WriteIndented = true)]
[JsonSerializable(typeof(SaveData))]
internal sealed partial class SaveJson : JsonSerializerContext;
