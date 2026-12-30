using SyntheticOdyssey.Core;

namespace SyntheticOdyssey.App;

public enum Expression { Neutral, Happy, Surprised, Dazed, Blink, Curious, Sleepy }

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
}

/// <summary>Turns what the pet is doing into a pose.</summary>
public static class PetAnimator
{
    public static PetPose PoseOf(Pet pet, Emote emote = Emote.None)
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
}
