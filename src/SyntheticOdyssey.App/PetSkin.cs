using System.Windows;
using System.Windows.Media;

namespace SyntheticOdyssey.App;

/// <summary>
/// Draws a pose. The feet are at (0, 0), the pet looks right and is 300 units tall.
/// The final art only has to replace this.
/// </summary>
public interface IPetSkin
{
    void Draw(DrawingContext dc, in PetPose pose);
}

/// <summary>Placeholder look: a stocky android made of thick lines and rounded boxes.</summary>
public sealed class SimpleSkin : IPetSkin
{
    private const double Hip = 92, Leg = 36, Foot = 20, Shoulder = 166, Arm = 34, Outline = 10;

    private static readonly Brush Shell = Frozen("#F4F7FB"), Shade = Frozen("#BCC8D6"), Joint = Frozen("#262D3A"),
        Ink = Frozen("#0D1119");
    public static readonly Brush Glow = Frozen("#39D5FF");
    private static readonly Pen InkPen = Line(Ink, 6), EyePen = Line(Glow, 8);
    private static readonly Pen LegInk = Line(Ink, 28 + Outline), LegShell = Line(Shell, 28), LegShade = Line(Shade, 28);
    private static readonly Pen ArmInk = Line(Ink, 22 + Outline), ArmShell = Line(Shell, 22), ArmShade = Line(Shade, 22);

    private static readonly Pen BladeInk = Line(Ink, 24), BladeGlow = Line(Glow, 15), BladeCore = Line(Brushes.White, 5);
    private static readonly Geometry SlashTrail = Shape("M10,-322 A160,160 0 0 1 112,-76 A205,205 0 0 0 10,-322 Z"),
        SlashCore = Shape("M50,-306 A160,160 0 0 1 124,-100 A182,182 0 0 0 50,-306 Z");

    public void Draw(DrawingContext dc, in PetPose pose)
    {
        // The lower foot touches the ground, whatever the legs are doing.
        double reach = Math.Max(LegReach(pose.NearThigh, pose.NearKnee), LegReach(pose.FarThigh, pose.FarKnee));

        dc.PushTransform(new TranslateTransform(pose.Lunge, 0));
        if (pose.Slash > 0)
        {
            dc.PushOpacity(pose.Slash);
            dc.DrawGeometry(Glow, null, SlashTrail);
            dc.DrawGeometry(Brushes.White, null, SlashCore);
            dc.Pop();
        }
        dc.PushTransform(new RotateTransform(pose.Spin, 0, -140));
        dc.PushTransform(new ScaleTransform(2 - pose.Stretch, pose.Stretch));
        dc.PushTransform(new TranslateTransform(0, Hip - reach));

        DrawLeg(dc, 14, pose.FarThigh, pose.FarKnee, LegShade, Shade);
        DrawLeg(dc, -12, pose.NearThigh, pose.NearKnee, LegShell, Shell);

        dc.PushTransform(new RotateTransform(pose.Lean, 0, -Hip));
        dc.PushTransform(new TranslateTransform(0, pose.Bob));
        DrawArm(dc, 26, pose.FarArm, pose.FarElbow, ArmShade);
        dc.DrawRoundedRectangle(Joint, InkPen, new Rect(-30, -Shoulder - 34, 60, 50), 8, 8);
        dc.DrawRoundedRectangle(Shell, InkPen, new Rect(-38, -Shoulder - 12, 76, 84), 24, 24);
        dc.DrawEllipse(Glow, null, new Point(14, -Shoulder + 24), 9, 9);
        DrawHead(dc, pose.Expression, pose.Charge);
        if (pose.Blade > 0) DrawBlade(dc, -26, pose.NearArm, pose.NearElbow, pose.Blade);
        DrawArm(dc, -26, pose.NearArm, pose.NearElbow, ArmShell);
        dc.Pop();
        dc.Pop();

        dc.Pop();
        dc.Pop();
        dc.Pop();
        dc.Pop();
    }

    private static void DrawHead(DrawingContext dc, Expression expression, double charge)
    {
        dc.DrawRoundedRectangle(Shell, InkPen, new Rect(-62, -297, 124, 104), 42, 42);
        dc.DrawRoundedRectangle(Ink, null, new Rect(-24, -270, 82, 54), 18, 18);
        dc.DrawEllipse(Joint, InkPen, new Point(-42, -242), 11, 11);

        if (expression == Expression.Off)
        {
            dc.DrawRoundedRectangle(Joint, null, new Rect(-12, -249, 58, 12), 6, 6);
            dc.DrawRoundedRectangle(Glow, null, new Rect(-12, -249, 12 + 46 * charge, 12), 6, 6);
            return;
        }

        foreach (double x in (ReadOnlySpan<double>)[2, 36])
        {
            const double y = -243;
            switch (expression)
            {
                case Expression.Neutral:
                    dc.DrawRoundedRectangle(Glow, null, new Rect(x - 8, y - 14, 16, 28), 7, 7);
                    break;
                case Expression.Surprised:
                    dc.DrawEllipse(null, EyePen, new Point(x, y), 9, 12);
                    break;
                case Expression.Blink:
                    dc.DrawLine(EyePen, new Point(x - 8, y + 4), new Point(x + 8, y + 4));
                    break;
                case Expression.Angry:
                    // Both eyes slant down to the middle of the face.
                    double inner = x > 10 ? -9 : 9;
                    dc.DrawLine(EyePen, new Point(x - inner, y - 8), new Point(x + inner, y + 2));
                    dc.DrawLine(EyePen, new Point(x - inner, y - 8), new Point(x - inner * 0.6, y + 8));
                    dc.DrawLine(EyePen, new Point(x - inner * 0.6, y + 8), new Point(x + inner, y + 8));
                    break;
                case Expression.Curious:
                    // One eye wide open, the other half closed.
                    double open = x > 10 ? 16 : 7;
                    dc.DrawRoundedRectangle(Glow, null, new Rect(x - 8, y - open, 16, open * 2), 7, 7);
                    break;
                case Expression.Sleepy:
                    dc.DrawLine(EyePen, new Point(x - 9, y + 2), new Point(x, y + 9));
                    dc.DrawLine(EyePen, new Point(x, y + 9), new Point(x + 9, y + 2));
                    break;
                case Expression.Happy:
                    dc.DrawLine(EyePen, new Point(x - 9, y + 5), new Point(x, y - 7));
                    dc.DrawLine(EyePen, new Point(x, y - 7), new Point(x + 9, y + 5));
                    break;
                case Expression.Dazed:
                    dc.DrawLine(EyePen, new Point(x - 8, y - 9), new Point(x + 8, y + 9));
                    dc.DrawLine(EyePen, new Point(x + 8, y - 9), new Point(x - 8, y + 9));
                    break;
            }
        }
    }

    private static void DrawLeg(DrawingContext dc, double x, double thigh, double knee, Pen pen, Brush foot)
    {
        var hip = new Point(x, -Hip);
        var bend = Along(hip, thigh, Leg);
        var ankle = Along(bend, thigh + knee, Leg);
        DrawLimb(dc, hip, bend, ankle, LegInk, pen);
        dc.DrawRoundedRectangle(foot, InkPen, new Rect(ankle.X - 19, ankle.Y - 2, 50, Foot - 1), 9, 9);
    }

    private static void DrawArm(DrawingContext dc, double x, double shoulder, double elbow, Pen pen)
    {
        var from = new Point(x, -Shoulder);
        var bend = Along(from, shoulder, Arm);
        var hand = Along(bend, shoulder + elbow, Arm);
        DrawLimb(dc, from, bend, hand, ArmInk, pen);
        dc.DrawEllipse(Joint, InkPen, hand, 12, 12);
    }

    /// <summary>A blade of light that continues the forearm.</summary>
    private static void DrawBlade(DrawingContext dc, double x, double shoulder, double elbow, double length)
    {
        var hand = Along(Along(new Point(x, -Shoulder), shoulder, Arm), shoulder + elbow, Arm);
        var tip = Along(hand, shoulder + elbow, 14 + 88 * length);
        dc.DrawLine(BladeInk, hand, tip);
        dc.DrawLine(BladeGlow, hand, tip);
        dc.DrawLine(BladeCore, hand, tip);
    }

    private static void DrawLimb(DrawingContext dc, Point a, Point b, Point c, Pen ink, Pen fill)
    {
        dc.DrawLine(ink, a, b);
        dc.DrawLine(ink, b, c);
        dc.DrawLine(fill, a, b);
        dc.DrawLine(fill, b, c);
    }

    private static double LegReach(double thigh, double knee) => Leg * Cos(thigh) + Leg * Cos(thigh + knee) + Foot;

    private static Point Along(Point from, double degrees, double length) =>
        new(from.X - length * Math.Sin(degrees * Math.PI / 180), from.Y + length * Cos(degrees));

    private static double Cos(double degrees) => Math.Cos(degrees * Math.PI / 180);

    private static Geometry Shape(string path)
    {
        var shape = Geometry.Parse(path);
        shape.Freeze();
        return shape;
    }

    private static Brush Frozen(string color)
    {
        var brush = new SolidColorBrush((Color)ColorConverter.ConvertFromString(color));
        brush.Freeze();
        return brush;
    }

    private static Pen Line(Brush brush, double width)
    {
        var pen = new Pen(brush, width) { StartLineCap = PenLineCap.Round, EndLineCap = PenLineCap.Round, LineJoin = PenLineJoin.Round };
        pen.Freeze();
        return pen;
    }
}
