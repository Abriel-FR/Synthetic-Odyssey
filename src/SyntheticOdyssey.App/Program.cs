using System.IO;
using System.Windows;
using System.Windows.Interop;
using System.Windows.Media;
using SyntheticOdyssey.Core;

namespace SyntheticOdyssey.App;

/// <summary>
/// Options: --data followed by a folder keeps another save there, for a second pet that does not touch the first.
/// To see fights: --fight (one after another, with a short reboot), --lose (the pet loses the first time it is hit).
/// With these two, nothing the pet earns is saved.
/// For measuring: --idle (never walks), --walk (never rests), --paused (starts paused),
/// --software and --hardware (who draws: the CPU or the graphics card).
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

        if (!args.Contains("--hardware"))
            RenderOptions.ProcessRenderMode = RenderMode.SoftwareOnly;

        var tuning = new PetTuning();
        if (args.Contains("--idle")) tuning = tuning with { MinRest = 1e9, MaxRest = 1e9 };
        if (args.Contains("--walk")) tuning = tuning with { MinRest = 0, MaxRest = 0.05, MinWalk = 1e9, MaxWalk = 1e9 };

        var combat = new CombatTuning();
        if (args.Contains("--fight")) combat = combat with { MinCalm = 0, MaxCalm = 0.5, MinReboot = 3, MaxReboot = 3 };
        var progress = new ProgressTuning();
        if (args.Contains("--lose"))
            progress = progress with { FirstLevel = progress.FirstLevel with { Health = 1 }, PerLevel = progress.PerLevel with { Health = 0 } };
        bool trial = args.Contains("--fight") || args.Contains("--lose");
        if (args.Contains("--idle") || args.Contains("--walk")) combat = combat with { MinCalm = 1e9, MaxCalm = 1e9 };

        var app = new Application { ShutdownMode = ShutdownMode.OnExplicitShutdown };
        var file = new SaveFile(folder);
        var data = file.Load();
        if (data is null)
        {
            data = new SaveData();
            var welcome = new SettingsWindow(data.Settings, firstLaunch: true, chosen => file.Write(data = data with { Settings = chosen }));
            welcome.ShowDialog();
            if (!welcome.Saved) return;
        }
        if (otherFolder is null) Autostart.Refresh();

        app.ShutdownMode = ShutdownMode.OnMainWindowClose;
        app.Run(new PetWindow(tuning, combat, progress, file, data, args.Contains("--paused"), trial));
    }
}
