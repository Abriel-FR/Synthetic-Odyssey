using System.IO.Compression;

namespace SyntheticOdyssey.Core.Pictures;

/// <summary>
/// Puts together all the pictures of the pet in one outfit. Each piece is drawn apart, with its depth,
/// so that 7 heads, 7 torsos, 7 pairs of legs and 20 weapons give every mix without storing them all.
/// The hands are drawn with the weapon that they hold.
/// It takes a few seconds, so it is done once for each change of outfit.
/// </summary>
public static class OutfitPictures
{
    private const int Margin = 12;

    /// <summary>These animations only change the face: the rest of the body comes from the calm one.</summary>
    private const string Calm = "calm";

    /// <summary>The attack of each weapon, in the order of the types. Only the one of the outfit is kept, under the name of the first.</summary>
    private static readonly string[] Attacks = ["strike", "shoot", "punch", "chop", "stab"];

    /// <param name="load">Gives the file of a piece, such as "helmet.base".</param>
    /// <param name="last">Stops after this animation.</param>
    /// <param name="only">The animations to keep, without their side. The attack is always there. Null keeps everything.</param>
    /// <param name="threads">At most this many at the same time. 0 takes half of the processor.</param>
    /// <returns>A file in the format of the sprites of the game.</returns>
    public static byte[] Compose(Outfit outfit, Func<string, byte[]> load, string? last = null, IReadOnlyCollection<string>? only = null, int threads = 0)
    {
        // The last two are the effects, behind the pet and in front of it.
        string[] names = ["body", "legs." + outfit.Legs, "torso." + outfit.Torso, "helmet." + outfit.Helmet, outfit.WeaponType.ToString().ToLowerInvariant() + "." + outfit.Weapon, "back." + outfit.Weapon, "front." + outfit.Weapon];
        const int face = 3, pieces = 5;
        var options = new ParallelOptions { MaxDegreeOfParallelism = threads > 0 ? threads : Math.Max(1, Environment.ProcessorCount / 2) };
        var layers = new Layer[names.Length];
        Parallel.For(0, layers.Length, options, i => layers[i] = new Layer(load(names[i])));

        MemoryStream head = new(), pictures = new();
        var writer = new BinaryWriter(head);
        string[] clips = [.. layers[face].Clips];
        if (last is not null) clips = clips[..(Array.IndexOf(clips, last) + 1)];
        string attack = Attacks[(int)outfit.WeaponType];
        bool Kept(string clip) => Array.IndexOf(Attacks, clip[..^1]) < 0 ? only?.Contains(clip[..^1]) ?? true : clip[..^1] == attack;
        clips = clips[..(Array.FindLastIndex(clips, clip => Kept(clip)) + 1)]; // the files start with the animations of a duel: a rival stops there
        writer.Write(clips.Count(Kept));
        var calm = new Dictionary<char, LayerFrame[]?[]>();
        foreach (string clip in clips)
        {
            var read = new LayerFrame[]?[layers.Length];
            Parallel.For(0, layers.Length, options, i => read[i] = layers[i].ReadNext(clip));
            if (clip[..^1] == Calm) calm[clip[^1]] = read;
            if (!Kept(clip)) continue; // it still had to be read, because each picture is coded from the one before

            var canvases = new Canvas[read.Max(frames => frames?.Length ?? 0)];
            Parallel.For(0, canvases.Length, options, f => canvases[f] = Draw(clip, f, canvases.Length));
            var (palette, indexed) = Palette.Reduce(Array.ConvertAll(canvases, canvas => canvas.Pixels));

            Add(writer, pictures, clip[..^1] == attack ? Attacks[0] + clip[^1] : clip, palette, canvases, indexed, options);

            Canvas Draw(string name, int frame, int count)
            {
                (LayerFrame, uint[]) Get(int layer)
                {
                    var frames = read[layer];
                    int at = frame;
                    if (frames is null && layer < pieces)
                    {
                        frames = calm[name[^1]][layer];
                        if (name.StartsWith("blink")) at += 10;
                    }
                    else if (frames is not null) at = frame * frames.Length / count; // fewer pictures: each one stays longer
                    return (frames?[at] ?? LayerFrame.Empty, layers[layer].Palette);
                }

                var canvas = Canvas.Of([.. Enumerable.Range(0, pieces).Select(Get)], Margin);
                Damage(canvas, name[..^1], frame);
                return read[pieces] is null ? canvas : canvas.With(Get(pieces), Get(pieces + 1));
            }
        }
        head.Write(pictures.GetBuffer(), 0, (int)pictures.Length);
        return head.ToArray();
    }

    /// <summary>Turns a single layer, such as the effects of a skill, into a file in the format of the sprites of the game.</summary>
    public static byte[] Unpack(byte[] file)
    {
        var layer = new Layer(file);
        MemoryStream head = new(), pictures = new();
        var writer = new BinaryWriter(head);
        string[] clips = [.. layer.Clips];
        writer.Write(clips.Length);
        foreach (string clip in clips)
        {
            var frames = layer.ReadNext(clip)!;
            var places = Array.ConvertAll(frames, frame => new Canvas { X = frame.X, Y = frame.Y, Width = frame.Width, Height = frame.Height });
            Add(writer, pictures, clip, layer.Palette, places, Array.ConvertAll(frames, frame => frame.Colors), new ParallelOptions { MaxDegreeOfParallelism = 2 });
        }
        head.Write(pictures.GetBuffer(), 0, (int)pictures.Length);
        return head.ToArray();
    }

    private static void Add(BinaryWriter writer, MemoryStream pictures, string clip, uint[] palette, Canvas[] canvases, byte[][] indexed, ParallelOptions options)
    {
        var packed = new (Canvas Place, byte[] Bytes)[canvases.Length];
        Parallel.For(0, packed.Length, options, f => packed[f] = Pack(canvases[f], indexed[f]));
        writer.Write(clip);
        writer.Write(palette.Length);
        writer.Write(packed.Length);
        foreach (uint color in palette) writer.Write(color);
        foreach (var (place, bytes) in packed)
        {
            foreach (int value in (int[])[place.X, place.Y, place.Width, place.Height]) writer.Write((short)value);
            writer.Write((int)pictures.Length);
            writer.Write(bytes.Length);
            pictures.Write(bytes);
        }
    }

    /// <summary>Blows and breakdowns disturb the picture of the pet itself.</summary>
    private static void Damage(Canvas canvas, string clip, int frame)
    {
        double force = (clip, frame) switch
        {
            ("hit", >= 1 and <= 4) => 1.7,
            ("defeat", >= 1 and <= 6) => 2.0,
            ("defeat", 11 or 12 or 14) => 1.3,
            ("reboot", 3 or 5) => 0.8,
            _ => 0,
        };
        if (force > 0) canvas.Glitch(force, frame / 2 + (int)(force * 100));
        if (clip is "hit" or "defeat" && frame < 2) canvas.Flash(frame == 0 ? 0.8 : 0.3);
    }

    /// <summary>Cuts the empty borders, then compresses.</summary>
    private static (Canvas Place, byte[] Bytes) Pack(Canvas canvas, byte[] pixels)
    {
        int left = canvas.Width, top = canvas.Height, right = 0, bottom = 0;
        for (int y = 0; y < canvas.Height; y++)
            for (int x = 0; x < canvas.Width; x++)
                if (pixels[y * canvas.Width + x] != 0) (left, top, right, bottom) = (Math.Min(left, x), Math.Min(top, y), Math.Max(right, x + 1), y + 1);
        if (right == 0) (left, top) = (0, 0); // nothing in this picture
        var place = new Canvas { X = canvas.X + left, Y = canvas.Y + top, Width = right - left, Height = bottom - top };
        var cut = new byte[place.Width * place.Height];
        for (int y = 0; y < place.Height; y++) pixels.AsSpan((y + top) * canvas.Width + left, place.Width).CopyTo(cut.AsSpan(y * place.Width));
        var target = new byte[BrotliEncoder.GetMaxCompressedLength(cut.Length)];
        if (!BrotliEncoder.TryCompress(cut, target, out int size, 6, 16)) throw new InvalidOperationException();
        return (place, target[..size]);
    }
}
