using System.Windows;
using System.Windows.Interop;
using System.Windows.Media;
using SyntheticOdyssey.Core;

namespace SyntheticOdyssey.App;

/// <summary>
/// Options, all meant for measuring: --idle (never walks), --walk (never rests),
/// --software and --hardware (who draws: the CPU or the graphics card).
/// </summary>
public static class Program
{
    [STAThread]
    public static void Main(string[] args)
    {
        using var onlyOne = new Mutex(true, @"Local\SyntheticOdyssey", out bool isFirst);
        if (!isFirst) return;

        if (!args.Contains("--hardware"))
            RenderOptions.ProcessRenderMode = RenderMode.SoftwareOnly;

        var tuning = new PetTuning();
        if (args.Contains("--idle")) tuning = tuning with { MinRest = 1e9, MaxRest = 1e9 };
        if (args.Contains("--walk")) tuning = tuning with { MinRest = 0, MaxRest = 0.05, MinWalk = 1e9, MaxWalk = 1e9 };

        new Application().Run(new PetWindow(tuning));
    }
}
