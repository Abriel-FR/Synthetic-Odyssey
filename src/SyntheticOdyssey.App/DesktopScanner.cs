using System.Runtime.InteropServices;
using System.Text;
using SyntheticOdyssey.Core;
using static SyntheticOdyssey.App.NativeMethods;

namespace SyntheticOdyssey.App;

/// <summary>
/// Reads the open windows and the screen of the pet, without the taskbar.
/// The map stays the same object until something moves.
/// </summary>
internal sealed class DesktopScanner(Screen screen, double petHeight)
{
    private const double SecondsBetweenScans = 0.25;

    private readonly StringBuilder _className = new(64);
    private readonly List<ScreenWindow> _shown = [];
    private List<DesktopWindow> _found = [];
    private Screen _screen = screen;
    private double _sinceScan;
    private DesktopMap? _map;

    /// <summary>True when a game, a video or a presentation fills the screen of the pet.</summary>
    public bool FullScreen { get; private set; }

    /// <param name="ridden">The window under the pet, checked on every call because it may be moving.</param>
    public DesktopMap Read(double seconds, nint ridden)
    {
        _sinceScan += seconds;
        if (_map is null || _sinceScan >= SecondsBetweenScans) return Scan();
        if (ridden == 0 || _map.FindWindow(ridden) is not { } known) return _map;

        if (!IsWalkable(ridden, out var now)) return Scan();
        if (now == known) return _map;
        return _map = new DesktopMap(_map.Area, [.. _map.Windows.Select(w => w.Id == ridden ? new DesktopWindow(ridden, now) : w)], petHeight);
    }

    private DesktopMap Scan()
    {
        _sinceScan = 0;
        _found = new List<DesktopWindow>(_found.Count);
        _shown.Clear();
        EnumWindows((hwnd, _) =>
        {
            if (!IsWalkable(hwnd, out var bounds)) return true;
            _found.Add(new DesktopWindow(hwnd, bounds));
            _shown.Add(new ScreenWindow(bounds,
                StaysOnTop: (GetWindowLongW(hwnd, GwlExStyle) & WsExTopmost) != 0,
                HasTitleBar: (GetWindowLongW(hwnd, GwlStyle) & WsCaption) == WsCaption));
            return true;
        }, 0);

        _screen = Screens.Read(_screen.Handle) ?? _screen;
        var area = _screen.Area;
        FullScreen = Core.FullScreen.IsActive(_screen.Bounds, area, _shown);

        if (_map is null || _map.Area != area || !_map.Windows.SequenceEqual(_found))
            _map = new DesktopMap(area, _found, petHeight);
        return _map;
    }

    /// <summary>Keeps normal application windows: not menus, tooltips, overlays, the desktop or the taskbar.</summary>
    private bool IsWalkable(nint hwnd, out Box bounds)
    {
        bounds = default;
        if (!IsWindowVisible(hwnd) || IsIconic(hwnd) || GetWindowTextLengthW(hwnd) == 0) return false;
        if ((GetWindowLongW(hwnd, GwlExStyle) & (WsExToolWindow | WsExTransparent | WsExNoActivate)) != 0) return false;
        if (DwmGetWindowAttribute(hwnd, DwmwaCloaked, out int cloaked, sizeof(int)) == 0 && cloaked != 0) return false;

        _className.Clear();
        GetClassNameW(hwnd, _className, _className.Capacity);
        if (_className.ToString() is "Progman" or "WorkerW" or "Shell_TrayWnd" or "Windows.UI.Core.CoreWindow") return false;

        if (DwmGetWindowAttribute(hwnd, DwmwaExtendedFrameBounds, out Rect rect, Marshal.SizeOf<Rect>()) != 0) return false;
        bounds = Screens.ToBox(rect);
        return bounds.Width >= 100 && bounds.Height >= 40;
    }
}
