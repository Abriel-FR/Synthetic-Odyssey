using System.IO;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using SyntheticOdyssey.Core;
using static SyntheticOdyssey.App.EffectShapes;

namespace SyntheticOdyssey.App;

/// <summary>Where the soles of the pet are in each picture of some moves, from its ground point, at 100 %.</summary>
internal static class Soles
{
    public readonly record struct Sole(Point Heel, Point Toe)
    {
        public Point Middle => Heel + (Toe - Heel) / 2;
        public Sole Moved(Vector way) => new(Heel + way, Toe + way);
    }

    // The moves of the file, in order: the pictures to the right, then the ones to the left.
    private static readonly (string Move, int Frames)[] Moves = [("ignite", 6), ("glide", 16), ("flip", 16), ("hang", 24), ("hangwalk", 24), ("hangturn", 14)];
    private static readonly Dictionary<string, Sole[][]> All = Load();

    /// <returns>The left foot, then the right one. Null for a move without it.</returns>
    public static Sole[]? Of(PetAnimator.Picture picture) => All.TryGetValue(picture.Clip, out var frames) ? frames[Math.Min(picture.Frame, frames.Length - 1)] : null;

    private static Dictionary<string, Sole[][]> Load()
    {
        using var stream = typeof(Soles).Assembly.GetManifestResourceStream("Soles.points")!;
        var bytes = new byte[stream.Length];
        stream.ReadExactly(bytes);
        var numbers = MemoryMarshal.Cast<byte, short>(bytes);
        var all = new Dictionary<string, Sole[][]>();
        int at = 0;
        foreach (var (move, count) in Moves)
            foreach (string side in new[] { "R", "L" })
            {
                var frames = new Sole[count][];
                for (int i = 0; i < count; i++, at += 8) frames[i] = [Read(numbers[at..]), Read(numbers[(at + 4)..])];
                all[move + side] = frames;
            }
        return all;

        static Sole Read(ReadOnlySpan<short> from) => new(new Point(from[0] / 10.0, from[1] / 10.0), new Point(from[2] / 10.0, from[3] / 10.0));
    }
}

/// <summary>The larger drawings of the abilities: the dash, the hook, the jets and the magnetic soles.</summary>
internal static class MoveShapes
{
    private const int HookFrames = 9, HookSpin = 6;
    private static BitmapSource[]? _hook;

    /// <summary>A light without an edge.</summary>
    public static void Glow(DrawingContext dc, Point at, double wide, double high, Color color, double strength)
    {
        if (strength <= 0.02) return;
        Color Shade(double part) => Color.FromArgb((byte)(255 * Math.Min(1, strength) * part), color.R, color.G, color.B);
        dc.DrawEllipse(new RadialGradientBrush([new(Shade(1), 0), new(Shade(0.45), 0.4), new(Shade(0), 1)]), null, at, wide, high);
    }

    /// <summary>A band along a line, whose end fades away.</summary>
    /// <param name="width">From 0 at the start of the line to 1 at its end.</param>
    private static void Band(DrawingContext dc, Point[] line, Func<double, double> width, Color color, double strength, double solid)
    {
        var points = new Point[line.Length * 2];
        for (int i = 0; i < line.Length; i++)
        {
            var way = line[Math.Min(i + 1, line.Length - 1)] - line[Math.Max(i - 1, 0)];
            var across = new Vector(-way.Y, way.X) / Math.Max(0.01, way.Length) * width(i / (line.Length - 1.0)) / 2;
            points[i] = line[i] + across;
            points[^(i + 1)] = line[i] - across;
        }
        Color Shade(double part) => Color.FromArgb((byte)(255 * strength * part), color.R, color.G, color.B);
        var shape = new StreamGeometry();
        using (var path = shape.Open())
        {
            path.BeginFigure(points[0], isFilled: true, isClosed: true);
            path.PolyLineTo(points[1..], false, false);
        }
        dc.DrawGeometry(new LinearGradientBrush([new(Shade(1), 0), new(Shade(1), solid), new(Shade(0), 1)], line[0], line[^1]) { MappingMode = BrushMappingMode.Absolute }, null, shape);
    }

    // ---- Dash

    /// <summary>The air that turns around the way of the dash: half of each turn is in front of the pet, and the other half behind it.</summary>
    /// <param name="reach">How far it went.</param>
    public static void DrawWake(DrawingContext dc, Random random, double from, int side, double reach, double part, bool front, Color[] colors)
    {
        const double turn = 215, middle = -56;
        double left = 1 - part;
        if (!front) Glow(dc, new Point(from + side * reach * (0.5 + part * 0.3), -2), reach * 0.55, 9, colors[1], 0.55 * left);

        for (int i = 0; i < (front ? 3 : 8); i++)
        {
            // Far streaks are thin and slow, near ones are wide and pass fast.
            double high = front ? -18 - 104 * random.NextDouble() : -8 - 124 * random.NextDouble(), start = random.NextDouble() * 0.55, length = (front ? 0.5 : 0.34) * (0.6 + random.NextDouble() * 0.4);
            double head = Math.Min(1, start + length + part * (front ? 0.5 : 0.2)), tail = Math.Min(head, start + part * (front ? 1.1 : 0.6));
            if (head - tail < 0.04) continue;
            Point[] line = [new(from + side * reach * head, high), new(from + side * reach * (head + tail) / 2, high), new(from + side * reach * tail, high)];
            Band(dc, line, along => (front ? 5 : 2.6) * (1 - along * 0.7) * left, colors[front ? 1 : 2], front ? 0.4 : 0.75, 0.15);
            if (front) Band(dc, line, along => 1.5 * (1 - along * 0.7) * left, colors[3], 0.8, 0.15);
        }

        for (int strand = 0; strand < 2; strand++)
            for (int half = strand; ; half++)
            {
                double begin = (half - strand * 0.5) * turn / 2;
                if (begin > reach) break;
                bool near = (half + strand) % 2 == 0;
                if (near != front) continue;
                // The oldest turns open and fade first.
                double place = Math.Min(1, (begin + turn / 4) / reach), age = Math.Clamp(part * 1.7 - place * 0.6, 0, 1), strength = (1 - age) * (near ? 0.9 : 0.5), radius = (half % 3 == 1 ? 34 : 45) + 20 * age, lift = half % 3 * 5 - 5;
                if (strength < 0.05) continue;
                const int steps = 16;
                var line = new List<Point>();
                for (int i = 0; i <= steps; i++)
                {
                    double along = i / (double)steps, angle = Math.PI * along, x = begin + turn / 2 * along - Math.Sin(angle) * 34;
                    if (x < 0 || x > reach) continue;
                    line.Add(new Point(from + side * x, middle + lift + radius * Math.Cos(angle) * (strand == half % 2 ? 1 : -1)));
                }
                if (line.Count < 8) continue;
                Point[] way = [.. line];
                foreach (var (color, wide, part2) in new[] { (colors[1], 2.6, 0.22), (colors[0], 1.3, 0.8), (colors[1], 1.0, 1.0), (colors[3], 0.42, 1.0) })
                    Band(dc, way, along => (near ? 11 : 4.5) * wide * Math.Pow(Math.Sin(Math.PI * along), 1.4) * (1 - age * 0.6), color, strength * part2, 0.999);
            }

        // Small pieces of light that stay in the air, larger when they are near.
        for (int i = 0; i < 9; i++)
        {
            double place = random.NextDouble(), high = -10 - 110 * random.NextDouble(), size = (front ? 3.4 : 1.8) * (0.6 + random.NextDouble() * 0.6) * left;
            var at = new Point(from + side * (reach * place + 46 * Out(part) * random.NextDouble()), high - 14 * part);
            if (front) Glow(dc, at, size * 2.6, size * 2.6, colors[1], 0.6 * left);
            Lens(dc, at - new Vector(side * size * 2.2, 0), at + new Vector(side * size * 2.2, 0), size, colors[front ? 3 : 2]);
        }
    }

    /// <summary>The air opens where it leaves: three rings one after the other, as in a tunnel. The near half of each one is thicker.</summary>
    public static void DrawGate(DrawingContext dc, int side, double part, bool front, Color[] colors)
    {
        var middle = new Point(0, -66);
        if (!front) Glow(dc, middle, 30, 76 * (0.6 + 0.4 * Out(part)), colors[1], 0.5 * (1 - part));
        for (int i = 0; i < 3; i++)
        {
            double own = (part - i * 0.12) / (1 - i * 0.12);
            if (own is <= 0 or >= 1) continue;
            double radius = (66 - 15 * i) * (0.35 + 0.65 * Out(own)), x = side * 26 * i;
            Arc(x, radius, (front ? 9 : 4) * (1 - own), 1 - own);
        }

        void Arc(double x, double radius, double width, double strength)
        {
            var line = new Point[21];
            for (int i = 0; i < line.Length; i++)
            {
                double angle = Math.PI * i / (line.Length - 1);
                line[i] = new Point(x + (front ? -side : side) * radius * 0.36 * Math.Sin(angle), middle.Y - radius * Math.Cos(angle));
            }
            foreach (var (color, wide) in Layers(colors, width)) Band(dc, line, along => wide * (0.35 + 0.65 * Math.Sin(Math.PI * along)), color, color.A / 255.0 * Math.Min(1, strength * 1.6), 0.999);
        }
    }

    /// <summary>The air pushed in front of the pet while it dashes, as a shell.</summary>
    public static void DrawBow(DrawingContext dc, int side, double strength, int step, Color[] colors)
    {
        for (int i = 0; i < 2; i++)
        {
            double far = 58 - i * 15 + step % 2 * 2, high = 54 - i * 13;
            var line = new Point[17];
            for (int j = 0; j < line.Length; j++)
            {
                double angle = Math.PI * j / (line.Length - 1);
                line[j] = new Point(side * (far * Math.Sin(angle) - 14 * (1 - Math.Sin(angle))), -50 - high * Math.Cos(angle));
            }
            foreach (var (color, wide, part) in new[] { (colors[1], 20.0, 0.16), (colors[1], 8.0, 0.35), (colors[2], 3.2, 0.8), (colors[3], 1.3, 1.0) })
                Band(dc, line, along => wide * Math.Pow(Math.Sin(Math.PI * along), 1.5), color, part * strength * (i == 0 ? 1 : 0.5), 0.999);
        }
    }

    // ---- Grappling hook

    /// <param name="hand">From the corner that it reaches.</param>
    /// <param name="part">How far the hook is on its way. At 1 it holds.</param>
    /// <param name="held">Seconds since it holds.</param>
    public static void DrawCable(DrawingContext dc, Point hand, double part, double held, int step, Color[] colors)
    {
        var way = new Point(0, 0) - hand;
        double length = way.Length, slack = 9 * (1 - part);
        way /= Math.Max(1, length);
        var across = new Vector(-way.Y, way.X);
        var end = hand + way * length * Out(part);
        var tail = end - way * Math.Min(50, (end - hand).Length);

        const int steps = 24;
        var line = new StreamGeometry();
        using (var path = line.Open())
        {
            path.BeginFigure(hand, false, false);
            for (int i = 1; i <= steps; i++)
            {
                double along = i / (double)steps;
                path.LineTo(hand + (tail - hand) * along + across * slack * Math.Sin(along * 15 + step) * Math.Sin(Math.PI * along), true, true);
            }
        }
        dc.DrawGeometry(null, OverlayCanvas.Line(Faint(colors[1]), 7), line);
        dc.DrawGeometry(null, OverlayCanvas.Line(Color.FromRgb(12, 17, 25), 4), line);
        dc.DrawGeometry(null, OverlayCanvas.Line(Color.FromRgb(104, 120, 142), 2.2), line);
        dc.DrawGeometry(null, new Pen(new SolidColorBrush(colors[1]), 1.5) { DashStyle = new DashStyle([5, 3], -step * 0.9) }, line);
        if (part >= 1)
            for (int i = 0; i < 2; i++)
            {
                // Two lights run down the tight cable.
                double place = (step * 0.06 + i * 0.5) % 1;
                var at = tail + (hand - tail) * place;
                Glow(dc, at, 9, 9, colors[1], 0.9);
                Lens(dc, at - way * 9, at + way * 9, 3, colors[3]);
            }

        // Its head turns on itself as it flies, then opens its claws.
        var pictures = _hook ??= LoadHook();
        int frame = part < 1 ? step % HookSpin : Math.Min(HookFrames - 1, HookSpin + (int)(held * 24));
        const double wide = 56, high = 62.5;
        Glow(dc, end - way * 26, 30, 30, colors[1], 0.5);
        dc.PushTransform(new MatrixTransform(-across.X, -across.Y, -way.X, -way.Y, end.X, end.Y));
        dc.DrawImage(pictures[frame], new Rect(-wide / 2, -8, wide, high));
        Lens(dc, new Point(-5.5, 35), new Point(5.5, 35), 3.4, colors[1]);
        Lens(dc, new Point(-4, 35), new Point(4, 35), 1.5, colors[3]);
        dc.Pop();
    }

    private static BitmapSource[] LoadHook()
    {
        using var stream = typeof(MoveShapes).Assembly.GetManifestResourceStream("Hook.png")!;
        var all = BitmapFrame.Create(stream, BitmapCreateOptions.PreservePixelFormat, BitmapCacheOption.OnLoad);
        int width = all.PixelWidth / HookFrames;
        return [.. Enumerable.Range(0, HookFrames).Select(i => { var one = new CroppedBitmap(all, new Int32Rect(i * width, 0, width, all.PixelHeight)); one.Freeze(); return one; })];
    }

    // ---- Thrusters

    /// <summary>A jet under each sole. What left the sole keeps its own way: the flame bends when the foot moves.</summary>
    /// <param name="past">Where the soles were, the last one first, with how long ago.</param>
    public static void DrawJets(DrawingContext dc, IReadOnlyList<(double Ago, Soles.Sole[] Soles)> past, double since, double fuel, int step, Color[] colors)
    {
        for (int foot = 0; foot < 2; foot++)
        {
            var random = new Random(step * 2 + foot);
            var sole = past[0].Soles[foot];
            if (fuel < 0.3 && random.NextDouble() < 0.55 - fuel)
            {
                Dust(dc, random, sole.Middle + new Vector(0, 8), 0.35 + random.NextDouble() * 0.3, 3, 0, 9);
                continue;
            }
            double power = (since < 0.25 ? 1.4 - since : 1) * (fuel < 0.3 ? 0.6 + fuel : 1) * (0.92 + random.NextDouble() * 0.16);
            const int steps = 9;
            var line = new Point[steps];
            for (int i = 0; i < steps; i++)
            {
                double ago = i * 0.018;
                var then = At(ago, foot);
                var push = Push(then);
                double sway = Math.Sin(step * 1.9 + foot * 2 - i * 0.9) * 0.28 * i;
                line[i] = then.Middle + push * (i * 7.4 * power) + new Vector(-push.Y, push.X) * sway;
            }
            var across = sole.Toe - sole.Heel;
            across /= Math.Max(1, across.Length);
            Glow(dc, sole.Middle + (line[3] - line[0]) * 0.5, 15 * power, 20 * power, colors[1], 0.55);
            foreach (var (color, wide, long_, strength) in new[] { (colors[1], 15.0, 9, 0.28), (colors[0], 11.0, 9, 0.55), (colors[1], 8.6, 8, 0.95), (colors[2], 5.8, 6, 1.0), (colors[3], 3.4, 5, 1.0) })
                // Narrow at the nozzle, full just under it, then a point.
                Band(dc, line[..long_], along => wide * (along < 0.25 ? 0.7 + 1.2 * along : Math.Pow((1 - along) / 0.75, 0.8)), color, strength, 0.35);
            // The nozzle: a bar of light along the sole.
            Lens(dc, sole.Middle - across * 7, sole.Middle + across * 7, 4, colors[1]);
            Lens(dc, sole.Middle - across * 5, sole.Middle + across * 5, 2, colors[3]);

            for (int j = 0; j < 4; j++)
            {
                double turn = step * 0.09 + j / 4.0 + foot * 0.17, age = turn % 1;
                var ember = new Random(j + foot * 7 + (int)turn * 31);
                var then = At(age * 0.25, foot);
                var place = then.Middle + Push(then) * (10 + 50 * age) + new Vector((ember.NextDouble() - 0.5) * 22 * age, 0);
                Glow(dc, place, 4 * (1 - age), 4 * (1 - age), colors[1], 0.8);
                dc.DrawEllipse(new SolidColorBrush(colors[3]), null, place, 1.1 * (1 - age), 1.1 * (1 - age));
            }
        }

        // Away from the sole, and always a little to the ground.
        static Vector Push(Soles.Sole sole)
        {
            var along = sole.Toe - sole.Heel;
            var away = along.X > 0 ? new Vector(-along.Y, along.X) : new Vector(along.Y, -along.X);
            away = away / Math.Max(1, away.Length) * 0.25 + new Vector(0, 0.85);
            return away / away.Length;
        }

        Soles.Sole At(double ago, int foot)
        {
            for (int i = 1; i < past.Count; i++)
            {
                if (past[i].Ago < ago) continue;
                double part = (ago - past[i - 1].Ago) / Math.Max(0.001, past[i].Ago - past[i - 1].Ago);
                Soles.Sole a = past[i - 1].Soles[foot], b = past[i].Soles[foot];
                return new(a.Heel + (b.Heel - a.Heel) * part, a.Toe + (b.Toe - a.Toe) * part);
            }
            return past[^1].Soles[foot];
        }
    }

    // ---- Magnetic boots

    /// <summary>Soles that light up. A small arc jumps to the window just before they touch it, then a halo stays while they hold.</summary>
    /// <param name="gaps">How far each sole is from the window.</param>
    /// <param name="nearing">The sole comes closer.</param>
    /// <param name="power">From 0, off, to 1.</param>
    public static void DrawMagnets(DrawingContext dc, Soles.Sole[] soles, double ceiling, double[] gaps, bool[] nearing, double power, double time, int step, Color[] colors)
    {
        for (int foot = 0; foot < 2; foot++)
        {
            var sole = soles[foot].Moved(new Vector(0, 1.8 * power)); // in the thickness of the sole
            var middle = sole.Middle;
            var along = sole.Toe - sole.Heel;
            double gap = gaps[foot], hold = Math.Clamp(1 - (gap - 0.8) / 3, 0, 1) * power, light = power * (0.5 + 0.5 * hold);

            if (hold > 0)
            {
                // The field: a halo on the window that breathes slowly.
                double breath = 0.85 + 0.15 * Math.Sin(time * 3.2 + foot);
                var at = new Point(middle.X, ceiling + 1.5);
                Glow(dc, at, 27 * breath, 10 * breath, colors[1], 0.75 * hold);
                Glow(dc, at, 15, 4.5, colors[2], 0.8 * hold);
                Lens(dc, at + new Vector(-17, -1), at + new Vector(17, -1), 2, colors[2]);
            }

            Glow(dc, middle, 15, 7, colors[1], 0.7 * light);
            dc.PushOpacity(light);
            dc.DrawLine(OverlayCanvas.Line(Color.FromArgb(120, colors[1].R, colors[1].G, colors[1].B), 5.5), sole.Heel, sole.Toe);
            dc.DrawLine(OverlayCanvas.Line(colors[1], 3.2), sole.Heel, sole.Toe);
            dc.DrawLine(OverlayCanvas.Line(colors[3], 1.4), sole.Heel + along * 0.08, sole.Toe - along * 0.08);
            dc.Pop();

            if (!nearing[foot] || gap is < 1.2 or > 15 || power < 0.5) continue;
            var random = new Random(step * 2 + foot);
            for (int i = 0; i < 2; i++)
            {
                var from = sole.Heel + along * (i == 0 ? 0.15 + random.NextDouble() * 0.2 : 0.65 + random.NextDouble() * 0.2);
                Discharge(dc, random, from, new Point(from.X + random.NextDouble() * 6 - 3, ceiling), colors);
            }
        }
    }

    /// <summary>A thin arc between two close metals, with a light where it touches each one.</summary>
    private static void Discharge(DrawingContext dc, Random random, Point from, Point to, Color[] colors)
    {
        // Each half is broken again in the middle.
        List<Point> line = [from, to];
        double swing = Math.Min(4, (to - from).Length * 0.28);
        for (int pass = 0; pass < 3; pass++, swing *= 0.55)
            for (int i = line.Count - 1; i > 0; i--) line.Insert(i, line[i - 1] + (line[i] - line[i - 1]) / 2 + new Vector((random.NextDouble() * 2 - 1) * swing, 0));
        var shape = new StreamGeometry();
        using (var path = shape.Open())
        {
            path.BeginFigure(line[0], false, false);
            path.PolyLineTo(line[1..], true, true);
        }
        Glow(dc, from + (to - from) / 2, 8, (to - from).Length / 2 + 5, colors[1], 0.5);
        dc.DrawGeometry(null, OverlayCanvas.Line(Color.FromArgb(130, colors[1].R, colors[1].G, colors[1].B), 3), shape);
        dc.DrawGeometry(null, OverlayCanvas.Line(colors[3], 1.1), shape);
        Glow(dc, from, 4.5, 4.5, colors[2], 1);
        Glow(dc, to, 6, 3.5, colors[2], 1);
    }
}
