using System.Windows;
using System.Windows.Interop;
using static SyntheticOdyssey.App.NativeMethods;

namespace SyntheticOdyssey.App;

/// <summary>
/// A small transparent window above the others, placed in screen pixels, that never takes the keyboard.
/// Windows sends clicks on its fully transparent pixels to whatever is behind.
/// </summary>
internal abstract class OverlayWindow : Window
{
    private (int X, int Y) _shownAt;

    protected OverlayWindow(double size)
    {
        Title = "Synthetic Odyssey";
        Width = Height = size;
        Left = Top = -10000; // until it is placed
        WindowStartupLocation = WindowStartupLocation.Manual;
        WindowStyle = WindowStyle.None;
        ResizeMode = ResizeMode.NoResize;
        AllowsTransparency = true;
        Background = null;
        ShowInTaskbar = false;
        ShowActivated = false;
        Topmost = true;
    }

    protected nint Handle { get; private set; }

    protected override void OnSourceInitialized(EventArgs e)
    {
        base.OnSourceInitialized(e);
        Handle = new WindowInteropHelper(this).Handle;
        SetWindowLongW(Handle, GwlExStyle, GetWindowLongW(Handle, GwlExStyle) | WsExToolWindow | WsExNoActivate);
    }

    protected override void OnDpiChanged(DpiScale oldDpi, DpiScale newDpi)
    {
        base.OnDpiChanged(oldDpi, newDpi);
        _shownAt = default; // Windows moved the window
    }

    /// <summary>Its top left corner, in screen pixels.</summary>
    protected (int X, int Y) Corner => _shownAt;

    protected void MoveTo(double left, double top)
    {
        var at = ((int)Math.Round(left), (int)Math.Round(top));
        if (at == _shownAt) return;
        _shownAt = at;
        SetWindowPos(Handle, 0, at.Item1, at.Item2, 0, 0, SwpNoSize | SwpNoZOrder | SwpNoActivate);
    }
}
