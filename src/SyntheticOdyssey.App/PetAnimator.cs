using SyntheticOdyssey.Core;

namespace SyntheticOdyssey.App;

/// <summary>
/// Chooses the picture for what the pet is doing. The pictures of each side are different, because the sword stays in the right hand:
/// the names end with R or L. Those of the left side are stored as if the pet looked right.
/// </summary>
internal sealed class PetAnimator
{
    private const double Rate = 24, StrikeRate = 30, BreathRate = 10, GuardRate = 18, HitLength = 16 / Rate, TurnLength = Pet.GuardTurnLength;

    /// <summary>First picture of the crash and of the landing after a jump, in the animations they belong to.</summary>
    private const int LandingFrame = 25, FallLoop = 6, FallPeriod = 16;

    /// <summary>Length of the animations that come before another one.</summary>
    private const int AgainFrames = 8, TurnOverFrames = 10, IgniteFrames = 6;

    private PetAction _action = PetAction.Fall, _before = PetAction.Fall;
    private static readonly PetTuning Tuning = new();

    private bool _calm, _calmFrom;
    private int _facing = 1, _strikeFrame, _stopFrom;
    private double _turnedFor = TurnLength, _idleFor, _x, _missed;

    /// <param name="ShiftX">How far from the pet to draw it, at 100 %.</param>
    public readonly record struct Picture(string Clip, int Frame, int Facing, double ShiftX = 0);

    /// <summary>Follows the pet. To call once for each step of the game.</summary>
    /// <param name="scale">Display scale of the screen.</param>
    public void Step(double seconds, Pet pet, double scale)
    {
        _turnedFor += seconds;
        if (pet.Action != _action)
        {
            // Its weapon is still out when it only had the time to land or to get up.
            _calm = _action == PetAction.Idle && (_calmFrom || _idleFor > 10 / Rate);
            _calmFrom = _action is PetAction.Walk or PetAction.Dash or PetAction.Celebrate or PetAction.Turn or PetAction.Dig;
            _before = _action;
            _action = pet.Action;
            _turnedFor = TurnLength;
            if (_action == PetAction.Idle && _before == PetAction.Walk) StopWalking(pet, scale);
            else if (pet.StartsWalking) _missed = Missed(Tuning.StartShift, pet, scale);
        }
        else if (pet.Facing != _facing && _action == PetAction.Guard) _turnedFor = 0;
        _facing = pet.Facing;
        _x = pet.X;
        _idleFor = pet.ActionTime;
        if (_action == PetAction.Strike) _strikeFrame = pet.StrikeFrame;
    }

    /// <summary>
    /// With no room to finish its step, it stops with its feet anywhere. It then skips to the picture where they are as far apart.
    /// </summary>
    private void StopWalking(Pet pet, double scale)
    {
        _missed = Missed(Tuning.StopShift, pet, scale);
        _stopFrom = (int)Math.Round(8 * (1 - Math.Abs(Math.Cos(2 * Math.PI * pet.Stride))));
    }

    /// <summary>The part of the shift of a first or last step that the pet had no room for, at 100 %.</summary>
    private double Missed(double shift, Pet pet, double scale) => Math.Clamp(shift - (pet.X - _x) * pet.Facing / scale, 0, shift);

    /// <summary>These pictures carry the body forward. This holds it back by what it had no room for.</summary>
    private double Held(int frame, Pet pet) => frame / 12.0 is var part ? pet.Facing * _missed * (1 - part * part * (3 - 2 * part)) : 0;

    /// <summary>Seconds until the picture changes, for the animations that follow the steps or the time of the action.</summary>
    public double NextPicture(Pet pet)
    {
        double pictures = (pet.Action is PetAction.Walk or PetAction.HangWalk && !pet.StartsWalking ? pet.Stride : pet.ActionTime) * Rate;
        return (1 - (pictures - Math.Floor(pictures))) / (Rate * pet.StridePace);
    }

    public Picture PictureOf(Pet pet, Combat combat, Emote emote)
    {
        double t = pet.ActionTime;
        int at = (int)(t * Rate);
        if (!pet.Powered)
        {
            if (_before is PetAction.Guard or PetAction.Strike or PetAction.Dodge or PetAction.Block or PetAction.Skill && pet.Action == PetAction.Off && at < 35) return Of("defeat", at);
            int level = Math.Min(4, (int)(combat.RebootProgress * 5));
            return Of("off", level * 4 + (int)(t * 6) % 4) with { ShiftX = combat.HelpedAgo < 0.25 ? Math.Round(Math.Sin(combat.HelpedAgo * 50) * 2) : 0 };
        }

        switch (pet.Action)
        {
            case PetAction.Walk when pet.StartsWalking:
                return Of("start", Math.Min(at, 11)) with { ShiftX = Held(Math.Min(at, 11), pet) };
            case PetAction.Walk:
                // Moves with the pictures and not between them, so that the feet do not slide.
                double step = pet.Stride * Rate;
                return Of("walk", (int)step % 24) with { ShiftX = -pet.Facing * (step - Math.Floor(step)) * 62.5 / Rate };
            case PetAction.Turn:
                return pet.Pivoting ? Of("pivot", Math.Min(at, 13)) : Of("turn", Math.Min(at, 25));

            case PetAction.Crouch:
                return Of("jump", Math.Min(1 + at, 7));
            case PetAction.Jump when pet.SecondJumpAgo * Rate < AgainFrames:
                return Of("again", (int)(pet.SecondJumpAgo * Rate));
            case PetAction.Jump:
                double speed = pet.RisingSpeed;
                return Of("jump", speed > 0 ? Math.Min(8 + at, 14) : Math.Clamp(15 + (int)(-speed / 90), 15, LandingFrame - 1));
            case PetAction.Climb:
                return Of("climb", Math.Min(at, 45)) with { ShiftX = -pet.Facing * 31.8 };
            case PetAction.Fall when pet.FromCeiling:
                return at < TurnOverFrames ? Of("turnover", at) : Of("fall", FallLoop + (at - TurnOverFrames) % FallPeriod);
            case PetAction.Fall:
                return Of("fall", at < FallLoop ? at : FallLoop + (at - FallLoop) % FallPeriod);
            case PetAction.Land:
                return pet.Tumbling ? Of("crash", Math.Min(at, 53)) : Of("jump", Math.Min(LandingFrame + at, 40));
            case PetAction.HoldOn:
                return at < 4 ? Of("jump", 38 - 2 * at) : Of("hold", (at - 4) % 24);
            case PetAction.Dig: // kneels, scans the ground three times, then gets up
                return Of("dig", at < 11 ? at : at < 83 ? 11 + (at - 11) % 24 : Math.Min(at - 48, 45));
            case PetAction.Carried:
                return Of("carried", at % 32);

            case PetAction.Dash:
                return Of("dash", Math.Min(at, 17));
            case PetAction.Grapple:
                return Of("throw", Math.Clamp(at, 2, 9)); // it is already crouched
            case PetAction.Reel:
                return Of("reel", at % 12);
            case PetAction.Glide:
                return at < IgniteFrames ? Of("ignite", at) : Of("glide", (at - IgniteFrames) % 16);
            case PetAction.Flip:
                return Of("flip", Math.Min(at, 15));
            case PetAction.Hang:
                return Of("hang", at % 24);
            case PetAction.HangWalk: // like the walk
                double under = pet.Stride * Rate;
                return Of("hangwalk", (int)under % 24) with { ShiftX = -pet.Facing * (under - Math.Floor(under)) * 62.5 / Rate };
            case PetAction.HangTurn:
                return Of("hangturn", Math.Min(at, 13));

            case PetAction.Block:
                return Of("block", Math.Min(at, 11));
            case PetAction.Guard:
                if (combat.PetHitAgo < HitLength) return Of("hit", (int)(combat.PetHitAgo * Rate));
                if (_turnedFor < TurnLength) return Of("hop", (int)(_turnedFor * Rate), -pet.Facing);
                if (_before == PetAction.Strike && 24 + (int)(t * StrikeRate) is < 31 and var last) return Of("strike", last);
                if (_calm && at < 10) return Of("draw", at);
                return Of("guard", (int)(t * GuardRate) % 24);
            case PetAction.Strike:
                return Of("strike", Math.Min(_strikeFrame, 30));
            case PetAction.Dodge:
                return Of("dodge", Math.Min(at, 12));
            case PetAction.Skill:
                return combat.LastSkill?.Skill switch
                {
                    Skill.Shockwave => Of("slam", Math.Min(at, 31)),
                    Skill.RailBeam => Of("beam", Math.Min(at, 33)),
                    _ => Of("cast", Math.Min(at, 27)),
                };
            case PetAction.Celebrate:
                // It ends its blow first.
                double blow = 20 / StrikeRate;
                if (t < blow) return _before == PetAction.Strike ? Of("strike", Math.Min(_strikeFrame + (int)(t * StrikeRate), 30)) : Of("guard", (int)(t * GuardRate) % 24);
                return Of("cheer", Math.Min((int)((t - blow) * Rate), 34));
            case PetAction.Reboot:
                return Of("reboot", Math.Min(at, 26));
        }

        // At rest, after it came back from what it did before.
        if (_before == PetAction.Walk && at < 12) return Of("stop", Math.Min(at + _stopFrom, 11)) with { ShiftX = Held(Math.Min(at + _stopFrom, 11), pet) };
        int back = _before switch
        {
            PetAction.Walk => 12,
            PetAction.HoldOn => 19,
            PetAction.Celebrate or PetAction.Turn or PetAction.Dig or PetAction.Dash => 0,
            _ => 10,
        };
        if (at < back - 10) return Of("jump", 32 + at);
        if (at < back) return Of("draw", back - 1 - at);

        int breath = (int)((t - back / Rate) * BreathRate), frame = breath % 24;
        if (frame is 10 or 11 && breath / 24 % 2 == 1) return Of("blink", frame - 10);
        return Of(emote switch { Emote.Heart or Emote.Music or Emote.LevelUp => "happy", Emote.Question => "curious", _ => "calm" }, frame);

        Picture Of(string clip, int index, int? facing = null) =>
            (facing ?? pet.Facing) is var side && side > 0 ? new(clip + "R", index, 1) : new(clip + "L", index, -1);
    }
}
