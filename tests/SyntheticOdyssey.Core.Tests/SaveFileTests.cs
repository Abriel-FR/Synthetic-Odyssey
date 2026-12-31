namespace SyntheticOdyssey.Core.Tests;

public sealed class SaveFileTests : IDisposable
{
    private readonly string _folder = Path.Combine(Path.GetTempPath(), "SyntheticOdyssey-" + Guid.NewGuid());
    private SaveFile File => new(_folder);

    public void Dispose()
    {
        if (Directory.Exists(_folder)) Directory.Delete(_folder, recursive: true);
    }

    [Fact]
    public void There_is_no_save_at_the_first_launch() => Assert.Null(File.Load());

    [Fact]
    public void Gives_back_what_was_saved()
    {
        var data = new SaveData { Settings = new Settings { PetName = "Zoé 🤖", Screen = @"\\.\DISPLAY2", Sounds = true }, PetPosition = 0.25, Progress = new SavedProgress { Level = 7, Xp = 120 }, LastSeen = DateTimeOffset.UtcNow, StatsPlace = new SavedPlace { Left = -300, Top = 40.5 } };
        File.Write(new SaveData());
        File.Write(data);
        Assert.Equal(data, File.Load());
        Assert.Equal(["save.backup.json", "save.json"], Directory.GetFiles(_folder).Select(Path.GetFileName).Order());
    }

    [Fact]
    public void Gives_back_the_equipment()
    {
        var gear = new SavedGear { Scrap = 12, Cores = 3, Worn = [new SavedItem { Slot = 3, Look = "salvage", Rarity = 2, Upgrade = 4, Locked = true }], Bag = [new SavedItem { Look = "oni", New = true }] };
        File.Write(new SaveData { Gear = gear });
        Assert.Equivalent(gear, File.Load()!.Gear, strict: true);
    }

    [Fact]
    public void Starting_over_keeps_the_settings_and_a_copy()
    {
        var before = new SaveData { Settings = new Settings { PetName = "Bolt" }, Progress = new SavedProgress { Level = 7, Xp = 3 }, Gear = new SavedGear { Scrap = 5 }, LastSeen = DateTimeOffset.UtcNow };
        File.Write(before);
        string text = System.IO.File.ReadAllText(File.FilePath);
        File.Reset(before.StartOver());
        Assert.Equal(new SaveData { Settings = before.Settings }, File.Load());
        Assert.Equal(text, System.IO.File.ReadAllText(Path.Combine(_folder, "save.before-reset.json")));
    }

    [Theory]
    [InlineData("")]
    [InlineData("{ \"Version\": 1, \"Sett")]
    [InlineData("null")]
    [InlineData("{ \"Settings\": null }")]
    [InlineData("{ \"PetPosition\": 7 }")]
    [InlineData("{ \"Progress\": null }")]
    [InlineData("{ \"Progress\": { \"Level\": 0 } }")]
    [InlineData("\0\0\0\0")]
    public void Sets_an_unreadable_save_aside(string text)
    {
        Directory.CreateDirectory(_folder);
        System.IO.File.WriteAllText(File.FilePath, text);
        Assert.Null(File.Load());
        Assert.Equal(text, System.IO.File.ReadAllText(Path.Combine(_folder, "save.broken.json")));
        Assert.False(System.IO.File.Exists(File.FilePath));
    }

    [Fact]
    public void An_unreadable_save_is_replaced_by_the_backup()
    {
        var older = new SaveData { Progress = new SavedProgress { Level = 4 } };
        File.Write(older);
        File.Write(new SaveData { Progress = new SavedProgress { Level = 5 } });
        System.IO.File.WriteAllText(File.FilePath, "\0\0\0");
        Assert.Equal(older, File.Load());
        Assert.Equal(older, File.Load()); // even when the game stopped before it saved again
        File.Write(older); // and the game goes on
        Assert.Equal(older, File.Load());
    }

    [Fact]
    public void A_draft_left_by_a_power_cut_is_ignored()
    {
        File.Write(new SaveData { PetPosition = 0.2 });
        System.IO.File.WriteAllText(File.FilePath + ".tmp", "{ \"Vers");
        Assert.Equal(0.2, File.Load()!.PetPosition);
        File.Write(new SaveData { PetPosition = 0.3 });
        Assert.Equal(0.3, File.Load()!.PetPosition);
    }

    [Fact]
    public void Reads_a_save_from_before_the_levels()
    {
        Directory.CreateDirectory(_folder);
        System.IO.File.WriteAllText(File.FilePath, """
            { "Version": 1, "Settings": { "PetName": "Ody", "Screen": "", "Sounds": false }, "PetPosition": 0.455 }
            """);
        Assert.Equal(new SaveData { PetPosition = 0.455 }, File.Load());
    }

    [Fact]
    public void Missing_values_get_their_default()
    {
        Directory.CreateDirectory(_folder);
        System.IO.File.WriteAllText(File.FilePath, """{ "Settings": { "PetName": "Bolt" } }""");
        Assert.Equal(new SaveData { Settings = new Settings { PetName = "Bolt" } }, File.Load());
    }
}
