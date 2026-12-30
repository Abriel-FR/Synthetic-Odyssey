namespace SyntheticOdyssey.Core;

public enum PetAction { Idle, Walk, Jump, Fall, Land, HoldOn, Carried, Guard, Strike, Celebrate, Off, Reboot }

/// <summary>
/// Movement rules of the pet. Knows nothing about how it is drawn or where windows come from.
/// X is the center of the feet and Y the ground under them.
/// </summary>
public sealed class Pet(PetTuning tuning, Random random, double x, double y)
{
    public const double StrikeHitTime = 0.16, StrikeLength = 0.4, CelebrateLength = 1.4, RebootLength = 1.2;
    private const double SoftLanding = 0.18, HardLanding = 1.3, GripRelease = 0.4;

    private readonly HashSet<nint> _covering = [];
    private DesktopMap? _map;
    private Box _supportBounds;
    private double _vx, _vy, _highestY = y, _decisionIn, _windowSpeed, _stillFor = GripRelease;

    public double X { get; private set; } = x;
    public double Y { get; private set; } = y;
    public int Facing { get; private set; } = 1;
    public PetAction Action { get; private set; } = PetAction.Fall;

    /// <summary>Seconds since the current action began.</summary>
    public double ActionTime { get; private set; }

    /// <summary>True for a long fall, and for the landing that ends it.</summary>
    public bool Tumbling { get; private set; }

    /// <summary>The window it stands on, or 0 on the taskbar and in the air.</summary>
    public nint SupportWindow { get; private set; }

    /// <summary>False after a defeat, until it starts again.</summary>
    public bool Powered { get; private set; } = true;

    /// <summary>The window under it is moving, or was a moment ago.</summary>
    public bool Riding => SupportWindow != 0 && _stillFor < GripRelease;

    /// <summary>On its feet with nothing else to do.</summary>
    public bool CanFight => Action is PetAction.Idle or PetAction.Walk or PetAction.Guard;

    private Box Body => BodyAt(X, Y);
    private bool Airborne => Action is PetAction.Jump or PetAction.Fall;

    public void PickUp()
    {
        SupportWindow = 0;
        Tumbling = false;
        Begin(PetAction.Carried);
    }

    public void CarryTo(double x, double y)
    {
        if (Action == PetAction.Carried) (X, Y) = (x, y);
    }

    public void Release()
    {
        if (Action != PetAction.Carried) return;
        _map = null; // look again at which windows are around the pet
        StartFalling();
    }

    /// <summary>Stops and faces an enemy.</summary>
    public void Guard(int facing)
    {
        if (!CanFight) return;
        Facing = facing;
        if (Action != PetAction.Guard) Begin(PetAction.Guard);
    }

    public void Strike()
    {
        if (CanFight) Begin(PetAction.Strike);
    }

    public void Celebrate()
    {
        if (CanFight || Action == PetAction.Strike) Begin(PetAction.Celebrate);
    }

    /// <summary>Goes back to its walk after a fight that nobody won.</summary>
    public void StandDown()
    {
        if (Action is PetAction.Guard or PetAction.Strike) Rest();
    }

    public void PowerOff()
    {
        Powered = false;
        if (CanFight || Action == PetAction.Strike) Rest();
    }

    public void PowerOn()
    {
        Powered = true;
        if (Action == PetAction.Off) Begin(PetAction.Reboot);
    }

    public void Step(double seconds, DesktopMap map)
    {
        if (seconds <= 0) return;
        ActionTime += seconds;
        if (Action == PetAction.Carried) return;

        KeepInside(map);
        if (!Airborne) FollowSupport(seconds, map);
        NoticeCoveringWindows(map);

        if (Airborne) Fly(seconds, map);
        else StayOnSupport(seconds, map);
    }

    private void KeepInside(DesktopMap map)
    {
        X = Math.Clamp(X, map.Area.Left + tuning.HalfWidth, map.Area.Right - tuning.HalfWidth);
        if (Y > map.Ground) Y = map.Ground;
    }

    /// <summary>Rides a window that moves slowly, and lets go of one that moves fast or goes away.</summary>
    private void FollowSupport(double seconds, DesktopMap map)
    {
        if (SupportWindow == 0) return;
        if (map.FindWindow(SupportWindow) is not { } now) { StartFalling(); return; }

        double left = now.Left - _supportBounds.Left, right = now.Right - _supportBounds.Right;
        double dx = Math.Abs(left - right) < 1 ? left : 0; // otherwise it is being resized
        double dy = now.Top - _supportBounds.Top;
        _supportBounds = now;

        bool moved = dx != 0 || dy != 0;
        double speed = Math.Sqrt(dx * dx + dy * dy) / seconds;
        _windowSpeed += (speed - _windowSpeed) * Math.Min(1, seconds * 12);
        if (_windowSpeed > tuning.GripSpeed) { StartFalling(); return; }

        X += dx;
        Y += dy;
        _stillFor = moved ? 0 : _stillFor + seconds;
        if (moved)
        {
            if (Powered && Action != PetAction.HoldOn) Begin(PetAction.HoldOn);
        }
        else if (Action == PetAction.HoldOn && _stillFor > GripRelease)
        {
            Rest();
        }
    }

    /// <summary>
    /// A window that opens or moves over the pet does not trap it: the pet stays in front of that window
    /// until it has walked out, and the window is rigid again afterwards.
    /// </summary>
    private void NoticeCoveringWindows(DesktopMap map)
    {
        var body = Body;
        if (!ReferenceEquals(map, _map))
        {
            _map = map;
            foreach (var solid in map.Solids)
                if (solid.Bounds.Overlaps(body, 0.5)) _covering.Add(solid.WindowId);
        }
        if (_covering.Count > 0)
            _covering.RemoveWhere(id => !map.Solids.Any(s => s.WindowId == id && s.Bounds.Overlaps(body, 0.5)));
    }

    private void StayOnSupport(double seconds, DesktopMap map)
    {
        if (!HasFooting(map)) { StartFalling(); return; }

        switch (Action)
        {
            case PetAction.Land when ActionTime > (Tumbling ? HardLanding : SoftLanding):
                Tumbling = false;
                Rest();
                break;
            case PetAction.Strike when ActionTime > StrikeLength:
                Begin(PetAction.Guard);
                break;
            case PetAction.Celebrate when ActionTime > CelebrateLength:
            case PetAction.Reboot when ActionTime > RebootLength:
                Rest();
                break;
            case PetAction.Idle when _covering.Count > 0 && ExitDirection(map) is var exit and not 0:
                Facing = exit;
                StartWalking();
                break;
            case PetAction.Idle when ActionTime > _decisionIn:
                if (random.NextDouble() < 0.5) Facing = -Facing;
                StartWalking();
                break;
            case PetAction.Walk when ActionTime > _decisionIn && _covering.Count == 0:
                Rest();
                break;
            case PetAction.Walk:
                Walk(seconds, map);
                break;
        }
    }

    private void Walk(double seconds, DesktopMap map)
    {
        double from = X, to = X + Facing * tuning.WalkSpeed * seconds;

        double min = map.Area.Left + tuning.HalfWidth, max = map.Area.Right - tuning.HalfWidth;
        if (to < min || to > max) { X = Math.Clamp(to, min, max); Facing = -Facing; return; }

        foreach (var solid in map.Solids)
        {
            if (_covering.Contains(solid.WindowId)) continue;
            double side = Facing > 0 ? solid.Bounds.Left : solid.Bounds.Right;
            double reachedFrom = (side - (from + Facing * tuning.HalfWidth)) * Facing;
            double reachedTo = (side - (to + Facing * tuning.HalfWidth)) * Facing;
            if (reachedFrom < -0.001 || reachedTo >= 0) continue; // not reaching this side now

            bool blocked = solid.Bounds.Overlaps(BodyAt(to, Y));
            if (CanJumpOnto(solid, map) && (blocked || random.NextDouble() < 0.5))
            {
                X = side - Facing * tuning.HalfWidth;
                double rise = Y - solid.Bounds.Top + tuning.Height * 0.4;
                Leap(Math.Sqrt(2 * tuning.Gravity * rise));
                return;
            }
            if (blocked)
            {
                X = side - Facing * tuning.HalfWidth;
                Facing = -Facing;
                return;
            }
        }

        X = to;
        if (HasFooting(map)) return;

        if (random.NextDouble() < tuning.EdgeHopChance)
        {
            Leap(tuning.Gravity * 0.2);
        }
        else
        {
            X = from;
            Facing = -Facing;
        }
    }

    private bool CanJumpOnto(Solid solid, DesktopMap map)
    {
        double top = solid.Bounds.Top, rise = Y - top;
        if (!solid.IsWindowTop || rise <= 0 || rise > tuning.JumpReach || top - tuning.Height < map.Area.Top) return false;

        double edge = Facing > 0 ? solid.Bounds.Left : solid.Bounds.Right;
        double landing = edge + Facing * tuning.HalfWidth;
        if (landing < solid.Bounds.Left || landing > solid.Bounds.Right) return false;

        var column = new Box(Math.Min(X, landing) - tuning.HalfWidth, top - tuning.Height, Math.Max(X, landing) + tuning.HalfWidth, top);
        var climb = BodyAt(edge - Facing * tuning.HalfWidth, Y) with { Top = top - tuning.Height };
        return !map.Solids.Any(s => !_covering.Contains(s.WindowId) && (s.Bounds.Overlaps(column, 0.5) || s.Bounds.Overlaps(climb, 0.5)));
    }

    private void Fly(double seconds, DesktopMap map)
    {
        // Short steps, so that a fast fall never goes through a thin window.
        while (seconds > 0 && Airborne)
        {
            double step = Math.Min(seconds, 1 / 120.0);
            seconds -= step;
            FlyStep(step, map);
        }
        _covering.RemoveWhere(id => !map.Solids.Any(s => s.WindowId == id && s.Bounds.Overlaps(Body, 0.5)));
    }

    private void FlyStep(double seconds, DesktopMap map)
    {
        X = Math.Clamp(X + _vx * seconds, map.Area.Left + tuning.HalfWidth, map.Area.Right - tuning.HalfWidth);
        foreach (var solid in map.Solids)
        {
            if (_covering.Contains(solid.WindowId) || !solid.Bounds.Overlaps(Body)) continue;
            X = _vx > 0 ? solid.Bounds.Left - tuning.HalfWidth : _vx < 0 ? solid.Bounds.Right + tuning.HalfWidth : X;
        }

        _vy = Math.Min(_vy + tuning.Gravity * seconds, tuning.MaxFallSpeed);
        double from = Y;
        Y += _vy * seconds;
        _highestY = Math.Min(_highestY, Y);

        if (_vy > 0)
        {
            if (Action == PetAction.Jump && Y - _highestY > tuning.TumbleHeight) Begin(PetAction.Fall);
            Tumbling = Y - _highestY > tuning.TumbleHeight;
        }

        foreach (var solid in map.Solids)
        {
            var box = solid.Bounds;
            if (_covering.Contains(solid.WindowId) || !box.Overlaps(Body)) continue;

            if (_vy < 0) { Y = box.Bottom + tuning.Height; _vy = 0; }
            else if (from <= box.Top + 0.001 && solid.IsWindowTop && IsOver(box)) { LandOn(box.Top, solid.WindowId, map); return; }
            else X = X < (box.Left + box.Right) / 2 ? box.Left - tuning.HalfWidth : box.Right + tuning.HalfWidth; // clipped a corner
        }

        if (Y >= map.Ground) LandOn(map.Ground, 0, map);
    }

    private void LandOn(double y, nint window, DesktopMap map)
    {
        Y = y;
        _vx = _vy = 0;
        _windowSpeed = 0;
        SupportWindow = window;
        _supportBounds = window == 0 ? default : map.FindWindow(window)!.Value;
        Begin(PetAction.Land);
    }

    private bool HasFooting(DesktopMap map)
    {
        if (SupportWindow == 0) return Y >= map.Ground;
        foreach (var solid in map.Solids)
            if (solid.WindowId == SupportWindow && solid.IsWindowTop && Math.Abs(solid.Bounds.Top - Y) < 1 && IsOver(solid.Bounds))
                return true;
        return false;
    }

    private bool IsOver(Box box) => X >= box.Left - tuning.FootReach && X <= box.Right + tuning.FootReach;

    /// <summary>Shortest way out from under the covering windows, or 0 when they span the whole screen.</summary>
    private int ExitDirection(DesktopMap map)
    {
        double left = double.MaxValue, right = double.MinValue;
        foreach (var solid in map.Solids)
        {
            if (!_covering.Contains(solid.WindowId)) continue;
            left = Math.Min(left, solid.Bounds.Left);
            right = Math.Max(right, solid.Bounds.Right);
        }
        bool canLeft = left - 2 * tuning.HalfWidth >= map.Area.Left, canRight = right + 2 * tuning.HalfWidth <= map.Area.Right;
        if (canLeft && canRight) return X - left < right - X ? -1 : 1;
        return canLeft ? -1 : canRight ? 1 : 0;
    }

    private void Leap(double speed)
    {
        SupportWindow = 0;
        _vx = Facing * tuning.AirSpeed;
        _vy = -speed;
        _highestY = Y;
        Begin(PetAction.Jump);
    }

    private void StartFalling()
    {
        SupportWindow = 0;
        _vx = _vy = 0;
        _highestY = Y;
        Tumbling = false;
        Begin(PetAction.Fall);
    }

    private void Rest()
    {
        _decisionIn = Between(tuning.MinRest, tuning.MaxRest);
        Begin(Powered ? PetAction.Idle : PetAction.Off);
    }

    private void StartWalking()
    {
        _decisionIn = Between(tuning.MinWalk, tuning.MaxWalk);
        Begin(PetAction.Walk);
    }

    private void Begin(PetAction action)
    {
        Action = action;
        ActionTime = 0;
    }

    private double Between(double min, double max) => min + random.NextDouble() * (max - min);

    private Box BodyAt(double x, double y) => new(x - tuning.HalfWidth, y - tuning.Height, x + tuning.HalfWidth, y);
}
