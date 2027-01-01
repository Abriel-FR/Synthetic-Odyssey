using System.Diagnostics;
using System.Diagnostics.CodeAnalysis;
using System.IO;
using System.Windows;
using System.Windows.Interop;
using System.Windows.Threading;
using SyntheticOdyssey.Core;
using static SyntheticOdyssey.App.NativeMethods;

namespace SyntheticOdyssey.App;

/// <summary>All the numbers of the game.</summary>
internal sealed record GameTuning(PetTuning Pet, CombatTuning Combat, ProgressTuning Progress, ItemTuning Items, LootTuning Loot, PropTuning Props, EventTuning Events);

/// <summary>
/// The window that follows the pet. Only the pet itself can be clicked.
/// It also runs the fights and the levels, and holds the icon next to the clock, the pause and the save, which all live as long as the pet.
/// </summary>
internal sealed class PetWindow : SpriteWindow
{
    /// <summary>How long the game stops when the owner parries or hits a weak spot, in seconds.</summary>
    private const double ImpactStop = 0.09;

    private const uint Cyan = 0xFF39D5FF;
    private const int BarY = -166;
    internal const double DragThreshold = 4;

    /// <summary>A shorter absence still earns something, but is not worth a card on the screen.</summary>
    private static readonly TimeSpan MinReported = TimeSpan.FromHours(1), ReportLength = TimeSpan.FromMinutes(1);

    private readonly GameTuning _tuning;
    private readonly List<GlitchWindow> _glitchWindows = [];
    private readonly SkillEffects _effects;
    private readonly UniqueEffects _uniqueEffects;
    private readonly MoveEffects _moveEffects;
    private readonly PropWindows _propWindows;
    private readonly EventMarks _eventMarks = new();
    private readonly EventKind? _tried;
    private readonly SaveFile _file;
    private readonly bool _trial;
    private readonly PetMood _mood = new(Random.Shared);
    private readonly Wardrobe _wardrobe;
    private readonly PetAnimator _animator = new();
    private readonly DispatcherTimer _timer = new(DispatcherPriority.Render);
    private readonly Stopwatch _clock = new();

    private SaveData _data;
    private Progress _progress;
    private Inventory _inventory;
    private Loot _loot;
    private TrayIcon? _tray;
    private Screen _screen;
    private bool _pausedByOwner, _pausedByFullScreen;
    private double _pressY;
    private Pet? _pet;
    private Combat? _combat;
    private Props? _props;
    private Events? _events;
    private EventWindow? _eventWindow;
    private Wardrobe? _rival;
    private double _newsTime, _quietFor, _impactAgo = double.PositiveInfinity;
    private DesktopScanner? _scanner;
    private NativeMethods.Point? _pressedAt;
    private PanelWindow? _panel;
    private DateTimeOffset? _lastSeen;
    private DateTimeOffset _reportUntil = DateTimeOffset.MaxValue;
    private (AwayReport Report, IReadOnlyList<Find> Finds)? _report;
    private SavedProgress _written;
    private int _writtenGear, _celebratedLevel;
    private bool _showLoot;

    /// <summary>The owner chose to quit.</summary>
    public event Action? Closed;

    /// <param name="trial">For looking at fights: only the settings are saved.</param>
    /// <param name="tried">An event that comes again and again.</param>
    public PetWindow(Wardrobe wardrobe, GameTuning tuning, SaveFile file, SaveData data, bool paused, bool trial, EventKind? tried = null)
        : base(null, Cyan, 0)
    {
        _wardrobe = wardrobe;
        _tuning = tuning;
        _file = file;
        _data = data;
        _trial = trial;
        _tried = tried;
        _effects = new SkillEffects(Handle);
        _uniqueEffects = new UniqueEffects(Handle);
        _moveEffects = new MoveEffects(Handle);
        _propWindows = new PropWindows(Handle);
        StartGame();
        _pausedByOwner = paused;
        _timer.Tick += (_, _) => Tick();
        _tray = new TrayIcon(Handle, TrayText);
        Application.Current.SessionEnding += (_, _) => Remember();

        GoToScreen();
        ApplyPause();
    }

    /// <summary>Reads the level and the equipment of the pet from the save.</summary>
    [MemberNotNull(nameof(_progress), nameof(_inventory), nameof(_loot), nameof(_written))]
    private void StartGame()
    {
        _progress = new Progress(_tuning.Progress, _data.Progress);
        _inventory = new Inventory(_tuning.Items, _data.Gear);
        _loot = new Loot(_tuning.Loot, _progress, _inventory, Random.Shared);
        _loot.Found += find =>
        {
            _showLoot = true;
            (_panel as GearPanel)?.Announce(find);
        };
        _written = _data.Progress;
        _writtenGear = _inventory.Version;
        _celebratedLevel = _progress.Level;
        _lastSeen = _data.LastSeen;
        _report = null;
        _showLoot = false;
    }

    /// <summary>Erases the level and the equipment. The settings stay, and the save before is kept in the same folder.</summary>
    private void StartOver()
    {
        RememberPosition();
        var data = _data.StartOver();
        _file.Reset(data);
        _data = data;
        StartGame();
        _panel?.Close(); // only now: closing it can save the game
        ReleaseCapture();
        _pet = null;
        GoToScreen();
    }

    private void Close()
    {
        _timer.Stop();
        _panel?.Close();
        _tray?.Dispose();
        Remember();
        foreach (var window in _glitchWindows) window.Dispose();
        _effects.Dispose();
        _uniqueEffects.Dispose();
        _moveEffects.Dispose();
        _propWindows.Dispose();
        _eventWindow?.Dispose();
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

        var tuning = _tuning.Pet.ScaledBy(screen.Scale);
        _scanner = new DesktopScanner(screen, tuning.Height);
        if (sameScreen) return;

        _panel?.Close();
        _pet = new Pet(tuning, Random.Shared, screen.Area.Left + screen.Area.Width * _data.PetPosition, screen.Area.Top + tuning.Height, _inventory.Abilities);
        _combat = new Combat(_tuning.Combat.ScaledBy(screen.Scale), _progress, _inventory, Random.Shared);
        _combat.Won += _loot.FightWon;
        _props = new Props(_tuning.Props, screen.Scale, _progress, _inventory, Random.Shared);
        _events = new Events(_tuning.Events, screen.Scale, _loot, _inventory, Random.Shared);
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
            _effects.Dispose();
            _uniqueEffects.Dispose();
            _moveEffects.Dispose();
            _propWindows.Dispose();
            _eventWindow?.Dispose();
            _eventWindow = null;
            _timer.Interval = TimeSpan.FromSeconds(1);
            _timer.IsEnabled = !_pausedByOwner;
            return;
        }
        _clock.Restart();
        Tick();
        if (Paused) return; // something is still full screen
        _timer.Start();
    }

    private void ApplySettings(Settings chosen)
    {
        var data = _data with { Settings = chosen };
        _file.Write(data);
        _data = data;
        bool open = _panel is not null;
        GoToScreen();
        if (open && _panel is null) OpenGear(menu: true); // it followed the pet to another screen
        _tray!.SetText(TrayText);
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
        _writtenGear = _inventory.Version;
        _data = _data with { Progress = _written, Gear = _inventory.Saved, LastSeen = _lastSeen };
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

        Sheet = _wardrobe.Pictures(_inventory.Outfit);
        if (Sheet is null) // only the first time, while the pet gets dressed
        {
            _timer.Interval = TimeSpan.FromSeconds(0.1);
            return;
        }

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
        double real = seconds;
        _impactAgo += real;
        if (_impactAgo < ImpactStop) seconds = 0; // the blow of the owner stops everything for a moment
        pet.Step(seconds, map);
        _combat!.Step(seconds, pet, _screen.Area);
        _loot.Step(pet);
        _props!.Step(seconds, pet, _combat, map);
        StepEvents(seconds, pet, _combat, map);
        _mood.Step(seconds, pet);
        _animator.Step(seconds, pet, _screen.Scale);
        ShowProgress(pet);
        ShowPet(pet, _combat);
        ShowGlitches(real);
        _effects.Update(pet, _combat, _inventory[Slot.Module], _screen.Scale);
        _uniqueEffects.Update(seconds, pet, _combat, _inventory.Weapon.Type, _screen.Scale);
        _moveEffects.Update(seconds, pet, _combat, _events!.Current as ThiefEvent, _inventory.Outfit, Sheet, _animator.PictureOf(pet, _combat, _mood.Emote), _screen.Scale);
        _propWindows.Update(seconds, _props, pet, map.Ground, _screen.Scale);
        ShowEvent();
        if (_panel is ShopPanel shop)
        {
            if (_events!.Current == shop.Merchant && shop.Merchant.Phase == EventPhase.Running) shop.Update();
            else shop.Close();
        }
        else (_panel as GearPanel)?.Update();

        // Only as many frames as the current action needs.
        double framesPerSecond = pet.Action switch
        {
            _ when _impactAgo < 0.4 => 60,
            _ when _propWindows.Fast || _events!.Current is ChestEvent { Phase: EventPhase.Running } or ThiefEvent { Phase: EventPhase.Running } => 60,
            PetAction.Off when pet.Riding => 60,
            _ when _eventWindow?.Fast == true => 30,
            PetAction.Idle or PetAction.Off when _combat.Glitches.Count == 0 && !_props.Moving && !_events!.Moving && pet.ActionTime > 1.5 => 12,
            PetAction.Jump or PetAction.Fall or PetAction.HoldOn or PetAction.Carried => 60,
            PetAction.Dash or PetAction.Reel or PetAction.Glide or PetAction.Flip => 60,
            _ => 30,
        };
        // Windows makes a wait of 33 ms last 47 ms, which skips pictures: a walk waits for its next picture instead.
        bool paced = framesPerSecond == 30 && _combat.Glitches.Count == 0 && _eventWindow?.Fast != true;
        var interval = TimeSpan.FromSeconds(paced ? _animator.NextPicture(pet) + 0.001 : 1 / framesPerSecond);
        if (_timer.Interval != interval) _timer.Interval = interval;
    }

    /// <summary>
    /// The time since the last frame, when it is long, is time without the pet: it was closed or paused,
    /// or the computer was off or asleep.
    /// </summary>
    private void NoticeAbsence()
    {
        var now = DateTimeOffset.UtcNow;
        if (_lastSeen is { } before && _progress.ComeBack(now - before) is { } report)
        {
            var finds = _loot.ComeBack(report.Counted);
            if (report.Away >= MinReported) _report = (report, finds);
        }
        _lastSeen = now;
    }

    /// <summary>Tells what changed once the pet is on its feet, and saves it.</summary>
    private void ShowProgress(Pet pet)
    {
        if (_lastSeen > _reportUntil) _panel?.Close();
        if (_combat!.Fighting || !pet.Powered) return;

        if (_progress.Saved != _written || _inventory.Version != _writtenGear)
        {
            (_panel as GearPanel)?.Refresh();
            if (_trial) (_written, _writtenGear) = (_progress.Saved, _inventory.Version);
            else Remember();
        }
        if (pet.Action is not (PetAction.Idle or PetAction.Walk or PetAction.Celebrate or PetAction.Dig)) return;
        if (_celebratedLevel != _progress.Level)
        {
            _celebratedLevel = _progress.Level;
            _mood.Show(Emote.LevelUp, 3);
        }
        if (_showLoot && _mood.Emote != Emote.LevelUp)
        {
            _showLoot = false;
            _mood.Show(Emote.Loot, 3);
        }
        if (_report is var (report, finds) && _panel is not (GearPanel or ShopPanel))
        {
            _report = null;
            Open(new ReportCard(_data.Settings.PetName, report, finds), pet.X, pet.Y);
            _reportUntil = DateTimeOffset.UtcNow + ReportLength;
        }
    }

    private void ShowPet(Pet pet, Combat combat)
    {
        double scale = _screen.Scale;
        var picture = _animator.PictureOf(pet, combat, _mood.Emote);
        // No bubble while it is upside down: it would be over the window.
        var over = pet.UpsideDown || pet.Action == PetAction.Flip ? null : combat.PinnedFor > 0 ? StatusMarks.Arcs(combat.PinnedFor, scale) : _mood.Emote != Emote.None ? EmoteBubble.Picture(_mood.Emote, null, _mood.EmoteTime, pet.Facing, scale)
            : EmoteBubble.Picture(Emote.None, _events!.Announcing ? _events.Current!.Kind : null, _newsTime, pet.Facing, scale);
        Show(new Scene(Sheet![picture.Clip], picture.Frame, picture.Facing, combat.Fighting ? combat.PetHealth / (double)combat.PetMaxHealth : -1, BarY, 0, over),
            pet.X + picture.ShiftX * scale, pet.Y, scale);
    }

    private void OpenGear(bool menu = false)
    {
        var actions = new MenuActions(() => _data.Settings, ApplySettings, () => _pausedByOwner, TogglePause, Close, _trial ? null : StartOver);
        var panel = new GearPanel(_progress, _inventory, actions, menu);
        panel.Closed += (_, _) => { if (Paused) Remember(); }; // nothing else saves then
        panel.Dropped += place =>
        {
            _data = _data with { StatsPlace = place };
            Remember();
        };
        Open(panel, _pet!.X, _pet.Y, _data.StatsPlace);
    }

    private void TogglePause()
    {
        _pausedByOwner = !_pausedByOwner;
        ApplyPause();
    }

    private void Open(PanelWindow panel, double x, double y, SavedPlace? place = null)
    {
        _panel?.Close();
        _reportUntil = DateTimeOffset.MaxValue;
        _panel = panel;
        new WindowInteropHelper(panel).Owner = Handle;
        panel.Closed += (_, _) => { if (_panel == panel) _panel = null; };
        panel.ShowNear(x, y, _tuning.Pet.Height * 1.1 * _screen.Scale, _screen, place);
    }

    /// <summary>They are put together as soon as the rival comes, and forgotten when it is gone.</summary>
    private SpriteSheet? RivalPictures() => _events?.Current is DuelEvent duel ? (_rival ??= _wardrobe.ForRival()).Pictures(duel.Outfit) : null;

    private void ShowGlitches(double seconds)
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
            if (window is null) _glitchWindows.Add(window = new GlitchWindow(glitch, Handle, _combat, _pet!, RivalPictures));
            window.Update(seconds, _screen.Scale);
            if (window.Impact) _impactAgo = 0;
        }
    }

    private void StepEvents(double seconds, Pet pet, Combat combat, DesktopMap map)
    {
        if (_tried is { } kind)
        {
            _quietFor = _events!.Current is null ? _quietFor + seconds : 0;
            if (_quietFor > 4) _events.Call(kind);
        }
        _events!.Step(seconds, pet, combat, _props!, map);
        _newsTime = _events.Announcing ? _newsTime + seconds : 0;
    }

    private void ShowEvent()
    {
        var shown = _events!.Current;
        if (_eventWindow is not null && _eventWindow.Event != shown)
        {
            _eventWindow.Dispose();
            _eventWindow = null;
        }
        if (shown is not null) (_eventWindow ??= new EventWindow(shown, Handle, _eventMarks, ClickEvent, RivalPictures)).Update(_screen.Scale, _pet!.X);
        if (shown is DuelEvent || _rival is null) return;
        _rival.Dispose();
        _rival = null;
    }

    /// <summary>Each click on the merchant opens or closes its shop.</summary>
    private void ClickEvent()
    {
        _events!.Click(_pet!);
        if (_events.Current is not MerchantEvent { Phase: EventPhase.Running } merchant) return;
        if (_panel is ShopPanel) _panel.Close();
        else Open(new ShopPanel(merchant, _inventory), merchant.X, merchant.Y);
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

    /// <summary>Helps a pet that is switched off. Otherwise it shows or hides its page, and is pleased when it is not busy with a fight.</summary>
    private void Click(Pet pet)
    {
        if (pet.Action == PetAction.Off) _combat!.HelpReboot();
        // Quick clicks on an enemy can land on the pet when that enemy disappears: they change nothing.
        else if (Environment.TickCount64 - GlitchWindow.LastClick < 700) return;
        else if (_panel is not null) _panel.Close();
        else if (pet.Action is PetAction.Idle or PetAction.Walk or PetAction.Dig or PetAction.Hang or PetAction.HangWalk)
        {
            _mood.Show(Emote.Heart, 2);
            OpenGear();
        }
        else if (pet.InFight) OpenGear();
    }

    /// <summary>Same menu on the pet and on the icon next to the clock.</summary>
    private void OpenMenu()
    {
        const int pause = 1, settings = 2, quit = 3, stats = 4;
        GetCursorPos(out var point);
        nint menu = CreatePopupMenu();
        if (!Paused) AppendMenuW(menu, 0, stats, "Stats and inventory");
        AppendMenuW(menu, 0, pause, _pausedByOwner ? "Resume" : "Pause");
        AppendMenuW(menu, 0, settings, "Menu...");
        AppendMenuW(menu, 0, quit, "Quit");
        SetForegroundWindow(Handle); // so that a click elsewhere closes the menu
        int choice = TrackPopupMenu(menu, TpmReturnCmd | TpmRightButton, point.X, point.Y, 0, Handle, 0);
        PostMessageW(Handle, 0, 0, 0); // Windows needs this for the next menu to open properly
        DestroyMenu(menu);

        if (choice == pause) TogglePause();
        else if (choice == stats) OpenGear();
        else if (choice == settings)
        {
            if (_panel is GearPanel panel) panel.ShowMenu();
            else OpenGear(menu: true);
        }
        else if (choice == quit) Close();
    }
}
