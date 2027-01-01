using System.IO.Compression;
using SyntheticOdyssey.Core;
using SyntheticOdyssey.Core.Pictures;

public class PicturesTests
{
    private const uint Red = 0xFFFF0000, Blue = 0xFF0000FF, White = 0xFFFFFFFF;

    /// <summary>The game looks for them by name while it runs: a missing one would stop it.</summary>
    [Fact]
    public void Every_piece_and_every_skill_has_its_pictures()
    {
        var names = new List<string> { "Pet/body" };
        foreach (var look in Looks.All)
        {
            foreach (var slot in (Slot[])[Slot.Helmet, Slot.Torso, Slot.Legs])
                if (Looks.Find(look.Id, slot) is not null) names.Add($"Pet/{slot}.{look.Id}");
            if (!look.Set) continue;
            names.AddRange([$"Pet/back.{look.Id}", $"Pet/front.{look.Id}"]);
            names.AddRange(Enum.GetNames<WeaponType>().Select(type => $"Pet/{type}.{look.Id}"));
        }
        foreach (var look in Looks.Uniques) names.AddRange([$"Pet/{look.Unique}.{look.Id}", $"Pet/back.{look.Id}", $"Pet/front.{look.Id}"]);
        names.AddRange(["Events/event.merchant"]);
        foreach (var skill in Enum.GetValues<Skill>())
            names.AddRange(Enum.GetValues<Rarity>().Where(rarity => rarity != Rarity.Unique).Select(rarity => $"Skills/skill.{skill}.{(int)rarity}"));

        string sprites = Sprites();

        Assert.All(names, name => Assert.True(File.Exists(Path.Combine(sprites, name.ToLowerInvariant().Replace("pet/", "Pet/").Replace("skills/", "Skills/").Replace("events/", "Events/") + ".layers")), name));
    }

    /// <summary>The pieces are read together, one animation after the other: another order stops the game when the pet puts the piece on.</summary>
    [Fact]
    public void Every_piece_has_its_animations_in_the_same_order()
    {
        string folder = Path.Combine(Sprites(), "Pet");
        string[] order = Clips(Path.Combine(folder, "helmet.base.layers"));
        Assert.All(Directory.GetFiles(folder, "*.layers"), file =>
        {
            string[] clips = Clips(file);
            Assert.True(clips.SequenceEqual(order.Where(clips.Contains)), Path.GetFileName(file));
        });

        static string[] Clips(string file) => [.. new Layer(File.ReadAllBytes(file)).Clips];
    }

    private static string Sprites()
    {
        string root = AppContext.BaseDirectory;
        while (!Directory.Exists(Path.Combine(root, "src"))) root = Path.GetDirectoryName(root)!;
        return Path.Combine(root, "src", "SyntheticOdyssey.App", "Sprites");
    }

    [Fact]
    public void A_layer_gives_back_what_was_written()
    {
        var random = new Random(1);
        var clips = new (string Name, LayerFrame[] Frames)[]
        {
            ("calmR", [.. Enumerable.Range(0, 6).Select(i => Noisy(random, 31 + i, 40, 5))]),
            ("walkR", [LayerFrame.Empty with { Depth = [] }, Noisy(random, 17, 23, 31)]),
        };

        var layer = new Layer(Layer.Write([.. Enumerable.Range(0, 32).Select(i => (uint)i)], clips));

        Assert.Equal(["calmR", "walkR"], layer.Clips);
        foreach (var (name, frames) in clips)
        {
            var read = layer.ReadNext(name)!;
            Assert.Equal(frames.Length, read.Length);
            foreach (var (expected, actual) in frames.Zip(read))
            {
                Assert.Equal((expected.X, expected.Y, expected.Width, expected.Height), (actual.X, actual.Y, actual.Width, actual.Height));
                Assert.Equal(expected.Colors, actual.Colors);
                // The depth of an empty block does not matter.
                Assert.All(expected.Depth!.Zip(actual.Depth!), pair => Assert.True(pair.First == 0 || pair.First == pair.Second));
            }
        }
    }

    [Fact]
    public void A_layer_skips_an_animation_it_does_not_have()
    {
        var layer = new Layer(Layer.Write([0, Red], [("calmR", [Square(1, 10)]), ("walkR", [Square(1, 10)])]));

        Assert.NotNull(layer.ReadNext("calmR"));
        Assert.Null(layer.ReadNext("happyR"));
        Assert.NotNull(layer.ReadNext("walkR"));
    }

    [Fact]
    public void The_nearest_piece_is_in_front()
    {
        uint[] red = [0, Red], blue = [0, Blue];

        var near = Canvas.Of([(Square(1, 10), red), (Square(1, 20), blue)], 2);
        var far = Canvas.Of([(Square(1, 30), red), (Square(1, 20), blue)], 2);

        Assert.Equal((8, 8), (near.Width, near.Height));
        Assert.Equal(0u, near.Pixels[0]);
        Assert.Equal(Red, near.Pixels[3 * 8 + 3]);
        Assert.Equal(Blue, far.Pixels[3 * 8 + 3]);
    }

    [Fact]
    public void A_palette_keeps_few_colors_as_they_are()
    {
        var (colors, pictures) = Palette.Reduce([[0, Red, White], [Blue, Red, 0]]);

        Assert.Equal(4, colors.Length);
        Assert.Equal([0u, Red, White], pictures[0].Select(i => colors[i]));
        Assert.Equal([Blue, Red, 0u], pictures[1].Select(i => colors[i]));
    }

    [Fact]
    public void An_outfit_takes_the_body_from_the_calm_animation_when_only_the_face_changes()
    {
        byte[] body = Layer.Write([0, Red], [("calmR", [Square(1, 20)])]);
        byte[] face = Layer.Write([0, Blue], [("calmR", [Square(0, 0)]), ("happyR", [Square(0, 0)])]);

        byte[] file = OutfitPictures.Compose(Outfit.Base, name => name.StartsWith("helmet") ? face : body);

        var reader = new BinaryReader(new MemoryStream(file));
        Assert.Equal(2, reader.ReadInt32());
        foreach (string clip in (string[])["calmR", "happyR"])
        {
            Assert.Equal(clip, reader.ReadString());
            Assert.Equal((2, 1), (reader.ReadInt32(), reader.ReadInt32()));
            Assert.Equal((0u, Red), (reader.ReadUInt32(), reader.ReadUInt32()));
            Assert.Equal((-2, -4, 4, 4), (reader.ReadInt16(), reader.ReadInt16(), reader.ReadInt16(), reader.ReadInt16()));
            reader.ReadInt64();
        }
        var pixels = new byte[16];
        Assert.True(BrotliDecoder.TryDecompress(file.AsSpan((int)reader.BaseStream.Position).ToArray().AsSpan(0, (int)(file.Length - reader.BaseStream.Position) / 2), pixels, out int size));
        Assert.Equal(16, size);
        Assert.All(pixels, pixel => Assert.Equal(1, pixel));
    }

    private static LayerFrame Square(byte color, byte depth) =>
        new(-2, -4, 4, 4, [.. Enumerable.Repeat(color, 16)], [.. Enumerable.Repeat(color == 0 ? (byte)0 : depth, 4)]);

    /// <summary>Flat areas and noise, with holes.</summary>
    private static LayerFrame Noisy(Random random, int width, int height, int x)
    {
        var frame = new LayerFrame(x, -height, width, height, new byte[width * height], new byte[(width + 1) / 2 * ((height + 1) / 2)]);
        for (int i = 0; i < frame.Colors.Length; i++) frame.Colors[i] = (byte)(random.Next(8) == 0 ? random.Next(32) : i / width / 7);
        for (int i = 0; i < frame.Colors.Length; i++)
            if (frame.Colors[i] != 0) frame.Depth![i / width / 2 * frame.DepthWidth + i % width / 2] = (byte)random.Next(1, 64);
        return frame;
    }
}
