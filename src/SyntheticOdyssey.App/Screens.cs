using System.Runtime.InteropServices;
using SyntheticOdyssey.Core;
using static SyntheticOdyssey.App.NativeMethods;

namespace SyntheticOdyssey.App;

/// <param name="Name">Name given by Windows, such as \\.\DISPLAY1.</param>
/// <param name="Bounds">The whole screen.</param>
/// <param name="Area">The screen without the taskbar.</param>
/// <param name="Scale">1 for a display scale of 100 %.</param>
internal readonly record struct Screen(nint Handle, string Name, Box Bounds, Box Area, bool IsMain, double Scale);

internal static class Screens
{
    public static List<Screen> All()
    {
        var screens = new List<Screen>();
        EnumDisplayMonitors(0, 0, (monitor, _, _, _) =>
        {
            if (Read(monitor) is { } screen) screens.Add(screen);
            return true;
        }, 0);
        return screens;
    }

    /// <summary>The screen with this name, or the main one when it is not plugged in.</summary>
    public static Screen Find(string name)
    {
        var all = All();
        foreach (var screen in all)
            if (screen.Name == name) return screen;
        foreach (var screen in all)
            if (screen.IsMain) return screen;
        return Read(MonitorFromPoint(default, 1)) ?? new Screen(0, "", new Box(0, 0, 1920, 1080), new Box(0, 0, 1920, 1032), true, 1);
    }

    /// <summary>Null when the screen was unplugged.</summary>
    public static Screen? Read(nint monitor)
    {
        var info = new MonitorInfo { Size = Marshal.SizeOf<MonitorInfo>() };
        if (!GetMonitorInfoW(monitor, ref info)) return null;
        double scale = GetDpiForMonitor(monitor, 0, out uint dpi, out _) == 0 ? dpi / 96.0 : 1;
        return new Screen(monitor, info.Device, ToBox(info.Monitor), ToBox(info.Work), (info.Flags & 1) != 0, scale);
    }

    public static Box ToBox(Rect r) => new(r.Left, r.Top, r.Right, r.Bottom);
}
