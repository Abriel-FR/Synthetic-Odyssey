using System.IO;
using System.Windows.Media.Imaging;
using SyntheticOdyssey.Core;
using SyntheticOdyssey.Core.Pictures;

namespace SyntheticOdyssey.App;

/// <summary>
/// Gives the pictures of the pet in its outfit. They are put together in the background when the outfit changes,
/// then kept in a file: the next start is immediate, and they take no memory.
/// </summary>
/// <param name="folder">Only holds these files: the ones of the other outfits get deleted.</param>
/// <param name="rival">Only the animations of a duel, in the colors of the glitches.</param>
internal sealed class Wardrobe(string folder, bool rival = false) : IDisposable
{
    /// <summary>Another version of the program may have other pictures.</summary>
    private static readonly string Version = typeof(Wardrobe).Module.ModuleVersionId.ToString("N")[..8];

    private SpriteSheet? _worn;
    private Outfit? _wanted;
    private Task<SpriteSheet>? _work;

    /// <returns>The pictures of this outfit, or of the previous one while these are not ready. Null when there is none yet.</returns>
    public SpriteSheet? Pictures(Outfit outfit)
    {
        // One outfit at a time: a change during the work waits for its end.
        if (_work is { IsCompleted: true })
        {
            var ready = _work.GetAwaiter().GetResult();
            _worn?.Dispose();
            _worn = ready;
            _work = null;
            GC.Collect(GC.MaxGeneration, GCCollectionMode.Aggressive, true, true);
        }
        if (_work is null && outfit != _wanted)
        {
            _wanted = outfit;
            _work = Task.Run(() => Open(outfit));
        }
        return _worn;
    }

    /// <summary>For the rival of a duel. Its pictures are next to those of the pet.</summary>
    public Wardrobe ForRival() => new(folder + "Rival", rival: true);

    public void Dispose()
    {
        _worn?.Dispose();
        _work?.ContinueWith(work => work.Result.Dispose(), TaskContinuationOptions.OnlyOnRanToCompletion);
        (_worn, _work) = (null, null);
    }

    /// <summary>The pet in its first outfit, for the settings.</summary>
    public static BitmapSource Portrait()
    {
        using var sheet = SpriteSheet.Of(OutfitPictures.Compose(Outfit.Base, Piece, last: "happyR"));
        return sheet.Picture("happyR", 0);
    }

    private SpriteSheet Open(Outfit outfit)
    {
        var sheet = Find(outfit);
        if (rival) sheet.Recolor(Rival.Recolor);
        return sheet;
    }

    private SpriteSheet Find(Outfit outfit)
    {
        string path = Path.Combine(folder, $"{outfit.Helmet}-{outfit.Torso}-{outfit.Legs}-{outfit.WeaponType}-{outfit.Weapon}.{Version}.sprites");
        try { return SpriteSheet.Open(path); }
        catch (Exception) { } // not made yet, or damaged in any way: it is made again

        // The rival comes while the owner does something else: it takes less of the processor, for a bit longer.
        byte[] pictures = rival ? OutfitPictures.Compose(outfit, Piece, only: Rival.Clips, threads: 2) : OutfitPictures.Compose(outfit, Piece);
        try
        {
            Save(pictures, path);
            return SpriteSheet.Open(path);
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            return SpriteSheet.Of(pictures); // no room on the disk, or no right to write there: about 5 MB of memory instead
        }
    }

    private void Save(byte[] pictures, string path)
    {
        Directory.CreateDirectory(folder);
        string draft = path + ".tmp";
        using (var file = File.Create(draft))
        {
            file.Write(pictures);
            file.Flush(flushToDisk: true); // otherwise a power cut could leave an empty file under the final name
        }
        File.Move(draft, path, overwrite: true);
        foreach (string old in Directory.EnumerateFiles(folder, "*.sprites*")) // and the drafts of a work that was cut short
            if (old != path)
                try { File.Delete(old); }
                catch (IOException) { } // the next change will do it
    }

    /// <summary>The effects of a skill, which get better with the rarity of its module.</summary>
    public static SpriteSheet Effects(Skill skill, Rarity rarity) =>
        SpriteSheet.Of(OutfitPictures.Unpack(Piece($"skill.{skill.ToString().ToLowerInvariant()}.{(int)rarity}")));

    /// <summary>The pictures of a prop, or of the scrap that comes out of it.</summary>
    public static SpriteSheet Prop(string name) => SpriteSheet.Of(OutfitPictures.Unpack(Piece("prop." + name)));

    /// <summary>The pictures of the thing of an event.</summary>
    public static SpriteSheet Event(string name) => SpriteSheet.Of(OutfitPictures.Unpack(Piece("event." + name)));

    /// <summary>The pictures of a giant glitch: twice as large, and half as many.</summary>
    public static SpriteSheet Boss(GlitchKind kind) => SpriteSheet.Of(OutfitPictures.Unpack(Piece("boss." + kind.ToString().ToLowerInvariant())));

    private static byte[] Piece(string name)
    {
        using var file = typeof(Wardrobe).Assembly.GetManifestResourceStream(name + ".layers")!;
        var bytes = new byte[file.Length];
        file.ReadExactly(bytes);
        return bytes;
    }
}
