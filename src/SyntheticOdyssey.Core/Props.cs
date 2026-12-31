namespace SyntheticOdyssey.Core;

/// <summary>
/// Puts small objects on the taskbar. Broken ones give scrap, and the owner can throw some of them at the glitches.
/// They are not saved: others come at the next start.
/// </summary>
public sealed class Props
{
    /// <summary>Room for one prop, to break or to throw.</summary>
    private sealed class Spot(bool throwable, double nextIn)
    {
        public bool Throwable { get; } = throwable;
        public double NextIn { get; set; } = nextIn;
        public PropKind? Last { get; set; }
        public Prop? Prop { get; set; }
    }

    private readonly PropTuning _tuning;
    private readonly double _scale;
    private readonly Progress _progress;
    private readonly Inventory _inventory;
    private readonly Random _random;
    private readonly List<Spot> _spots = [];
    private readonly List<Prop> _props = [];
    private readonly Queue<(double Time, double X, double Y)> _hand = [];
    private Prop? _held, _petTarget;
    private double _heldFor, _petBreakIn;
    private int _hitsLanded;

    /// <param name="scale">Display scale of the screen: the tuning is for 100 %.</param>
    public Props(PropTuning tuning, double scale, Progress progress, Inventory inventory, Random random)
    {
        (_tuning, _scale, _progress, _inventory, _random) = (tuning.ScaledBy(scale), scale, progress, inventory, random);
        for (int i = 0; i < tuning.ToBreak + tuning.ToThrow; i++) _spots.Add(new Spot(i >= tuning.ToBreak, Between(0, tuning.MaxFirstDelay)));
        _petBreakIn = Between(tuning.MinPetBreak, tuning.MaxPetBreak);
    }

    /// <summary>The props to draw, including the ones that are broken or leaving.</summary>
    public IReadOnlyList<Prop> All => _props;

    /// <summary>A part of the taskbar where no new prop comes, because an event is there. From left to right.</summary>
    public (double From, double To)? Reserved { get; set; }

    /// <summary>At least one of them does something: worth more frames.</summary>
    public bool Moving => _props.Exists(p => p.Action != PropAction.Rest);

    /// <summary>Where the props come from at this level.</summary>
    public Place Place
    {
        get
        {
            int place = 0;
            for (int i = 1; i < _tuning.PlaceLevels.Count; i++)
                if (_progress.Level >= _tuning.PlaceLevels[i]) place = i;
            return (Place)place;
        }
    }

    /// <summary>Call it after the pet, the fights and the loot.</summary>
    public void Step(double seconds, Pet pet, Combat combat, DesktopMap map)
    {
        if (seconds <= 0) return;
        foreach (var prop in _props) Move(prop, seconds, pet, combat, map);
        foreach (var spot in _spots) Fill(spot, seconds, pet, map);
        LeadPet(seconds, pet, combat);
    }

    /// <summary>A click on a prop is worth one hit.</summary>
    public void Click(Prop prop) => Hit(prop);

    /// <summary>The owner takes it, when it is one to throw.</summary>
    public bool Grab(Prop prop)
    {
        if (_held is not null || !prop.Info.Throwable || !prop.Usable) return false;
        _held = prop;
        _heldFor = 0;
        _hand.Clear();
        _hand.Enqueue((0, prop.X, prop.Y));
        prop.Begin(PropAction.Held);
        return true;
    }

    /// <summary>Moves the prop that is held. X and Y are its new place, not the one of the mouse.</summary>
    public void CarryTo(double x, double y)
    {
        if (_held is { } prop) (prop.X, prop.Y) = (x, y);
    }

    /// <summary>Lets go: it flies with the speed of the hand, or just falls when the hand was still.</summary>
    public void Release()
    {
        if (_held is not { } prop) return;
        _held = null;
        var (time, x, y) = _hand.Peek();
        double seconds = _heldFor - time;
        prop.SpeedX = seconds > 0 ? Limit((prop.X - x) / seconds) : 0;
        prop.SpeedY = seconds > 0 ? Limit((prop.Y - y) / seconds) : 0;
        if (prop.SpeedX != 0) prop.Spin = Math.Sign(prop.SpeedX);
        prop.Begin(PropAction.Fly);

        double Limit(double speed) => Math.Clamp(speed, -_tuning.MaxThrow, _tuning.MaxThrow);
    }

    private void Move(Prop prop, double seconds, Pet pet, Combat combat, DesktopMap map)
    {
        prop.ActionTime += seconds;
        switch (prop.Action)
        {
            case PropAction.Held:
                (prop.X, prop.Y) = (Inside(prop.X), Math.Min(prop.Y, map.Ground));
                _heldFor += seconds;
                _hand.Enqueue((_heldFor, prop.X, prop.Y));
                // Keeps one place older than that time, to measure over all of it.
                while (_hand.Count > 2 && _heldFor - _hand.ElementAt(1).Time >= _tuning.ThrowTime) _hand.Dequeue();
                return;

            case PropAction.Fly:
                // Short steps, so that it never goes through a glitch.
                for (double left = seconds; left > 0 && prop.Action == PropAction.Fly; left -= 1 / 120.0)
                    Fly(prop, Math.Min(left, 1 / 120.0), pet, combat, map);
                return;

            case PropAction.Break when prop.Y < map.Ground: // broken in the air
                Fall(prop, seconds, map);
                return;
        }
        if (prop.Action != PropAction.Break) prop.X = Inside(prop.X); // the screen can change
        prop.Y = map.Ground;

        if (prop.Action == PropAction.Appear && prop.ActionTime > Prop.AppearLength || prop.Action == PropAction.Hit && prop.ActionTime > Prop.HitLength)
            prop.Begin(PropAction.Rest);
        prop.StayFor -= seconds;
        if (prop.Action == PropAction.Rest && !combat.Fighting && prop != _petTarget && (prop.StayFor <= 0 || prop.Info.Place != Place))
            prop.Begin(PropAction.Leave);

        double Inside(double x) => Math.Clamp(x, map.Area.Left + prop.Width / 2, Math.Max(map.Area.Left + prop.Width / 2, map.Area.Right - prop.Width / 2));
    }

    private void Fly(Prop prop, double seconds, Pet pet, Combat combat, DesktopMap map)
    {
        Fall(prop, seconds, map);
        prop.X += prop.SpeedX * seconds;
        double left = map.Area.Left + prop.Width / 2, right = map.Area.Right - prop.Width / 2;
        if (prop.X < left || prop.X > right)
        {
            prop.X = prop.X < left ? left : right;
            prop.SpeedX *= -_tuning.Bounce;
        }

        double speed = Math.Sqrt(prop.SpeedX * prop.SpeedX + prop.SpeedY * prop.SpeedY);
        if (speed >= _tuning.MinHitSpeed && combat.Fighting)
        {
            double center = prop.Y - prop.Height / 2;
            foreach (var glitch in combat.Glitches)
            {
                // One that is still appearing could not be stunned.
                if (!glitch.Active || glitch.Action == GlitchAction.Appear) continue;
                if (Math.Abs(prop.X - glitch.X) > _tuning.GlitchHalfWidth || center > glitch.Y || center < glitch.Y - _tuning.GlitchHeight) continue;
                combat.Throw(glitch, pet, _tuning.ThrowPower, _tuning.ThrowStun);
                prop.SpeedX = prop.SpeedY = 0;
                Break(prop);
                return;
            }
        }
        if (prop.Y < map.Ground) return;
        if (speed > _tuning.BreakSpeed) Break(prop);
        else prop.Begin(PropAction.Rest);
    }

    private void Fall(Prop prop, double seconds, DesktopMap map)
    {
        prop.SpeedY += _tuning.Gravity * seconds;
        prop.Y = Math.Min(map.Ground, prop.Y + prop.SpeedY * seconds);
    }

    private void Hit(Prop prop)
    {
        if (!prop.Usable) return;
        if (--prop.Health <= 0) Break(prop);
        else prop.Begin(PropAction.Hit);
    }

    private void Break(Prop prop)
    {
        prop.Begin(PropAction.Break);
        prop.Scrap = _random.Next(_tuning.MinScrap, _tuning.MaxScrap + 1);
        _inventory.Receive(prop.Scrap, 0);
        _spots.Find(s => s.Prop == prop)!.NextIn = Between(_tuning.MinReplace, _tuning.MaxReplace);
    }

    private void Fill(Spot spot, double seconds, Pet pet, DesktopMap map)
    {
        if (spot.Prop is { } prop)
        {
            if (!prop.Gone) return;
            _props.Remove(prop);
            spot.Prop = null;
        }
        if ((spot.NextIn -= seconds) > 0) return;

        var place = Place;
        var kinds = PropInfo.All.Where(info => info.Place == place && info.Throwable == spot.Throwable && !_props.Exists(p => p.Info == info)).ToList();
        if (kinds.Count > 1) kinds.RemoveAll(info => info.Kind == spot.Last);
        if (kinds.Count > 0)
        {
            var info = kinds[_random.Next(kinds.Count)];
            if (FindRoom(info, pet, map) is { } x)
            {
                spot.Last = info.Kind;
                spot.NextIn = 0; // when it leaves by itself, another one comes at once
                spot.Prop = new Prop(info, x, map.Ground, _scale, _tuning.Health, Between(_tuning.MinStay, _tuning.MaxStay));
                _props.Add(spot.Prop);
                return;
            }
        }
        spot.NextIn = _tuning.NoRoomDelay;
    }

    /// <summary>A free place on the taskbar: not on another prop, near the pet or in a window.</summary>
    private double? FindRoom(PropInfo info, Pet pet, DesktopMap map)
    {
        double half = info.Width * _scale / 2, height = info.Height * _scale;
        double from = map.Area.Left + half + _tuning.Gap, to = map.Area.Right - half - _tuning.Gap;
        for (int tries = 0; tries < 20 && from < to; tries++)
        {
            double x = Between(from, to);
            var box = new Box(x - half, map.Ground - height, x + half, map.Ground);
            if (Math.Abs(x - pet.X) < half + _tuning.PetGap) continue;
            if (Reserved is { } taken && x + half + _tuning.Gap > taken.From && x - half - _tuning.Gap < taken.To) continue;
            if (_props.Exists(p => Math.Abs(p.X - x) < half + p.Width / 2 + _tuning.Gap)) continue;
            if (map.Solids.Any(solid => solid.Bounds.Overlaps(box))) continue;
            return x;
        }
        return null;
    }

    /// <summary>Between two fights, makes the pet break a prop with its weapon.</summary>
    private void LeadPet(double seconds, Pet pet, Combat combat)
    {
        _petBreakIn -= seconds;
        if (_petTarget is not { } target)
        {
            if (_petBreakIn > 0 || combat.Fighting || !pet.Powered || pet.SupportWindow != 0 || pet.Action != PetAction.Idle) return;
            _petTarget = _props.Find(p => !p.Info.Throwable && p.Usable && InReach(p, pet));
            _hitsLanded = int.MaxValue; // no blow yet
            return;
        }

        if (pet.Action == PetAction.Strike)
        {
            LandHits(target, pet, pet.BlowTime);
            return;
        }
        bool ends = combat.Fighting || !pet.CanFight || !InReach(target, pet);
        if (!ends && pet.Action == PetAction.Guard) LandHits(target, pet, double.PositiveInfinity); // a slow frame can skip the end of a blow
        if (ends || !target.Usable)
        {
            _petTarget = null;
            if (!combat.Fighting) pet.StandDown();
            if (!target.Usable) _petBreakIn = Between(_tuning.MinPetBreak, _tuning.MaxPetBreak);
            return;
        }
        int side = target.X < pet.X ? -1 : 1;
        pet.Guard(side); // it draws its weapon, then turns to the prop
        if (!pet.Ready || pet.Facing != side) return;
        _hitsLanded = 0;
        pet.Strike(_inventory.Weapon.Quick, _inventory.Weapon.Rate);
    }

    private void LandHits(Prop target, Pet pet, double time)
    {
        for (; _hitsLanded < pet.Blow.Hits.Count && time >= pet.Blow.Hits[_hitsLanded]; _hitsLanded++)
            if (InReach(target, pet)) Hit(target);
    }

    private bool InReach(Prop prop, Pet pet) =>
        pet.SupportWindow == 0 && Math.Abs(prop.X - pet.X) is var distance && distance >= _tuning.MinPetReach && distance <= _tuning.MaxPetReach;

    private double Between(double min, double max) => min + _random.NextDouble() * (max - min);
}
