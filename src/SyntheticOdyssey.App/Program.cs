using System.IO;
using System.Windows;
using System.Windows.Interop;
using System.Windows.Media;
using SyntheticOdyssey.Core;

namespace SyntheticOdyssey.App;

/// <summary>
/// Options: --data followed by a folder keeps another save there, for a second pet that does not touch the first.
/// To see fights: --fight (one after another, with a short reboot), --lose (the pet loses the first time it is hit).
/// To see loot: --loot (short pauses between fights, an item after each one, of any set).
/// To see an event again and again: its name, such as --merchant, which also gives credits. --uniques puts the five unique weapons in the bag.
/// To see the abilities: --abilities gives them all at level 30, without fights nor events, and the pet uses them often. Add --fight for the parry, or --thief for the tackle.
/// With all of these, nothing the pet earns is saved.
/// For measuring: --idle (never walks), --walk (never rests), --paused (starts paused).
/// </summary>
public static class Program
{
    [STAThread]
    public static void Main(string[] args)
    {
        int option = Array.IndexOf(args, "--data");
        string? otherFolder = option >= 0 && option + 1 < args.Length ? Path.GetFullPath(args[option + 1]) : null;
        string folder = otherFolder ?? Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "SyntheticOdyssey");

        string mutexName = @"Local\SyntheticOdyssey" + otherFolder?.ToUpperInvariant().Replace('\\', '/');
        using var onlyOne = new Mutex(true, mutexName, out bool isFirst);
        if (!isFirst) return;

        // The graphics card would cost more memory than the settings and the stats are worth.
        RenderOptions.ProcessRenderMode = RenderMode.SoftwareOnly;

        var tuning = new PetTuning();
        if (args.Contains("--idle")) tuning = tuning with { MinRest = 1e9, MaxRest = 1e9 };
        if (args.Contains("--walk")) tuning = tuning with { MinRest = 0, MaxRest = 0.05, MinWalk = 1e9, MaxWalk = 1e9 };

        bool abilities = args.Contains("--abilities");
        if (abilities)
            tuning = tuning with { MinStrollDash = 15, MaxStrollDash = 25, HighWindowChance = 1, CeilingChance = 1, MinHang = 8, MaxHang = 14, HangEvery = 6, MinRest = 0.5, MaxRest = 1.5 };

        var combat = new CombatTuning();
        if (args.Contains("--fight")) combat = combat with { MinCalm = 0, MaxCalm = 0.5, MinReboot = 3, MaxReboot = 3 };
        bool uniques = args.Contains("--uniques");
        if (uniques) combat = combat with { MinCalm = 8, MaxCalm = 10, MinReboot = 3, MaxReboot = 3 }; // time to open the bag between two fights
        var progress = new ProgressTuning();
        if (args.Contains("--lose"))
            progress = progress with { FirstLevel = progress.FirstLevel with { Health = 1 }, PerLevel = progress.PerLevel with { Health = 0 } };
        var items = args.Contains("--lose") ? ItemTuning.Nothing : new ItemTuning();
        var loot = new LootTuning();
        if (args.Contains("--loot"))
        {
            combat = combat with { MinCalm = 7, MaxCalm = 8, MinReboot = 3, MaxReboot = 3 };
            loot = loot with { MinWins = 1, MaxWins = 1, ItemChance = 1, Sets = loot.Sets.ToDictionary(set => set.Key, set => (set.Value.Weight, 1)) };
        }
        var props = new PropTuning();
        int place = Array.IndexOf(["--scrapyard", "--alley", "--laboratory"], args.FirstOrDefault(arg => arg is "--scrapyard" or "--alley" or "--laboratory"));
        if (place >= 0)
            props = props with { PlaceLevels = [.. props.PlaceLevels.Select((_, i) => i <= place ? 1 : int.MaxValue)], MinReplace = 3, MaxReplace = 6, MinPetBreak = 10, MaxPetBreak = 20 };
        EventKind? tried = Enum.GetValues<EventKind>().Cast<EventKind?>().FirstOrDefault(kind => args.Contains("--" + kind.ToString()!.ToLowerInvariant()));
        bool trial = uniques || abilities || place >= 0 || tried is not null || args.Contains("--loot") || args.Contains("--fight") || args.Contains("--lose");
        if (args.Contains("--idle") || args.Contains("--walk") || abilities && !args.Contains("--fight")) combat = combat with { MinCalm = 1e9, MaxCalm = 1e9 };

        // Nothing cuts a move, unless it is asked for.
        var events = new EventTuning();
        if (abilities)
        {
            props = props with { MinPetBreak = 1e9, MaxPetBreak = 1e9 };
            if (tried is null) events = events with { MinWait = 1e9, MaxWait = 1e9 };
        }

        var app = new Application { ShutdownMode = ShutdownMode.OnExplicitShutdown };
        var file = new SaveFile(folder);
        var data = file.Load();
        if (data is null)
        {
            data = new SaveData();
            var welcome = new SettingsWindow(data.Settings, chosen => file.Write(data = data with { Settings = chosen }));
            welcome.ShowDialog();
            if (!welcome.Saved) return;
        }
        if (tried == EventKind.Merchant) data = data with { Gear = (data.Gear ?? new SavedGear()) with { Credits = 5000 } };
        if (abilities) data = data with { Progress = new SavedProgress { Level = 30 }, Gear = (data.Gear ?? new SavedGear()) with { Abilities = [.. AbilityInfo.All.Select(_ => AbilityInfo.MaxRank)] } };
        if (uniques)
            data = data with { Gear = (data.Gear ?? new SavedGear()) with { Bag = [.. Looks.Uniques.Select(look => new SavedItem { Slot = (int)Slot.Weapon, Look = look.Id, Rarity = (int)Rarity.Unique, New = true }), .. data.Gear?.Bag ?? []] } };
        if (otherFolder is null) Autostart.Refresh();

        string pictures = otherFolder ?? Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "SyntheticOdyssey");
        var pet = new PetWindow(new Wardrobe(Path.Combine(pictures, "Outfit")), new GameTuning(tuning, combat, progress, items, loot, props, events), file, data, args.Contains("--paused"), trial, tried);
        pet.Closed += app.Shutdown;
        app.Run();
    }
}
