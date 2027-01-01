using SyntheticOdyssey.Core;
using static SyntheticOdyssey.App.NativeMethods;

namespace SyntheticOdyssey.App;

/// <summary>Shows the thing of an event: the cache, the rift, the chest, the thief or the merchant. It lives as long as the event.</summary>
internal sealed class EventWindow : SpriteWindow
{
    private const double Rate = 24;

    private readonly nint _pet;
    private readonly Action _clicked;
    private readonly EventMarks _marks;
    private readonly Task<SpriteSheet>? _work;
    private readonly Func<SpriteSheet?>? _rival;
    private bool _placed;
    private double _petX;

    // The module of the merchant opens and closes with its shop.
    private const int ArriveFrames = 44, OpenFrames = 9;
    private bool _open;
    private double _toggledAt = double.NegativeInfinity;

    /// <param name="rival">Gives the pictures of the rival of a duel, once they are ready.</param>
    /// <param name="pet">The window of the pet. The thief runs in front of it, and the other things stand behind.</param>
    public EventWindow(GameEvent shown, nint pet, EventMarks marks, Action clicked, Func<SpriteSheet?>? rival) : base(null, 0, shown.Kind == EventKind.Thief ? pet : 0, takesClicks: shown.Kind != EventKind.Stairs)
    {
        (Event, _pet, _marks, _clicked, _rival) = (shown, pet, marks, clicked, rival);
        if (shown is DuelEvent) return;
        string name = shown.Kind.ToString().ToLowerInvariant();
        _work = Task.Run(() => Wardrobe.Event(name));
    }

    public GameEvent Event { get; }

    /// <summary>A short animation is running, even if nothing moves in the event.</summary>
    public bool Fast { get; private set; }

    /// <param name="petX">A rival looks at the pet.</param>
    public void Update(double scale, double petX)
    {
        if (!Event.Over) _petX = petX;
        // The enemy is out: its own window shows it, until it falls. Then only a beaten rival is still there for a moment.
        if (Event is ChallengeEvent { InFight: true } && !(Event is DuelEvent && Event.Phase == EventPhase.Won && Event.PhaseTime > Glitch.DieLength - 0.1))
        {
            Hide();
            return;
        }
        if (Event is DuelEvent) Sheet = _rival?.Invoke();
        if (_work is { IsCompleted: false } || _work is null && Sheet is null) return;
        if (Sheet is null)
        {
            Sheet = _work!.GetAwaiter().GetResult();
            GC.Collect(GC.MaxGeneration, GCCollectionMode.Aggressive, true, true); // unpacking leaves several MB behind
        }

        double time = Event.PhaseTime, up = 0, side = 0, opacity = 1, stretch = 1;
        int at = (int)(time * Rate), slow = (int)(time * 12);
        var (name, frame, facing, radius, middle) = ("rest", 0, 1, 0, 0);
        SpriteOverlay? over = null;
        switch (Event)
        {
            case StairsEvent:
                (name, frame) = Event.Phase == EventPhase.Won ? ("open", at) : ("rest", slow % 24);
                up = 4 * Math.Sin(time * 2);
                break;
            case WaveEvent or BossEvent:
                frame = slow % 16;
                break;
            case ChestEvent chest:
                (radius, middle) = (56, -40);
                bool beat = Event.Phase == EventPhase.Running && chest.Results.Count > 0 && chest.Results[^1] && time - chest.Beats[chest.Results.Count - 1] is >= 0 and < 6 / Rate;
                (name, frame) = Event.Phase == EventPhase.Won ? ("open", at) : beat ? ("beat", (int)((time - chest.Beats[chest.Results.Count - 1]) * Rate)) : ("rest", (int)(time * 8) % 12);
                if (Event.Phase == EventPhase.Running || chest.Jammed) over = _marks.Rings(chest, scale);
                if (chest.MistakeAgo < 0.3) side = 6 * (1 - chest.MistakeAgo / 0.3) * Math.Cos(chest.MistakeAgo * 60);
                break;
            case DuelEvent duel:
                facing = duel.X < _petX ? 1 : -1;
                (radius, middle) = (Event.Phase == EventPhase.Waiting ? 56 : 0, -83);
                (name, frame) = Rival.PictureOf(duel);
                name += facing > 0 ? "R" : "L";
                break;
            case ThiefEvent thief:
                (radius, middle, facing) = (52, -56, thief.Facing);
                (name, frame) = Event.Phase == EventPhase.Appear ? ("arrive", at)
                    : Event.Phase == EventPhase.Leave ? ("escape", at)
                    : Event.Phase == EventPhase.Won ? ("caught", at)
                    : thief.HitAgo < 4 / Rate ? ("hit", (int)(thief.HitAgo * Rate))
                    : !thief.Moving ? ("rest", slow % 24)
                    : Event.Phase == EventPhase.Running ? ("run", at % 14) : ("walk", at % 24);
                break;
            case MerchantEvent merchant:
                bool here = Event.Phase is EventPhase.Waiting or EventPhase.Running;
                (radius, middle) = (here ? 62 : 0, -66);
                (name, frame) = Merchant(merchant, time);
                if (here && !_open && name == "rest") over = _marks.Bubble(scale);
                break;
        }
        switch (Event.Phase)
        {
            case not EventPhase.Won when Event is ThiefEvent: break; // its pictures already do it
            case EventPhase.Appear: Fade(time / (Event is MerchantEvent ? 0.15 : Event.AppearTime)); break;
            case EventPhase.Leave: Fade((Event.LeaveTime - time) / (Event is MerchantEvent ? 0.2 : Event.LeaveTime)); break;
            case EventPhase.Won: Fade((GameEvent.WonLength - time) / 0.4); break;
        }

        var clip = Sheet[name];
        Show(new Scene(clip, Math.Clamp(frame, 0, clip.Frames.Length - 1), facing, -1, middle * 2, Event.Phase is EventPhase.Waiting or EventPhase.Running ? radius : 0, over, stretch,
            Opacity: Math.Round(Math.Clamp(opacity, 0, 1) * 20) / 20, Fringe: Event is DuelEvent), Event.X + side * scale, Event.Y - up * scale, scale);

        const uint noMove = 0x2;
        if (_placed || Event.Kind == EventKind.Thief) return;
        _placed = true;
        SetWindowPos(Handle, _pet, 0, 0, 0, 0, noMove | SwpNoSize | SwpNoActivate);

        void Fade(double part)
        {
            part = Math.Clamp(part, 0, 1);
            if (Event.Kind is EventKind.Wave or EventKind.Boss) stretch = Math.Max(0.05, Math.Round(part * 20) / 20); // the rift opens and closes
            else opacity = part;
        }
    }

    /// <summary>It lands, waits, shows what it sells, thanks for a trade, and flies away.</summary>
    private (string, int) Merchant(MerchantEvent merchant, double time)
    {
        int at = (int)(time * Rate), slow = (int)(time * 12);
        Fast = false;
        if (merchant.Phase == EventPhase.Leave)
        {
            // It has just the time to close its module before it takes off.
            return _open && at < OpenFrames ? ("open", OpenFrames - 1 - at) : ("leave", at);
        }
        if (merchant.Phase == EventPhase.Appear) return ("arrive", at);
        int landed = at + (int)(merchant.AppearTime * Rate);
        if (merchant.Phase == EventPhase.Waiting) return landed < ArriveFrames ? ("arrive", landed) : ("rest", (landed - ArriveFrames) / 2 % 24);

        if (merchant.Browsing != _open) (_open, _toggledAt) = (merchant.Browsing, time);
        int since = (int)((time - _toggledAt) * Rate), traded = (int)Math.Min(merchant.TradedAgo * Rate, 1000);
        Fast = since < OpenFrames || traded < 25;
        if (since < OpenFrames) return ("open", _open ? since : OpenFrames - 1 - since);
        return _open ? traded < 25 ? ("trade", traded) : ("shop", slow % 12) : ("rest", slow % 24);
    }

    protected override bool OnMessage(uint message, nint wParam, nint lParam)
    {
        const uint leftButtonDown = 0x201, leftButtonDoubleClick = 0x203;
        if (message is not (leftButtonDown or leftButtonDoubleClick)) return false;
        _clicked();
        return true;
    }
}
