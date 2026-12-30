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

/// <summary>Everything kept between two launches.</summary>
public sealed record SaveData
{
    public int Version { get; set; } = 1;
    public Settings Settings { get; set; } = new();

    /// <summary>Where the pet was, from 0 (left of the screen) to 1 (right).</summary>
    public double PetPosition { get; set; } = 0.5;
}

/// <summary>The save on disk. A crash while writing never damages the previous save.</summary>
public sealed class SaveFile(string folder)
{
    public string FilePath { get; } = Path.Combine(folder, "save.json");

    /// <summary>
    /// The save, or null when there is none. An unreadable save is set aside as save.broken.json
    /// instead of being overwritten.
    /// </summary>
    public SaveData? Load()
    {
        if (!File.Exists(FilePath)) return null;
        try
        {
            var data = JsonSerializer.Deserialize(File.ReadAllText(FilePath), SaveJson.Default.SaveData);
            if (data is { Settings: { PetName: not null, Screen: not null } } && data.PetPosition is >= 0 and <= 1) return data;
        }
        catch (JsonException) { }
        File.Move(FilePath, Path.Combine(folder, "save.broken.json"), overwrite: true);
        return null;
    }

    public void Write(SaveData data)
    {
        Directory.CreateDirectory(folder);
        string draft = FilePath + ".tmp";
        File.WriteAllText(draft, JsonSerializer.Serialize(data, SaveJson.Default.SaveData));
        File.Move(draft, FilePath, overwrite: true);
    }
}

[JsonSourceGenerationOptions(WriteIndented = true)]
[JsonSerializable(typeof(SaveData))]
internal sealed partial class SaveJson : JsonSerializerContext;
