using System.Windows;
using System.Windows.Input;
using SyntheticOdyssey.Core;

namespace SyntheticOdyssey.App;

/// <summary>A window of the pet that opens above it and can be dragged.</summary>
internal abstract class PanelWindow : OverlayWindow
{
    private const double Gap = 12;

    private Box _area;
    private double _scale = 1;
    private NativeMethods.Point? _pressedAt;
    private (int X, int Y) _cornerAtPress;
    private bool _dragged;

    /// <summary>The owner dropped it there.</summary>
    public event Action<SavedPlace>? Dropped;

    protected PanelWindow(bool takesKeyboard) : base(double.NaN, takesKeyboard)
    {
        SizeToContent = SizeToContent.WidthAndHeight;
        SizeChanged += (_, _) => { if (Handle != 0 && _area != default) MoveInside(Corner.X, Corner.Y); };
    }

    /// <summary>Opens at the chosen place, or else above the pet, or beside it when there is no room above.</summary>
    /// <param name="petHeight">In screen pixels, like the position of the pet.</param>
    public void ShowNear(Pet pet, double petHeight, Screen screen, SavedPlace? place)
    {
        Show();
        _area = screen.Area;
        _scale = screen.Scale;
        if (place is not null)
        {
            MoveInside(place.Left, place.Top);
            return;
        }
        double width = ActualWidth * screen.Scale, height = ActualHeight * screen.Scale, gap = Gap * screen.Scale;
        double left = pet.X - width / 2, top = pet.Y - petHeight - gap - height;
        if (top < screen.Area.Top)
        {
            top = screen.Area.Top + gap;
            left = pet.X + petHeight / 2 + gap;
            if (left + width > screen.Area.Right) left = pet.X - petHeight / 2 - gap - width;
        }
        MoveInside(left, top);
    }

    private void MoveInside(double left, double top) => MoveTo(
        Math.Max(_area.Left, Math.Min(left, _area.Right - ActualWidth * _scale)),
        Math.Max(_area.Top, Math.Min(top, _area.Bottom - ActualHeight * _scale)));

    protected virtual void OnClick() { }

    protected override void OnMouseLeftButtonDown(MouseButtonEventArgs e)
    {
        if (!CaptureMouse()) return;
        NativeMethods.GetCursorPos(out var point);
        _pressedAt = point;
        _cornerAtPress = Corner;
        _dragged = false;
    }

    protected override void OnMouseMove(MouseEventArgs e)
    {
        if (_pressedAt is not { } start) return;
        NativeMethods.GetCursorPos(out var now);
        int dx = now.X - start.X, dy = now.Y - start.Y;
        _dragged |= Math.Abs(dx) + Math.Abs(dy) >= PetWindow.DragThreshold;
        if (_dragged) MoveInside(_cornerAtPress.X + dx, _cornerAtPress.Y + dy);
    }

    protected override void OnMouseLeftButtonUp(MouseButtonEventArgs e)
    {
        bool clicked = _pressedAt is not null && !_dragged;
        ReleaseMouseCapture();
        if (clicked) OnClick();
    }

    protected override void OnLostMouseCapture(MouseEventArgs e)
    {
        if (_pressedAt is null) return;
        _pressedAt = null;
        if (_dragged) Dropped?.Invoke(new SavedPlace { Left = Corner.X, Top = Corner.Y });
    }
}
