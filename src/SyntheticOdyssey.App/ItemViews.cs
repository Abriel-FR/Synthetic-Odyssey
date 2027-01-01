using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Shapes;
using System.Windows.Threading;
using SyntheticOdyssey.Core;

namespace SyntheticOdyssey.App;

/// <summary>How the pieces look on the page of the pet and in the shop.</summary>
internal sealed class ItemViews
{
    private static readonly string[] StatNames = ["Health", "Attack", "Defense", "Speed", "Luck"];
    private static readonly Brush Tile = Theme.Gradient("#465368", "#333D4E"), TileOver = Theme.Gradient("#55647C", "#3F4B5F");

    private readonly ItemPictures _pictures = new();

    /// <summary>The picture of an ability, in a square.</summary>
    public BitmapSource PictureOf(Ability ability) => _pictures[ability];

    /// <param name="size">In a grid, NaN takes the size of the cell.</param>
    /// <param name="click">Null for a tile that is not a button.</param>
    public ContentControl MakeTile(Item item, double size, Action? click = null, bool selected = false)
    {
        var picture = new Image { Source = _pictures[item], Margin = new Thickness(2) };
        RenderOptions.SetBitmapScalingMode(picture, BitmapScalingMode.HighQuality);
        var face = new Grid { Children = { picture, Theme.Pips(item.Rarity).At(4, 3) } };
        face.Children.Add(new Border { Height = 4, Background = Theme.Of(item.Rarity), VerticalAlignment = VerticalAlignment.Bottom, CornerRadius = new CornerRadius(0, 0, 3, 3) });
        if (item.Upgrade > 0)
        {
            var level = Theme.Write($"+{item.Upgrade}", size: 13, bold: true).At(top: 9, right: 4); // under the pips
            level.HorizontalAlignment = HorizontalAlignment.Right;
            level.VerticalAlignment = VerticalAlignment.Top;
            face.Children.Add(level);
        }
        if (item.IsNew) face.Children.Add(new Ellipse { Width = 8, Height = 8, Fill = Theme.Glow, HorizontalAlignment = HorizontalAlignment.Left, VerticalAlignment = VerticalAlignment.Bottom }.At(4, bottom: 7));
        if (item.Locked)
        {
            var mark = Theme.LockIcon(12).At(right: 4, bottom: 7);
            mark.HorizontalAlignment = HorizontalAlignment.Right;
            mark.VerticalAlignment = VerticalAlignment.Bottom;
            face.Children.Add(mark);
        }
        if (click is null) return Still(face, size);

        var tile = new FlatButton(face, click, Tile, TileOver)
        {
            Width = size, Height = size, MinHeight = 0, Padding = default, HorizontalContentAlignment = HorizontalAlignment.Stretch, VerticalContentAlignment = VerticalAlignment.Stretch,
            BorderBrush = selected ? Theme.Text : null,
        };
        AutomationProperties.SetName(tile, $"{item.Name}, {Theme.NameOf(item.Rarity)}{(item.Locked ? ", locked" : "")}{(item.IsNew ? ", new" : "")}");
        return tile;
    }

    /// <summary>A tile that is not a button.</summary>
    public static ContentControl Still(UIElement face, double size) =>
        new() { Width = size, Height = size, Focusable = false, Content = new Border { Background = Tile, CornerRadius = new CornerRadius(4), Child = face } };

    /// <summary>The name, the rarity and what a unique piece does.</summary>
    public static StackPanel MakeTitle(Item item, string about)
    {
        var title = Theme.Write(Titled(item), size: 19);
        title.FontWeight = FontWeights.Bold;
        var rarity = new StackPanel { Orientation = Orientation.Horizontal, Children = { Theme.Pips(item.Rarity), Theme.Write(Theme.NameOf(item.Rarity), Theme.Of(item.Rarity), bold: true).At(5) } };
        ((FrameworkElement)rarity.Children[0]).VerticalAlignment = VerticalAlignment.Center;
        var lines = new StackPanel { Children = { title, rarity } };
        if (item.Look.Effect.Length > 0) lines.Children.Add(Theme.Write(item.Look.Effect, size: 14, bold: true));
        lines.Children.Add(Theme.Write(about, Theme.Quiet, 13));
        return lines;
    }

    public static string Titled(Item item) => item.Name + (item.Upgrade > 0 ? $" +{item.Upgrade}" : "");

    /// <summary>One line for each stat that either of them gives.</summary>
    /// <param name="after">Null when nothing can change any more.</param>
    public static Grid Compare(PetStats before, PetStats? after, string title)
    {
        int[] now = Values(before), then = Values(after ?? before);
        var table = new Grid { ColumnDefinitions = { Column(1.1), Column(0.7), Column(1.2), Column(0.9) } }.At(top: 8);
        AddRow(table, 1, Theme.Write(""), Theme.Write("Now", Theme.Quiet, 13), Theme.Write(title, Theme.Quiet, 13), Theme.Write("Change", Theme.Quiet, 13));
        for (int i = 0; i < now.Length; i++)
        {
            if (now[i] == 0 && then[i] == 0) continue;
            int change = then[i] - now[i];
            AddRow(table, 1.5, Theme.Write(StatNames[i], Theme.Label), Theme.Write(Number(now[i]), bold: true), Theme.Write(after is null ? "–" : Number(then[i]), bold: true),
                Theme.Write(change > 0 ? $"▲ {change}" : change < 0 ? $"▼ {-change}" : "=", change > 0 ? Theme.Up : change < 0 ? Theme.Down : null, bold: true));
        }
        return table;

        static ColumnDefinition Column(double part) => new() { Width = new GridLength(part, GridUnitType.Star) };
        static string Number(int value) => value == 0 ? "–" : $"{value}";
    }

    /// <summary>All the stats, and what is added to the first ones.</summary>
    public static Grid Totals(PetStats own, PetStats total)
    {
        int[] first = Values(own), all = Values(total);
        var table = new Grid { ColumnDefinitions = { new ColumnDefinition(), new ColumnDefinition { Width = GridLength.Auto }, new ColumnDefinition { Width = new GridLength(62) } } }.At(top: 5, bottom: 10);
        for (int i = 0; i < first.Length; i++)
            AddRow(table, 1.5, Theme.Write(StatNames[i], Theme.Label), Theme.Write($"{all[i]}", bold: true), Theme.Write(all[i] > first[i] ? $"+{all[i] - first[i]}" : "", Theme.Up));
        return table;
    }

    /// <summary>The boosts that run, with the time they still last. Null when there is none.</summary>
    public static WrapPanel? Boosts(Inventory inventory)
    {
        WrapPanel? line = null;
        foreach (var kind in Enum.GetValues<BoostKind>())
        {
            if (inventory.BoostLeft(kind) is not (> 0 and var left)) continue;
            line ??= new WrapPanel();
            line.Children.Add(new StackPanel
            {
                Orientation = Orientation.Horizontal, ToolTip = BoostInfo.Of(kind).Text,
                Children = { Theme.BoostIcon(kind, 22), Theme.Write($"{BoostInfo.Of(kind).Name} {Minutes(left)}", Theme.Label, 13).At(5, 2) },
            }.At(right: 14, bottom: 4));
        }
        return line;
    }

    /// <summary>What <see cref="Boosts"/> says, to know when to draw it again.</summary>
    public static int BoostMinutes(Inventory inventory) => Enum.GetValues<BoostKind>().Sum(kind => (int)Math.Ceiling(inventory.BoostLeft(kind) / 60));

    public static string Cores(int count) => count == 1 ? "1 core" : $"{count} cores";
    public static string Credits(int count) => count == 1 ? "1 credit" : $"{count:n0} credits";

    /// <summary>An amount with its icon.</summary>
    public static StackPanel Amount(FrameworkElement icon, int amount, string name = "", double size = 15, Brush? color = null)
    {
        TextBlock number = Theme.Write($"{amount:n0}", color, size, bold: true).At(6), word = Theme.Write(name, Theme.Quiet).At(name.Length > 0 ? 5 : 0);
        number.VerticalAlignment = word.VerticalAlignment = VerticalAlignment.Center;
        return new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center, Children = { icon, number, word } };
    }

    private static string Minutes(double seconds) => (int)Math.Ceiling(seconds / 60) is >= 60 and var minutes ? $"{minutes / 60} h {minutes % 60:00}" : $"{(int)Math.Ceiling(seconds / 60)} min";
    private static int[] Values(PetStats stats) => [stats.Health, stats.Attack, stats.Defense, stats.Speed, stats.Luck];

    /// <summary>The first cell is on the left, the others on the right of their column.</summary>
    private static void AddRow(Grid grid, double space, params TextBlock[] cells)
    {
        int row = grid.RowDefinitions.Count;
        grid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        for (int i = 0; i < cells.Length; i++)
        {
            cells[i].Margin = new Thickness(0, space, 0, space);
            cells[i].VerticalAlignment = VerticalAlignment.Bottom;
            if (i > 0) cells[i].HorizontalAlignment = HorizontalAlignment.Right;
            Grid.SetRow(cells[i], row);
            Grid.SetColumn(cells[i], i);
            grid.Children.Add(cells[i]);
        }
    }
}

/// <summary>A line that tells what just happened, for a few seconds.</summary>
internal sealed class Message : Border
{
    private readonly DispatcherTimer _timer = new() { Interval = TimeSpan.FromSeconds(5) };

    public Message()
    {
        (Background, BorderThickness, Padding, CornerRadius) = (Theme.Dark, new Thickness(4, 0, 0, 0), new Thickness(12, 5, 14, 6), new CornerRadius(4));
        (HorizontalAlignment, Visibility, MinHeight) = (HorizontalAlignment.Center, Visibility.Hidden, 34);
        _timer.Tick += (_, _) =>
        {
            _timer.Stop();
            Visibility = Visibility.Hidden;
        };
    }

    public void Say(string text, Brush color)
    {
        Child = Theme.Write(text);
        BorderBrush = color;
        Visibility = Visibility.Visible;
        _timer.Stop();
        _timer.Start();
    }
}
