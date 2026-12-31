using System.Diagnostics;
using System.IO;
using System.Windows;
using System.Windows.Interop;
using System.Windows.Threading;
using SyntheticOdyssey.Core;
using static SyntheticOdyssey.App.NativeMethods;

namespace SyntheticOdyssey.App;

/// <summary>
/// The window that follows the pet. Only the pet itself can be clicked.
/// It also runs the fights and the levels, and holds the icon next to the clock, the pause and the save, which all live as long as the pet.
/// </summary>
internal sealed class PetWindow : SpriteWindow
{
    private const uint Cyan = 0xFF39D5FF;
    private const int BarY = -166;
    internal const double DragThreshold = 4;

    /// <summary>A shorter absence still earns something, but is not worth a card on the screen.</summary>
    private static readonly TimeSpan MinReported = TimeSpan.FromHours(1), ReportLength = TimeSpan.FromMinutes(1);

    private readonly PetTuning _baseTuning;
    private readonly CombatTuning _baseCombatTuning;
    private readonly List<GlitchWindow> _glitchWindows = [];
    private readonly SaveFile _file;
    private readonly bool _trial;
    private readonly Progress _progress;
    private readonly PetMood _mood = new(Random.Shared);
    private readonly SpriteSheet _sheet;
    private readonly PetAnimator _animator = new();
    private readonly DispatcherTimer _timer = new(DispatcherPriority.Render);
    private readonly Stopwatch _clock = new();

    private SaveData _data;
    private TrayIcon? _tray;
    private SettingsWindow? _settings;
    private Screen _screen;
    private bool _pausedByOwner, _pausedByFullScreen;
    private double _pressY;
    private Pet? _pet;
    private Combat? _combat;
    private DesktopScanner? _scanner;
    private NativeMethods.Point? _pressedAt;
    private PetPanel? _panel;
    private DateTimeOffset? _lastSeen;
    private DateTimeOffset _reportUntil = DateTimeOffset.MaxValue;
    private AwayReport? _report;
    private SavedProgress _written;
    private int _celebratedLevel;

    /// <summary>The owner chose to quit.</summary>
    public event Action? Closed;

    /// <param name="trial">For looking at fights: only the settings are saved.</param>
    public PetWindow(PetTuning tuning, CombatTuning combatTuning, ProgressTuning progressTuning, SaveFile file, SaveData data, bool paused, bool trial)
        : this(SpriteSheet.Load("Pet"), tuning, combatTuning, progressTuning, file, data, paused, trial) { }

    private PetWindow(SpriteSheet sheet, PetTuning tuning, CombatTuning combatTuning, ProgressTuning progressTuning, SaveFile file, SaveData data, bool paused, bool trial)
        : base(sheet, Cyan, 0)
    {
        _sheet = sheet;
        _baseTuning = tuning;
        _baseCombatTuning = combatTuning;
        _file = file;
        _data = data;
        _trial = trial;
        _progress = new Progress(progressTuning, data.Progress);
        _written = data.Progress;
        _celebratedLevel = _progress.Level;
        _lastSeen = data.LastSeen;
        _pausedByOwner = paused;
        _timer.Tick += (_, _) => Tick();
        _tray = new TrayIcon(Handle, TrayText);
        Application.Current.SessionEnding += (_, _) => Remember();

        GoToScreen();
        ApplyPause();
    }

    private void Close()
    {
        _timer.Stop();
        _panel?.Close();
        _settings?.Close();
        _tray?.Dispose();
        Remember();
        foreach (var window in _glitchWindows) window.Dispose();
        Dispose();
        Closed?.Invoke();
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

        _panel?.Close();
        _pet = new Pet(tuning, Random.Shared, screen.Area.Left + screen.Area.Width * _data.PetPosition, screen.Area.Top + tuning.Height);
        _combat = new Combat(_baseCombatTuning.ScaledBy(screen.Scale), _progress, Random.Shared);
    }

    /// <summary>While paused the pet is hidden. Nothing runs, except a look once a second for the end of a full screen.</summary>
    private void ApplyPause()
    {
        _tray!.SetText(TrayText);
        if (Paused)
        {
            ReleaseCapture();
            _panel?.Close();
            Remember();
            Hide();
            foreach (var window in _glitchWindows) window.Dispose();
            _glitchWindows.Clear();
            _timer.Interval = TimeSpan.FromSeconds(1);
            _timer.IsEnabled = !_pausedByOwner;
            return;
        }
        _clock.Restart();
        Tick();
        if (Paused) return; // something is still full screen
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
        if (_trial) return;
        RememberPosition();
        _written = _progress.Saved;
        _data = _data with { Progress = _written, LastSeen = _lastSeen };
        try { _file.Write(_data); }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException) { } // the next save tries again
    }

    protected override bool OnMessage(uint message, nint wParam, nint lParam)
    {
        const uint displayChange = 0x7E, dpiChanged = 0x2E0, mouseMove = 0x200, leftButtonDown = 0x201, leftButtonUp = 0x202, rightButtonUp = 0x205, captureLost = 0x215;
        var later = Dispatcher.CurrentDispatcher;
        switch (message)
        {
            case TrayIcon.Message when (uint)lParam is leftButtonUp or rightButtonUp: later.BeginInvoke(OpenMenu); break;
            case displayChange or dpiChanged: later.BeginInvoke(GoToScreen); break;
            case leftButtonDown: Press(); break;
            case mouseMove when _pressedAt is not null && _pet!.Action != PetAction.Carried: Tick(); break;
            case leftButtonUp when _pressedAt is not null: LetGo(); break;
            case rightButtonUp: later.BeginInvoke(OpenMenu); break;
            case captureLost: Release(); break;
            default:
                if (message == TrayIcon.TaskbarCreated) _tray?.Add();
                return false;
        }
        return true;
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
        NoticeAbsence();
        pet.Step(seconds, map);
        _combat!.Step(seconds, pet, _screen.Area);
        _mood.Step(seconds, pet);
        _animator.Step(seconds, pet, _screen.Scale);
        ShowProgress(pet);
        ShowPet(pet, _combat);
        ShowGlitches();

        // Only as many frames as the current action needs.
        double framesPerSecond = pet.Action switch
        {
            PetAction.Off when pet.Riding => 60,
            PetAction.Idle or PetAction.Off when _combat.Glitches.Count == 0 && pet.ActionTime > 1.5 => 12,
            PetAction.Jump or PetAction.Fall or PetAction.HoldOn or PetAction.Carried => 60,
            _ => 30,
        };
        var interval = TimeSpan.FromSeconds(1 / framesPerSecond);
        if (_timer.Interval != interval) _timer.Interval = interval;
    }

    /// <summary>
    /// The time since the last frame, when it is long, is time without the pet: it was closed or paused,
    /// or the computer was off or asleep.
    /// </summary>
    private void NoticeAbsence()
    {
        var now = DateTimeOffset.UtcNow;
        if (_lastSeen is { } before && _progress.ComeBack(now - before) is { } report && report.Away >= MinReported) _report = report;
        _lastSeen = now;
    }

    /// <summary>Tells what changed once the pet is on its feet, and saves it.</summary>
    private void ShowProgress(Pet pet)
    {
        if (_lastSeen > _reportUntil) _panel?.Close();
        if (_combat!.Fighting || !pet.Powered) return;

        if (_progress.Saved != _written)
        {
            _panel?.Refresh();
            if (_trial) _written = _progress.Saved;
            else Remember();
        }
        if (pet.Action is not (PetAction.Idle or PetAction.Walk or PetAction.Celebrate)) return;
        if (_celebratedLevel != _progress.Level)
        {
            _celebratedLevel = _progress.Level;
            _mood.Show(Emote.LevelUp, 3);
        }
        if (_report is { } report)
        {
            _report = null;
            Open(PetPanel.ForReport(_data.Settings.PetName, report));
            _reportUntil = DateTimeOffset.UtcNow + ReportLength;
        }
    }

    private void ShowPet(Pet pet, Combat combat)
    {
        double scale = _screen.Scale;
        var picture = _animator.PictureOf(pet, combat, _mood.Emote);
        var bubble = EmoteBubble.Picture(_mood.Emote, _mood.EmoteTime, pet.Facing, scale);
        Show(new Scene(_sheet[picture.Clip], picture.Frame, picture.Facing, combat.Fighting ? combat.PetHealth / (double)combat.PetMaxHealth : -1, BarY, 0, bubble),
            pet.X + picture.ShiftX * scale, pet.Y, scale);
    }

    private void OpenStats()
    {
        var panel = PetPanel.ForStats(_data.Settings.PetName, _progress);
        panel.Dropped += place =>
        {
            _data = _data with { StatsPlace = place };
            Remember();
        };
        Open(panel, _data.StatsPlace);
    }

    private void Open(PetPanel panel, SavedPlace? place = null)
    {
        _panel?.Close();
        _reportUntil = DateTimeOffset.MaxValue;
        _panel = panel;
        new WindowInteropHelper(panel).Owner = Handle;
        panel.Closed += (_, _) => { if (_panel == panel) _panel = null; };
        panel.ShowNear(_pet!, _baseTuning.Height * 1.1 * _screen.Scale, _screen, place);
    }

    private void ShowGlitches()
    {
        var glitches = _combat!.Glitches;
        for (int i = _glitchWindows.Count - 1; i >= 0; i--)
        {
            if (glitches.Contains(_glitchWindows[i].Glitch)) continue;
            _glitchWindows[i].Dispose();
            _glitchWindows.RemoveAt(i);
        }
        foreach (var glitch in glitches)
        {
            var window = _glitchWindows.Find(w => w.Glitch == glitch);
            if (window is null) _glitchWindows.Add(window = new GlitchWindow(glitch, Handle, clicked => _combat!.Click(clicked, _pet!)));
            window.Update(_screen.Scale);
        }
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

    private void Press()
    {
        SetCapture(Handle);
        GetCursorPos(out var point);
        _pressedAt = point;
    }

    private void LetGo()
    {
        bool clicked = _pet!.Action != PetAction.Carried;
        ReleaseCapture();
        if (clicked) Click(_pet);
    }

    /// <summary>The mouse button is up, or something else took the mouse.</summary>
    private void Release()
    {
        _pressedAt = null;
        _pet?.Release();
    }

    /// <summary>Helps a pet that is switched off. Otherwise it is pleased, and shows or hides its stats.</summary>
    private void Click(Pet pet)
    {
        if (pet.Action == PetAction.Off) _combat!.HelpReboot();
        else if (_panel is not null) _panel.Close();
        else if (pet.Action is PetAction.Idle or PetAction.Walk)
        {
            _mood.Show(Emote.Heart, 2);
            OpenStats();
        }
    }

    /// <summary>Same menu on the pet and on the icon next to the clock.</summary>
    private void OpenMenu()
    {
        const int pause = 1, settings = 2, quit = 3, stats = 4;
        GetCursorPos(out var point);
        nint menu = CreatePopupMenu();
        if (!Paused) AppendMenuW(menu, 0, stats, "Stats");
        AppendMenuW(menu, 0, pause, _pausedByOwner ? "Resume" : "Pause");
        AppendMenuW(menu, 0, settings, "Settings...");
        AppendMenuW(menu, 0, quit, "Quit");
        SetForegroundWindow(Handle); // so that a click elsewhere closes the menu
        int choice = TrackPopupMenu(menu, TpmReturnCmd | TpmRightButton, point.X, point.Y, 0, Handle, 0);
        PostMessageW(Handle, 0, 0, 0); // Windows needs this for the next menu to open properly
        DestroyMenu(menu);

        if (choice == pause) { _pausedByOwner = !_pausedByOwner; ApplyPause(); }
        else if (choice == stats) OpenStats();
        else if (choice == settings) OpenSettings();
        else if (choice == quit) Close();
    }
}
