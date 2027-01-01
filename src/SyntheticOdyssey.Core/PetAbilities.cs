namespace SyntheticOdyssey.Core;

/// <summary>How the pet moves with what it has learned. It decides everything here by itself.</summary>
public sealed partial class Pet
{
    // ---- Dash ----

    /// <summary>Dashes after a thief within reach, on a long way to a goal, or now and then on its walk.</summary>
    private bool StartsDash(DesktopMap map)
    {
        if (_dashIn > 0 || _stopping && Action == PetAction.Walk || !_abilities.Has(Ability.Dash) || !Powered || _covering.Count > 0) return false;
        double distance;
        if (_goal is null && Chase is { } thief)
        {
            distance = Math.Abs(thief - X) + tuning.DashOvershoot;
            if (distance > tuning.DashDistance) return false;
            if (thief < X != Facing < 0)
            {
                if (Action != PetAction.Idle) return false; // it turns at its next step
                Turn(onTheSpot: true);
                return true;
            }
        }
        else if (Action != PetAction.Walk) return false;
        else if (_route is { } route)
        {
            distance = Math.Min(Math.Abs(route.X - X), tuning.DashDistance);
            if (DirectionOf(route) != Facing || distance < tuning.DashDistance / 2) return false;
        }
        else
        {
            distance = tuning.DashDistance;
            if (_strollDashIn > 0 || FreeAhead(map, Facing) < distance + tuning.StrideLength) return false;
        }

        _dashIn = _abilities.ValueOf(Ability.Dash);
        _strollDashIn = Between(tuning.MinStrollDash, tuning.MaxStrollDash);
        (_dashFor, _dashed, DashFrom) = (distance, 0, X);
        _stopping = true; // it jumps on nothing on its way
        Begin(PetAction.Dash);
        return true;
    }

    private void Dash(double seconds, DesktopMap map)
    {
        double part = Math.Clamp((ActionTime - DashStart) / (DashEnd - DashStart), 0, 1);
        double now = _dashFor * part * (2 - part), from = X;
        X += Facing * Math.Clamp(now - _dashed, 0, FreeAhead(map, Facing));
        if (now > _dashed) _dashSweep = new Box(Math.Min(from, X) - tuning.HalfWidth, 0, Math.Max(from, X) + tuning.HalfWidth, 0);
        _dashed = now;
        if (ActionTime > DashLength) Rest();
    }

    // ---- Put down by its owner ----

    private void ForgetPlace() => (_placedFor, _aim) = (0, 0);

    /// <summary>
    /// Its owner put it down near a window that only its double jump or its hook can reach: it goes to the nearest edge
    /// and gets onto it. A window to walk under comes first.
    /// </summary>
    private void FollowAim(double seconds, DesktopMap map)
    {
        _routeIn -= seconds;
        if (Airborne || _routeIn > 0 && _routeFrom == SupportWindow) return;
        _route = null;
        if (UpsideDown || _covering.Count > 0 || !Powered || Action is not (PetAction.Idle or PetAction.Walk or PetAction.Turn or PetAction.Dash or PetAction.Crouch)) return;
        _routeIn = tuning.RouteRefresh;
        _routeFrom = SupportWindow;
        if (_aim == 0 && CeilingAbove(map) is not null || FloorUnder(map) is not { } floor) return;

        double nearest = _aim == 0 ? tuning.PlacedReach : double.MaxValue;
        foreach (var solid in map.Solids)
        {
            if (!solid.IsWindowTop || Y - solid.Bounds.Top <= tuning.ClimbReach || _aim != 0 && solid.WindowId != _aim) continue;
            for (int direction = -1; direction <= 1; direction += 2)
            {
                if (JumpStart(solid, direction, X, floor, map) is not { } start || Math.Abs(start - X) >= nearest) continue;
                nearest = Math.Abs(start - X);
                _route = new RouteStep(start, solid.WindowId, direction);
            }
        }
        _aim = _route?.Window ?? 0;
    }

    /// <summary>Its owner let go of it with its head close to the bottom of a window: it hangs on without falling first.</summary>
    private void CatchCeiling(DesktopMap map)
    {
        if (_goal is not null || !Powered || !_abilities.Has(Ability.MagneticBoots)) return;
        foreach (var window in map.Windows)
        {
            if (FindCeiling(window.Id, map, tuning.Height / 2, tuning.Height * 1.5) is null) continue;
            _target = window.Id;
            StartFlip();
            return;
        }
    }

    // ---- Double jump and grappling hook ----

    private void JumpAgain()
    {
        _vy = -Math.Sqrt(2 * tuning.Gravity * _secondJump);
        _secondJump = 0;
        SecondJumpAgo = 0;
    }

    /// <summary>Its cable pulls it straight to the edge, where it climbs as usual.</summary>
    private void Reel(double seconds, DesktopMap map)
    {
        Solid? found = null;
        foreach (var solid in map.Solids)
            if (solid.WindowId == _target && solid.IsWindowTop && Hook is { } hook && Math.Abs(Side(solid, Facing) - hook.X) < tuning.HalfWidth && Math.Abs(solid.Bounds.Top - hook.Y) < tuning.HalfWidth) found = solid;
        if (found is not { } window) { LoseHook(); return; }

        double edge = Side(window, Facing);
        Hook = (edge, window.Bounds.Top);
        double dx = edge - Facing * tuning.HangShift - X, dy = window.Bounds.Top + tuning.ArmReach - Y;
        double left = Math.Sqrt(dx * dx + dy * dy), step = tuning.ReelSpeed * seconds;
        if (left > step)
        {
            X += dx * step / left;
            Y += dy * step / left;
            if (map.Solids.Any(solid => solid.WindowId != _target && !_covering.Contains(solid.WindowId) && solid.Bounds.Overlaps(Body, 0.5))) LoseHook();
            return;
        }
        X = edge + Facing * tuning.ClimbShift;
        StandOn(window.Bounds.Top, window.WindowId, map);
        Begin(PetAction.Climb);

        void LoseHook()
        {
            foreach (var solid in map.Solids)
                if (solid.Bounds.Overlaps(Body, 0.5)) _covering.Add(solid.WindowId);
            StartFalling();
        }
    }

    // ---- Thrusters ----

    /// <summary>Lights its thrusters in any high fall, unless it hurries after a thief.</summary>
    private void StartGliding(DesktopMap map)
    {
        _canGlide = false;
        if (!Powered || !_abilities.Has(Ability.Thrusters) || _dropping && Chase is not null) return;
        double floor = map.Ground;
        foreach (var solid in map.Solids)
            if (solid.IsWindowTop && solid.Bounds.Top > Y && IsOver(solid.Bounds) && !Ignores(solid)) floor = Math.Min(floor, solid.Bounds.Top);
        if (floor - _highestY < tuning.GlideMinHeight) return;
        _fuel = _fullFuel = _abilities.ValueOf(Ability.Thrusters);
        // Straight down where its owner let go of it, or to come down for a fight.
        bool straight = _placedFor > 0 || _dropping;
        _glideTo = straight ? X : null;
        double nearest = double.MaxValue;
        foreach (var solid in map.Solids)
        {
            if (straight) break;
            // The nearest window that it can land on before its fuel runs out.
            double fall = solid.Bounds.Top - Y, room = Math.Min(tuning.HalfWidth, solid.Bounds.Width / 2);
            double to = Math.Clamp(X, solid.Bounds.Left + room, solid.Bounds.Right - room), across = Math.Abs(to - X);
            if (!solid.IsWindowTop || fall <= 0 || fall > tuning.GlideFallSpeed * _fuel || across > tuning.GlideAirSpeed * fall / tuning.GlideFallSpeed || across >= nearest) continue;
            (nearest, _glideTo) = (across, to);
        }
        if (_glideTo is { } place && Math.Abs(place - X) > 1) Facing = place < X ? -1 : 1;
        Begin(PetAction.Glide);
    }

    private void Glide(double seconds)
    {
        _vy = Math.Max(tuning.GlideFallSpeed, _vy - tuning.GlideBrake * seconds);
        _vx = _glideTo is { } to ? Math.Clamp((to - X) / seconds, -tuning.GlideAirSpeed, tuning.GlideAirSpeed) : Facing * tuning.GlideAirSpeed;
        if ((_fuel -= seconds) > 0) return;
        _vx = 0;
        _highestY = Y; // only what is left counts as a fall
        Begin(PetAction.Fall);
    }

    // ---- Magnetic boots ----

    /// <summary>A window over its head whose bottom it wants to walk under.</summary>
    private Solid? CeilingAbove(DesktopMap map)
    {
        bool placed = _placedFor > 0;
        if (_hangIn > 0 && !placed || _goal is not null || !_abilities.Has(Ability.MagneticBoots)) return null;
        foreach (var solid in map.Solids)
        {
            if (!IsCeiling(solid, map) || !placed && _ceilingChoices.TryGetValue(solid.WindowId, out bool no) && !no) continue;
            if (FindCeiling(solid.WindowId, map) is not { } ceiling) continue;
            if (placed) return ceiling;
            if (!_ceilingChoices.TryGetValue(solid.WindowId, out bool yes)) _ceilingChoices[solid.WindowId] = yes = random.NextDouble() < tuning.CeilingChance;
            if (yes) return ceiling;
        }
        return null;
    }

    private void JumpUnder(Solid ceiling)
    {
        _toCeiling = true;
        Crouch(ceiling.WindowId);
    }

    private void StartFlip()
    {
        ForgetPlace();
        SupportWindow = 0;
        _flipFrom = Y;
        Begin(PetAction.Flip);
    }

    private Solid? FindCeiling(nint window, DesktopMap map) => FindCeiling(window, map, tuning.MinCeiling, tuning.MaxCeiling);

    /// <summary>
    /// The part of the bottom of this window that is right above it, within reach and with nothing in between.
    /// It passes in front of the windows that are behind that one.
    /// </summary>
    private Solid? FindCeiling(nint window, DesktopMap map, double min, double max)
    {
        foreach (var solid in map.Solids)
        {
            var box = solid.Bounds;
            double rise = Y - box.Bottom;
            if (solid.WindowId != window || !IsCeiling(solid, map) || rise < min || rise > max) continue;
            double room = tuning.HalfWidth + tuning.CeilingRoom / 2;
            if (box.Width < 2 * room) continue;
            if (_placedFor > 0) room = tuning.HalfWidth; // exactly where its owner wants it
            if (X - room < box.Left || X + room > box.Right) continue;
            var way = new Box(X - tuning.HalfWidth, box.Bottom, X + tuning.HalfWidth, Y);
            if (!map.Solids.Any(other => !_covering.Contains(other.WindowId) && !IsBehind(other.WindowId, window, map) && other.Bounds.Overlaps(way, 0.5))) return solid;
        }
        return null;
    }

    private static bool IsBehind(nint window, nint other, DesktopMap map)
    {
        foreach (var one in map.Windows) // from front to back
            if (one.Id == other || one.Id == window) return one.Id == other && window != other;
        return false;
    }

    private static bool IsCeiling(Solid solid, DesktopMap map) => map.FindWindow(solid.WindowId) is { } window && window.Bottom == solid.Bounds.Bottom;

    /// <summary>Jumps and turns over. Its body ends up just under the window, and Y stays under it until then.</summary>
    private void Flip(DesktopMap map)
    {
        Solid? found = null;
        foreach (var solid in map.Solids)
            if (solid.WindowId == _target && IsCeiling(solid, map) && X >= solid.Bounds.Left && X <= solid.Bounds.Right) found = solid;
        double part = Math.Min(1, ActionTime / FlipLength);
        if (found is not { } ceiling || ceiling.Bounds.Bottom + tuning.Height is var end && end > Math.Min(_flipFrom + tuning.Height / 2, map.Ground)) { StartFalling(); return; }

        Y = _flipFrom + (ceiling.Bounds.Bottom + tuning.Height - _flipFrom) * part * (2 - part);
        foreach (var solid in map.Solids)
            if (IsBehind(solid.WindowId, _target, map) && solid.Bounds.Overlaps(Body, 0.5)) _covering.Add(solid.WindowId);
        if (map.Solids.Any(solid => !_covering.Contains(solid.WindowId) && solid.Bounds.Overlaps(Body, 0.5)))
        {
            foreach (var solid in map.Solids)
                if (solid.Bounds.Overlaps(Body, 0.5)) _covering.Add(solid.WindowId);
            StartFalling();
            return;
        }
        if (part < 1) return;
        StandOn(ceiling.Bounds.Bottom, ceiling.WindowId, map);
        UpsideDown = true;
        Facing = -Facing;
        _hangFor = Between(tuning.MinHang, tuning.MaxHang);
        _decisionIn = 1;
        Begin(PetAction.Hang);
    }

    private void Hang(double seconds, DesktopMap map)
    {
        _hangFor -= seconds;
        if (!HoldsCeiling(map) || Y + tuning.Height > map.Ground)
        {
            StartFalling();
            Y = Math.Min(Y, map.Ground);
            return;
        }
        if (!_abilities.Has(Ability.MagneticBoots)) { LetGo(); return; } // its owner took them back
        // It stops and turns only at the end of a whole stride: the left foot is in front in the pictures of its rest.
        double step = tuning.WalkSpeed * _abilities.ValueOf(Ability.MagneticBoots) * seconds, stride = tuning.StrideLength;
        switch (Action)
        {
            case PetAction.Hang when Riding:
                break;
            case PetAction.Hang when _hangFor <= 0:
                LetGo();
                break;
            case PetAction.Hang when ActionTime > _decisionIn:
                if (FreeUnder(map, Facing) >= stride) StartHangWalk();
                else if (FreeUnder(map, -Facing) >= stride) Begin(PetAction.HangTurn);
                else LetGo();
                break;
            case PetAction.HangTurn when ActionTime > PivotLength:
                Facing = -Facing;
                StartHangWalk();
                break;
            case PetAction.HangWalk:
                int before = (int)_strides;
                _strides += step / stride;
                X += Facing * Math.Clamp(FreeUnder(map, Facing), 0, step);
                if ((int)_strides == before) break;
                if (_hangFor <= 0 || ActionTime > _decisionIn)
                {
                    _decisionIn = Between(1, 3);
                    Begin(PetAction.Hang);
                }
                else if (FreeUnder(map, Facing) < stride + step) Begin(PetAction.HangTurn);
                break;
        }

        void StartHangWalk()
        {
            _strides = 0;
            _decisionIn = Between(tuning.MinWalk, tuning.MaxWalk);
            Begin(PetAction.HangWalk);
        }
    }

    private bool HoldsCeiling(DesktopMap map)
    {
        foreach (var solid in map.Solids)
            if (solid.WindowId == SupportWindow && IsCeiling(solid, map) && Math.Abs(solid.Bounds.Bottom - Y) < 1 && X >= solid.Bounds.Left && X <= solid.Bounds.Right) return true;
        return false;
    }

    /// <summary>How far it can walk under its window, without its body past the edge or against something.</summary>
    private double FreeUnder(DesktopMap map, int direction)
    {
        double free = 0;
        foreach (var solid in map.Solids)
            if (solid.WindowId == SupportWindow && IsCeiling(solid, map) && X >= solid.Bounds.Left && X <= solid.Bounds.Right)
                free = Math.Max(0, (Side(solid, -direction) - X) * direction - tuning.HalfWidth);
        free = Math.Min(free, direction > 0 ? map.Area.Right - tuning.HalfWidth - X : X - map.Area.Left - tuning.HalfWidth);
        foreach (var solid in map.Solids)
        {
            double distance = (Side(solid, direction) - X) * direction - tuning.HalfWidth;
            if (distance >= -0.001 && distance < free && !_covering.Contains(solid.WindowId) && !IsBehind(solid.WindowId, SupportWindow, map) && solid.Bounds.Overlaps(Body with { Left = double.MinValue, Right = double.MaxValue }, 0.5)) free = distance;
        }
        return free;
    }

    /// <summary>Drops on its feet, without being dazed.</summary>
    private void LetGo()
    {
        StartFalling();
        _softly = true;
    }
}
