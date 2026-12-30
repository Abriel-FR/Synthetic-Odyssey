using System.Diagnostics;
using System.Windows;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Threading;
using SyntheticOdyssey.Core;
using static SyntheticOdyssey.App.NativeMethods;

namespace SyntheticOdyssey.App;

/// <summary>
/// A small transparent window that follows the pet. Windows sends clicks on its fully transparent
/// pixels to whatever is behind, so only the pet itself can be clicked.
/// </summary>
internal sealed class PetWindow : Window
{
    private const double SkinHeight = 300, CanvasUnits = 376, FeetFromTop = 326;
    private const double DragThreshold = 4;

    private readonly PetTuning _baseTuning;
    private readonly IPetSkin _skin = new SimpleSkin();
    private readonly PetView _view;
    private readonly DispatcherTimer _timer = new(DispatcherPriority.Render);
    private readonly Stopwatch _clock = new();

    private nint _handle;
    private double _pixelsPerUnit, _pressY;
    private Pet? _pet;
    private DesktopScanner? _scanner;
    private (int X, int Y) _shownAt;
    private NativeMethods.Point? _pressedAt;

    public PetWindow(PetTuning tuning)
    {
        _baseTuning = tuning;
        double unit = tuning.Height / SkinHeight;
        Title = "Synthetic Odyssey";
        Width = Height = CanvasUnits * unit;
        Left = Top = -10000; // placed at the first tick
        WindowStartupLocation = WindowStartupLocation.Manual;
        WindowStyle = WindowStyle.None;
        ResizeMode = ResizeMode.NoResize;
        AllowsTransparency = true;
        Background = null;
        ShowInTaskbar = false;
        ShowActivated = false;
        Topmost = true;
        Content = _view = new PetView(this, unit);
        _timer.Tick += (_, _) => Tick();
    }

    protected override void OnSourceInitialized(EventArgs e)
    {
        base.OnSourceInitialized(e);
        _handle = new WindowInteropHelper(this).Handle;
        SetWindowLongW(_handle, GwlExStyle, GetWindowLongW(_handle, GwlExStyle) | WsExToolWindow | WsExNoActivate);

        double scale = GetDpiForWindow(_handle) / 96.0;
        var tuning = _baseTuning.ScaledBy(scale);
        _pixelsPerUnit = tuning.Height / SkinHeight;
        _scanner = new DesktopScanner(tuning.Height);

        var area = _scanner.Read(0, 0).Area;
        double x = area.Left + area.Width * (0.2 + 0.6 * Random.Shared.NextDouble());
        _pet = new Pet(tuning, Random.Shared, x, area.Top + tuning.Height);
        _clock.Start();
        Tick();
        _timer.Start();
    }

    private void Tick()
    {
        double seconds = Math.Min(_clock.Elapsed.TotalSeconds, 0.25);
        _clock.Restart();

        var pet = _pet!;
        if (_pressedAt is { } start) FollowMouse(pet, start);
        pet.Step(seconds, _scanner!.Read(seconds, pet.SupportWindow));

        var at = ((int)Math.Round(pet.X - CanvasUnits / 2 * _pixelsPerUnit), (int)Math.Round(pet.Y - FeetFromTop * _pixelsPerUnit));
        if (at != _shownAt)
        {
            _shownAt = at;
            SetWindowPos(_handle, 0, at.Item1, at.Item2, 0, 0, SwpNoSize | SwpNoZOrder | SwpNoActivate);
        }
        _view.InvalidateVisual();

        // Only as many frames as the current action needs.
        double framesPerSecond = pet.Action switch
        {
            PetAction.Idle => 12,
            PetAction.Walk or PetAction.Land => 30,
            _ => 60,
        };
        var interval = TimeSpan.FromSeconds(1 / framesPerSecond);
        if (_timer.Interval != interval) _timer.Interval = interval;
    }

    private void FollowMouse(Pet pet, NativeMethods.Point start)
    {
        GetCursorPos(out var now);
        if (pet.Action != PetAction.Carried)
        {
            if (Math.Abs(now.X - start.X) + Math.Abs(now.Y - start.Y) < DragThreshold) return;
            _pressY = pet.Y - start.Y;
            pet.PickUp();
        }
        pet.CarryTo(now.X, now.Y + _pressY);
    }

    protected override void OnMouseLeftButtonDown(MouseButtonEventArgs e)
    {
        if (!CaptureMouse()) return;
        GetCursorPos(out var point);
        _pressedAt = point;
    }

    protected override void OnMouseMove(MouseEventArgs e)
    {
        if (_pressedAt is not null && _pet!.Action != PetAction.Carried) Tick();
    }

    protected override void OnMouseLeftButtonUp(MouseButtonEventArgs e) => ReleaseMouseCapture();

    protected override void OnLostMouseCapture(MouseEventArgs e)
    {
        _pressedAt = null;
        _pet?.Release();
    }

    protected override void OnMouseRightButtonUp(MouseButtonEventArgs e)
    {
        GetCursorPos(out var point);
        nint menu = CreatePopupMenu();
        AppendMenuW(menu, 0, 1, "Quit");
        SetForegroundWindow(_handle); // so that a click elsewhere closes the menu
        int choice = TrackPopupMenu(menu, TpmReturnCmd | TpmRightButton, point.X, point.Y, 0, _handle, 0);
        DestroyMenu(menu);
        if (choice == 1) Close();
    }

    private sealed class PetView(PetWindow owner, double unit) : FrameworkElement
    {
        protected override void OnRender(DrawingContext dc)
        {
            if (owner._pet is not { } pet) return;
            var pose = PetAnimator.PoseOf(pet);
            dc.PushTransform(new MatrixTransform(unit * pet.Facing, 0, 0, unit, CanvasUnits / 2 * unit, FeetFromTop * unit));
            owner._skin.Draw(dc, pose);
            dc.Pop();
        }
    }
}
