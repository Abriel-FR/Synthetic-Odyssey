namespace SyntheticOdyssey.Core;

/// <summary>
/// Plays the pictures of one attack animation in another order: it can hold, repeat or rewind some of them.
/// So one animation is enough for several attacks.
/// </summary>
internal sealed class Timeline
{
    /// <summary>Pictures played from one to another in this many seconds.</summary>
    internal readonly record struct Part(double From, double To, double Seconds);

    private readonly Part[] _parts;

    /// <param name="hitFrames">The pictures that hit, each time they are played forward.</param>
    public Timeline(IReadOnlyList<int> hitFrames, Part[] parts)
    {
        _parts = parts;
        var hits = new List<double>();
        foreach (var part in parts)
        {
            foreach (int frame in hitFrames)
                if (frame >= part.From && frame < part.To) hits.Add(Length + (frame - part.From) / (part.To - part.From) * part.Seconds);
            Length += part.Seconds;
        }
        Hits = hits;
    }

    /// <summary>When it hits, in seconds from its start.</summary>
    public IReadOnlyList<double> Hits { get; }
    public double Length { get; }

    /// <summary>The picture to show this long after its start.</summary>
    public double FrameAt(double seconds)
    {
        foreach (var part in _parts)
        {
            if (seconds < part.Seconds) return part.From + (part.To - part.From) * seconds / part.Seconds;
            seconds -= part.Seconds;
        }
        return _parts[^1].To;
    }

    public static Part Play(int from, int to, double rate) => new(from, to, Math.Abs(to - from) / rate);
    public static Part Hold(int frame, double seconds) => new(frame, frame, seconds);
}
