namespace SyntheticOdyssey.Core;

/// <summary>
/// Sends glitches to the pet now and then, and runs the fight. Losing costs nothing:
/// the pet switches off, then starts again by itself, sooner when its owner clicks it.
/// </summary>
public sealed class Combat
{
    private enum Phase { Calm, Fight, Rebooting }

    private readonly CombatTuning _tuning;
    private readonly Progress _progress;
    private readonly Inventory _inventory, _plain;
    private readonly Random _random;
    private readonly List<Glitch> _glitches = [];
    private Phase _phase;
    private Glitch? _target;
    private double _calmFor, _fightTime, _strikeIn, _rebootIn, _rebootLength;
    private bool _landed;
    private int _health;

    public Combat(CombatTuning tuning, Progress progress, Inventory inventory, Random random)
    {
        _tuning = tuning;
        _progress = progress;
        _inventory = inventory;
        _plain = new Inventory(inventory.Tuning);
        _random = random;
        _calmFor = Between(tuning.MinCalm, tuning.MaxCalm);
        _health = PetMaxHealth;
    }

    /// <summary>Every glitch of a fight was beaten.</summary>
    public event Action? Won;

    /// <summary>The glitches to draw, including the ones that are vanishing.</summary>
    public IReadOnlyList<Glitch> Glitches => _glitches;
    public bool Fighting => _phase == Phase.Fight;
    
    /// <summary>Never above the maximum, which can go down when the owner changes the equipment.</summary>
    public int PetHealth => Math.Min(_health, PetMaxHealth);
    public int PetMaxHealth => Stats.Health;
    private PetStats Stats => _inventory.Total(_progress.Stats);

    /// <summary>Seconds since the pet was last hit, and since its owner last helped it start again.</summary>
    public double PetHitAgo { get; private set; } = double.PositiveInfinity;
    public double HelpedAgo { get; private set; } = double.PositiveInfinity;

    /// <summary>From 0 when the pet switches off to 1 when it starts again.</summary>
    public double RebootProgress => _phase == Phase.Rebooting ? Math.Clamp(1 - _rebootIn / _rebootLength, 0, 1) : 1;

    public void Step(double seconds, Pet pet, Box area)
    {
        if (seconds <= 0) return;
        PetHitAgo += seconds;
        HelpedAgo += seconds;
        foreach (var glitch in _glitches) glitch.Age(seconds);

        switch (_phase)
        {
            case Phase.Calm:
                if ((_calmFor -= seconds) <= 0 && pet.Action is PetAction.Idle or PetAction.Walk) StartFight(pet, area);
                break;
            case Phase.Fight:
                Fight(seconds, pet, area);
                break;
            case Phase.Rebooting when (_rebootIn -= seconds) <= 0:
                pet.PowerOn();
                BeCalm();
                break;
        }
        _glitches.RemoveAll(g => g.Gone);
    }

    /// <summary>A click on a glitch helps the pet.</summary>
    public void Click(Glitch glitch, Pet pet) => HitGlitch(glitch, pet, _tuning.ClickPower);

    /// <summary>A click on the pet while it is switched off.</summary>
    public void HelpReboot()
    {
        if (_phase != Phase.Rebooting) return;
        _rebootIn -= _tuning.RebootHelp;
        HelpedAgo = 0;
    }

    private void StartFight(Pet pet, Box area)
    {
        _phase = Phase.Fight;
        _fightTime = 0;
        _strikeIn = 0;
        _health = PetMaxHealth;

        // Measured against a pet of this level with the equipment it starts with. Better equipment makes the glitches a part
        // stronger, so that fights stay a challenge, but never as much as it helps the pet.
        var tuning = _progress.Tuning;
        int level = _progress.Level;
        PetStats first = tuning.FirstLevel, plain = _plain.Total(tuning.StatsAt(level)), worn = Stats;
        double gear = Math.Max(1, Offense(worn) * Endurance(worn) / (Offense(plain) * Endurance(plain)));
        double toughness = Offense(plain) / Offense(first) * Math.Pow(gear, _tuning.HealthPerGear);
        double strength = Endurance(plain) / Endurance(first) * Math.Pow(gear, _tuning.DamagePerGear);

        bool pair = _random.NextDouble() < Math.Min(_tuning.MaxPairChance, _tuning.PairChance + _tuning.PairChancePerLevel * (level - 1));
        int side = HasRoom(pet.Facing, _tuning.SpawnDistance, pet, area) ? pet.Facing : -pet.Facing;
        // On a window, only those that fly: there may be no floor under the others. The two biggest come alone.
        int kinds = pet.SupportWindow != 0 ? 2 : pair ? 4 : 6;
        var kind = (GlitchKind)_random.Next(kinds);
        AddGlitch(side, kind);
        if (pair) AddGlitch(-side, (GlitchKind)_random.Next(kinds));

        double Offense(PetStats stats) => stats.Attack * StrikeRate(stats.Speed);
        double Endurance(PetStats stats) => stats.Health / DamageTaken(stats.Defense);

        void AddGlitch(int at, GlitchKind kind)
        {
            int health = pair ? _random.Next(_tuning.MinPairHealth, _tuning.MaxPairHealth + 1) : _random.Next(_tuning.MinHealth, _tuning.MaxHealth + 1);
            double x = Math.Clamp(pet.X + at * _tuning.SpawnDistance, area.Left, area.Right);
            var glitch = new Glitch(kind, x, pet.Y, at, (int)Math.Round(health * toughness), pair ? strength * _tuning.PairDamage : strength, pair ? tuning.PairXp : tuning.GlitchXp);
            glitch.AttackIn = NextAttack();
            _glitches.Add(glitch);
        }
    }

    private void Fight(double seconds, Pet pet, Box area)
    {
        if ((_fightTime += seconds) > _tuning.TimeLimit)
        {
            SendGlitchesAway();
            pet.StandDown();
            BeCalm();
            return;
        }

        foreach (var glitch in _glitches)
        {
            if (glitch.Active) MoveGlitch(glitch, seconds, pet, area);
            if (_phase != Phase.Fight) return; // that blow switched the pet off
        }
        MovePet(seconds, pet);
    }

    private void MovePet(double seconds, Pet pet)
    {
        _strikeIn -= seconds;
        // It finishes one glitch before it turns to the other, unless that one waits behind.
        if (_target is not { Active: true } || pet.CanFight && !InReach(_target, pet)) _target = Nearest(pet);
        if (_target is not { } target) return;

        if (pet.CanFight)
        {
            pet.Guard(target.X < pet.X ? -1 : 1);
            if (_strikeIn > 0 || !pet.Ready || !InReach(target, pet)) return;
            double rate = StrikeRate(Stats.Speed);
            pet.Strike(rate);
            _strikeIn = Between(_tuning.MinStrikeDelay, _tuning.MaxStrikeDelay) / rate;
            _landed = false;
        }
        else if (pet.Action == PetAction.Strike && !_landed && pet.StrikeTime >= Pet.StrikeHitTime)
        {
            _landed = true;
            if (InReach(target, pet)) HitGlitch(target, pet, 1);
        }
    }

    private void MoveGlitch(Glitch glitch, double seconds, Pet pet, Box area)
    {
        double home = HomeOf(glitch, pet, area);
        switch (glitch.Action)
        {
            case GlitchAction.Appear when glitch.ActionTime > Glitch.AppearLength:
                glitch.Begin(GlitchAction.Hover);
                break;

            case GlitchAction.Hover:
                double dx = home - glitch.X, dy = pet.Y - glitch.Y, distance = Math.Sqrt(dx * dx + dy * dy);
                // Faster when the pet fell or was carried far away.
                double step = Math.Max(_tuning.GlitchSpeed, distance * 2) * seconds;
                double part = distance <= step ? 1 : step / distance;
                glitch.X += dx * part;
                glitch.Y += dy * part;
                glitch.Facing = pet.X < glitch.X ? -1 : 1;
                glitch.Moving = part < 1;

                if (part < 1 || !CanBeHit(pet) || (glitch.AttackIn -= seconds) > 0) break;
                glitch.Begin(GlitchAction.WindUp);
                break;

            case GlitchAction.WindUp when glitch.ActionTime > Glitch.WindUpLength:
                glitch.Landed = false;
                glitch.Begin(GlitchAction.Strike);
                break;

            case GlitchAction.Strike:
                if (!glitch.Landed && glitch.ActionTime >= Glitch.StrikeHitTime)
                {
                    glitch.Landed = true;
                    if (CanBeHit(pet) && Near(glitch, pet, StandoffOf(glitch) + _tuning.PetReach)) HitPet(glitch, pet);
                    if (_phase != Phase.Fight) return;
                }
                if (glitch.ActionTime < Glitch.StrikeLength) break;
                glitch.AttackIn = NextAttack();
                glitch.Begin(GlitchAction.Hover);
                break;
        }
    }

    /// <summary>Its place next to the pet: on its own side, or behind the other glitch when that side has no room.</summary>
    private double HomeOf(Glitch glitch, Pet pet, Box area)
    {
        int side = SideOf(glitch);
        double distance = StandoffOf(glitch);
        foreach (var other in _glitches)
        {
            if (other == glitch) break;
            if (other.Active && SideOf(other) == side) distance += _tuning.PairGap;
        }
        return pet.X + side * distance;

        int SideOf(Glitch g) => HasRoom(g.Side, StandoffOf(g), pet, area) ? g.Side : -g.Side;
    }

    private void HitGlitch(Glitch glitch, Pet pet, double power)
    {
        if (_phase != Phase.Fight || !glitch.Active) return;
        glitch.TakeHit(Math.Max(1, (int)Math.Round(Stats.Attack * power)));
        if (!glitch.Active) _progress.Gain(glitch.Xp);
        if (Nearest(pet) is not null) return;
        pet.Celebrate();
        Won?.Invoke();
        BeCalm();
    }

    private void HitPet(Glitch glitch, Pet pet)
    {
        double damage = _random.Next(_tuning.MinDamage, _tuning.MaxDamage + 1) * glitch.Strength * DamageTaken(Stats.Defense);
        _health = Math.Max(0, PetHealth - Math.Max(1, (int)Math.Round(damage)));
        PetHitAgo = 0;
        if (PetHealth > 0) return;

        SendGlitchesAway();
        pet.PowerOff();
        _phase = Phase.Rebooting;
        _rebootIn = _rebootLength = Between(_tuning.MinReboot, _tuning.MaxReboot);
    }

    private void SendGlitchesAway()
    {
        foreach (var glitch in _glitches)
            if (glitch.Active) glitch.Begin(GlitchAction.Leave);
    }

    private void BeCalm()
    {
        _phase = Phase.Calm;
        _calmFor = Between(_tuning.MinCalm, _tuning.MaxCalm);
    }

    private Glitch? Nearest(Pet pet)
    {
        Glitch? nearest = null;
        foreach (var glitch in _glitches)
            if (glitch.Active && (nearest is null || Math.Abs(glitch.X - pet.X) < Math.Abs(nearest.X - pet.X))) nearest = glitch;
        return nearest;
    }

    private static bool CanBeHit(Pet pet) => pet.Action is PetAction.Guard or PetAction.Strike;
    private static bool HasRoom(int side, double distance, Pet pet, Box area) => pet.X + side * distance is var x && x >= area.Left && x <= area.Right;
    private double StandoffOf(Glitch glitch) => _tuning.Standoffs[(int)glitch.Kind];
    private bool InReach(Glitch glitch, Pet pet) => Near(glitch, pet, StandoffOf(glitch) + _tuning.PetReach);
    private static bool Near(Glitch glitch, Pet pet, double distance) =>
        Math.Abs(glitch.X - pet.X) <= distance && Math.Abs(glitch.Y - pet.Y) <= distance;

    /// <summary>Part of the damage that goes through this much defense.</summary>
    private double DamageTaken(int defense) => _tuning.HalvingDefense / (_tuning.HalvingDefense + defense);

    /// <summary>How often the pet strikes with this speed, 1 at level 1.</summary>
    private double StrikeRate(int speed) => Math.Max(0.1, 1 + (speed - _progress.Tuning.FirstLevel.Speed) * _tuning.StrikesPerSpeed);

    private double NextAttack() =>
        Between(_tuning.MinAttackDelay, _tuning.MaxAttackDelay) / (1 + (_progress.Level - 1) * _tuning.AttacksPerLevel);
    private double Between(double min, double max) => min + _random.NextDouble() * (max - min);
}
