using System.Runtime.InteropServices;

namespace SyntheticOdyssey.Core.Pictures;

/// <summary>Reduces the colors of an animation to the 255 that suit it best, plus transparent.</summary>
public static class Palette
{
    private readonly record struct Shade(double B, double G, double R, double A, double Weight)
    {
        public double this[int channel] => channel switch { 0 => B, 1 => G, 2 => R, _ => A };
    }

    /// <returns>The palette, and for each picture the place of its colors in it.</returns>
    public static (uint[] Colors, byte[][] Pictures) Reduce(IReadOnlyList<uint[]> pictures)
    {
        // Colors that are almost the same count as one.
        const uint Close = 0xFCFCFCFC;
        var sums = new Dictionary<uint, (int Count, long B, long G, long R, long A)>();
        foreach (var picture in pictures)
            foreach (uint color in picture)
            {
                if (color >> 24 <= 3) continue;
                ref var sum = ref CollectionsMarshal.GetValueRefOrAddDefault(sums, color & Close, out _);
                sum = (sum.Count + 1, sum.B + (color & 255), sum.G + (color >> 8 & 255), sum.R + (color >> 16 & 255), sum.A + (color >> 24));
            }

        uint[] keys = [.. sums.Keys];
        var shades = Array.ConvertAll(keys, key => sums[key] is var s ? new Shade((double)s.B / s.Count, (double)s.G / s.Count, (double)s.R / s.Count, (double)s.A / s.Count, Math.Sqrt(s.Count)) : default);
        var groups = Split(shades, 255);
        var colors = new uint[groups.Count + 1];
        var places = new Dictionary<uint, byte>(keys.Length);
        for (int g = 0; g < groups.Count; g++)
        {
            double weight = 0, b = 0, green = 0, r = 0, a = 0;
            foreach (int i in groups[g])
            {
                var s = shades[i];
                weight += s.Weight; b += s.B * s.Weight; green += s.G * s.Weight; r += s.R * s.Weight; a += s.A * s.Weight;
                places[keys[i]] = (byte)(g + 1);
            }
            uint alpha = Round(a, 255);
            colors[g + 1] = alpha << 24 | Round(r, alpha) << 16 | Round(green, alpha) << 8 | Round(b, alpha);

            uint Round(double total, uint most) => Math.Min((uint)Math.Round(total / weight), most);
        }
        var result = new byte[pictures.Count][];
        for (int p = 0; p < result.Length; p++) result[p] = Array.ConvertAll(pictures[p], color => color >> 24 > 3 ? places[color & Close] : (byte)0);
        return (colors, result);
    }

    /// <summary>Cuts in two, again and again, the group whose colors differ the most.</summary>
    private static List<int[]> Split(Shade[] shades, int most)
    {
        List<int[]> groups = [];
        if (shades.Length == 0) return groups;
        var queue = new PriorityQueue<(int[] Group, int Channel, double Middle), double>();
        Add(Enumerable.Range(0, shades.Length).ToArray());
        while (queue.Count > 0 && queue.Count + groups.Count < most)
        {
            var (group, channel, middle) = queue.Dequeue();
            int[] low = Array.FindAll(group, i => shades[i][channel] <= middle), high = Array.FindAll(group, i => shades[i][channel] > middle);
            if (low.Length == 0 || high.Length == 0) { groups.Add(group); continue; }
            Add(low);
            Add(high);
        }
        while (queue.Count > 0) groups.Add(queue.Dequeue().Group);
        return groups;

        void Add(int[] group)
        {
            double total = 0, worst = 0, spread = 0, middle = 0;
            int widest = 0;
            foreach (int i in group) total += shades[i].Weight;
            for (int channel = 0; channel < 4; channel++)
            {
                double mean = 0, error = 0;
                foreach (int i in group) mean += shades[i][channel] * shades[i].Weight;
                mean /= total;
                foreach (int i in group) error += Math.Pow(shades[i][channel] - mean, 2) * shades[i].Weight;
                spread += error;
                if (error > worst) (worst, widest, middle) = (error, channel, mean);
            }
            queue.Enqueue((group, widest, middle), -spread);
        }
    }
}
