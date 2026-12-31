using System.Runtime.InteropServices;
using static SyntheticOdyssey.App.NativeMethods;

namespace SyntheticOdyssey.App;

/// <summary>
/// What a sprite window shows. The same scene is not drawn twice.
/// </summary>
/// <param name="Facing">1 for right, -1 to mirror the picture.</param>
/// <param name="Bar">Part of the health bar that is full, or below 0 for no bar.</param>
/// <param name="BarY">Top of the bar, from the ground, at 100 %.</param>
/// <param name="Under">Another picture over the character, but under <paramref name="Overlay"/>.</param>
/// <param name="Lean">How much the picture goes to the right for each pixel above the ground: the feet stay in place.</param>
/// <param name="Stretch">Makes the picture wider, from the ground point.</param>
/// <param name="Slope">How much the picture goes down for each pixel away from the ground point, on the side it faces.</param>
/// <param name="Opacity">1 for the picture as it is, 0 for nothing.</param>
/// <param name="BarWidth">Width of the health bar at 100 %.</param>
/// <param name="Fringe">Adds the green and magenta edges of the glitches behind the picture.</param>
/// <param name="ClickRadius">Size of the invisible disc that also takes the clicks, centered at half the bar height.</param>
internal readonly record struct Scene(Clip Clip, int Frame, int Facing, double Bar = -1, int BarY = 0, int ClickRadius = 0, SpriteOverlay? Overlay = null,
    double Stretch = 1, double Slope = 0, double Opacity = 1, SpriteOverlay? Under = null, double Lean = 0, int BarWidth = 48, bool Fringe = false);

/// <summary>
/// A small picture drawn over the character, already at the size of the screen. X and Y are from its ground point.
/// Not a record: the next picture can use the same memory, and is still another picture.
/// </summary>
internal sealed class SpriteOverlay(uint[] pixels, int width, int height, int x, int y)
{
    public uint[] Pixels => pixels;
    public int Width => width;
    public int Height => height;
    public int X => x;
    public int Y => y;
}

/// <summary>
/// A transparent window that is exactly as large as the picture it shows. Windows gets the picture and its place together,
/// and nothing is drawn while neither changes. This costs much less than a transparent WPF window.
/// It never takes the keyboard, and clicks on its fully transparent pixels go to whatever is behind.
/// </summary>
internal abstract unsafe class SpriteWindow : IDisposable
{
    private const string ClassName = "SyntheticOdysseySprite";
    private const int BarHeight = 6;
    private const uint BarTrack = 0xC00A0E14, ClickPixel = 0x01000000;

    private static readonly Dictionary<nint, SpriteWindow> Windows = [];
    private static readonly WindowProc Proc = OnWindowMessage; // kept here so that it is never collected

    private readonly uint _barColor;
    private nint _dc, _bitmap;
    private uint* _bits;
    private int _capacityX, _capacityY, _left, _top;
    private (int X, int Y) _at;
    private Scene _shown;
    private double _scale;
    private bool _visible;

    static SpriteWindow()
    {
        const int arrow = 32512;
        var info = new WindowClass { Proc = Marshal.GetFunctionPointerForDelegate(Proc), Instance = GetModuleHandleW(null), Cursor = LoadCursorW(0, arrow), ClassName = ClassName };
        RegisterClassW(ref info);
    }

    protected SpriteWindow(SpriteSheet? sheet, uint barColor, nint owner, bool takesClicks = true)
    {
        const uint popup = 0x80000000;
        Sheet = sheet;
        _barColor = barColor;
        Handle = CreateWindowExW(WsExLayered | WsExTopmost | WsExToolWindow | WsExNoActivate | (takesClicks ? 0 : WsExTransparent), ClassName, "Synthetic Odyssey", popup, 0, 0, 0, 0, owner, 0, GetModuleHandleW(null), 0);
        if (Handle == 0) throw new System.ComponentModel.Win32Exception();
        Windows[Handle] = this;
        _dc = CreateCompatibleDC(0);
    }

    public nint Handle { get; private set; }

    /// <summary>Where the pictures come from. Needed before showing anything.</summary>
    protected SpriteSheet? Sheet { get; set; }

    public void Hide()
    {
        _visible = false;
        ShowWindow(Handle, 0);
    }

    public virtual void Dispose()
    {
        if (Handle == 0) return;
        DestroyWindow(Handle);
        Windows.Remove(Handle);
        DeleteDC(_dc);
        DeleteObject(_bitmap);
        Handle = _dc = _bitmap = 0;
    }

    /// <param name="x">Ground point of the character, in screen pixels.</param>
    protected void Show(in Scene scene, double x, double y, double scale)
    {
        bool same = _visible && scene == _shown && scale == _scale;
        if (!same)
        {
            _shown = scene;
            _scale = scale;
        }
        int groundX = (int)Math.Round(x), groundY = (int)Math.Round(y);
        if (same)
        {
            var moved = (groundX + _left, groundY + _top);
            if (moved == _at) return;
            _at = moved;
            SetWindowPos(Handle, 0, _at.X, _at.Y, 0, 0, SwpNoSize | SwpNoZOrder | SwpNoActivate);
            return;
        }

        var frame = scene.Clip.Frames[scene.Frame];
        int start = (int)Math.Round(frame.X * scene.Stretch), wide = Math.Max(1, (int)Math.Round(frame.Width * scene.Stretch));
        var sprite = Place(scene.Facing > 0 ? start : -start - wide, frame.Y, wide, frame.Height, scale);
        var bar = Place(-scene.BarWidth / 2, scene.BarY, scene.BarWidth, BarHeight, scale);
        var disc = Place(-scene.ClickRadius, scene.BarY / 2 - scene.ClickRadius, scene.ClickRadius * 2, scene.ClickRadius * 2, scale);
        var box = sprite;
        if (scene.Slope != 0)
        {
            box.Top += (int)Math.Floor(Math.Min(0, scene.Slope * start * scale));
            box.Bottom += (int)Math.Ceiling(Math.Max(0, scene.Slope * (start + wide) * scale));
        }
        if (scene.Lean != 0)
        {
            int head = Shift(scene.Lean, box.Top), feet = Shift(scene.Lean, box.Bottom);
            box.Left += Math.Min(0, Math.Min(head, feet));
            box.Right += Math.Max(0, Math.Max(head, feet));
        }
        if (scene.Fringe)
        {
            box.Left -= FringeWidth;
            box.Right += FringeWidth;
        }
        if (scene.Bar >= 0) box = Union(box, bar);
        if (scene.ClickRadius > 0) box = Union(box, disc);
        foreach (var over in (SpriteOverlay?[])[scene.Under, scene.Overlay])
            if (over is not null) box = Union(box, new Rect { Left = over.X, Top = over.Y, Right = over.X + over.Width, Bottom = over.Y + over.Height });

        int width = box.Right - box.Left, height = box.Bottom - box.Top;
        Reserve(width, height);
        for (int row = 0; row < height; row++) new Span<uint>(_bits + row * _capacityX, width).Clear();
        if (scene.ClickRadius > 0) DrawDisc(disc, box);
        if (scene.Fringe) DrawFringe(frame, sprite, box);
        DrawSprite(frame, sprite, box);
        if (scene.Bar >= 0) DrawBar(bar, box, scene.Bar);
        if (scene.Under is { } under) DrawOverlay(under, box);
        if (scene.Overlay is { } top) DrawOverlay(top, box);

        (_left, _top) = (box.Left, box.Top);
        _at = (groundX + _left, groundY + _top);
        var place = new Point { X = _at.X, Y = _at.Y };
        var size = new Point { X = width, Y = height };
        var from = default(Point);
        const uint alphaFormat = 0x01000000, useAlpha = 2; // the alpha of each pixel, times the opacity
        uint blend = alphaFormat | (uint)Math.Round(scene.Opacity * 255) << 16;
        UpdateLayeredWindow(Handle, 0, ref place, ref size, _dc, ref from, 0, ref blend, useAlpha);
        if (_visible) return;
        _visible = true;
        ShowWindow(Handle, 4); // without taking the keyboard
    }

    /// <summary>Where the mouse is in a mouse message, from the ground point and at 100 %.</summary>
    protected (double X, double Y) FromGround(nint place) => (((short)(place & 0xFFFF) + _left) / _scale, ((short)(place >> 16 & 0xFFFF) + _top) / _scale);

    /// <returns>True when the message was handled.</returns>
    protected virtual bool OnMessage(uint message, nint wParam, nint lParam) => false;

    private static nint OnWindowMessage(nint hwnd, uint message, nint wParam, nint lParam)
    {
        const uint mouseActivate = 0x21;
        const int noActivate = 3;
        if (message == mouseActivate) return noActivate;
        if (Windows.TryGetValue(hwnd, out var window) && window.OnMessage(message, wParam, lParam)) return 0;
        return DefWindowProcW(hwnd, message, wParam, lParam);
    }

    private static Rect Place(int x, int y, int width, int height, double scale) => new()
    {
        Left = (int)Math.Round(x * scale), Top = (int)Math.Round(y * scale),
        Right = (int)Math.Round((x + width) * scale), Bottom = (int)Math.Round((y + height) * scale),
    };

    private static Rect Union(Rect a, Rect b) => new()
    {
        Left = Math.Min(a.Left, b.Left), Top = Math.Min(a.Top, b.Top), Right = Math.Max(a.Right, b.Right), Bottom = Math.Max(a.Bottom, b.Bottom),
    };

    /// <summary>Keeps the same memory from one picture to the next, and only grows it.</summary>
    private void Reserve(int width, int height)
    {
        if (width <= _capacityX && height <= _capacityY) return;
        _capacityX = Math.Max(_capacityX, (width + 31) & ~31);
        _capacityY = Math.Max(_capacityY, (height + 31) & ~31);
        var header = new BitmapHeader { Size = sizeof(BitmapHeader), Width = _capacityX, Height = -_capacityY, Planes = 1, BitCount = 32 };
        nint bitmap = CreateDIBSection(0, ref header, 0, out nint bits, 0, 0);
        if (bitmap == 0) throw new OutOfMemoryException();
        SelectObject(_dc, bitmap);
        DeleteObject(_bitmap);
        _bitmap = bitmap;
        _bits = (uint*)bits;
    }

    private static int Shift(double lean, int y) => (int)Math.Round(-lean * y);

    private uint* At(int x, int y, Rect box) => _bits + (y - box.Top) * _capacityX + (x - box.Left);

    private void DrawSprite(Frame frame, Rect to, Rect box)
    {
        var palette = _shown.Clip.Palette;
        bool mirror = _shown.Facing < 0;
        Sheet!.Read(frame, (pixels, f) =>
        {
            int width = to.Right - to.Left, height = to.Bottom - to.Top;
            double slope = _shown.Slope;
            if (width == f.Width && height == f.Height && slope == 0)
            {
                for (int y = 0; y < height; y++)
                {
                    var row = pixels.Slice(y * width, width);
                    uint* target = At(to.Left + Shift(_shown.Lean, to.Top + y), to.Top + y, box);
                    if (mirror) target += width - 1;
                    int step = mirror ? -1 : 1;
                    foreach (byte color in row)
                    {
                        if (color != 0) *target = palette[color];
                        target += step;
                    }
                }
                return;
            }

            // Another size or a slope: mixes the four nearest pixels.
            double stepX = (double)f.Width / width, stepY = (double)f.Height / height;
            for (int y = slope == 0 ? 0 : box.Top - to.Top; y < (slope == 0 ? height : box.Bottom - to.Top); y++)
            {
                uint* target = At(to.Left + Shift(_shown.Lean, to.Top + y), to.Top + y, box);
                for (int x = 0; x < width; x++)
                {
                    double sourceY = (y + 0.5 - slope * (mirror ? -1 : 1) * (to.Left + x)) * stepY - 0.5;
                    int y0 = (int)Math.Floor(sourceY);
                    uint partY = (uint)((sourceY - y0) * 256);
                    double sourceX = ((mirror ? width - 1 - x : x) + 0.5) * stepX - 0.5;
                    int x0 = (int)Math.Floor(sourceX);
                    uint partX = (uint)((sourceX - x0) * 256);
                    uint above = Mix(Pixel(pixels, f, x0, y0), Pixel(pixels, f, x0 + 1, y0), partX);
                    uint below = Mix(Pixel(pixels, f, x0, y0 + 1), Pixel(pixels, f, x0 + 1, y0 + 1), partX);
                    uint color = Mix(above, below, partY);
                    if (color >> 24 != 0) target[x] = color;
                }
            }
        });

        uint Pixel(ReadOnlySpan<byte> pixels, Frame f, int x, int y) =>
            x < 0 || y < 0 || x >= f.Width || y >= f.Height ? 0 : palette[pixels[y * f.Width + x]];
    }

    private int FringeWidth => Math.Max(1, (int)Math.Round(_scale * 2));

    /// <summary>The solid part of the picture in one color, a little to each side. The picture itself comes over it.</summary>
    private void DrawFringe(Frame frame, Rect to, Rect box)
    {
        const uint green = 0xFF9EFF0D, magenta = 0xFFFF21CC;
        var palette = _shown.Clip.Palette;
        bool mirror = _shown.Facing < 0;
        Sheet!.Read(frame, (pixels, f) =>
        {
            int width = to.Right - to.Left, height = to.Bottom - to.Top;
            for (int y = 0; y < height; y++)
            {
                var row = pixels.Slice(y * f.Height / height * f.Width, f.Width);
                uint* target = At(to.Left, to.Top + y, box);
                foreach (var (color, side) in ((uint, int)[])[(green, FringeWidth), (magenta, -FringeWidth)])
                    for (int x = 0; x < width; x++)
                        if (palette[row[(mirror ? width - 1 - x : x) * f.Width / width]] >> 24 > 150) target[x + side] = color;
            }
        });
    }

    private void DrawBar(Rect bar, Rect box, double part)
    {
        int edge = Math.Max(1, (int)Math.Round(_scale)), full = bar.Left + edge + (int)Math.Round((bar.Right - bar.Left - 2 * edge) * Math.Clamp(part, 0, 1));
        for (int y = bar.Top; y < bar.Bottom; y++)
            for (int x = bar.Left; x < bar.Right; x++)
            {
                bool inside = y >= bar.Top + edge && y < bar.Bottom - edge && x >= bar.Left + edge && x < full;
                *At(x, y, box) = inside ? _barColor : BarTrack;
            }
    }

    private void DrawDisc(Rect disc, Rect box)
    {
        double radius = (disc.Right - disc.Left) / 2.0;
        for (int y = disc.Top; y < disc.Bottom; y++)
        {
            double up = y + 0.5 - disc.Top - radius;
            int half = (int)Math.Sqrt(Math.Max(0, radius * radius - up * up)), middle = (disc.Left + disc.Right) / 2;
            new Span<uint>(At(middle - half, y, box), half * 2).Fill(ClickPixel);
        }
    }

    private void DrawOverlay(SpriteOverlay over, Rect box)
    {
        for (int y = 0; y < over.Height; y++)
        {
            uint* target = At(over.X, over.Y + y, box);
            for (int x = 0; x < over.Width; x++)
            {
                uint color = over.Pixels[y * over.Width + x], alpha = color >> 24;
                if (alpha != 0) target[x] = color + Mix(0, target[x], 256 - alpha - (alpha >> 7));
            }
        }
    }

    /// <summary>Two premultiplied colors, from the first one (0) to the second one (256).</summary>
    private static uint Mix(uint a, uint b, uint part)
    {
        const uint pair = 0xFF00FF;
        uint low = ((a & pair) * (256 - part) + (b & pair) * part) >> 8 & pair;
        uint high = ((a >> 8 & pair) * (256 - part) + (b >> 8 & pair) * part) & ~pair;
        return low | high;
    }
}
