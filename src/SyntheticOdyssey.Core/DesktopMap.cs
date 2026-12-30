namespace SyntheticOdyssey.Core;

/// <summary>A rectangle in physical screen pixels. Y grows downwards.</summary>
public readonly record struct Box(double Left, double Top, double Right, double Bottom)
{
    public double Width => Right - Left;
    public double Height => Bottom - Top;

    public bool Overlaps(Box other, double tolerance = 0) =>
        Left < other.Right - tolerance && Right > other.Left + tolerance &&
        Top < other.Bottom - tolerance && Bottom > other.Top + tolerance;
}

public readonly record struct DesktopWindow(nint Id, Box Bounds);

/// <summary>A visible, rigid part of a window. Its top can be walked on only when it is the window's real top.</summary>
public readonly record struct Solid(nint WindowId, Box Bounds, bool IsWindowTop);

/// <summary>
/// What the pet can stand on and bump into: the ground (top of the taskbar) and the visible parts of windows.
/// </summary>
/// <remarks>
/// A window that fills the whole height (maximized or snapped) leaves no room above, below or beside it.
/// It counts as a backdrop: it hides what is behind it, and the pet walks in front of it on the taskbar.
/// </remarks>
public sealed class DesktopMap
{
    public Box Area { get; }
    public double Ground => Area.Bottom;
    public IReadOnlyList<DesktopWindow> Windows { get; }
    public IReadOnlyList<Solid> Solids { get; }

    /// <param name="area">Screen area without the taskbar.</param>
    /// <param name="windows">Windows from front to back.</param>
    /// <param name="petHeight">Room the pet needs to stand.</param>
    public DesktopMap(Box area, IReadOnlyList<DesktopWindow> windows, double petHeight)
    {
        Area = area;
        Windows = windows;

        var solids = new List<Solid>();
        for (int i = 0; i < windows.Count; i++)
        {
            var window = windows[i];
            if (IsBackdrop(window.Bounds, petHeight)) continue;

            var visible = new List<Box> { window.Bounds };
            for (int front = 0; front < i && visible.Count > 0; front++)
                visible = Subtract(visible, windows[front].Bounds);

            foreach (var part in visible)
                solids.Add(new Solid(window.Id, part, part.Top == window.Bounds.Top));
        }
        Solids = solids;
    }

    public Box? FindWindow(nint id)
    {
        foreach (var window in Windows)
            if (window.Id == id) return window.Bounds;
        return null;
    }

    private bool IsBackdrop(Box window, double petHeight) =>
        window.Top < Area.Top + petHeight && window.Bottom > Area.Bottom - petHeight;

    private static List<Box> Subtract(List<Box> parts, Box cover)
    {
        var result = new List<Box>(parts.Count);
        foreach (var part in parts)
        {
            if (!part.Overlaps(cover)) { result.Add(part); continue; }

            double top = Math.Max(part.Top, cover.Top), bottom = Math.Min(part.Bottom, cover.Bottom);
            if (part.Top < top) result.Add(part with { Bottom = top });
            if (part.Bottom > bottom) result.Add(part with { Top = bottom });
            if (part.Left < cover.Left) result.Add(new Box(part.Left, top, cover.Left, bottom));
            if (part.Right > cover.Right) result.Add(new Box(cover.Right, top, part.Right, bottom));
        }
        return result;
    }
}
