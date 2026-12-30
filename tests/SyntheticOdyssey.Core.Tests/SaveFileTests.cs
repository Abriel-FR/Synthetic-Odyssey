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
        var data = new SaveData { Settings = new Settings { PetName = "Zoé 🤖", Screen = @"\\.\DISPLAY2", Sounds = true }, PetPosition = 0.25 };
        File.Write(new SaveData());
        File.Write(data);
        Assert.Equal(data, File.Load());
        Assert.Equal(["save.json"], Directory.GetFiles(_folder).Select(Path.GetFileName));
    }

    [Theory]
    [InlineData("")]
    [InlineData("{ \"Version\": 1, \"Sett")]
    [InlineData("null")]
    [InlineData("{ \"Settings\": null }")]
    [InlineData("{ \"PetPosition\": 7 }")]
    public void Sets_an_unreadable_save_aside(string text)
    {
        Directory.CreateDirectory(_folder);
        System.IO.File.WriteAllText(File.FilePath, text);
        Assert.Null(File.Load());
        Assert.Equal(text, System.IO.File.ReadAllText(Path.Combine(_folder, "save.broken.json")));
        Assert.False(System.IO.File.Exists(File.FilePath));
    }

    [Fact]
    public void Missing_values_get_their_default()
    {
        Directory.CreateDirectory(_folder);
        System.IO.File.WriteAllText(File.FilePath, """{ "Settings": { "PetName": "Bolt" } }""");
        Assert.Equal(new SaveData { Settings = new Settings { PetName = "Bolt" } }, File.Load());
    }
}
