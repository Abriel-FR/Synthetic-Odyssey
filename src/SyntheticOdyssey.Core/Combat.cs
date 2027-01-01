namespace SyntheticOdyssey.Core;

/// <summary>
/// Sends glitches to the pet now and then, and runs the fight. Losing costs nothing:
/// the pet switches off, then starts again by itself, sooner when its owner clicks it.
/// </summary>
public sealed class Combat
{
    private enum Phase { Calm, Fight, Rebooting }
    private enum Challenge { None, Boss, Duel }

    private readonly CombatTuning _tuning;
    private readonly Progress _progress;
    private readonly Inventory _inventory, _plain;
    private readonly Random _random;
    private readonly List<Glitch> _glitches = [];
    private Phase _phase;
    private Glitch? _target, _counterTarget;
    private Blow? _blow;
    private int _hitsLanded, _blowsMade;
    private double _skillIn, _shieldFor, _shieldMax;
    private double _calmFor, _fightTime, _strikeIn, _rebootIn, _rebootLength;
    private double _health, _shield;
    private (double X, double Y)? _rift;
    private Challenge _challenge;
    private Outfit? _rival;
    private double _relief;
    private readonly List<(double In, Blow Blow)> _ghosts = [];
    private Glitch? _heated;
    private int _punches;
    private double _spotIn;
    private int _lastSpot = -1;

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
    public int PetHealth => Math.Min((int)Math.Ceiling(_health - 1e-6), PetMaxHealth);
    public int PetMaxHealth => Stats.Health;
    private PetStats Stats => _inventory.Total(_progress.Stats);

    /// <summary>Seconds since the pet was last hit, and since its owner last helped it start again.</summary>
    public double PetHitAgo { get; private set; } = double.PositiveInfinity;
    public double HelpedAgo { get; private set; } = double.PositiveInfinity;

    /// <summary>Seconds during which an attack holds the pet: it ends its blow, but can neither begin another one, nor dodge, nor use its skill.</summary>
    public double PinnedFor { get; private set; }

    /// <summary>The last skill it used, or null before the first one.</summary>
    public SkillUse? LastSkill { get; private set; }

    /// <summary>What is left of its barrier, from 1 to 0 when there is none.</summary>
    public double Shield => _shield > 0 ? _shield / _shieldMax : 0;

    /// <summary>Seconds since the barrier took a hit, and since it broke or ran out.</summary>
    public double ShieldHitAgo { get; private set; } = double.PositiveInfinity;
    public double ShieldGoneAgo { get; private set; } = double.PositiveInfinity;

    /// <summary>No new fight begins, because the owner is busy with an event.</summary>
    public bool Held { get; set; }

    /// <summary>Fights still to win in the wave, the current one included, or 0 without a wave.</summary>
    public int WaveLeft { get; private set; }

    /// <summary>The pet won every fight of the last wave.</summary>
    public bool WaveWon { get; private set; }

    /// <summary>A boss or a rival is coming or fights.</summary>
    public bool Challenged => _challenge != Challenge.None;

    /// <summary>The pet won the last one of these fights.</summary>
    public bool ChallengeWon { get; private set; }

    /// <summary>The weak spot of the boss that is lit, from 0, or null. The same one never lights up twice in a row, and the boss does not attack meanwhile.</summary>
    public int? WeakSpot { get; private set; }

    /// <summary>Seconds since it lit up, and how long it stays lit.</summary>
    public double WeakSpotTime { get; private set; }
    public double WeakSpotLength => _tuning.WeakSpotLength;

    /// <summary>Weak spots the owner clicked in this fight.</summary>
    public int WeakSpotsHit { get; private set; }

    /// <summary>Seconds since the owner last parried a blow.</summary>
    public double ParriedAgo { get; private set; } = double.PositiveInfinity;

    /// <summary>Seconds since the pet last blocked a hit by itself, and the enemy that made it. One of its parries blocks every hit of an attack.</summary>
    public double BlockedAgo { get; private set; } = double.PositiveInfinity;
    public Glitch? BlockedFrom { get; private set; }

    /// <summary>Seconds since the effect of a unique weapon last showed, and the enemy it touched. That of Supernova is <see cref="Heat"/>.</summary>
    public double UniqueAgo { get; private set; } = double.PositiveInfinity;
    public Glitch? UniqueTarget { get; private set; }

    /// <summary>Seconds before the next ghost blade of Afterimage hits, or null. It sets off <see cref="CombatTuning.GhostDelay"/> before.</summary>
    public double? GhostIn => _ghosts.Count > 0 ? _ghosts[0].In : null;

    /// <summary>How hot Supernova is, from 0 to 1.</summary>
    public double Heat { get; private set; }

    /// <summary>From 0 when the pet switches off to 1 when it starts again.</summary>
    public double RebootProgress => _phase == Phase.Rebooting ? Math.Clamp(1 - _rebootIn / _rebootLength, 0, 1) : 1;

    public void Step(double seconds, Pet pet, Box area)
    {
        if (seconds <= 0) return;
        PetHitAgo += seconds;
        PinnedFor = Math.Max(0, PinnedFor - seconds);
        HelpedAgo += seconds;
        ParriedAgo += seconds;
        BlockedAgo += seconds;
        UniqueAgo += seconds;
        ShieldHitAgo += seconds;
        ShieldGoneAgo += seconds;
        _skillIn -= Fighting ? seconds : seconds * _tuning.CalmRecharge;
        if (_shield > 0 && (_shieldFor -= seconds) <= 0) DropShield();
        if (LastSkill is { } skill) skill.Time += seconds;
        foreach (var glitch in _glitches) glitch.Age(seconds);

        switch (_phase)
        {
            case Phase.Calm:
                if ((!Held || WaveLeft > 0 || Challenged) && (_calmFor -= seconds) <= 0 && pet.Action is PetAction.Idle or PetAction.Walk) StartFight(pet, area);
                else if (_calmFor <= 0 && pet.UpsideDown) pet.DropDown(); // fights are on its feet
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

    /// <summary>A click on a glitch helps the pet. On a rival it tries to parry, and on a boss only the weak spots count.</summary>
    public void Click(Glitch glitch, Pet pet)
    {
        if (glitch.Outfit is not null) Parry(glitch, pet);
        else if (!glitch.Boss) HitGlitch(glitch, pet, _tuning.ClickPower);
    }

    /// <summary>A click on this rival would parry its blow.</summary>
    public bool CanParry(Glitch glitch) => _phase == Phase.Fight && glitch.HitIn <= _tuning.ParryLength;

    /// <summary>One try for each blow. It cancels the blow, hurts and stuns.</summary>
    private void Parry(Glitch glitch, Pet pet)
    {
        if (_phase != Phase.Fight || glitch.HitIn is null) return;
        if (!CanParry(glitch))
        {
            glitch.ParryMissed = true;
            return;
        }
        ParriedAgo = 0;
        glitch.AttackIn = NextAttack();
        HitGlitch(glitch, pet, _tuning.ParryPower, _tuning.ParryStun);
    }

    /// <summary>A click on the weak spot that is lit.</summary>
    public void HitWeakSpot(Pet pet)
    {
        if (WeakSpot is null || _glitches.Find(g => g.Boss && g.Active) is not { } boss) return;
        HideWeakSpot();
        HitGlitch(boss, pet, _tuning.WeakSpotPower, ++WeakSpotsHit % _tuning.WeakSpotsPerStun == 0 ? _tuning.WeakSpotStun : 0);
    }

    private void HideWeakSpot()
    {
        WeakSpot = null;
        WeakSpotTime = 0;
        _spotIn = _tuning.WeakSpotRest;
    }

    private void StepWeakSpot(Glitch boss, double seconds)
    {
        if (WeakSpot is not null)
        {
            if ((WeakSpotTime += seconds) > _tuning.WeakSpotLength) HideWeakSpot();
        }
        else if ((_spotIn -= seconds) <= 0 && boss is { Action: GlitchAction.Hover, Moving: false, StunnedFor: 0 })
        {
            int spot = _random.Next(_lastSpot < 0 ? _tuning.WeakSpots : _tuning.WeakSpots - 1);
            WeakSpot = _lastSpot = _lastSpot >= 0 && spot >= _lastSpot ? spot + 1 : spot;
        }
    }

    /// <summary>A prop thrown at a glitch.</summary>
    public void Throw(Glitch glitch, Pet pet, double power, double stun) => HitGlitch(glitch, pet, power, stun);

    /// <summary>
    /// Several pairs of weak glitches, one pair right after the other. The pet does not recover in between, so it needs help.
    /// The first time one of them is not beaten, the wave is over. False when a fight or a reboot is going on.
    /// </summary>
    /// <param name="x">Where they come out.</param>
    public bool StartWave(int fights, double x, double y)
    {
        if (_phase != Phase.Calm || WaveLeft > 0 || Challenged) return false;
        WaveLeft = fights;
        WaveWon = false;
        _rift = (x, y);
        _health = PetMaxHealth;
        _calmFor = 0;
        return true;
    }

    /// <summary>One giant glitch that comes out of this place. False when a fight or a reboot is going on.</summary>
    public bool StartBoss(double x, double y) => StartChallenge(Challenge.Boss, null, x, y);

    /// <summary>A fight against a rival pet that waits at this place. False when a fight or a reboot is going on.</summary>
    public bool StartDuel(Outfit rival, double x, double y) => StartChallenge(Challenge.Duel, rival, x, y);

    private bool StartChallenge(Challenge challenge, Outfit? rival, double x, double y)
    {
        if (_phase != Phase.Calm || WaveLeft > 0 || Challenged) return false;
        (_challenge, _rival, _rift) = (challenge, rival, (x, y));
        ChallengeWon = false;
        WeakSpotsHit = 0;
        _calmFor = 0;
        return true;
    }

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
        bool wave = WaveLeft > 0;
        if (!wave) _health = PetMaxHealth;

        // Measured against a pet of this level with the equipment it starts with. Better equipment makes the glitches a part
        // stronger, so that fights stay a challenge, but never as much as it helps the pet.
        var tuning = _progress.Tuning;
        int level = _progress.Level;
        PetStats first = tuning.FirstLevel, plain = _plain.Total(tuning.StatsAt(level)), worn = _inventory.WithoutBoosts(_progress.Stats);
        double gear = Math.Max(1, Offense(worn) * Endurance(worn) / (Offense(plain) * Endurance(plain)));
        double toughness = Offense(plain) / Offense(first) * Math.Pow(gear, _tuning.HealthPerGear);
        double strength = Endurance(plain) / Endurance(first) * Math.Pow(gear, _tuning.DamagePerGear);

        // The same for the attack skill of a rare module, in the fights where it is ready: it would end them at once.
        var module = _inventory[Slot.Module];
        double skill = _skillIn <= 0 ? SkillInfo.ExtraPower(module.Skill!.Value, module.Rarity) * _tuning.HealthPerSkill * worn.Attack : 0;

        bool pair = _random.NextDouble() < Math.Min(_tuning.MaxPairChance, _tuning.PairChance + _tuning.PairChancePerLevel * (level - 1)) || wave;
        if (wave) (toughness, strength, skill) = (toughness * _tuning.WaveHealth, strength * _tuning.WaveDamage, skill * _tuning.WaveHealth);
        if (Challenged)
        {
            AddChallenger();
            return;
        }
        if (!wave) (toughness, strength, skill) = (toughness * (1 - _relief), strength * (1 - _relief), skill * (1 - _relief));
        int side = HasRoom(pet.Facing, _tuning.SpawnDistance, pet, area) ? pet.Facing : -pet.Facing;
        // On a window, only those that fly: there may be no floor under the others. The two biggest come alone.
        int kinds = pet.SupportWindow != 0 ? 2 : pair ? 4 : 6;
        var kind = (GlitchKind)_random.Next(kinds);
        AddGlitch(side, kind);
        if (pair) AddGlitch(-side, (GlitchKind)_random.Next(kinds));

        double Offense(PetStats stats) => stats.Attack * StrikeRate(stats.Speed);
        double Endurance(PetStats stats) => stats.Health / DamageTaken(stats.Defense);

        void AddChallenger()
        {
            bool boss = _challenge == Challenge.Boss;
            double health = (_tuning.MinHealth + _tuning.MaxHealth) / 2.0 * toughness * (boss ? _tuning.BossHealth : _tuning.RivalHealth) + skill;
            var ((x, y), at) = (_rift!.Value, _rift.Value.X < pet.X ? -1 : 1);
            _glitches.Add(new Glitch((GlitchKind)_random.Next(pet.SupportWindow != 0 ? 2 : 6), x, y, at, (int)Math.Round(health), strength * (boss ? _tuning.BossDamage : _tuning.RivalDamage), boss ? _tuning.BossXp : _tuning.RivalXp)
            {
                Size = boss ? _tuning.BossSize : 1, Outfit = _rival, AttackIn = NextAttack(), OwnNext = _random.Next(2) == 0,
            });
            HideWeakSpot();
        }

        void AddGlitch(int at, GlitchKind kind)
        {
            int health = pair ? _random.Next(_tuning.MinPairHealth, _tuning.MaxPairHealth + 1) : _random.Next(_tuning.MinHealth, _tuning.MaxHealth + 1);
            double x = Math.Clamp(pet.X + at * _tuning.SpawnDistance, area.Left, area.Right);
            var glitch = new Glitch(kind, x, pet.Y, at, (int)Math.Round(health * toughness + (pair ? skill / 2 : skill)), pair ? strength * _tuning.PairDamage : strength, pair ? tuning.PairXp : tuning.GlitchXp)
            {
                Credits = pair ? _tuning.PairCredits : _random.Next(_tuning.MinCredits, _tuning.MaxCredits + 1),
            };
            glitch.AttackIn = NextAttack();
            glitch.OwnNext = _random.Next(2) == 0;
            if (wave && _rift is { } rift) (glitch.X, glitch.Y) = rift;
            _glitches.Add(glitch);
        }
    }

    private void Fight(double seconds, Pet pet, Box area)
    {
        if (_challenge == Challenge.Duel) pet.DropDown(); // the rival stays on the ground
        if ((_fightTime += seconds) > (Challenged ? _tuning.ChallengeLimit : _tuning.TimeLimit))
        {
            SendGlitchesAway();
            WaveLeft = 0;
            pet.StandDown();
            BeCalm();
            return;
        }
        if (_challenge == Challenge.Boss) StepWeakSpot(_glitches[^1], seconds);

        foreach (var glitch in _glitches)
        {
            if (glitch.Active) MoveGlitch(glitch, seconds, pet, area);
            if (_phase != Phase.Fight) return; // that blow switched the pet off
        }
        if (LastSkill is { Over: false } skill) ApplySkill(skill, seconds, pet);
        if (_phase == Phase.Fight) StepGhosts(seconds, pet);
        if (_phase == Phase.Fight) MovePet(seconds, pet);
    }

    private void MovePet(double seconds, Pet pet)
    {
        _strikeIn -= seconds;
        // It finishes one glitch before it turns to the other, unless that one waits behind.
        if (_target is not { Active: true } || pet.CanFight && !InReach(_target, pet)) _target = Nearest(pet);
        if (_target is not { } target) return;

        if (pet.CanFight)
        {
            if (_counterTarget is { Active: true } dodged) target = _target = dodged;
            pet.Guard(target.X < pet.X ? -1 : 1);
            LandHits(pet, double.PositiveInfinity); // a slow frame can skip the end of a blow
            _blow = null;
            if (_phase != Phase.Fight || !target.Active) return;
            if (_counterTarget is not null) _strikeIn = 0;
            if (!pet.Ready || PinnedFor > 0 || !InReach(target, pet) || TrySkill(target, pet) || _strikeIn > 0) return;
            var weapon = _inventory.Weapon;
            double rate = StrikeRate(Stats.Speed) * weapon.Rate;
            _blow = ChooseBlow(weapon, target);
            _hitsLanded = 0;
            _strikeIn = (_blow.Length + Between(_tuning.MinStrikeRest, _tuning.MaxStrikeRest)) / rate;
            pet.Strike(_blow, rate);
        }
        else if (pet.Action == PetAction.Strike) LandHits(pet, pet.BlowTime);
        else if (pet.Action != PetAction.Dodge) (_blow, _counterTarget) = (null, null); // it fell or was picked up
    }

    private Blow ChooseBlow(Weapon weapon, Glitch target)
    {
        if (_counterTarget is not null)
        {
            _counterTarget = null;
            return weapon.Counter;
        }
        if (_blowsMade >= _tuning.BlowsPerSpecial)
        {
            _blowsMade = 0;
            return weapon.Special;
        }
        _blowsMade++;
        bool worthIt = target.Health > Stats.Attack * weapon.Quick.Power * weapon.Quick.Hits.Count;
        return worthIt && _random.NextDouble() < _tuning.ChargedChance ? weapon.Charged : weapon.Quick;
    }

    /// <summary>The hits of the current blow up to this time.</summary>
    private void LandHits(Pet pet, double time)
    {
        while (_blow is { } blow && _hitsLanded < blow.Hits.Count && time >= blow.Hits[_hitsLanded])
        {
            double stun = ++_hitsLanded == blow.Hits.Count ? blow.Stun : 0;
            if (Unique && _inventory.Weapon.Type == WeaponType.Blade) _ghosts.Add((_tuning.GhostDelay, blow));
            Land(blow, pet, glitch => HitWithWeapon(glitch, pet, blow.Power, stun));
        }
    }

    private void Land(Blow blow, Pet pet, Action<Glitch> hit)
    {
        if (blow.HitsAll)
        {
            foreach (var glitch in _glitches)
                if (InReach(glitch, pet)) hit(glitch);
        }
        // When its enemy is already beaten, the rest is for another one on the same side.
        else if (Nearest(pet, pet.Facing) is { } glitch && InReach(glitch, pet)) hit(glitch);
    }

    /// <summary>The weapon has an effect of its own.</summary>
    private bool Unique => _inventory[Slot.Weapon].Look.Unique is not null;

    /// <summary>One hit of the weapon, with what a unique one adds to it.</summary>
    private void HitWithWeapon(Glitch glitch, Pet pet, double power, double stun)
    {
        if (_phase != Phase.Fight || !glitch.Active || glitch.BlinkTime is not null) return;
        switch (Unique ? _inventory.Weapon.Type : (WeaponType?)null)
        {
            case WeaponType.Cannon:
                if (_heated != glitch) (_heated, Heat) = (glitch, 0);
                power *= 1 + Heat * _tuning.MaxHeat;
                Heat = Math.Min(1, Heat + _tuning.HeatPerHit / _tuning.MaxHeat);
                break;
            case WeaponType.Fists when ++_punches % _tuning.ThunderEvery == 0:
                stun = Math.Max(stun, _tuning.ThunderStun);
                foreach (var other in _glitches)
                    if (InReach(other, pet)) other.Stun(_tuning.ThunderStun);
                ShowUnique(glitch);
                break;
            case WeaponType.Axe:
                double left = glitch.Health - DamageOf(power), limit = glitch.Boss || glitch.Outfit is not null ? _tuning.FinishBigBelow : _tuning.FinishBelow;
                if (left <= 0 || left > glitch.MaxHealth * limit) break;
                power = (glitch.Health + 1.0) / Stats.Attack;
                ShowUnique(glitch);
                break;
            case WeaponType.Daggers:
                _health = Math.Min(PetMaxHealth, _health + PetMaxHealth * _tuning.LeechPart);
                ShowUnique(glitch);
                break;
        }
        HitGlitch(glitch, pet, power, stun);
    }

    private void ShowUnique(Glitch target) => (UniqueAgo, UniqueTarget) = (0, target);

    /// <summary>
    /// The ghost blades of Afterimage. Each one hits what is then in reach, like the hit it follows: another enemy when that hit beat
    /// its own, and nothing when there is none. They land even when the pet does something else, but never outlive the fight.
    /// </summary>
    private void StepGhosts(double seconds, Pet pet)
    {
        for (int i = 0; i < _ghosts.Count; i++) _ghosts[i] = _ghosts[i] with { In = _ghosts[i].In - seconds };
        while (_ghosts.Count > 0 && _ghosts[0].In <= 0)
        {
            var blow = _ghosts[0].Blow;
            _ghosts.RemoveAt(0);
            Land(blow, pet, glitch =>
            {
                if (_phase != Phase.Fight || !glitch.Active || glitch.BlinkTime is not null) return;
                ShowUnique(glitch);
                HitGlitch(glitch, pet, blow.Power * _tuning.GhostPower);
            });
        }
    }

    /// <summary>Uses the skill of its module when it is ready and useful.</summary>
    private bool TrySkill(Glitch target, Pet pet)
    {
        if (_skillIn > 0 || _counterTarget is not null) return false;
        var module = _inventory[Slot.Module];
        var skill = module.Skill!.Value;
        double health = _health / PetMaxHealth;
        bool useful = skill switch
        {
            Skill.Barrier => health < _tuning.BarrierBelow,
            Skill.NanoRepair => health < _tuning.RepairBelow,
            _ => target.Action != GlitchAction.Appear && target.Health > Stats.Attack,
        };
        if (!useful) return false;
        var info = SkillInfo.Of(skill);
        _skillIn = info.Delays[(int)module.Rarity];
        LastSkill = new SkillUse(skill, module.Rarity, target);
        pet.UseSkill(info.GestureLength);
        return true;
    }

    private void ApplySkill(SkillUse use, double seconds, Pet pet)
    {
        // The missiles fly by themselves. The beam stops with the gesture.
        bool needsPet = !use.Started || use.Skill == Skill.RailBeam && use.Landed < use.Hits.Count;
        if (needsPet && pet.Action != PetAction.Skill)
        {
            use.Interrupted = use.Over = true;
            return;
        }
        var info = SkillInfo.Of(use.Skill);
        double value = info.Values[(int)use.Rarity];
        if (!use.Started && use.Time >= info.Start)
        {
            use.Started = true;
            if (use.Skill == Skill.Barrier)
            {
                _shield = _shieldMax = PetMaxHealth * value;
                _shieldFor = SkillInfo.BarrierLengths[(int)use.Rarity];
            }
        }
        if (use.Skill == Skill.NanoRepair && use.Started && use.Time < info.Start + SkillInfo.RepairLength)
            _health = Math.Min(PetMaxHealth, _health + PetMaxHealth * value * seconds / SkillInfo.RepairLength);

        while (_phase == Phase.Fight && use.Landed < use.Hits.Count && use.Time >= use.Hits[use.Landed].At)
        {
            double power = use.Hits[use.Landed++].Power;
            foreach (var glitch in _glitches)
            {
                bool hit = use.Skill == Skill.Shockwave || glitch == (use.Target.Active ? use.Target : Nearest(pet));
                if (hit && Near(glitch, pet, _tuning.SkillReach)) HitGlitch(glitch, pet, power, use.Skill == Skill.Shockwave ? SkillInfo.ShockwaveStun : 0);
            }
        }
    }

    private void DropShield()
    {
        _shield = 0;
        ShieldGoneAgo = 0;
    }

    private void EndFight()
    {
        (_blow, _counterTarget, _heated, Heat) = (null, null, null, 0);
        _ghosts.Clear();
        (_challenge, _rival, WeakSpot) = (Challenge.None, null, null);
        PinnedFor = 0;
        if (_shield > 0) DropShield();
        if (LastSkill is { } skill) skill.Over = true;
    }

    private void MoveGlitch(Glitch glitch, double seconds, Pet pet, Box area)
    {
        double home = HomeOf(glitch, pet, area);
        switch (glitch.Action)
        {
            case GlitchAction.Hover when glitch.Blink is { } time:
                bool changes = time < Glitch.BlinkLength / 2 && time + seconds >= Glitch.BlinkLength / 2;
                glitch.Blink = time + seconds < Glitch.BlinkLength ? time + seconds : null;
                if (!changes || !pet.InFight) break; // it comes back where it was when the pet was picked up
                (glitch.X, glitch.Y) = (RivalHome(glitch, pet, area), pet.Y);
                glitch.Facing = pet.X < glitch.X ? -1 : 1;
                break;

            case GlitchAction.Hover when glitch.StunnedFor > 0:
                (glitch.Moving, glitch.Speed) = (false, 0);
                break;

            case GlitchAction.Appear when glitch.ActionTime > Glitch.AppearLength:
                glitch.Begin(GlitchAction.Hover);
                break;

            case GlitchAction.Hover when glitch.Outfit is { } outfit:
                if (WalkRival(glitch, seconds, pet, area) && CanBeHit(pet) && (glitch.AttackIn -= seconds) <= 0) glitch.WindUp(GlitchAttack.OfRival(outfit.WeaponType, _random));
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

                if (part < 1 || !CanBeHit(pet) || (glitch.AttackIn -= seconds) > 0 || glitch.Boss && WeakSpot is not null) break;
                glitch.WindUp();
                break;

            case GlitchAction.WindUp when glitch.ActionTime > glitch.Attack.WindUp:
                glitch.Begin(GlitchAction.Strike);
                double chance = Math.Min(_tuning.MaxDodgeChance, _tuning.DodgeChance + Stats.Speed * _tuning.DodgePerSpeed) * glitch.Attack.DodgeEase;
                bool near = Near(glitch, pet, StandoffOf(glitch) + _tuning.PetReach);
                if (pet.Ready && PinnedFor <= 0 && near && _random.NextDouble() < chance)
                {
                    pet.Dodge(glitch.X < pet.X ? -1 : 1);
                    _counterTarget = glitch;
                    break;
                }
                // Even in the middle of its own blow, which goes on.
                double block = _inventory.Abilities.ValueOf(Ability.Parry);
                glitch.Blocked = block > 0 && near && _random.NextDouble() < block;
                if (glitch.Blocked) pet.Block(glitch.X < pet.X ? -1 : 1);
                break;

            case GlitchAction.Strike:
                var attack = glitch.Attack;
                while (glitch.HitsMade < attack.Hits.Count && glitch.AttackTime >= attack.Hits[glitch.HitsMade])
                {
                    glitch.HitsMade++;
                    if (CanBeHit(pet) && Near(glitch, pet, StandoffOf(glitch) + _tuning.PetReach)) HitPet(glitch, pet);
                    else if (attack.Linked) glitch.HitsMade = attack.Hits.Count;
                    if (_phase != Phase.Fight) return;
                }
                if (glitch.AttackTime < attack.Length) break;
                glitch.AttackIn = NextAttack();
                glitch.Begin(GlitchAction.Hover);
                break;
        }
    }

    /// <summary>
    /// A rival stands still as long as the pet is about at the right distance. Otherwise it walks to its place, and always looks at the pet.
    /// When that is too far, it vanishes and comes back there. It never moves in any other way.
    /// </summary>
    /// <returns>Whether it stands where it can attack.</returns>
    private bool WalkRival(Glitch rival, double seconds, Pet pet, Box area)
    {
        double left = RivalHome(rival, pet, area) - rival.X;
        bool hurt = rival.HitAgo < Glitch.FlinchLength;
        if (!rival.Moving)
        {
            rival.Facing = pet.X < rival.X ? -1 : 1;
            bool forward = Math.Sign(left) == rival.Facing, sameHeight = Math.Abs(pet.Y - rival.Y) < _tuning.Pixel;
            bool near = Math.Abs(left) <= (forward ? _tuning.PetReach - _tuning.Pixel : _tuning.RivalComfort);
            if (near && sameHeight) return true;
            // Not while the pet is carried, falls or ends its own step: its place would still change.
            if (!pet.InFight || hurt) return Near(rival, pet, StandoffOf(rival) + _tuning.PetReach);
            bool crosses = forward && Math.Abs(left) > Math.Abs(pet.X - rival.X);
            if (!sameHeight || crosses || Math.Abs(left) > _tuning.RivalFar) rival.Blink = 0;
            else (rival.Moving, rival.Speed) = (true, 0);
            return false;
        }

        int direction = Math.Sign(left);
        double rest = Math.Abs(left) - _tuning.RivalStop, most = direction == rival.Facing ? _tuning.RivalSpeed : _tuning.RivalBackSpeed;
        double change = _tuning.RivalSpeed / _tuning.RivalStart;
        bool stops = !pet.InFight || rest <= 0;
        if (hurt || stops && Math.Abs(rival.Speed) <= change * seconds)
        {
            (rival.Moving, rival.Speed) = (false, 0);
            return false;
        }
        // Slow enough to stop at its place.
        double wanted = stops ? 0 : direction * Math.Min(most, Math.Max(10 * _tuning.Pixel, Math.Sqrt(2 * change * rest) - change * seconds));
        rival.Speed += Math.Clamp(wanted - rival.Speed, -change * seconds, change * seconds);
        rival.X += rival.Speed * seconds;
        rival.Walked += rival.Speed * seconds * rival.Facing / _tuning.Pixel;
        return false;
    }

    /// <summary>On the side of the pet where it already is, so that it does not have to walk through it, unless there is no room.</summary>
    private double RivalHome(Glitch rival, Pet pet, Box area)
    {
        int side = rival.X < pet.X ? -1 : 1;
        if (Room(side) < _tuning.RivalRoom && Room(-side) > Room(side)) side = -side;
        return pet.X + side * Math.Min(_tuning.RivalStandoff, Room(side));

        double Room(int at) => Math.Max(0, at < 0 ? pet.X - area.Left - _tuning.RivalHalfWidth : area.Right - _tuning.RivalHalfWidth - pet.X);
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

    private void HitGlitch(Glitch glitch, Pet pet, double power, double stun = 0)
    {
        if (_phase != Phase.Fight || !glitch.Active || glitch.BlinkTime is not null) return;
        glitch.TakeHit(DamageOf(power));
        if (stun > 0) glitch.Stun(stun);
        if (!glitch.Active)
        {
            _progress.Gain((int)Math.Round(glitch.Xp * _inventory.Learning, MidpointRounding.AwayFromZero));
            if (glitch.Credits > 0) _inventory.Receive(0, 0, credits: glitch.Credits);
        }
        if (Nearest(pet) is not null) return;
        pet.Celebrate();
        _relief = Math.Max(0, _relief - _tuning.ReliefLostPerWin);
        Won?.Invoke();
        if (WaveLeft > 0) WaveWon = --WaveLeft == 0;
        ChallengeWon = Challenged;
        BeCalm();
    }

    private int DamageOf(double power) => Math.Max(1, (int)Math.Round(Stats.Attack * power, MidpointRounding.AwayFromZero));

    private void HitPet(Glitch glitch, Pet pet)
    {
        if (glitch.Blocked)
        {
            (BlockedAgo, BlockedFrom) = (0, glitch);
            return;
        }
        double damage = _random.Next(_tuning.MinDamage, _tuning.MaxDamage + 1) * glitch.Attack.Power * glitch.Strength * DamageTaken(Stats.Defense);
        damage = Math.Max(1, Math.Round(damage));
        if (_shield > 0)
        {
            ShieldHitAgo = 0;
            double taken = Math.Min(_shield, damage);
            damage -= taken;
            if ((_shield -= taken) <= 0) DropShield();
            if (damage <= 0) return;
        }
        _health = Math.Max(0, Math.Min(_health, PetMaxHealth) - damage);
        PetHitAgo = 0;
        PinnedFor = Math.Max(PinnedFor, glitch.Attack.Pin);
        glitch.Repair(glitch.Attack.Drain / (glitch.Boss ? _tuning.BossHealth : 1));
        if (PetHealth > 0) return;

        SendGlitchesAway();
        WaveLeft = 0;
        pet.PowerOff();
        _relief = Math.Min(_tuning.MaxRelief, _relief + _tuning.ReliefPerDefeat);
        EndFight();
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
        EndFight();
        _phase = Phase.Calm;
        _calmFor = WaveLeft > 0 ? 0 : Between(_tuning.MinCalm, _tuning.MaxCalm);
    }

    /// <param name="side">Only the ones on this side, or 0 for both.</param>
    private Glitch? Nearest(Pet pet, int side = 0)
    {
        Glitch? nearest = null;
        foreach (var glitch in _glitches)
            if (glitch.Active && (glitch.X - pet.X) * side >= 0 && (nearest is null || Math.Abs(glitch.X - pet.X) < Math.Abs(nearest.X - pet.X))) nearest = glitch;
        return nearest;
    }

    private static bool CanBeHit(Pet pet) => pet.InFight && pet.Action != PetAction.Dodge;
    private static bool HasRoom(int side, double distance, Pet pet, Box area) => pet.X + side * distance is var x && x >= area.Left && x <= area.Right;
    private double StandoffOf(Glitch glitch) => glitch.Outfit is not null ? _tuning.RivalStandoff : _tuning.Standoffs[(int)glitch.Kind] * (1 + (glitch.Size - 1) * _tuning.BossStandoff);
    private bool InReach(Glitch glitch, Pet pet) => glitch.BlinkTime is null &&
        Near(glitch, pet, StandoffOf(glitch) + (_inventory.Weapon.Type == WeaponType.Cannon && glitch.Outfit is null ? _tuning.CannonReach : _tuning.PetReach));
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
