using SyntheticOdyssey.Core;

namespace SyntheticOdyssey.App;

public enum Expression { Neutral, Happy, Surprised, Dazed, Blink, Curious, Sleepy, Angry, Off }

/// <summary>
/// Joint angles in degrees, 0 = straight down and positive = backwards for a pet that looks right.
/// Any skin can draw a pose.
/// </summary>
public record struct PetPose
{
    public double NearThigh, NearKnee, FarThigh, FarKnee;
    public double NearArm, NearElbow, FarArm, FarElbow;
    public double Lean, Bob, Spin;
    /// <summary>1 = normal height, less = flattened.</summary>
    public double Stretch;
    public Expression Expression;
    /// <summary>How far it moves forward without its feet being anywhere else for the game.</summary>
    public double Lunge;
    /// <summary>How much of the blade is out, from 0 to 1.</summary>
    public double Blade;
    /// <summary>Trail of the blade: 0 = none, 1 = just swung.</summary>
    public double Slash;
    /// <summary>Power bar on the visor while it is switched off, from 0 to 1.</summary>
    public double Charge;
}

/// <summary>Turns what the pet is doing into a pose.</summary>
public static class PetAnimator
{
    public static PetPose PoseOf(Pet pet, Combat combat, Emote emote = Emote.None)
    {
        double t = pet.ActionTime;
        var pose = new PetPose { Stretch = 1, NearThigh = 8, NearKnee = 4, FarThigh = -9, FarKnee = 4, NearArm = 12, NearElbow = -25, FarArm = -8, FarElbow = -24 };

        switch (pet.Action)
        {
            case PetAction.Idle:
                double breath = Math.Sin(t * 2.4);
                pose.NearArm += breath * 3;
                pose.FarArm -= breath * 3;
                pose.Bob = breath * 2;
                if (t % 3.7 is > 3.5) pose.Expression = Expression.Blink;
                break;

            case PetAction.Walk:
                double swing = Math.Sin(t * 7), lift = Math.Cos(t * 7);
                pose.NearThigh = -swing * 27;
                pose.FarThigh = swing * 27;
                pose.NearKnee = 8 + Math.Max(0, lift) * 42;
                pose.FarKnee = 8 + Math.Max(0, -lift) * 42;
                pose.NearArm = swing * 24;
                pose.FarArm = -swing * 26;
                pose.Lean = 3;
                break;

            case PetAction.Jump:
                pose.NearThigh = 25; pose.NearKnee = 45;
                pose.FarThigh = -50; pose.FarKnee = 70;
                pose.NearArm = 140; pose.FarArm = -130;
                pose.Lean = 6;
                pose.Expression = Expression.Happy;
                break;

            case PetAction.Fall:
                double flail = t * 22;
                pose.NearArm = 130 + Math.Sin(flail) * 40;
                pose.FarArm = -130 + Math.Cos(flail) * 40;
                pose.NearThigh = Math.Sin(flail * 0.7) * 40; pose.NearKnee = 35;
                pose.FarThigh = -Math.Sin(flail * 0.7) * 40; pose.FarKnee = 35;
                pose.Spin = pet.Tumbling ? t * 540 : 0;
                pose.Expression = Expression.Surprised;
                break;

            case PetAction.Land when pet.Tumbling:
                // Flattened, wobbles while dazed, then pops back up.
                double wobble = Math.Exp(-t * 3) * Math.Cos(t * 18);
                pose.Stretch = 1 - (wobble > 0 ? 0.45 : 0.12) * wobble;
                pose.Lean = Math.Sin(t * 9) * 8;
                pose.NearArm = 40; pose.FarArm = -40;
                pose.Expression = Expression.Dazed;
                break;

            case PetAction.Land:
                pose.Stretch = 0.88;
                break;

            case PetAction.HoldOn:
                // Crouched, arms forward and feet wide, shaking a little.
                double shake = Math.Sin(t * 30) * 3;
                pose.NearThigh = 40; pose.NearKnee = 30;
                pose.FarThigh = -65; pose.FarKnee = 75;
                pose.NearArm = -55 + shake; pose.NearElbow = -20;
                pose.FarArm = -70 - shake; pose.FarElbow = -10;
                pose.Lean = 14;
                pose.Expression = Expression.Surprised;
                break;

            case PetAction.Carried:
                double dangle = Math.Sin(t * 5) * 14;
                pose.NearThigh = dangle; pose.NearKnee = 15;
                pose.FarThigh = -dangle; pose.FarKnee = 15;
                pose.NearArm = 160; pose.FarArm = -150;
                pose.Expression = Expression.Happy;
                break;

            case PetAction.Guard:
                double ready = Math.Sin(t * 6);
                pose = OnGuard(pose);
                pose.Bob = ready * 2;
                pose.NearArm += ready * 4;
                pose.Blade = 1;
                break;

            case PetAction.Strike:
                // Raises the blade, swings it from the back over the head, then recovers.
                pose = OnGuard(pose);
                pose.Blade = 1;
                double raise = Smooth(t / 0.1), slash = Smooth((t - 0.1) / 0.08), recover = Smooth((t - 0.26) / 0.14);
                pose.NearArm = Mix(Mix(Mix(-60, -190, raise), -65, slash), -60, recover);
                pose.NearElbow = Mix(Mix(Mix(-50, -30, raise), 0, slash), -50, recover);
                pose.Lean = Mix(Mix(Mix(6, -6, raise), 16, slash), 6, recover);
                pose.Lunge = Mix(Mix(0, 26, slash), 0, recover);
                pose.Slash = t < 0.13 ? 0 : Math.Max(0, 1 - (t - 0.13) / 0.18);
                break;

            case PetAction.Celebrate:
                double cheer = Math.Abs(Math.Sin(t * 9));
                pose.NearArm = 140; pose.NearElbow = 5;
                pose.FarArm = -120; pose.FarElbow = -40;
                pose.Bob = -cheer * 10;
                pose.Blade = 0.9 * Math.Clamp((Pet.CelebrateLength - t) / 0.2, 0, 1);
                pose.Expression = Expression.Happy;
                break;

            case PetAction.Off:
                pose = Slumped(pose);
                if (combat.HelpedAgo < 0.25) pose.Bob += Math.Sin(combat.HelpedAgo * 50) * 6;
                break;

            case PetAction.Reboot:
                double up = Smooth((t - 0.3) / 0.6);
                var sitting = Slumped(pose);
                pose.NearThigh = Mix(sitting.NearThigh, pose.NearThigh, up); pose.NearKnee = Mix(sitting.NearKnee, pose.NearKnee, up);
                pose.FarThigh = Mix(sitting.FarThigh, pose.FarThigh, up); pose.FarKnee = Mix(sitting.FarKnee, pose.FarKnee, up);
                pose.NearArm = Mix(sitting.NearArm, pose.NearArm, up); pose.FarArm = Mix(sitting.FarArm, pose.FarArm, up);
                pose.Lean = Mix(sitting.Lean, 0, up);
                pose.Expression = t < 0.6 ? Expression.Blink : Expression.Curious;
                break;
        }

        if (!pet.Powered)
        {
            pose.Expression = Expression.Off;
            pose.Charge = combat.RebootProgress;
        }
        else if (combat.PetHitAgo < 0.3 && pet.Action is PetAction.Guard or PetAction.Strike)
        {
            double knock = 1 - combat.PetHitAgo / 0.3;
            pose.Lean -= 18 * knock;
            pose.Lunge -= 14 * knock;
            pose.Expression = Expression.Dazed;
        }

        // An emote changes the face, unless the action already did.
        if (pose.Expression == Expression.Neutral)
            pose.Expression = emote switch
            {
                Emote.Heart or Emote.Music => Expression.Happy,
                Emote.Question => Expression.Curious,
                Emote.Sleep => Expression.Sleepy,
                _ => Expression.Neutral,
            };
        return pose;
    }

    private static PetPose OnGuard(PetPose pose) => pose with
    {
        NearThigh = 32, NearKnee = 14, FarThigh = -42, FarKnee = 34,
        NearArm = -60, NearElbow = -50, FarArm = 20, FarElbow = -70,
        Lean = 6, Expression = Expression.Angry,
    };

    /// <summary>Sitting on the ground, head down.</summary>
    private static PetPose Slumped(PetPose pose) => pose with
    {
        NearThigh = -78, NearKnee = -6, FarThigh = -88, FarKnee = 8,
        NearArm = 6, NearElbow = -14, FarArm = -14, FarElbow = -10,
        Lean = 12,
    };

    private static double Smooth(double part) => Math.Clamp(part, 0, 1) is var p ? p * p * (3 - 2 * p) : 0;
    private static double Mix(double from, double to, double part) => from + (to - from) * part;
}
