namespace SyntheticOdyssey.Core;

/// <summary>Small pictures the pet shows in a bubble, so that it never needs words.</summary>
public enum Emote { None, Heart, Music, Question, Sleep, Alert, Sweat, Dizzy, LevelUp, Loot }

/// <summary>Chooses when the pet shows an emote: as a reaction, or now and then while it rests.</summary>
public sealed class PetMood(Random random)
{
    private const double MinQuiet = 15, MaxQuiet = 45;

    private static readonly Emote[] Idle = [Emote.Music, Emote.Question, Emote.Sleep, Emote.Heart];

    private PetAction _action;
    private double _remaining, _quietFor = MinQuiet;

    public Emote Emote { get; private set; }

    /// <summary>Seconds since the emote appeared.</summary>
    public double EmoteTime { get; private set; }

    public void Show(Emote emote, double seconds)
    {
        Emote = emote;
        EmoteTime = 0;
        _remaining = seconds;
    }

    public void Step(double seconds, Pet pet)
    {
        EmoteTime += seconds;
        if ((_remaining -= seconds) <= 0) Emote = Emote.None;

        if (pet.Action != _action)
        {
            var before = _action;
            _action = pet.Action;
            // These two only make sense during the action that caused them.
            if (Emote is Emote.Sweat or Emote.Sleep) Emote = Emote.None;

            if (_action == PetAction.Off) Emote = Emote.None;
            else if (!pet.Powered) return;
            else if (_action == PetAction.Fall) Show(Emote.Alert, 0.8);
            else if (_action == PetAction.HoldOn) Show(Emote.Sweat, double.PositiveInfinity);
            else if (_action == PetAction.Land && pet.Tumbling) Show(Emote.Dizzy, 1.3);
            else if (_action == PetAction.Guard && before is not (PetAction.Strike or PetAction.Dodge or PetAction.Block or PetAction.Skill)) Show(Emote.Alert, 1);
            else if (_action == PetAction.Celebrate) Show(Emote.Music, Pet.CelebrateLength);
            else if (_action == PetAction.Reboot) Show(Emote.Question, Pet.RebootLength);
        }

        if (_action != PetAction.Idle || Emote != Emote.None || (_quietFor -= seconds) > 0) return;
        _quietFor = MinQuiet + random.NextDouble() * (MaxQuiet - MinQuiet);
        Show(Idle[random.Next(Idle.Length)], 2.5);
    }
}
