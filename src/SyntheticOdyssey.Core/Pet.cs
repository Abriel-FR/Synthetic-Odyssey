namespace SyntheticOdyssey.Core;

public enum PetAction { Idle, Walk, Turn, Crouch, Jump, Climb, Fall, Land, HoldOn, Carried, Guard, Strike, Celebrate, Off, Reboot, Dig, Dodge, Skill, Dash, Block, Grapple, Reel, Glide, Flip, Hang, HangWalk, HangTurn }

/// <summary>
/// Movement rules of the pet. Knows nothing about how it is drawn or where windows come from.
/// X is the center of the feet and Y the ground under them. When it is upside down, Y is the bottom of the window it hangs from.
/// </summary>
/// <param name="abilities">What it has learned, or null for nothing.</param>
public sealed partial class Pet(PetTuning tuning, Random random, double x, double y, Abilities? abilities = null)
{
    // The pictures were animated for these lengths, most of them at 24 pictures a second.
    public const double DodgeLength = 0.5, CelebrateLength = 20 / 30.0 + 34 / 24.0, RebootLength = 27 / 24.0;
    public const double FirstStepLength = 12 / 24.0, StopLength = 12 / 24.0, TurnLength = 26 / 24.0, PivotLength = 14 / 24.0, GuardTurnLength = 8 / 24.0;
    public const double CrouchLength = 8 / 24.0, ClimbLength = 46 / 24.0, SoftLanding = 16 / 24.0, HardLanding = 54 / 24.0;
    /// <summary>A search in the ground, and the moment it finds something.</summary>
    public const double DigLength = 4, DigFindTime = 3;
    /// <summary>The dash: it gathers itself, moves in a flash, then brakes.</summary>
    public const double DashLength = 18 / 24.0, DashStart = 4 / 24.0, DashEnd = 10 / 24.0;
    /// <summary>The hook leaves its hand at HookThrow, and is on the window at the end of the throw.</summary>
    public const double GrappleLength = 10 / 24.0, HookThrow = 4 / 24.0;
    public const double BlockLength = 12 / 24.0, FlipLength = 16 / 24.0;
    /// <summary>The half turn at the beginning of a fall from a ceiling.</summary>
    public const double TurnOverLength = 10 / 24.0;
    private const double GripRelease = 0.4, DrawLength = 10 / 24.0;

    private readonly HashSet<nint> _covering = [];

    /// <summary>Windows and edges it already chose about on this walk: true to jump, false to pass by or turn back. An edge has the id 0.</summary>
    private readonly Dictionary<nint, bool> _choices = [];
    private DesktopMap? _map;
    private Box _supportBounds;
    private double _vx, _vy, _highestY = y, _decisionIn, _windowSpeed, _stillFor = GripRelease, _readyIn, _strides, _strikeRate = 1, _skillLength;
    private nint _target;
    private bool _pivoting, _firstStep, _climbing, _stopping, _dropping;
    private RouteStep? _route;
    private nint _routeFrom;
    private double _routeIn;
    private readonly Abilities _abilities = abilities ?? new Abilities();
    private readonly Dictionary<nint, bool> _ceilingChoices = [];
    private double _dashIn, _strollDashIn = tuning.MinStrollDash, _dashFor, _dashed, _secondJump, _fuel, _fullFuel, _hangIn, _hangFor, _flipFrom;
    private double? _glideTo;
    private double _placedFor;
    private nint _aim;
    private bool _canGlide, _softly, _toCeiling;
    private Box? _dashSweep;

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

    /// <summary>Turns around on the spot, instead of between two steps.</summary>
    public bool Pivoting => Action == PetAction.Turn && _pivoting;

    /// <summary>It starts from a rest: the first step brings it to its walk.</summary>
    public bool StartsWalking => Action == PetAction.Walk && _firstStep && ActionTime < FirstStepLength;

    /// <summary>Part of the current stride, from 0 (left foot just put down) to 1.</summary>
    public double Stride => _strides - Math.Floor(_strides);

    /// <summary>How many times faster than a walk on the ground its steps follow each other.</summary>
    public double StridePace => Action == PetAction.HangWalk ? _abilities.ValueOf(Ability.MagneticBoots) : 1;

    /// <summary>It jumps to hang from the edge of a high window.</summary>
    public bool ReachesForEdge => Action == PetAction.Jump && _climbing;

    /// <summary>Speed upwards, below 0 when it falls.</summary>
    public double RisingSpeed => -_vy;

    /// <summary>The attack it is making, or made last.</summary>
    public Blow Blow { get; private set; } = Weapon.Of(WeaponType.Blade).Quick;

    /// <summary>Seconds since that attack began, at the speed of the attack.</summary>
    public double BlowTime => ActionTime * _strikeRate;

    /// <summary>The picture of the attack animation to show, from 0 to <see cref="Blow.LastFrame"/>.</summary>
    public int StrikeFrame => (int)Blow.FrameAt(BlowTime);

    /// <summary>In a fight, on its feet, whatever it is doing there.</summary>
    public bool InFight => Action is PetAction.Guard or PetAction.Strike or PetAction.Dodge or PetAction.Block or PetAction.Skill;

    /// <summary>Its weapon is out and it faces the enemy it was told to.</summary>
    public bool Ready => Action == PetAction.Guard && _readyIn <= 0;

    /// <summary>On its feet with nothing else to do.</summary>
    public bool CanFight => Action is PetAction.Idle or PetAction.Walk or PetAction.Guard;

    /// <summary>A place it wants to touch. It goes there by itself as soon as the windows make a way up, and walks as usual until then.</summary>
    public (double X, double Y)? Goal
    {
        get => _goal;
        set => (_goal, _route, _routeIn) = (value, null, 0);
    }
    private (double X, double Y)? _goal;

    /// <summary>The windows make a way to its goal, and it follows it.</summary>
    public bool HasRoute => _route is not null;

    /// <summary>Something that runs away on the taskbar, or null. A pet that can dash goes after it.</summary>
    public double? Chase { get; set; }

    /// <summary>Where its last dash began.</summary>
    public double DashFrom { get; private set; }

    /// <summary>Seconds since it jumped again in the air.</summary>
    public double SecondJumpAgo { get; private set; } = double.PositiveInfinity;

    /// <summary>The corner of the window that its hook flies to or holds, or null.</summary>
    public (double X, double Y)? Hook { get; private set; }

    /// <summary>How far the hook is on its way, from 0 in its hand to 1 on the window.</summary>
    public double HookOut => Action switch
    {
        PetAction.Grapple => Math.Clamp((ActionTime - HookThrow) / (GrappleLength - HookThrow), 0, 1),
        PetAction.Reel => 1,
        _ => 0,
    };

    /// <summary>What is left for its thrusters while it glides, from 1 to 0.</summary>
    public double Fuel => Action == PetAction.Glide ? Math.Clamp(_fuel / _fullFuel, 0, 1) : 0;

    /// <summary>It hangs by its boots: Y is the bottom of the window, and its body is under it.</summary>
    public bool UpsideDown { get; private set; }

    /// <summary>This fall began upside down: it turns over first.</summary>
    public bool FromCeiling { get; private set; }

    /// <summary>Its dash goes through this place at this very moment.</summary>
    public bool Tackles(double x, double halfWidth) => SupportWindow == 0 && _dashSweep is { } sweep && x + halfWidth >= sweep.Left && x - halfWidth <= sweep.Right;

    private Box Body => BodyAt(X, UpsideDown ? Y + tuning.Height : Y);
    private bool Airborne => Action is PetAction.Jump or PetAction.Fall or PetAction.Reel or PetAction.Glide or PetAction.Flip;

    /// <summary>Gets down from its window, in front of the ones below, when it has nothing else to do.</summary>
    public void DropDown()
    {
        ForgetPlace();
        if (UpsideDown) LetGo();
        if (SupportWindow == 0 || !CanFight) return;
        StartFalling();
        _dropping = true;
    }

    public void PickUp()
    {
        ForgetPlace();
        SupportWindow = 0;
        Tumbling = _dropping = _canGlide = _softly = _toCeiling = FromCeiling = UpsideDown = false;
        Hook = null;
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
        _placedFor = tuning.PlacedFor;
    }

    /// <summary>Stops, draws its weapon, then faces an enemy.</summary>
    public void Guard(int facing)
    {
        ForgetPlace();
        if (!CanFight) return;
        if (Action == PetAction.Walk)
        {
            _stopping = true; // it finishes its step
        }
        else if (Action == PetAction.Idle && _stopping && ActionTime < StopLength)
        {
            return;
        }
        else if (Action != PetAction.Guard)
        {
            _readyIn = DrawLength;
            Begin(PetAction.Guard);
        }
        else if (Facing != facing && Ready)
        {
            Facing = facing;
            _readyIn = GuardTurnLength;
        }
    }

    /// <summary>Looks for a treasure where it stands.</summary>
    public void Dig()
    {
        if (Action == PetAction.Idle && Powered) Begin(PetAction.Dig);
    }

    /// <param name="rate">Above 1, the whole blow is faster.</param>
    public void Strike(Blow blow, double rate = 1)
    {
        if (!Ready) return;
        Blow = blow;
        _strikeRate = rate;
        Begin(PetAction.Strike);
    }

    /// <summary>Slips under an attack that comes from this side. Nothing hits it meanwhile.</summary>
    public void Dodge(int facing)
    {
        if (!Ready) return;
        Facing = facing;
        Begin(PetAction.Dodge);
    }

    /// <summary>Raises its weapon against an attack that comes from this side.</summary>
    public void Block(int facing)
    {
        if (!Ready) return;
        Facing = facing;
        Begin(PetAction.Block);
    }

    /// <summary>Makes the gesture of a skill.</summary>
    public void UseSkill(double length)
    {
        if (!Ready) return;
        _skillLength = length;
        Begin(PetAction.Skill);
    }

    public void Celebrate()
    {
        if (CanFight || InFight) Begin(PetAction.Celebrate);
    }

    /// <summary>Goes back to its walk after a fight that nobody won.</summary>
    public void StandDown()
    {
        if (InFight) Rest();
    }

    public void PowerOff()
    {
        Powered = false;
        ForgetPlace();
        if (CanFight || InFight) Rest();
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
        _readyIn -= seconds;
        _dashIn -= seconds;
        _strollDashIn -= seconds;
        _hangIn -= seconds;
        _placedFor -= seconds;
        SecondJumpAgo += seconds;
        _dashSweep = null;
        if (Action == PetAction.Carried) return;

        KeepInside(map);
        if (!Airborne) FollowSupport(seconds, map);
        NoticeCoveringWindows(map);
        FollowRoute(seconds, map);
        if (_placedFor > 0 && Action == PetAction.Fall && ActionTime <= seconds) CatchCeiling(map);

        if (Airborne) Fly(seconds, map);
        else if (UpsideDown) Hang(seconds, map);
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
        double dy = UpsideDown ? now.Bottom - _supportBounds.Bottom : now.Top - _supportBounds.Top;
        _supportBounds = now;

        bool moved = dx != 0 || dy != 0;
        double speed = Math.Sqrt(dx * dx + dy * dy) / seconds;
        _windowSpeed += (speed - _windowSpeed) * Math.Min(1, seconds * 12);
        if (_windowSpeed > tuning.GripSpeed) { StartFalling(); return; }

        X += dx;
        Y += dy;
        _stillFor = moved ? 0 : _stillFor + seconds;
        if (UpsideDown)
        {
            if (moved && Action != PetAction.Hang) Begin(PetAction.Hang);
        }
        else if (moved)
        {
            if (Powered && Action is not (PetAction.HoldOn or PetAction.Climb)) Begin(PetAction.HoldOn);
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
        if (UpsideDown)
            foreach (var solid in map.Solids) // it walks in front of them
                if (IsBehind(solid.WindowId, SupportWindow, map) && solid.Bounds.Overlaps(body, 0.5)) _covering.Add(solid.WindowId);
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
            case PetAction.Strike when BlowTime > Blow.Length:
            case PetAction.Dodge when ActionTime > DodgeLength:
            case PetAction.Block when ActionTime > BlockLength:
            case PetAction.Skill when ActionTime > _skillLength:
                Begin(PetAction.Guard);
                break;
            case PetAction.Celebrate when ActionTime > CelebrateLength:
            case PetAction.Reboot when ActionTime > RebootLength:
                Rest();
                break;
            case PetAction.Dig when ActionTime > DigLength:
            case PetAction.Climb when ActionTime > ClimbLength:
                Rest();
                break;
            case PetAction.Dash:
                Dash(seconds, map);
                break;
            case PetAction.Grapple when ActionTime > GrappleLength:
                SupportWindow = 0;
                Begin(PetAction.Reel);
                break;
            case PetAction.Crouch when ActionTime > CrouchLength:
                Leap(map);
                break;
            case PetAction.Turn when ActionTime > (_pivoting ? PivotLength : TurnLength):
                Facing = -Facing;
                StartWalking(firstStep: _pivoting);
                break;
            case PetAction.Idle when _placedFor > 0 && CeilingAbove(map) is { } ceiling:
                JumpUnder(ceiling);
                break;
            case PetAction.Idle when _covering.Count > 0 && ExitDirection(map) is var exit and not 0:
                Go(exit);
                break;
            case PetAction.Idle when StartsDash(map):
                break;
            case PetAction.Idle when ActionTime > (_route is null ? _decisionIn : Math.Min(_decisionIn, tuning.RouteRest)):
                Go(ChooseDirection(map));
                break;
            case PetAction.Walk when !StartsWalking:
                Walk(seconds, map);
                break;
        }
    }

    /// <summary>Leaves a rest in this direction.</summary>
    private void Go(int direction)
    {
        if (direction != Facing) Turn(onTheSpot: true);
        else StartWalking(firstStep: true);
    }

    private int ChooseDirection(DesktopMap map)
    {
        if (_route is { } route) return DirectionOf(route);
        int direction = random.NextDouble() < 0.5 ? -Facing : Facing;
        double needed = tuning.StrideLength + tuning.StartShift;
        return FreeAhead(map, direction) < needed && FreeAhead(map, -direction) >= needed ? -direction : direction;
    }

    private void Walk(double seconds, DesktopMap map)
    {
        if (StartsDash(map)) return;
        if (!_stopping && _route is null && CeilingAbove(map) is { } ceiling)
        {
            JumpUnder(ceiling);
            return;
        }
        double step = tuning.WalkSpeed * seconds;
        int before = (int)(_strides * 2);
        _strides += step / tuning.StrideLength;
        int halves = (int)(_strides * 2);
        if (halves != before)
        {
            // It only stops and turns at the step where the pictures of both moves follow each other.
            bool leftFoot = halves % 2 == 0;
            if (leftFoot && (_stopping || ActionTime > _decisionIn && _covering.Count == 0 && _route is null))
            {
                Shift(tuning.StopShift, map);
                Rest();
                _stopping = true;
                return;
            }
            if (leftFoot == Facing > 0 && ShouldTurn(map)) { Turn(onTheSpot: false); return; }
        }

        if (!_stopping && WindowToJumpOn(map) is { } window) { Crouch(window); return; }

        double free = FreeAhead(map, Facing);
        X += Facing * Math.Clamp(free, 0, step);
        if (free > step) return;
        if (_stopping)
        {
            Rest(); // no room to finish its step
            _stopping = true;
            return;
        }
        if (AtEdge(map) && Chooses(0, tuning.EdgeHopChance)) Crouch(0);
        else Turn(onTheSpot: false); // something came in its way
    }

    /// <summary>The next step that allows a turn would be too late.</summary>
    private bool ShouldTurn(DesktopMap map)
    {
        double free = FreeAhead(map, Facing);
        if (_route is { } route)
        {
            if (DirectionOf(route) != Facing) return true;
            if (!_stopping && Math.Abs(route.X - X) <= free) return false;
        }
        if (free >= tuning.StrideLength * 1.1) return false;
        bool edgeFirst = SupportWindow != 0 && EdgeAhead(map, Facing) <= free;
        return !edgeFirst || !Chooses(0, tuning.EdgeHopChance);
    }

    /// <summary>How far it can walk before a wall, a window that it cannot get onto, or an edge.</summary>
    private double FreeAhead(DesktopMap map, int direction)
    {
        double free = direction > 0 ? map.Area.Right - tuning.HalfWidth - X : X - map.Area.Left - tuning.HalfWidth;
        foreach (var solid in map.Solids)
        {
            if (_covering.Contains(solid.WindowId)) continue;
            double distance = (Side(solid, direction) - X) * direction - tuning.HalfWidth;
            if (distance < -0.001 || distance >= free || !solid.Bounds.Overlaps(BodyAt(X, Y) with { Left = double.MinValue, Right = double.MaxValue }, 0.5)) continue;
            if (_stopping || direction != Facing || !CanGetOnto(solid, map) || !Dares(solid)) free = distance; // it does not jump while it stops
        }
        if (SupportWindow == 0) return free;

        double edge = EdgeAhead(map, direction);
        return Math.Min(free, Math.Max(0, edge));
    }

    private double EdgeAhead(DesktopMap map, int direction)
    {
        double edge = 0;
        foreach (var solid in map.Solids)
            if (solid.WindowId == SupportWindow && solid.IsWindowTop && IsOver(solid.Bounds)) edge = Math.Max(edge, (Side(solid, -direction) - X) * direction);
        return edge;
    }

    private bool AtEdge(DesktopMap map) => SupportWindow != 0 && EdgeAhead(map, Facing) < 1;

    /// <summary>The side that something going in this direction meets first.</summary>
    private static double Side(Solid solid, int direction) => direction > 0 ? solid.Bounds.Left : solid.Bounds.Right;

    private bool Chooses(nint id, double chance)
    {
        if (!_choices.TryGetValue(id, out bool yes)) _choices[id] = yes = random.NextDouble() < chance;
        return yes;
    }

    /// <summary>A window close enough to jump on its top. It always does when that window blocks the way, and sometimes otherwise.</summary>
    private Solid? WindowToJumpOn(DesktopMap map)
    {
        foreach (var solid in map.Solids)
        {
            double distance = (Side(solid, Facing) - X) * Facing;
            if (distance < 0 || distance > tuning.LeapDistance || _covering.Contains(solid.WindowId) || !CanGetOnto(solid, map) || !Dares(solid)) continue;
            bool wanted = _route is { } route ? route.Window == solid.WindowId && route.Direction == Facing : Chooses(solid.WindowId, 0.5);
            if (wanted || solid.Bounds.Overlaps(BodyAt(X, Y) with { Left = double.MinValue, Right = double.MaxValue }, 0.5)) return solid;
        }
        return null;
    }

    /// <summary>How high above its feet a window can be, with what it has learned.</summary>
    private double Reach => Math.Max(tuning.ClimbReach, Math.Max(_abilities.ValueOf(Ability.DoubleJump), _abilities.ValueOf(Ability.GrapplingHook)) * tuning.Pixel);

    /// <summary>It does not get onto every window that only its abilities can reach.</summary>
    private bool Dares(Solid solid) =>
        Y - solid.Bounds.Top <= tuning.ClimbReach || _route is { Window: not 0 } route && route.Window == solid.WindowId || Chooses(solid.WindowId, tuning.HighWindowChance);

    private bool CanGetOnto(Solid solid, DesktopMap map) => CanGetOnto(solid, map, X, Y, Facing);

    /// <summary>The same from another place.</summary>
    private bool CanGetOnto(Solid solid, DesktopMap map, double x, double y, int facing)
    {
        double top = solid.Bounds.Top, rise = y - top;
        if (!solid.IsWindowTop || rise <= 0 || rise > Reach || top - tuning.Height < map.Area.Top) return false;

        double edge = Side(solid, facing), landing = edge + facing * tuning.LandingRoom;
        if (landing < solid.Bounds.Left || landing > solid.Bounds.Right) return false;

        double start = Math.Abs(edge - x) > tuning.LeapDistance ? edge - facing * tuning.LeapDistance : x;
        var above = new Box(Math.Min(start, landing) - tuning.HalfWidth, top - tuning.Height, Math.Max(start, landing) + tuning.HalfWidth, top);
        var before = facing > 0 ? new Box(start - tuning.HalfWidth, top, edge, y) : new Box(edge, top, start + tuning.HalfWidth, y);
        return !map.Solids.Any(s => !_covering.Contains(s.WindowId) && (s.Bounds.Overlaps(above, 0.5) || s.Bounds.Overlaps(before, 0.5)));
    }

    /// <summary>What to do next on the way to the goal: walk to X, then jump on a window in this direction, unless Window is 0.</summary>
    private readonly record struct RouteStep(double X, nint Window, int Direction);

    private int DirectionOf(RouteStep route)
    {
        // Between that place and the edge, it is still time to jump.
        bool there = route.Window != 0 && (X - route.X) * route.Direction is >= -1 and var past && past < tuning.LeapDistance * 0.9 - tuning.HalfWidth;
        return there ? route.Direction : route.X < X ? -1 : 1;
    }

    /// <summary>Looks for a way a few times a second, because the owner moves the windows.</summary>
    private void FollowRoute(double seconds, DesktopMap map)
    {
        if (_goal is not { } goal)
        {
            // It runs after a thief as it goes to a goal.
            bool chases = Chase is not null && _abilities.Has(Ability.Dash) && Powered;
            if (chases && (UpsideDown || SupportWindow != 0 && Action is PetAction.Idle or PetAction.Walk)) DropDown();
            if (chases) ForgetPlace();
            else if (_placedFor > 0 || _aim != 0) { FollowAim(seconds, map); return; }
            _route = chases && SupportWindow == 0 && !Airborne ? new RouteStep(Chase!.Value, 0, 0) : null;
            return;
        }
        _routeIn -= seconds;
        if (Airborne || _routeIn > 0 && _routeFrom == SupportWindow) return;
        _routeIn = tuning.RouteRefresh;
        _routeFrom = SupportWindow;
        _route = _covering.Count > 0 || !Powered || UpsideDown ? null : FindRoute(goal, map);
    }

    /// <summary>The first step of the way with the fewest jumps, only upwards, or null when there is none.</summary>
    private RouteStep? FindRoute((double X, double Y) goal, DesktopMap map)
    {
        if (FloorUnder(map) is not { } from) return null;

        var seen = new HashSet<Box> { from };
        var next = new Queue<(Box Floor, double X, RouteStep? First)>([(from, X, null)]);
        while (next.TryDequeue(out var place))
        {
            double y = place.Floor.Top;
            double end = Math.Clamp(goal.X, place.Floor.Left, place.Floor.Right);
            if (Touches(goal, end, y) && IsFree(place.X, end, y, map)) return place.First ?? new RouteStep(end, 0, 0);

            foreach (var solid in map.Solids)
            {
                if (!solid.IsWindowTop || seen.Contains(solid.Bounds)) continue;
                for (int direction = -1; direction <= 1; direction += 2)
                {
                    if (JumpStart(solid, direction, place.X, place.Floor, map) is not { } start) continue;
                    seen.Add(solid.Bounds);
                    next.Enqueue((solid.Bounds, Side(solid, direction) + direction * tuning.LandingRoom, place.First ?? new RouteStep(start, solid.WindowId, direction)));
                    break;
                }
            }
        }
        return null;
    }

    /// <summary>What it stands on, as wide as it can walk, or null.</summary>
    private Box? FloorUnder(DesktopMap map)
    {
        if (SupportWindow == 0) return new Box(map.Area.Left + tuning.HalfWidth, map.Ground, map.Area.Right - tuning.HalfWidth, map.Ground);
        Box? under = null;
        foreach (var solid in map.Solids)
            if (solid.WindowId == SupportWindow && solid.IsWindowTop && IsOver(solid.Bounds)) under = solid.Bounds;
        return under;
    }

    /// <summary>Where it can jump on this window in this direction when it walks on this floor from X, or null.</summary>
    private double? JumpStart(Solid window, int direction, double x, Box floor, DesktopMap map)
    {
        double edge = Side(window, direction);
        // Where it is when it can already jump from there, otherwise as far from the edge as it can jump.
        double start = (edge - x) * direction is var now && now >= tuning.HalfWidth && now <= tuning.LeapDistance
            ? x : Math.Clamp(edge - direction * tuning.LeapDistance * 0.9, floor.Left, floor.Right);
        double distance = (edge - start) * direction;
        if (distance < tuning.HalfWidth || distance > tuning.LeapDistance) return null;
        return CanGetOnto(window, map, start, floor.Top, direction) && IsFree(x, start, floor.Top, map) ? start : null;
    }

    /// <summary>Nothing blocks its way between two places at this height.</summary>
    private bool IsFree(double from, double to, double y, DesktopMap map)
    {
        var way = new Box(Math.Min(from, to) - tuning.HalfWidth, y - tuning.Height, Math.Max(from, to) + tuning.HalfWidth, y);
        return !map.Solids.Any(solid => solid.Bounds.Overlaps(way, 0.5));
    }

    /// <summary>The windows already make a way to this place.</summary>
    public bool CanReach((double X, double Y) place, DesktopMap map) => FindRoute(place, map) is not null;

    /// <summary>It stands where it can touch this place.</summary>
    public bool Touches((double X, double Y) place) => !Airborne && !UpsideDown && Action is not (PetAction.Carried or PetAction.Climb) && Touches(place, X, Y);

    private bool Touches((double X, double Y) place, double x, double y) =>
        Math.Abs(place.X - x) <= tuning.HalfWidth && place.Y <= y && place.Y >= y - tuning.Height;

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
        if (Action == PetAction.Reel) { Reel(seconds, map); return; }
        if (Action == PetAction.Flip) { Flip(map); return; }
        if (_secondJump > 0 && _vy >= 0) JumpAgain();
        if (_canGlide && _vy >= tuning.Gravity * tuning.GlideDelay && (!FromCeiling || ActionTime > TurnOverLength)) StartGliding(map);
        X = Math.Clamp(X + _vx * seconds, map.Area.Left + tuning.HalfWidth, map.Area.Right - tuning.HalfWidth);
        if (_climbing && ReachEdge(map)) return;
        foreach (var solid in map.Solids)
        {
            if (Ignores(solid) || !solid.Bounds.Overlaps(Body)) continue;
            X = _vx > 0 ? solid.Bounds.Left - tuning.HalfWidth : _vx < 0 ? solid.Bounds.Right + tuning.HalfWidth : X;
        }

        if (Action == PetAction.Glide) Glide(seconds);
        else _vy = Math.Min(_vy + tuning.Gravity * seconds, tuning.MaxFallSpeed);
        double from = Y;
        Y += _vy * seconds;
        _highestY = Math.Min(_highestY, Y);

        if (_vy > 0)
        {
            if (Action == PetAction.Jump && Y - _highestY > tuning.TumbleHeight)
            {
                _canGlide = true; // it missed its window
                Begin(PetAction.Fall);
            }
            Tumbling = !_softly && Action != PetAction.Glide && Y - _highestY > tuning.TumbleHeight;
        }

        foreach (var solid in map.Solids)
        {
            var box = solid.Bounds;
            if (Ignores(solid) || !box.Overlaps(Body)) continue;

            if (_vy < 0) { Y = box.Bottom + tuning.Height; _vy = 0; }
            else if (from <= box.Top + 0.001 && solid.IsWindowTop && IsOver(box)) { LandOn(box.Top, solid.WindowId, map); return; }
            else X = X < (box.Left + box.Right) / 2 ? box.Left - tuning.HalfWidth : box.Right + tuning.HalfWidth; // clipped a corner
        }

        if (Y >= map.Ground) LandOn(map.Ground, 0, map);
    }

    /// <summary>In front of the window whose edge it reaches for, so that it does not bump into it.</summary>
    private bool Ignores(Solid solid) => _dropping || _covering.Contains(solid.WindowId) || _climbing && solid.WindowId == _target;

    /// <summary>Grabs the edge when its hands are high enough. It counts as standing on the window from then on.</summary>
    private bool ReachEdge(DesktopMap map)
    {
        foreach (var solid in map.Solids)
        {
            if (solid.WindowId != _target || !solid.IsWindowTop || Math.Abs(Side(solid, Facing) - X) > tuning.HalfWidth) continue;
            if (Y - solid.Bounds.Top > tuning.ArmReach) continue;
            X = Side(solid, Facing) + Facing * tuning.ClimbShift;
            StandOn(solid.Bounds.Top, solid.WindowId, map);
            Begin(PetAction.Climb);
            return true;
        }
        if (_vy <= 0) return false;
        _climbing = false; // the window moved away
        _secondJump = 0;
        if (map.Solids.Any(s => s.WindowId == _target && s.Bounds.Overlaps(Body, 0.5))) _covering.Add(_target);
        return false;
    }

    private void LandOn(double y, nint window, DesktopMap map)
    {
        StandOn(y, window, map);
        Begin(PetAction.Land);
    }

    private void StandOn(double y, nint window, DesktopMap map)
    {
        Y = y;
        _vx = _vy = 0;
        _windowSpeed = 0;
        _climbing = _canGlide = _softly = FromCeiling = false;
        _secondJump = 0;
        Hook = null;
        _ceilingChoices.Clear();
        if (_dropping) _map = null; // look again at which windows are around the pet
        _dropping = false;
        _choices.Clear();
        SupportWindow = window;
        _supportBounds = window == 0 ? default : map.FindWindow(window)!.Value;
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

    private void Crouch(nint window)
    {
        _target = window;
        Begin(PetAction.Crouch);
    }

    private void Crouch(Solid window) => Crouch(window.WindowId);

    /// <summary>Jumps on the window it chose, up to its edge when it is high, or down from the edge it stands on.</summary>
    private void Leap(DesktopMap map)
    {
        double speed = Math.Sqrt(2 * tuning.Gravity * tuning.HopHeight), across = tuning.AirSpeed;
        _climbing = false;
        _secondJump = 0;
        if (_toCeiling)
        {
            _toCeiling = false;
            if (FindCeiling(_target, map) is null) { Rest(); return; }
            StartFlip();
            return;
        }
        if (_target != 0)
        {
            Solid? found = null;
            foreach (var solid in map.Solids)
                if (solid.WindowId == _target && (Side(solid, Facing) - X) * Facing >= 0 && CanGetOnto(solid, map)) found = solid;
            if (found is not { } window) { Rest(); return; }
            ForgetPlace();

            double rise = Y - window.Bounds.Top, edge = Side(window, Facing);
            if (rise > Math.Max(tuning.ClimbReach, _abilities.ValueOf(Ability.DoubleJump) * tuning.Pixel))
            {
                Hook = (edge, window.Bounds.Top);
                Begin(PetAction.Grapple);
                return;
            }
            _climbing = rise > tuning.JumpReach;
            double height = _climbing ? Math.Max(rise - tuning.ArmReach, 0) + tuning.HopHeight * 0.2 : rise + tuning.HopHeight * 2;
            if (rise > tuning.ClimbReach) (_secondJump, height) = (height * 0.45 + tuning.HopHeight * 0.2, height * 0.55 + tuning.HopHeight * 0.2);
            speed = Math.Sqrt(2 * tuning.Gravity * height);
            double time = speed / tuning.Gravity + Math.Sqrt(2 * _secondJump / tuning.Gravity) + (_climbing ? 0 : Math.Sqrt(2 * tuning.HopHeight * 2 / tuning.Gravity));
            double to = _climbing ? edge - Facing * tuning.HangShift : edge + Facing * tuning.LandingRoom;
            across = Math.Abs(to - X) / time;
        }
        SupportWindow = 0;
        _canGlide = _target == 0; // down from an edge
        _vx = Facing * across;
        _vy = -speed;
        _highestY = Y;
        Tumbling = false;
        Begin(PetAction.Jump);
    }

    private void StartFalling()
    {
        SupportWindow = 0;
        _climbing = _softly = _toCeiling = false;
        _canGlide = true;
        _secondJump = 0;
        Hook = null;
        _vx = _vy = 0;
        if (UpsideDown)
        {
            // The same place for its body, and half a turn for its pictures.
            Y += tuning.Height;
            Facing = -Facing;
            _hangIn = tuning.HangEvery;
        }
        FromCeiling = UpsideDown;
        UpsideDown = false;
        _highestY = Y;
        Tumbling = false;
        Begin(PetAction.Fall);
    }

    private void Rest()
    {
        _stopping = false;
        _decisionIn = Between(tuning.MinRest, tuning.MaxRest);
        Begin(Powered ? PetAction.Idle : PetAction.Off);
    }

    private void Turn(bool onTheSpot)
    {
        _pivoting = onTheSpot;
        _choices.Clear();
        _ceilingChoices.Clear();
        Begin(PetAction.Turn);
    }

    private void StartWalking(bool firstStep)
    {
        _decisionIn = Between(tuning.MinWalk, tuning.MaxWalk);
        _firstStep = firstStep;
        _stopping = false;
        // After a turn between two steps, the foot in front is the left one to the right and the right one to the left.
        _strides = firstStep || Facing > 0 ? 0 : 0.5;
        if (firstStep && _map is not null) Shift(tuning.StartShift, _map);
        Begin(PetAction.Walk);
    }

    /// <summary>
    /// The pictures of a first or last step carry the body forward, and are placed where the step ends.
    /// It stays where it is when there is no room for that.
    /// </summary>
    private void Shift(double distance, DesktopMap map)
    {
        double from = X;
        X += Facing * distance;
        var body = Body;
        bool free = X >= map.Area.Left + tuning.HalfWidth && X <= map.Area.Right - tuning.HalfWidth && HasFooting(map)
            && !map.Solids.Any(s => !_covering.Contains(s.WindowId) && s.Bounds.Overlaps(body, 0.5));
        if (!free) X = from;
    }

    private void Begin(PetAction action)
    {
        Action = action;
        ActionTime = 0;
    }

    private double Between(double min, double max) => min + random.NextDouble() * (max - min);

    private Box BodyAt(double x, double y) => new(x - tuning.HalfWidth, y - tuning.Height, x + tuning.HalfWidth, y);
}
