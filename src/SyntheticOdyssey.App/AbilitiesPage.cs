using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Shapes;
using SyntheticOdyssey.Core;

namespace SyntheticOdyssey.App;

/// <summary>The six abilities, what their ranks give and cost, and the buttons to take a rank or give it back.</summary>
/// <param name="views">Has the pictures of the abilities.</param>
/// <param name="change">Does something to the inventory, then draws the page again.</param>
/// <param name="say">Tells what just happened.</param>
internal sealed class AbilitiesPage(Inventory inventory, Progress progress, ItemViews views, Action<Action> change, Action<string, Brush> say)
{
    private static readonly Brush Chosen = Theme.Color("#222B38");

    private Ability _selected = AbilityInfo.All.FirstOrDefault(info => inventory.CanRaise(info.Ability, progress.Level))?.Ability ?? Ability.Dash;

    /// <summary>An ability can be unlocked or improved now.</summary>
    public static bool HasOffer(Inventory inventory, int level) => AbilityInfo.All.Any(info => inventory.CanRaise(info.Ability, level));

    public UIElement Draw()
    {
        var purse = Theme.Ends(Theme.Write("Your pet uses them by itself.", Theme.Quiet, 13).At(top: 2), ItemViews.Amount(Theme.CoreIcon(17), inventory.Cores, "Cores")).At(16, 10, 16, 8);
        var list = new StackPanel().At(14, 0, 14);
        foreach (var info in AbilityInfo.All) list.Children.Add(MakeRow(info));
        var detail = new Border { Background = Theme.Dark, Padding = new Thickness(16, 12, 16, 16), Child = MakeDetail(AbilityInfo.Of(_selected)) }.At(top: 8);
        foreach (var part in new FrameworkElement[] { purse, list }) DockPanel.SetDock(part, Dock.Top);
        return new DockPanel { Children = { purse, list, detail } };
    }

    private FlatButton MakeRow(AbilityInfo info)
    {
        int rank = inventory.Abilities.RankOf(info.Ability);
        bool ready = progress.Level >= info.Level, full = rank == AbilityInfo.MaxRank;
        var name = Theme.Write(info.Name, ready ? Theme.Text : Theme.Quiet, 16, bold: true);
        var text = new StackPanel { VerticalAlignment = VerticalAlignment.Center, Children = { name, Notches(rank, ready).At(top: 5) } }.At(12);

        FrameworkElement state = !ready ? new StackPanel { Orientation = Orientation.Horizontal, Children = { Theme.LockIcon(12).At(right: 6), Theme.Write($"Level {info.Level}", Theme.Quiet) } }
            : full ? Theme.Write("Max rank", Theme.Glow, bold: true)
            : ItemViews.Amount(Theme.CoreIcon(16), info.CostOf(rank + 1), color: inventory.Cores < info.CostOf(rank + 1) ? Theme.Down : null);
        state.VerticalAlignment = VerticalAlignment.Center;
        state.Margin = new Thickness(0, 0, 12, 0);
        DockPanel.SetDock(state, Dock.Right);
        var icon = Face(info.Ability, rank > 0, ready, 46);
        DockPanel.SetDock(icon, Dock.Left);

        bool selected = _selected == info.Ability;
        var row = new FlatButton(new DockPanel { Children = { icon, state, text } }, () => change(() => _selected = info.Ability), selected ? Chosen : Theme.Empty, Theme.Field)
        {
            Height = 54, Padding = new Thickness(2), Margin = new Thickness(0, 0, 0, 5), HorizontalContentAlignment = HorizontalAlignment.Stretch, VerticalContentAlignment = VerticalAlignment.Stretch,
            BorderBrush = selected ? Theme.Text : null,
        };
        AutomationProperties.SetName(row, $"{info.Name}, rank {rank} of {AbilityInfo.MaxRank}{(ready ? "" : $", from level {info.Level}")}");
        return row;
    }

    private DockPanel MakeDetail(AbilityInfo info)
    {
        int rank = inventory.Abilities.RankOf(info.Ability), missing = rank == AbilityInfo.MaxRank ? 0 : info.CostOf(rank + 1) - inventory.Cores;
        bool ready = progress.Level >= info.Level, full = rank == AbilityInfo.MaxRank;

        var icon = Face(info.Ability, rank > 0, ready, 64);
        icon.VerticalAlignment = VerticalAlignment.Top;
        DockPanel.SetDock(icon, Dock.Left);
        var title = Theme.Write(info.Name, size: 19);
        title.FontWeight = FontWeights.Bold;
        var head = new DockPanel { Children = { icon, new StackPanel { Children = { title, Theme.Write(info.Text, Theme.Label, 14) } }.At(14) } };

        // The ranks one under the other: the one it has, then what the next ones give.
        var ranks = new StackPanel().At(top: 10);
        for (int i = 1; i <= AbilityInfo.MaxRank; i++)
        {
            bool has = i <= rank, now = i == rank;
            var line = Theme.Ends(
                new StackPanel { Orientation = Orientation.Horizontal, Children = { Notch(has), Theme.Write($"Rank {i}", now ? Theme.Text : Theme.Quiet, 14, now).At(8), Theme.Write(info.RankText(i), now ? Theme.Text : Theme.Quiet, 14, now).At(14) } },
                now ? Theme.Write("Now", Theme.Glow, 14, bold: true) : has ? Theme.Write("") : ItemViews.Amount(Theme.CoreIcon(13), info.CostOf(i), size: 14, color: Theme.Label));
            ranks.Children.Add(line.At(top: 3, bottom: 3));
        }

        string text = !ready ? $"Available at level {info.Level}" : full ? "Max rank reached" : missing > 0 ? $"{ItemViews.Cores(missing)} short" : $"{(rank == 0 ? "Unlock" : "Improve")}: {ItemViews.Cores(info.CostOf(rank + 1))}";
        var raise = new FlatButton(text, () =>
        {
            change(() => inventory.Raise(info.Ability, progress.Level));
            say(rank == 0 ? $"{info.Name} unlocked" : $"{info.Name} is now rank {rank + 1}", Theme.Glow);
        }, Theme.Glow, Theme.GlowOver) { Foreground = Theme.Ink, IsEnabled = inventory.CanRaise(info.Ability, progress.Level) };
        var actions = new DockPanel { VerticalAlignment = VerticalAlignment.Bottom };
        if (rank > 0)
        {
            string back = ItemViews.Cores(info.CostOf(rank));
            var lower = new FlatButton($"Take back: +{back}", () =>
            {
                change(() => inventory.Lower(info.Ability));
                say(rank == 1 ? $"{info.Name} given up, {back} back" : $"{info.Name} is back to rank {rank - 1}, {back} back", Theme.Of(Rarity.VeryRare));
            }) { Margin = new Thickness(6, 0, 0, 0), Padding = new Thickness(14, 0, 14, 0), ToolTip = "Gives back the last rank with all its cores, to use them for another ability." };
            DockPanel.SetDock(lower, Dock.Right);
            actions.Children.Add(lower);
        }
        actions.Children.Add(raise);

        foreach (var part in new FrameworkElement[] { head, ranks }) DockPanel.SetDock(part, Dock.Top);
        return new DockPanel { MinHeight = 218, Children = { head, ranks, actions } };
    }

    private static StackPanel Notches(int rank, bool ready)
    {
        var line = new StackPanel { Orientation = Orientation.Horizontal, Opacity = ready ? 1 : 0.5 };
        for (int i = 1; i <= AbilityInfo.MaxRank; i++) line.Children.Add(Notch(i <= rank).At(right: 4));
        return line;
    }

    private static Rectangle Notch(bool on) => new() { Width = 22, Height = 7, Fill = on ? Theme.Glow : Theme.Line, VerticalAlignment = VerticalAlignment.Center, RenderTransform = new SkewTransform(-28, 0, 0, 3.5) };

    /// <summary>In color once it is unlocked, in gray before, and faded while its level is not reached.</summary>
    private Border Face(Ability ability, bool has, bool ready, double size)
    {
        BitmapSource picture = views.PictureOf(ability);
        if (!has) picture = new FormatConvertedBitmap(picture, PixelFormats.Gray8, null, 0);
        var brush = new ImageBrush(picture) { Opacity = has ? 1 : ready ? 0.8 : 0.35 };
        RenderOptions.SetBitmapScalingMode(brush, BitmapScalingMode.HighQuality);
        return new Border { Width = size, Height = size, CornerRadius = new CornerRadius(4), Background = brush };
    }
}
