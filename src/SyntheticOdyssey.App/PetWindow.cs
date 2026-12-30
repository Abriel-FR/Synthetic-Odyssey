using System.Diagnostics;
using System.IO;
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
/// It also holds the icon next to the clock, the pause and the save, which all live as long as the pet.
/// </summary>
internal sealed class PetWindow : Window
{
    private const double SkinHeight = 300, CanvasUnits = 376, FeetFromTop = 326;
    private const double DragThreshold = 4;

    private readonly PetTuning _baseTuning;
    private readonly SaveFile _file;
    private readonly PetMood _mood = new(Random.Shared);
    private readonly IPetSkin _skin = new SimpleSkin();
    private readonly PetView _view;
    private readonly DispatcherTimer _timer = new(DispatcherPriority.Render);
    private readonly Stopwatch _clock = new();

    private SaveData _data;
    private TrayIcon? _tray;
    private SettingsWindow? _settings;
    private Screen _screen;
    private bool _pausedByOwner, _pausedByFullScreen;
    private nint _handle;
    private double _pixelsPerUnit, _pressY;
    private Pet? _pet;
    private DesktopScanner? _scanner;
    private (int X, int Y) _shownAt;
    private NativeMethods.Point? _pressedAt;

    public PetWindow(PetTuning tuning, SaveFile file, SaveData data, bool paused)
    {
        _baseTuning = tuning;
        _file = file;
        _data = data;
        _pausedByOwner = paused;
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

        HwndSource.FromHwnd(_handle).AddHook(OnMessage);
        _tray = new TrayIcon(_handle, TrayText);
        Application.Current.SessionEnding += (_, _) => Remember();

        GoToScreen();
        // Later, because the window is still being shown at this point.
        Dispatcher.BeginInvoke(ApplyPause);
    }

    protected override void OnClosed(EventArgs e)
    {
        _timer.Stop();
        _tray?.Dispose();
        Remember();
        base.OnClosed(e);
    }

    private bool Paused => _pausedByOwner || _pausedByFullScreen;
    private string TrayText => _data.Settings.PetName + (_pausedByOwner ? " (paused)" : "");

    /// <summary>Puts the pet on the chosen screen. It drops in from the top, unless it was already there.</summary>
    private void GoToScreen()
    {
        var screen = Screens.Find(_data.Settings.Screen);
        bool sameScreen = _pet is not null && screen.Name == _screen.Name && screen.Scale == _screen.Scale;
        if (!sameScreen && _pet is not null) RememberPosition();
        _screen = screen;

        var tuning = _baseTuning.ScaledBy(screen.Scale);
        _scanner = new DesktopScanner(screen, tuning.Height);
        if (sameScreen) return;

        _pixelsPerUnit = tuning.Height / SkinHeight;
        _pet = new Pet(tuning, Random.Shared, screen.Area.Left + screen.Area.Width * _data.PetPosition, screen.Area.Top + tuning.Height);
    }

    /// <summary>While paused the pet is hidden. Nothing runs, except a look once a second for the end of a full screen.</summary>
    private void ApplyPause()
    {
        _tray!.SetText(TrayText);
        if (Paused)
        {
            ReleaseMouseCapture();
            Hide();
            _timer.Interval = TimeSpan.FromSeconds(1);
            _timer.IsEnabled = !_pausedByOwner;
            return;
        }
        _clock.Restart();
        Tick();
        if (Paused) return; // something is still full screen
        Show();
        _timer.Start();
    }

    private void OpenSettings()
    {
        if (_settings is null)
        {
            _settings = new SettingsWindow(_data.Settings, firstLaunch: false, chosen =>
            {
                var data = _data with { Settings = chosen };
                _file.Write(data);
                _data = data;
                GoToScreen();
                _tray!.SetText(TrayText);
            });
            _settings.Closed += (_, _) => _settings = null;
            _settings.Show();
        }
        _settings.Activate();
    }

    private void RememberPosition()
    {
        double position = (_pet!.X - _screen.Area.Left) / _screen.Area.Width;
        _data = _data with { PetPosition = Math.Clamp(position, 0, 1) };
    }

    private void Remember()
    {
        RememberPosition();
        try { _file.Write(_data); }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException) { } // only the position is lost
    }

    private nint OnMessage(nint hwnd, int message, nint wParam, nint lParam, ref bool handled)
    {
        const int displayChange = 0x7E, leftButtonUp = 0x202, rightButtonUp = 0x205;
        if (message == TrayIcon.Message && (int)lParam is leftButtonUp or rightButtonUp) Dispatcher.BeginInvoke(OpenMenu);
        else if (message == TrayIcon.TaskbarCreated) _tray?.Add();
        else if (message == displayChange) Dispatcher.BeginInvoke(GoToScreen);
        return 0;
    }

    protected override void OnDpiChanged(DpiScale oldDpi, DpiScale newDpi)
    {
        base.OnDpiChanged(oldDpi, newDpi);
        _shownAt = default; // Windows moved the window
        GoToScreen();
    }

    private void Tick()
    {
        double seconds = Math.Min(_clock.Elapsed.TotalSeconds, 0.25);
        _clock.Restart();

        var pet = _pet!;
        if (_pressedAt is { } start) FollowMouse(pet, start);
        var map = _scanner!.Read(seconds, pet.SupportWindow);
        if (_scanner.FullScreen != _pausedByFullScreen)
        {
            _pausedByFullScreen = _scanner.FullScreen;
            ApplyPause();
            return;
        }
        if (Paused) return;
        pet.Step(seconds, map);
        _mood.Step(seconds, pet);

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
        if (_pressedAt is not null && _pet!.Action is PetAction.Idle or PetAction.Walk) _mood.Show(Emote.Heart, 2);
        _pressedAt = null;
        _pet?.Release();
    }

    protected override void OnMouseRightButtonUp(MouseButtonEventArgs e) => OpenMenu();

    /// <summary>Same menu on the pet and on the icon next to the clock.</summary>
    private void OpenMenu()
    {
        const int pause = 1, settings = 2, quit = 3;
        GetCursorPos(out var point);
        nint menu = CreatePopupMenu();
        AppendMenuW(menu, 0, pause, _pausedByOwner ? "Resume" : "Pause");
        AppendMenuW(menu, 0, settings, "Settings...");
        AppendMenuW(menu, 0, quit, "Quit");
        SetForegroundWindow(_handle); // so that a click elsewhere closes the menu
        int choice = TrackPopupMenu(menu, TpmReturnCmd | TpmRightButton, point.X, point.Y, 0, _handle, 0);
        PostMessageW(_handle, 0, 0, 0); // Windows needs this for the next menu to open properly
        DestroyMenu(menu);

        if (choice == pause) { _pausedByOwner = !_pausedByOwner; ApplyPause(); }
        else if (choice == settings) OpenSettings();
        else if (choice == quit) Close();
    }

    private sealed class PetView(PetWindow owner, double unit) : FrameworkElement
    {
        protected override void OnRender(DrawingContext dc)
        {
            if (owner._pet is not { } pet) return;
            var pose = PetAnimator.PoseOf(pet, owner._mood.Emote);
            dc.PushTransform(new MatrixTransform(unit * pet.Facing, 0, 0, unit, CanvasUnits / 2 * unit, FeetFromTop * unit));
            owner._skin.Draw(dc, pose);
            EmoteBubble.Draw(dc, owner._mood.Emote, owner._mood.EmoteTime, pet.Facing);
            dc.Pop();
        }
    }
}
