namespace SyntheticOdyssey.Core.Pictures;

/// <summary>A picture being put together, in premultiplied BGRA. X and Y place its top left corner from the ground point under the pet.</summary>
public sealed class Canvas
{
    private const uint Magenta = 0xFFFF2BD6, Acid = 0xFFB4FF1A, Ink = 0xFF140A1C;

    public required int X { get; init; }
    public required int Y { get; init; }
    public required int Width { get; init; }
    public required int Height { get; init; }
    public uint[] Pixels { get; private set; } = [];

    /// <summary>Puts the pieces of the pet together. For each pixel, the farthest piece goes first.</summary>
    /// <param name="margin">Free room around, for effects.</param>
    public static Canvas Of(IReadOnlyList<(LayerFrame Frame, uint[] Palette)> pieces, int margin)
    {
        int left = pieces.Min(p => p.Frame.X), top = pieces.Min(p => p.Frame.Y);
        int right = pieces.Max(p => p.Frame.X + p.Frame.Width), bottom = pieces.Max(p => p.Frame.Y + p.Frame.Height);
        var canvas = new Canvas { X = left - margin, Y = top - margin, Width = right - left + 2 * margin, Height = bottom - top + 2 * margin };
        canvas.Pixels = new uint[canvas.Width * canvas.Height];
        Span<(int Depth, uint Color)> stack = stackalloc (int, uint)[pieces.Count];
        for (int y = top; y < bottom; y++)
            for (int x = left; x < right; x++)
            {
                int count = 0;
                foreach (var (frame, palette) in pieces)
                {
                    int px = x - frame.X, py = y - frame.Y;
                    if (px < 0 || py < 0 || px >= frame.Width || py >= frame.Height) continue;
                    byte color = frame.Colors[py * frame.Width + px];
                    if (color == 0) continue;
                    int depth = frame.Depth![py / 2 * frame.DepthWidth + px / 2], at = count++;
                    for (; at > 0 && stack[at - 1].Depth < depth; at--) stack[at] = stack[at - 1];
                    stack[at] = (depth, palette[color]);
                }
                if (count == 0) continue;
                uint result = stack[0].Color;
                for (int i = 1; i < count; i++) result = Over(stack[i].Color, result);
                canvas.Pixels[(y - canvas.Y) * canvas.Width + x - canvas.X] = result;
            }
        return canvas;
    }

    /// <summary>Adds an effect, drawn behind the pet and in front of it.</summary>
    public Canvas With((LayerFrame Frame, uint[] Palette) back, (LayerFrame Frame, uint[] Palette) front)
    {
        int left = Math.Min(X, Math.Min(back.Frame.X, front.Frame.X)), top = Math.Min(Y, Math.Min(back.Frame.Y, front.Frame.Y));
        int right = Math.Max(X + Width, Math.Max(back.Frame.X + back.Frame.Width, front.Frame.X + front.Frame.Width));
        int bottom = Math.Max(Y + Height, Math.Max(back.Frame.Y + back.Frame.Height, front.Frame.Y + front.Frame.Height));
        var canvas = new Canvas { X = left, Y = top, Width = right - left, Height = bottom - top, Pixels = new uint[(right - left) * (bottom - top)] };
        canvas.Add(back);
        for (int y = 0; y < Height; y++)
            for (int x = 0; x < Width; x++) canvas.Put(X + x, Y + y, Pixels[y * Width + x]);
        canvas.Add(front);
        return canvas;
    }

    private void Add((LayerFrame Frame, uint[] Palette) layer)
    {
        var (frame, palette) = layer;
        for (int y = 0; y < frame.Height; y++)
            for (int x = 0; x < frame.Width; x++) Put(frame.X + x, frame.Y + y, palette[frame.Colors[y * frame.Width + x]]);
    }

    private void Put(int x, int y, uint color)
    {
        if (color == 0) return;
        ref uint below = ref Pixels[(y - Y) * Width + x - X];
        below = Over(color, below);
    }

    /// <summary>Whitens the picture, from 0 (no change) to 1 (white).</summary>
    public void Flash(double part)
    {
        for (int i = 0; i < Pixels.Length; i++)
        {
            uint color = Pixels[i], alpha = color >> 24, result = alpha << 24;
            for (int s = 0; s < 24; s += 8) result |= (uint)((color >> s & 255) * (1 - part) + alpha * part) << s;
            Pixels[i] = result;
        }
    }

    /// <summary>Slices slide sideways, with colored ghosts behind and a few lost blocks.</summary>
    public void Glitch(double force, int seed)
    {
        const double unit = 125; // pixels
        var random = new Random(seed);
        bool strong = force > 1.5 || random.NextDouble() < 0.45;
        if (strong)
            for (int slice = 1 + (int)(random.NextDouble() * 2 * force); slice > 0; slice--)
            {
                int height = Math.Max(2, (int)((0.02 + random.NextDouble() * 0.06) * unit)), from = random.Next(Math.Max(1, Height - height));
                int shift = (int)Math.Round((random.Next(2) * 2 - 1) * (0.02 + random.NextDouble() * 0.035) * force * unit);
                for (int y = from; y < Math.Min(Height, from + height); y++) Slide(y, shift);
            }
        int ghost = Math.Max(1, (int)Math.Round((0.010 + 0.007 * force * (strong ? 1.6 : 0.5)) * unit));
        var body = Pixels;
        Pixels = new uint[body.Length];
        for (int y = 0; y < Height; y++)
            for (int x = 0; x < Width; x++)
            {
                uint color = body[y * Width + x];
                if (color >> 24 != 255)
                {
                    if (x + ghost < Width) color = Over(color, Fade(Magenta, (body[y * Width + x + ghost] >> 24) * 0.62));
                    if (x >= ghost) color = Over(color, Fade(Acid, (body[y * Width + x - ghost] >> 24) * 0.62));
                }
                Pixels[y * Width + x] = color;
            }
        if (!strong) return;
        for (int block = (int)(2 + 3 * force); block > 0; block--)
        {
            int y = random.Next(Height), x = Array.FindIndex(body, y * Width, Width, color => color >> 24 > 80) - y * Width;
            if (x < 0) continue;
            if (random.Next(2) == 0) x = Array.FindLastIndex(body, (y + 1) * Width - 1, Width, color => color >> 24 > 80) - y * Width;
            int width = random.Next(2, 9), height = random.Next(1, 4);
            uint fill = random.Next(3) switch { 0 => Magenta, 1 => Acid, _ => Ink };
            x = Math.Clamp(x + random.Next(-8, 6), 0, Width - width);
            for (int j = y; j < Math.Min(Height, y + height); j++) Pixels.AsSpan(j * Width + x, width).Fill(fill);
        }
    }

    private void Slide(int y, int shift)
    {
        var row = Pixels.AsSpan(y * Width, Width);
        uint[] copy = row.ToArray();
        for (int x = 0; x < Width; x++) row[x] = x - shift is var from && from >= 0 && from < Width ? copy[from] : 0;
    }

    private static uint Fade(uint color, double alpha)
    {
        uint result = (uint)alpha << 24;
        for (int s = 0; s < 24; s += 8) result |= (uint)((color >> s & 255) * alpha / 255) << s;
        return result;
    }

    /// <summary>Two premultiplied colors, the first one in front.</summary>
    private static uint Over(uint front, uint back)
    {
        uint rest = 255 - (front >> 24);
        if (rest == 0 || back == 0) return front;
        uint low = (back & 0xFF00FF) * rest + 0x800080, high = (back >> 8 & 0xFF00FF) * rest + 0x800080;
        low = low + (low >> 8 & 0xFF00FF) >> 8 & 0xFF00FF;
        high = high + (high >> 8 & 0xFF00FF) & 0xFF00FF00;
        return front + (low | high);
    }
}
