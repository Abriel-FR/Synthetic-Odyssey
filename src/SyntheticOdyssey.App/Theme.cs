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

    private static readonly Brush[] Rarities = [Color("#AAB4C0"), Color("#4C9BFF"), Color("#B57BFF"), Color("#FFAB3D")];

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
