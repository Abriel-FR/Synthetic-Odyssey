using SyntheticOdyssey.Core;
using static SyntheticOdyssey.App.NativeMethods;

namespace SyntheticOdyssey.App;

/// <summary>Shows the props and the pieces of scrap that come out of them, each one in its own small window.</summary>
/// <param name="pet">The window of the pet. A prop stands behind it, and goes in front once the owner takes it.</param>
internal sealed class PropWindows(nint pet) : IDisposable
{
    private const double Rate = 24;

    private readonly List<PropWindow> _windows = [];
    private readonly List<Scrap> _scraps = [];
    private SpriteSheet? _scrapSheet;

    /// <summary>The owner holds a prop, or one flies: worth the most frames.</summary>
    public bool Fast => _scraps.Count > 0 || _windows.Exists(w => w.Prop.Action is PropAction.Held or PropAction.Fly);

    public void Update(double seconds, Props props, Pet target, double ground, double scale)
    {
        for (int i = _windows.Count - 1; i >= 0; i--)
        {
            if (props.All.Contains(_windows[i].Prop)) continue;
            _windows[i].Dispose();
            _windows.RemoveAt(i);
        }
        foreach (var prop in props.All)
        {
            var window = _windows.Find(w => w.Prop == prop);
            if (window is null) _windows.Add(window = new PropWindow(prop, props, pet));
            if (window.Update(scale)) Scatter(prop, scale);
        }

        for (int i = _scraps.Count - 1; i >= 0; i--)
        {
            if (_scraps[i].Update(seconds, target, ground, scale)) continue;
            _scraps[i].Dispose();
            _scraps.RemoveAt(i);
        }
    }

    private void Scatter(Prop prop, double scale)
    {
        _scrapSheet ??= Wardrobe.Prop("scrap");
        for (int i = 0; i < prop.Scrap; i++) _scraps.Add(new Scrap(_scrapSheet, pet, prop.X, prop.Y - prop.Height * 0.6, scale));
    }

    public void Dispose()
    {
        foreach (var window in _windows) window.Dispose();
        foreach (var scrap in _scraps) scrap.Dispose();
        _windows.Clear();
        _scraps.Clear();
    }

    private sealed class PropWindow : SpriteWindow
    {
        /// <summary>A new prop drops in from this height.</summary>
        private const double DropHeight = 40;

        private readonly Props _props;
        private readonly nint _pet;
        private readonly Task<SpriteSheet> _work;
        private Point? _pressedAt;
        private (double X, double Y) _grip;
        private bool _placed, _inFront, _broken;

        public PropWindow(Prop prop, Props props, nint pet) : base(null, 0, 0)
        {
            (Prop, _props, _pet) = (prop, props, pet);
            _broken = prop.Action == PropAction.Break; // its scrap was already shown, before a pause
            string name = prop.Info.Kind.ToString().ToLowerInvariant();
            _work = Task.Run(() => Wardrobe.Prop(name));
        }

        public Prop Prop { get; }

        /// <returns>True once, when it breaks.</returns>
        public bool Update(double scale)
        {
            bool breaks = Prop.Action == PropAction.Break && !_broken;
            _broken |= breaks;
            if (!_work.IsCompleted) return breaks;
            if (Sheet is null)
            {
                Sheet = _work.GetAwaiter().GetResult();
                GC.Collect(GC.MaxGeneration, GCCollectionMode.Aggressive, true, true); // unpacking leaves several MB behind
            }
            if (Prop.Action == PropAction.Held) Follow();

            double t = Prop.ActionTime, at = t * Rate, up = 0, opacity = 1;
            var (name, frame) = ("rest", (int)(t * 8) % 12);
            switch (Prop.Action)
            {
                case PropAction.Appear:
                    double left = 1 - Math.Min(1, t / Prop.AppearLength);
                    (frame, up, opacity) = (0, DropHeight * left * left, Math.Min(1, at / 5));
                    break;
                case PropAction.Leave:
                    (frame, opacity) = (0, 1 - t / Prop.LeaveLength);
                    break;
                case PropAction.Hit:
                    (name, frame) = ("hit", (int)at);
                    break;
                case PropAction.Fly: // these pictures turn around the middle of the prop
                    (name, frame, up) = ("fly", (int)(at * 0.75) % 12, Prop.Height / scale / 2);
                    if (Prop.Spin < 0) frame = (12 - frame) % 12;
                    break;
                case PropAction.Break:
                    (name, frame, opacity) = ("break", (int)at, 1 - (t - Prop.BreakFadeTime) / (Prop.BreakLength - Prop.BreakFadeTime));
                    break;
            }
            var clip = Sheet[name];
            // Only 20 steps, so that a fade is not drawn more often than needed.
            Show(new Scene(clip, Math.Clamp(frame, 0, clip.Frames.Length - 1), 1, Opacity: Math.Round(Math.Clamp(opacity, 0, 1) * 20) / 20), Prop.X, Prop.Y - up * scale, scale);
            Order();
            return breaks;
        }

        /// <summary>Under the pet at first, and above everything once the owner takes it.</summary>
        private void Order()
        {
            const uint noMove = 0x2;
            const nint topmost = -1;
            bool front = Prop.Action is PropAction.Held or PropAction.Fly;
            if (_placed && front == _inFront) return;
            (_placed, _inFront) = (true, front);
            SetWindowPos(Handle, front ? topmost : _pet, 0, 0, 0, 0, noMove | SwpNoSize | SwpNoActivate);
        }

        private void Follow()
        {
            GetCursorPos(out var now);
            _props.CarryTo(now.X + _grip.X, now.Y + _grip.Y);
        }

        protected override bool OnMessage(uint message, nint wParam, nint lParam)
        {
            const uint mouseMove = 0x200, leftButtonDown = 0x201, leftButtonUp = 0x202, leftButtonDoubleClick = 0x203, captureLost = 0x215;
            switch (message)
            {
                case leftButtonDown or leftButtonDoubleClick when !Prop.Info.Throwable:
                    _props.Click(Prop);
                    return true;
                case leftButtonDown or leftButtonDoubleClick:
                    SetCapture(Handle);
                    GetCursorPos(out var point);
                    _pressedAt = point;
                    return true;
                case mouseMove when _pressedAt is { } start && Prop.Action != PropAction.Held:
                    GetCursorPos(out var now);
                    if (Math.Abs(now.X - start.X) + Math.Abs(now.Y - start.Y) < PetWindow.DragThreshold) return true;
                    _grip = (Prop.X - start.X, Prop.Y - start.Y);
                    if (!_props.Grab(Prop)) ReleaseCapture();
                    return true;
                case leftButtonUp when _pressedAt is not null:
                    bool clicked = Prop.Action != PropAction.Held;
                    ReleaseCapture();
                    if (clicked) _props.Click(Prop);
                    return true;
                case captureLost:
                    _pressedAt = null;
                    if (Prop.Action == PropAction.Held) _props.Release();
                    return true;
            }
            return false;
        }

        public override void Dispose()
        {
            if (_pressedAt is not null) ReleaseCapture();
            base.Dispose();
        }
    }

    /// <summary>A piece that jumps out of a broken prop, then goes to the pet. It is only a picture: the pet already has the scrap.</summary>
    private sealed class Scrap : SpriteWindow
    {
        // At 100 %, from the approved mock-up.
        private const double Gravity = 887, OnGround = 1.3, PetMiddle = 65, Taken = 15;

        private double _x, _y, _speedX, _speedY, _time, _turn;

        public Scrap(SpriteSheet sheet, nint pet, double x, double y, double scale) : base(sheet, 0, pet, takesClicks: false)
        {
            (_x, _y, _turn) = (x, y, Random.Shared.Next(12));
            (_speedX, _speedY) = ((Random.Shared.NextDouble() - 0.5) * 242 * scale, -(193 + Random.Shared.NextDouble() * 129) * scale);
        }

        /// <returns>False once the pet has it.</returns>
        public bool Update(double seconds, Pet pet, double ground, double scale)
        {
            _time += seconds;
            _turn += seconds * Rate * 0.6;
            if (_time < OnGround)
            {
                _speedY += Gravity * scale * seconds;
                _x += _speedX * seconds;
                _y += _speedY * seconds;
                if (_y > ground)
                {
                    _y = ground;
                    _speedY = _speedY > 80 * scale ? _speedY * -0.35 : 0;
                    _speedX *= 0.5;
                }
            }
            else
            {
                double part = Math.Min(1, seconds * 9);
                _x += (pet.X - _x) * part;
                _y += (pet.Y - PetMiddle * scale - _y) * part;
                if (Math.Abs(pet.X - _x) < Taken * scale) return false;
            }
            Show(new Scene(Sheet!["rest"], (int)_turn % 12, 1), _x, _y, scale);
            return true;
        }
    }
}
