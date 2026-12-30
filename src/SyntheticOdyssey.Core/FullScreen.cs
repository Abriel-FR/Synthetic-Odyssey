namespace SyntheticOdyssey.Core;

/// <param name="StaysOnTop">Always above normal windows, like a small floating video.</param>
/// <param name="HasTitleBar">False for a window that dropped its frame to fill the screen.</param>
public readonly record struct ScreenWindow(Box Bounds, bool StaysOnTop, bool HasTitleBar);

public static class FullScreen
{
    /// <summary>
    /// True when a game, a video or a presentation is the front window of the screen.
    /// It does not need the focus, which may be on another screen.
    /// </summary>
    /// <param name="screen">The whole screen.</param>
    /// <param name="area">The screen without the taskbar. Same as the screen when the taskbar hides itself.</param>
    /// <param name="windows">Windows from front to back, on any screen.</param>
    public static bool IsActive(Box screen, Box area, IEnumerable<ScreenWindow> windows)
    {
        foreach (var window in windows)
        {
            if (!window.Bounds.Overlaps(screen, 1)) continue;
            if (Covers(window.Bounds, screen))
                // Without a visible taskbar, a merely maximized window covers the screen too.
                return area != screen || !window.HasTitleBar;
            if (!window.StaysOnTop) return false;
        }
        return false;
    }

    private static bool Covers(Box window, Box screen) =>
        window.Left <= screen.Left && window.Top <= screen.Top && window.Right >= screen.Right && window.Bottom >= screen.Bottom;
}
