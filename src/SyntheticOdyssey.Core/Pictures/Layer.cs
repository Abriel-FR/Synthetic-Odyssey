using System.IO.Compression;

namespace SyntheticOdyssey.Core.Pictures;

/// <summary>One picture of a piece. X and Y place its top left corner from the ground point under the pet.</summary>
/// <param name="Depth">One value for each block of 2 by 2 pixels, from 1 (near) to 63 (far).</param>
public sealed record LayerFrame(int X, int Y, int Width, int Height, byte[] Colors, byte[]? Depth)
{
    public static readonly LayerFrame Empty = new(0, 0, 0, 0, [], null);
    public int DepthWidth => (Width + 1) / 2;
    public int DepthHeight => (Height + 1) / 2;
}

/// <summary>
/// The pictures of one piece of gear, in every animation. The coder learns from each picture to shorten the next ones,
/// so they can only be read in order, once.
/// </summary>
public sealed class Layer
{
    private readonly record struct Place(short X, short Y, short Width, short Height, sbyte ShiftX, sbyte ShiftY, sbyte DepthShiftX, sbyte DepthShiftY);

    private readonly List<(string Name, Place[] Places)> _clips = [];
    private readonly IndexedCoder _colors;
    private readonly IndexedCoder? _depth;
    private LayerFrame _before = LayerFrame.Empty;
    private int _next;

    /// <summary>Premultiplied BGRA colors. The first one is transparent.</summary>
    public uint[] Palette { get; }

    public Layer(byte[] file)
    {
        var reader = new BinaryReader(new MemoryStream(file));
        int size = reader.ReadInt32(), colors = reader.ReadInt32(), start = 8 + size;
        var header = new BinaryReader(new BrotliStream(new MemoryStream(file, 8, size), CompressionMode.Decompress));
        Palette = new uint[header.ReadByte()];
        for (int i = 0; i < Palette.Length; i++) Palette[i] = header.ReadUInt32();
        bool depth = header.ReadBoolean();
        int clips = header.ReadInt32();
        for (int c = 0; c < clips; c++)
        {
            string name = header.ReadString();
            var places = new Place[header.ReadInt32()];
            for (int i = 0; i < places.Length; i++)
                places[i] = new Place(header.ReadInt16(), header.ReadInt16(), header.ReadInt16(), header.ReadInt16(), header.ReadSByte(), header.ReadSByte(), header.ReadSByte(), header.ReadSByte());
            _clips.Add((name, places));
        }
        _colors = new IndexedCoder(file, start);
        if (depth) _depth = new IndexedCoder(file, start + colors);
    }

    public IEnumerable<string> Clips => _clips.Select(clip => clip.Name);

    /// <returns>The pictures of the next animation, or null when it is not <paramref name="clip"/>.</returns>
    public LayerFrame[]? ReadNext(string clip)
    {
        if (_next == _clips.Count || _clips[_next].Name != clip) return null;
        var places = _clips[_next++].Places;
        var frames = new LayerFrame[places.Length];
        for (int i = 0; i < frames.Length; i++)
        {
            var at = places[i];
            var frame = new LayerFrame(at.X, at.Y, at.Width, at.Height, new byte[at.Width * at.Height], _depth is null ? null : new byte[(at.Width + 1) / 2 * ((at.Height + 1) / 2)]);
            Code(_colors, _depth, frame, _before, (at.ShiftX, at.ShiftY), (at.DepthShiftX, at.DepthShiftY), Bits(Palette.Length));
            frames[i] = _before = frame;
        }
        return frames;
    }

    /// <summary>Writes a file that this class can read.</summary>
    public static byte[] Write(uint[] palette, IReadOnlyList<(string Name, LayerFrame[] Frames)> clips)
    {
        MemoryStream colorBytes = new(), depthBytes = new(), headerBytes = new(), file = new();
        IndexedCoder colors = new(colorBytes), depth = new(depthBytes);
        bool deep = clips.Any(clip => clip.Frames.Any(frame => frame.Depth is not null));
        using (var header = new BinaryWriter(new BrotliStream(headerBytes, CompressionLevel.SmallestSize)))
        {
            header.Write((byte)palette.Length);
            foreach (uint color in palette) header.Write(color);
            header.Write(deep);
            header.Write(clips.Count);
            var before = LayerFrame.Empty;
            foreach (var (name, frames) in clips)
            {
                header.Write(name);
                header.Write(frames.Length);
                foreach (var source in frames)
                {
                    // Coding fills the empty blocks of the depth: works on a copy.
                    var frame = source with { Depth = source.Depth?.ToArray() };
                    var shift = Shift(frame.Colors, frame.Width, frame.Height, before.Colors, before.Width, before.Height, 8);
                    var depthShift = deep ? Shift(frame.Depth!, frame.DepthWidth, frame.DepthHeight, before.Depth ?? [], before.DepthWidth, before.DepthHeight, 4) : default;
                    foreach (int value in (int[])[frame.X, frame.Y, frame.Width, frame.Height]) header.Write((short)value);
                    foreach (int value in (int[])[shift.X, shift.Y, depthShift.X, depthShift.Y]) header.Write((sbyte)value);
                    Code(colors, deep ? depth : null, frame, before, shift, depthShift, Bits(palette.Length));
                    before = frame;
                }
            }
        }
        colors.Finish();
        depth.Finish();
        var writer = new BinaryWriter(file);
        byte[] top = headerBytes.ToArray();
        writer.Write(top.Length);
        writer.Write((int)colorBytes.Length);
        writer.Write(top);
        writer.Write(colorBytes.ToArray());
        if (deep) writer.Write(depthBytes.ToArray());
        return file.ToArray();
    }

    private static int Bits(int colors) => Math.Max(1, 32 - int.LeadingZeroCount(colors - 1));

    private static void Code(IndexedCoder colors, IndexedCoder? depth, LayerFrame frame, LayerFrame before, (int X, int Y) shift, (int X, int Y) depthShift, int bits)
    {
        colors.Picture(frame.Colors, frame.Width, frame.Height, before.Colors, before.Width, before.Height, shift.X, shift.Y, bits);
        depth?.Picture(frame.Depth!, frame.DepthWidth, frame.DepthHeight, before.Depth ?? [], before.DepthWidth, before.DepthHeight, depthShift.X, depthShift.Y, 6, frame);
    }

    /// <summary>Where the previous picture looks the most like this one.</summary>
    private static (int X, int Y) Shift(byte[] now, int width, int height, byte[] before, int beforeWidth, int beforeHeight, int reach)
    {
        int best = 0;
        (int, int) shift = (0, 0);
        for (int dy = -reach; dy <= reach; dy++)
            for (int dx = -reach; dx <= reach; dx++)
            {
                int same = 0;
                for (int y = Math.Max(0, -dy); y < Math.Min(height, beforeHeight - dy); y += 2)
                    for (int x = Math.Max(0, -dx); x < Math.Min(width, beforeWidth - dx); x++)
                        if (now[y * width + x] is not 0 and var value && value == before[(y + dy) * beforeWidth + x + dx]) same++;
                if (same > best) (best, shift) = (same, (dx, dy));
            }
        return shift;
    }
}
