using System.IO;
using System.IO.Compression;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using SyntheticOdyssey.Core;

namespace SyntheticOdyssey.App;

/// <summary>
/// The large picture of the pet with what it wears. Each piece was rendered alone with the depth of its pixels,
/// so that any piece goes in front of and behind any other in the right places.
/// The body and the torsos have one picture for each type of weapon, because the arms move and some weapons cover the hands.
/// </summary>
internal static class Doll
{
    private sealed record Layer(int X, int Y, int Width, int Height, byte[] Data, int Pose)
    {
        /// <summary>
        /// After a palette of 256 premultiplied BGRA colors, for each pose: the color of each pixel, then the low and the high bytes of its depth.
        /// </summary>
        public const int PaletteBytes = 1024;

        private readonly int _start = PaletteBytes + Pose * Width * Height * 3;

        public uint ColorAt(int pixel) => BitConverter.ToUInt32(Data, Data[_start + pixel] * 4);
        public int DepthAt(int pixel) => Data[_start + Width * Height + pixel] | Data[_start + 2 * Width * Height + pixel] << 8;
    }

    public static BitmapSource Picture(Outfit outfit)
    {
        string[] names = ["body", "legs-" + outfit.Legs, "torso-" + outfit.Torso, "helmet-" + outfit.Helmet, outfit.WeaponType.ToString().ToLowerInvariant() + "-" + outfit.Weapon];
        var layers = Read(names, (int)outfit.WeaponType, out int width, out int height);
        var pixels = new uint[width * height];
        Span<(int Depth, uint Color)> stack = stackalloc (int, uint)[names.Length];
        for (int y = 0; y < height; y++)
            for (int x = 0; x < width; x++)
            {
                // The farthest first.
                int count = 0;
                foreach (var layer in layers)
                {
                    int lx = x - layer.X, ly = y - layer.Y;
                    if (lx < 0 || ly < 0 || lx >= layer.Width || ly >= layer.Height) continue;
                    uint color = layer.ColorAt(ly * layer.Width + lx);
                    if (color >> 24 == 0) continue;
                    int depth = layer.DepthAt(ly * layer.Width + lx), at = count++;
                    for (; at > 0 && stack[at - 1].Depth < depth; at--) stack[at] = stack[at - 1];
                    stack[at] = (depth, color);
                }
                uint mixed = 0;
                for (int i = 0; i < count; i++) mixed = Over(stack[i].Color, mixed);
                pixels[y * width + x] = mixed;
            }
        var picture = BitmapSource.Create(width, height, 96, 96, PixelFormats.Pbgra32, null, pixels, width * 4);
        picture.Freeze();
        return picture;
    }

    /// <summary>A premultiplied color over another.</summary>
    private static uint Over(uint top, uint under)
    {
        uint rest = 255 - (top >> 24), result = 0;
        for (int shift = 0; shift < 32; shift += 8)
            result |= Math.Min(255, (top >> shift & 255) + ((under >> shift & 255) * rest + 127) / 255) << shift;
        return result;
    }

    private static List<Layer> Read(string[] names, int weaponType, out int width, out int height)
    {
        var found = new Dictionary<string, Layer>();
        using var reader = new BinaryReader(typeof(Doll).Assembly.GetManifestResourceStream("Doll.layers")!);
        int count = reader.ReadInt32();
        width = reader.ReadInt32();
        height = reader.ReadInt32();
        for (; count > 0; count--)
        {
            string name = reader.ReadString();
            int x = reader.ReadInt16(), y = reader.ReadInt16(), w = reader.ReadInt16(), h = reader.ReadInt16(), poses = reader.ReadByte(), size = reader.ReadInt32();
            if (!names.Contains(name))
            {
                reader.BaseStream.Seek(size, SeekOrigin.Current);
                continue;
            }
            var data = new byte[Layer.PaletteBytes + poses * w * h * 3];
            if (!BrotliDecoder.TryDecompress(reader.ReadBytes(size), data, out int read) || read != data.Length) throw new InvalidDataException("A picture is damaged.");
            found.Add(name, new Layer(x, y, w, h, data, poses == 1 ? 0 : weaponType));
        }
        return [.. names.Select(name => found[name])];
    }
}
