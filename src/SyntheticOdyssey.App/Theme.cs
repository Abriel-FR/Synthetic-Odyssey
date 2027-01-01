using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Shapes;
using Path = System.Windows.Shapes.Path;
using SyntheticOdyssey.Core;

namespace SyntheticOdyssey.App;

/// <summary>Colors, font and small parts shared by the windows of the pet.</summary>
internal static class Theme
{
    public static readonly FontFamily Font = new(new Uri("pack://application:,,,/"), "./Menu/#Saira, Segoe UI");

    public static readonly Brush Dark = Color("#12161D"), Side = Color("#181D26"), Empty = Color("#1F2530"), Line = Color("#2B3442"), Field = Color("#262E3B"),
        Text = Color("#F3F8F7"), Label = Color("#B3BFCF"), Quiet = Color("#9FADC0"), Glow = Color("#39D5FF"), Up = Color("#8ADFB0"), Down = Color("#FF8F86"),
        Key = Color("#2A3341"), KeyOver = Color("#364255"), GlowOver = Color("#7EE4FF"), Ink = Color("#07090D");

    private static readonly Brush[] Rarities = [Color("#AAB4C0"), Color("#4C9BFF"), Color("#B57BFF"), Color("#FFAB3D"), Color("#FF5A6A")];

    public static Brush Of(Rarity rarity) => Rarities[(int)rarity];
    public static string NameOf(Rarity rarity) => rarity == Rarity.VeryRare ? "Very rare" : rarity.ToString();

    public static Brush Color(string color)
    {
        var brush = new SolidColorBrush((Color)ColorConverter.ConvertFromString(color));
        brush.Freeze();
        return brush;
    }

    public static Brush Gradient(string top, string bottom)
    {
        var brush = new LinearGradientBrush((Color)ColorConverter.ConvertFromString(top), (Color)ColorConverter.ConvertFromString(bottom), 90);
        brush.Freeze();
        return brush;
    }

    public static TextBlock Write(string text, Brush? color = null, double size = 15, bool bold = false) => new()
    {
        Text = text, Foreground = color ?? Text, FontSize = size, FontWeight = bold ? FontWeights.SemiBold : FontWeights.Normal, TextWrapping = TextWrapping.Wrap,
    };

    public static T At<T>(this T element, double left = 0, double top = 0, double right = 0, double bottom = 0) where T : FrameworkElement
    {
        element.Margin = new Thickness(left, top, right, bottom);
        return element;
    }

    /// <summary>The outline of a page with cut corners.</summary>
    public static Geometry Corners(Size size, bool topRight = false, bool bottomLeft = false)
    {
        double w = size.Width, h = size.Height, right = topRight ? 18 : 0, left = bottomLeft ? 18 : 0;
        var shape = new StreamGeometry();
        using (var context = shape.Open())
        {
            context.BeginFigure(default, isFilled: true, isClosed: true);
            context.PolyLineTo([new(w - right, 0), new(w, right), new(w, h), new(left, h), new(0, h - left)], isStroked: false, isSmoothJoin: false);
        }
        shape.Freeze();
        return shape;
    }

    /// <summary>One at each end of a line.</summary>
    public static DockPanel Ends(FrameworkElement left, FrameworkElement right)
    {
        DockPanel.SetDock(right, Dock.Right);
        return new DockPanel { Children = { right, left } };
    }

    /// <summary>The slanted marks that count the rarity.</summary>
    public static StackPanel Pips(Rarity rarity)
    {
        var pips = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Left, VerticalAlignment = VerticalAlignment.Top };
        for (int i = 0; i <= (int)rarity; i++)
            pips.Children.Add(new Rectangle { Width = 5, Height = 9, Fill = Of(rarity), RenderTransform = new SkewTransform(-20, 0, 2.5, 4.5) }.At(right: 2));
        return pips;
    }

    public static Path Icon(string path, Brush fill, double size, Brush? stroke = null)
    {
        var shape = Geometry.Parse(path);
        shape.Freeze();
        return new Path { Data = shape, Fill = fill, Stroke = stroke, Stretch = Stretch.Uniform, Width = size, Height = size };
    }

    public static Path ScrapIcon(double size) => Icon("F0 M8,1 L14,4.5 L14,11.5 L8,15 L2,11.5 L2,4.5 Z M8,5.2 A2.8,2.8 0 1 0 8,10.8 A2.8,2.8 0 1 0 8,5.2 Z", Color("#B9C2CC"), size);
    public static Path CoreIcon(double size) => Icon("F0 M8,0 L13,8 L8,16 L3,8 Z M8,3 L10,8 L8,13 Z", Of(Rarity.VeryRare), size);
    public static Image CreditIcon(double size) => Drawing(size, 24, ("M12,1 L21.5,6.5 V17.5 L12,23 L2.5,17.5 V6.5 Z", "#39D5FF", 0), ("M12,4 L19,8 V16 L12,20 L5,16 V8 Z", "#0C2630", 0), ("M8.5,7.5 H16 V10.5 H11.5 V13.5 H16 V16.5 H8.5 Z", "#DFF9FF", 0));

    public static Image BoostIcon(BoostKind kind, double size)
    {
        const string frame = "M22,1 L40,11.5 V32.5 L22,43 L4,32.5 V11.5 Z", dark = "#10141B";
        return kind switch
        {
            BoostKind.Overclock => Drawing(size, 44, (frame, dark, 0), (frame, "#FF6A3C", 2), ("M22,6 L27,12 V25 H17 V12 Z", "#FF6A3C", 0), ("M22,6 V25 H17 V12 Z", "#FFE2D2", 0), ("M12,25 H32 V29 H12 Z", "#FF6A3C", 0), ("M20,29 H24 V37 H20 Z", "#FFE2D2", 0), ("M8.5,20 L11.5,16 L14.5,20 M29.5,20 L32.5,16 L35.5,20", "#FF6A3C", 2.5)),
            BoostKind.Plating => Drawing(size, 44, (frame, dark, 0), (frame, "#FF5C9A", 2), ("M22,36 L9,23 V15 L14,10 H19 L22,13 L25,10 H30 L35,15 V23 Z", "#FF5C9A", 0), ("M22,36 L9,23 V15 L14,10 H19 L22,13 Z", "#FFD9E7", 0), ("M9,20 L22,25 L35,20 M22,13 V36", dark, 2)),
            BoostKind.LuckySignal => Drawing(size, 44, (frame, dark, 0), (frame, "#FFD23F", 2), ("M20.5,22 H23.5 L27,37 H17 Z", "#FFD23F", 0), ("M22,9 L24.5,15 L30.5,17.5 L24.5,20 L22,26 L19.5,20 L13.5,17.5 L19.5,15 Z", "#FFF6D0", 0), ("M12,9 A12,12 0 0 0 12,26 M32,9 A12,12 0 0 1 32,26", "#FFD23F", 2.5)),
            _ => Drawing(size, 44, (frame, dark, 0), (frame, "#39D5FF", 2), ("M9,27 H14 V34 H9 Z M16,22 H21 V34 H16 Z M23,17 H28 V34 H23 Z", "#39D5FF", 0), ("M9,20 L25,9 L24,6 L35,8 L30,18 L28,14 L12,24 Z", "#DFF9FF", 0)),
        };
    }

    public static Image AbilityIcon(Ability ability, double size, string color, string light) => ability switch
    {
        Ability.Dash => Drawing(size, 44, ("M21,7 H29 L40,22 L29,37 H21 L32,22 Z", light, 0), ("M11,12 H17 L24.5,22 L17,32 H11 L18.5,22 Z", color, 0), ("M2,17 H10 M5,22 H13 M2,27 H10", color, 2.5)),
        Ability.Parry => Drawing(size, 44, ("M8,37 L11,40 L17,34 L15,29 L10,28 L4,34 Z", color, 0), ("M14,27 L33,5 L35,10 L18,31 Z", light, 0), ("M10,24 L21,35", color, 3), ("M30,22 A16,16 0 0 1 27,38 M35.5,18 A23,23 0 0 1 33.5,40", color, 2.5), ("M40,4 L41.5,8.5 L44,10 L41.5,11.5 L40,16 L38.5,11.5 L36,10 L38.5,8.5 Z", light, 0)),
        Ability.DoubleJump => Drawing(size, 44, ("M22,3 L34,16 L30,19.5 L22,11 L14,19.5 L10,16 Z", light, 0), ("M22,14 L34,27 L30,30.5 L22,22 L14,30.5 L10,27 Z", color, 0), ("M5,36.5 A17,4.5 0 1 0 39,36.5 A17,4.5 0 1 0 5,36.5 Z", color, 2.5), ("M13,36.5 A9,2 0 1 0 31,36.5 A9,2 0 1 0 13,36.5 Z", light, 1.5)),
        Ability.GrapplingHook => Drawing(size, 44, ("M4,41 C12,37 14,29 23,21", color, 2.8), ("M20,18 L26,24 L30,20 L24,14 Z", color, 0), ("M28,16 L37,7", light, 4), ("M37,7 C30,2 21,4 19,11 M37,7 C42,14 40,23 33,25", light, 3.2), ("M15.5,9 L19,15 L23,10 Z M35,21 L29,25 L34,29 Z", light, 0)),
        Ability.Thrusters => Drawing(size, 44, ("M7,8 H18 V20 L16,24 H9 L7,20 Z M26,8 H37 V20 L35,24 H28 L26,20 Z", light, 0), ("M7,14 H18 M26,14 H37", color, 2), ("M10,26 H15 L12.5,41 Z M29,26 H34 L31.5,41 Z", color, 0), ("M8,4 H17 M27,4 H36", color, 2.5)),
        _ => Drawing(size, 44, ("M3,4 H41", color, 3), ("M12,10 H34 V14 H12 Z", color, 0), ("M14,16 H25 V19 L34,20 C36,20.5 36,16.5 34,16 H25 Z", light, 0), ("M14,16 H25 V33 H14 Z M25,16 H33 C37,16 37,23 32,23 H25 Z", light, 0), ("M14,28 H25", color, 2.5), ("M30,29 V38 M26.5,35 L30,39 L33.5,35", color, 2.5)),
    };

    /// <param name="box">The parts are drawn in a square of this size.</param>
    /// <param name="parts">With a width of 0 the shape is filled, otherwise it is a line.</param>
    private static Image Drawing(double size, double box, params (string Path, string Color, double Width)[] parts)
    {
        var all = new DrawingGroup { Children = { new GeometryDrawing(Brushes.Transparent, null, new RectangleGeometry(new Rect(0, 0, box, box))) } };
        foreach (var (path, color, width) in parts) all.Children.Add(new GeometryDrawing(width == 0 ? Color(color) : null, width == 0 ? null : new Pen(Color(color), width), Geometry.Parse(path)));
        all.Freeze();
        return new Image { Source = new DrawingImage(all), Width = size, Height = size };
    }

    public static Path LockIcon(double size) => Icon("F0 M2,6 H12 V13 H2 Z M3.2,6 V4 A3.8,3.8 0 0 1 10.8,4 V6 H9 V4 A2,2 0 0 0 5,4 V6 Z", Text, size);
}

/// <summary>A flat button whose color changes under the mouse.</summary>
internal sealed class FlatButton : Button
{
    private static readonly ControlTemplate Look = MakeLook();
    private readonly Brush _color, _over;

    public FlatButton(object content, Action click, Brush? color = null, Brush? over = null)
    {
        _color = color ?? Theme.Key;
        _over = over ?? Theme.KeyOver;
        Template = Look;
        Content = content;
        Background = _color;
        Foreground = Theme.Text;
        BorderBrush = null;
        FontWeight = FontWeights.SemiBold;
        FontSize = 15;
        MinHeight = 40;
        Padding = new Thickness(8, 0, 8, 0);
        Cursor = Cursors.Hand;
        FocusVisualStyle = null;
        Click += (_, _) => click();
        IsEnabledChanged += (_, _) =>
        {
            Background = IsEnabled ? _color : Theme.Color("#1D232D");
            Foreground = Theme.Color("#8491A4");
        };
    }

    protected override void OnMouseEnter(MouseEventArgs e)
    {
        base.OnMouseEnter(e);
        Background = _over;
    }

    protected override void OnMouseLeave(MouseEventArgs e)
    {
        base.OnMouseLeave(e);
        Background = _color;
    }

    protected override void OnGotKeyboardFocus(KeyboardFocusChangedEventArgs e)
    {
        base.OnGotKeyboardFocus(e);
        if (InputManager.Current.MostRecentInputDevice is KeyboardDevice) BorderBrush = Theme.Text;
    }

    protected override void OnLostKeyboardFocus(KeyboardFocusChangedEventArgs e)
    {
        base.OnLostKeyboardFocus(e);
        BorderBrush = null;
    }

    private static ControlTemplate MakeLook()
    {
        var border = new FrameworkElementFactory(typeof(Border));
        border.SetValue(Border.CornerRadiusProperty, new CornerRadius(4));
        border.SetValue(Border.BorderThicknessProperty, new Thickness(2));
        border.SetBinding(Border.BackgroundProperty, Parent(nameof(Background)));
        border.SetBinding(Border.BorderBrushProperty, Parent(nameof(BorderBrush)));
        var content = new FrameworkElementFactory(typeof(ContentPresenter));
        content.SetBinding(MarginProperty, Parent(nameof(Padding)));
        content.SetBinding(HorizontalAlignmentProperty, Parent(nameof(HorizontalContentAlignment)));
        content.SetBinding(VerticalAlignmentProperty, Parent(nameof(VerticalContentAlignment)));
        border.AppendChild(content);
        return new ControlTemplate(typeof(Button)) { VisualTree = border };

        static Binding Parent(string property) => new(property) { RelativeSource = RelativeSource.TemplatedParent };
    }
}

/// <summary>The pictures of the pieces, for the inventory.</summary>
internal sealed class ItemPictures
{
    private readonly Dictionary<string, BitmapSource> _pictures = [];

    public ItemPictures()
    {
        using var reader = new BinaryReader(typeof(ItemPictures).Assembly.GetManifestResourceStream("Items.icons")!);
        for (int left = reader.ReadInt32(); left > 0; left--)
        {
            string name = reader.ReadString();
            var picture = BitmapFrame.Create(new MemoryStream(reader.ReadBytes(reader.ReadInt32())), BitmapCreateOptions.None, BitmapCacheOption.OnLoad);
            picture.Freeze();
            _pictures.Add(name, picture);
        }
    }

    public BitmapSource this[Item item] => _pictures[$"{(item.Weapon is { } weapon ? weapon.Type.ToString() : item.Slot.ToString()).ToLowerInvariant()}-{item.Look.Id}"];
}
