using System.Buffers;
using System.IO;
using System.IO.Compression;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace SyntheticOdyssey.App;

/// <summary>One picture of a character. X and Y place its top left corner from the ground point under the character.</summary>
internal readonly record struct Frame(short X, short Y, short Width, short Height, int Offset, int Length);

/// <param name="Palette">Up to 256 premultiplied BGRA colors. The first one is transparent.</param>
internal sealed record Clip(string Name, uint[] Palette, Frame[] Frames)
{
    /// <summary>One picture with nothing in it, for a window that only shows something drawn by the code.</summary>
    public static readonly Clip Empty = new("", [0], [default]);
}

/// <summary>
/// All the pictures of a character, rendered with Blender. They stay compressed inside the program:
/// only the one on screen is unpacked, so that many animations cost almost no memory.
/// The character looks right, and is 150 pixels tall for the pet.
/// </summary>
internal sealed unsafe class SpriteSheet : IDisposable
{
    public const double PetHeight = 150;

    private readonly Dictionary<string, Clip> _clips = [];
    private readonly byte* _pictures;
    private readonly Stream? _file;
    private readonly long _start;

    private SpriteSheet(Stream file)
    {
        var reader = new BinaryReader(file);
        int clips = reader.ReadInt32();
        for (int i = 0; i < clips; i++)
        {
            string clip = reader.ReadString();
            var palette = new uint[reader.ReadInt32()];
            var frames = new Frame[reader.ReadInt32()];
            for (int c = 0; c < palette.Length; c++) palette[c] = reader.ReadUInt32();
            for (int f = 0; f < frames.Length; f++)
                frames[f] = new Frame(reader.ReadInt16(), reader.ReadInt16(), reader.ReadInt16(), reader.ReadInt16(), reader.ReadInt32(), reader.ReadInt32());
            _clips.Add(clip, new Clip(clip, palette, frames));
        }
        _start = file.Position;
        // Points inside the program itself, which Windows loads piece by piece when it is read.
        if (file is UnmanagedMemoryStream program) _pictures = program.PositionPointer;
        else _file = file;
        var last = _clips.Values.SelectMany(clip => clip.Frames).MaxBy(frame => frame.Offset);
        if (_start + last.Offset + last.Length != file.Length) throw new InvalidDataException("The file is cut.");
    }

    /// <param name="name">Name of the file in the folder Sprites.</param>
    public static SpriteSheet Load(string name) => new(typeof(SpriteSheet).Assembly.GetManifestResourceStream(name + ".sprites")!);

    /// <summary>Keeps the whole file in memory.</summary>
    public static SpriteSheet Of(byte[] file) => new(new MemoryStream(file));

    /// <summary>Reads the pictures from the disk, one at a time.</summary>
    public static SpriteSheet Open(string path)
    {
        var file = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read | FileShare.Delete);
        try { return new SpriteSheet(file); }
        catch
        {
            file.Dispose();
            throw;
        }
    }

    public void Dispose() => _file?.Dispose();

    public void Recolor(Func<uint, uint> change)
    {
        foreach (var clip in _clips.Values)
            for (int i = 0; i < clip.Palette.Length; i++) clip.Palette[i] = change(clip.Palette[i]);
    }

    public Clip this[string clip] => _clips[clip];

    public Clip? Find(string clip) => _clips.GetValueOrDefault(clip);

    /// <summary>For the other windows of the game.</summary>
    public BitmapSource Picture(string clip, int index)
    {
        var (_, palette, frames) = this[clip];
        BitmapSource? picture = null;
        Read(frames[index], (pixels, frame) =>
        {
            var colors = new uint[pixels.Length];
            for (int i = 0; i < colors.Length; i++) colors[i] = palette[pixels[i]];
            picture = BitmapSource.Create(frame.Width, frame.Height, 96, 96, PixelFormats.Pbgra32, null, colors, frame.Width * 4);
        });
        return picture!;
    }

    /// <summary>Calls back with one byte for each pixel: its place in the palette.</summary>
    public void Read(Frame frame, ReadOnlySpanAction<byte, Frame> use)
    {
        int size = frame.Width * frame.Height;
        var pixels = ArrayPool<byte>.Shared.Rent(size);
        var packed = _file is null ? null : ArrayPool<byte>.Shared.Rent(frame.Length);
        try
        {
            if (packed is not null)
            {
                _file!.Position = _start + frame.Offset;
                _file.ReadExactly(packed, 0, frame.Length);
            }
            var source = packed is null ? new ReadOnlySpan<byte>(_pictures + frame.Offset, frame.Length) : packed.AsSpan(0, frame.Length);
            if (!BrotliDecoder.TryDecompress(source, pixels, out int read) || read != size)
                throw new InvalidDataException("A picture is damaged.");
            use(pixels.AsSpan(0, size), frame);
        }
        finally
        {
            ArrayPool<byte>.Shared.Return(pixels);
            if (packed is not null) ArrayPool<byte>.Shared.Return(packed);
        }
    }
}
