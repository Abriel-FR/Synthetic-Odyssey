namespace SyntheticOdyssey.Core.Pictures;

/// <summary>
/// Lossless coder for small pictures with few colors. It guesses each pixel from its neighbors and from the previous
/// picture, then stores only what the guess missed. About half the size of a general-purpose compressor, but slower:
/// meant for pictures that are read once, when the outfit changes.
/// </summary>
public sealed class IndexedCoder
{
    const int TableBits = 20, Inputs = 7;
    static readonly short[] StretchTable = new short[4096];
    static readonly short[] SquashTable = new short[4096];
    readonly ushort[] table = new ushort[1 << TableBits];
    readonly int[] weights = new int[Inputs * 1024];
    readonly int[] slots = new int[Inputs], inputs = new int[Inputs], contexts = new int[Inputs];
    readonly Stream? output;
    readonly byte[]? input;
    int position;
    uint low, high = uint.MaxValue, code;

    static IndexedCoder()
    {
        for (int i = 0; i < 4096; i++) SquashTable[i] = (short)Math.Clamp((int)Math.Round(4096 / (1 + Math.Exp(-(i - 2048) / 256.0))), 1, 4095);
        for (int i = 0; i < 4096; i++) StretchTable[i] = (short)Math.Clamp((int)Math.Round(Math.Log((i + .5) / (4095.5 - i)) * 256), -2047, 2047);
    }

    public IndexedCoder(Stream output) : this() => this.output = output;

    public IndexedCoder(byte[] input, int start) : this()
    {
        this.input = input;
        position = start;
        for (int i = 0; i < 4; i++) code = code << 8 | Next();
    }

    IndexedCoder()
    {
        Array.Fill(table, (ushort)(2048 << 4));
        Array.Fill(weights, (1 << 16) * 2 / Inputs);
    }

    byte Next() => position < input!.Length ? input[position++] : (byte)0;

    /// <summary>Codes one yes or no answer; <paramref name="node"/> says which question it answers.</summary>
    int Bit(int bit, int node, int set)
    {
        int row = set * Inputs, sum = 0;
        for (int i = 0; i < Inputs; i++)
        {
            int slot = (int)((uint)((contexts[i] + node * 0x2545F491) * 0x9E3779B1u) >> (32 - TableBits));
            slots[i] = slot;
            int stretched = StretchTable[table[slot] >> 4];
            inputs[i] = stretched;
            sum += stretched * (weights[row + i] >> 2) >> 6;
        }
        int probability = SquashTable[Math.Clamp((sum >> 8) + 2048, 0, 4095)];
        uint middle = low + (uint)((ulong)(high - low) * (uint)probability >> 12);
        if (input is not null) bit = code <= middle ? 1 : 0;
        if (bit != 0) high = middle; else low = middle + 1;
        while (((low ^ high) & 0xFF000000) == 0)
        {
            if (input is not null) code = code << 8 | Next(); else output!.WriteByte((byte)(high >> 24));
            low <<= 8;
            high = high << 8 | 255;
        }
        int error = (bit << 12) - probability;
        for (int i = 0; i < Inputs; i++)
        {
            weights[row + i] += inputs[i] * error + 0x2000 >> 14;
            // Low four bits count the visits: a new context learns fast, an old one slowly.
            int cell = table[slots[i]], count = cell & 15, chance = cell >> 4;
            chance += ((bit << 12) - bit - chance) * Rates[count] >> 16;
            table[slots[i]] = (ushort)(chance << 4 | (count < 15 ? count + 1 : 15));
        }
        return bit;
    }

    static readonly int[] Rates = [32768, 24000, 18000, 14000, 11500, 9800, 8500, 7500, 6700, 6000, 5400, 4900, 4400, 4000, 3600, 3200];

    /// <summary>Codes a picture in place. <paramref name="before"/> is the previous one, shifted by (dx, dy).</summary>
    /// <param name="depthOf">When coding a depth, the picture it belongs to: the depth of its empty blocks is not stored.</param>
    public void Picture(byte[] pixels, int width, int height, byte[] before, int beforeWidth, int beforeHeight, int dx, int dy, int bits, LayerFrame? depthOf = null)
    {
        int At(int x, int y) => x < 0 || y < 0 || x >= width ? 0 : pixels[y * width + x];
        int Old(int x, int y) { x += dx; y += dy; return x < 0 || y < 0 || x >= beforeWidth || y >= beforeHeight ? 0 : before[y * beforeWidth + x]; }
        for (int y = 0; y < height; y++)
            for (int x = 0; x < width; x++)
            {
                int w = At(x - 1, y), n = At(x, y - 1), nw = At(x - 1, y - 1), ne = At(x + 1, y - 1), ww = At(x - 2, y), nn = At(x, y - 2);
                if (depthOf is not null && IsEmpty(depthOf, x * 2, y * 2)) { pixels[y * width + x] = (byte)(w != 0 ? w : n); continue; }
                int p = Old(x, y), pe = Old(x + 1, y), ps = Old(x, y + 1), pw = Old(x - 1, y), pn = Old(x, y - 1);
                contexts[0] = Mix(1, w, n, nw, ne);
                contexts[1] = Mix(2, w, n, 0, 0);
                contexts[2] = Mix(3, w | nn << 8, n | ww << 8, nw, ne);
                contexts[3] = Mix(4, p, w, n, 0);
                contexts[4] = Mix(5, p, pe, ps, pw | pn << 8);
                contexts[5] = Mix(6, p, pe | ps << 8, w, n);
                contexts[6] = Mix(7, w, ww, ne, 0);
                int first = nw == n ? w : nw == w ? n : p == n ? n : w;
                int second = first != w ? w : first != n ? n : first != p ? p : ne;
                int same = (w == n ? 1 : 0) | (nw == n ? 2 : 0) | (ne == n ? 4 : 0) | (p == first ? 8 : 0) | (pe == p ? 16 : 0) | (ps == p ? 32 : 0);
                int value = pixels[y * width + x], result;
                if (Bit(value == first ? 1 : 0, 1, same) != 0) result = first;
                else if (second != first && Bit(value == second ? 1 : 0, 2, 128 + same) != 0) result = second;
                else
                {
                    int node = 1;
                    for (int b = bits - 1; b >= 0; b--) node = node << 1 | Bit(value >> b & 1, node + 2, 256 + Math.Min(node, 255));
                    result = node - (1 << bits);
                }
                pixels[y * width + x] = (byte)result;
            }
    }

    static bool IsEmpty(LayerFrame frame, int x, int y)
    {
        for (int j = y; j < Math.Min(y + 2, frame.Height); j++)
            for (int i = x; i < Math.Min(x + 2, frame.Width); i++)
                if (frame.Colors[j * frame.Width + i] != 0) return false;
        return true;
    }

    static int Mix(int a, int b, int c, int d, int e)
    {
        uint h = (uint)a * 0x9E3779B1;
        h = (h ^ (uint)b) * 0x85EBCA77; h ^= h >> 15;
        h = (h ^ (uint)c) * 0xC2B2AE3D; h ^= h >> 13;
        h = (h ^ (uint)d) * 0x27D4EB2F; h ^= h >> 15;
        h = (h ^ (uint)e) * 0x165667B1; return (int)(h ^ h >> 16);
    }

    public void Finish()
    {
        for (int i = 0; i < 4; i++) { output!.WriteByte((byte)(low >> 24)); low <<= 8; }
    }
}
