using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using SyntheticOdyssey.Core;

namespace SyntheticOdyssey.App;

/// <summary>
/// A small card above the pet: its stats, or what it did while it was away. A click on it closes it, and it can be dragged.
/// It never takes the keyboard. The look is simple on purpose: the art direction sprint will draw the real one.
/// </summary>
internal sealed class PetPanel : OverlayWindow
{
    private const double PanelWidth = 250, Gap = 12;

    private static readonly Brush Paper = Frozen("#F20D1119"), Text = Frozen("#F4F7FB"), Quiet = Frozen("#93A1B5"), Track = Frozen("#2A3444");

    private readonly StackPanel _lines = new() { Margin = new Thickness(16, 12, 16, 14) };

    /// <summary>Refreshes the stats, or does nothing for a report.</summary>
    private Action _refresh = () => { };

    private Box _area;
    private double _scale = 1;
    private NativeMethods.Point? _pressedAt;
    private (int X, int Y) _cornerAtPress;
    private bool _dragged;

    /// <summary>The owner dropped it there.</summary>
    public event Action<SavedPlace>? Dropped;

    private PetPanel() : base(PanelWidth)
    {
        Height = double.NaN;
        SizeToContent = SizeToContent.Height;
        Foreground = Text;
        FontSize = 13;
        Cursor = Cursors.Hand;
        Content = new Border { Background = Paper, BorderBrush = SimpleSkin.Glow, BorderThickness = new Thickness(1.5), CornerRadius = new CornerRadius(10), Child = _lines };
    }

    public static PetPanel ForStats(string name, Progress progress)
    {
        var panel = new PetPanel();
        var level = new TextBlock { Foreground = SimpleSkin.Glow, FontWeight = FontWeights.SemiBold, FontSize = 16 };
        panel._lines.Children.Add(Row(new TextBlock { Text = name, FontWeight = FontWeights.SemiBold, FontSize = 16, TextTrimming = TextTrimming.CharacterEllipsis }, level));

        var bar = new ScaleTransform();
        panel._lines.Children.Add(new Grid
        {
            Height = 6,
            Margin = new Thickness(0, 8, 0, 3),
            Children = { new Border { Background = Track }, new Border { Background = SimpleSkin.Glow, RenderTransform = bar } },
        });
        var xp = new TextBlock { Foreground = Quiet, FontSize = 11, Margin = new Thickness(0, 0, 0, 6) };
        panel._lines.Children.Add(xp);

        TextBlock health = AddStat("Health"), attack = AddStat("Attack"), defense = AddStat("Defense"), speed = AddStat("Speed"), luck = AddStat("Luck");
        panel._lines.Children.Add(new TextBlock { Text = "Luck will help it find loot, later.", Foreground = Quiet, FontSize = 11, Margin = new Thickness(0, 6, 0, 0) });

        panel._refresh = () =>
        {
            var stats = progress.Stats;
            level.Text = $"Level {progress.Level}";
            bar.ScaleX = progress.Xp / (double)progress.XpToNext;
            xp.Text = $"{progress.Xp} / {progress.XpToNext} XP";
            health.Text = $"{stats.Health}";
            attack.Text = $"{stats.Attack}";
            defense.Text = $"{stats.Defense}";
            speed.Text = $"{stats.Speed}";
            luck.Text = $"{stats.Luck}";
        };
        panel._refresh();
        return panel;

        TextBlock AddStat(string label)
        {
            var value = new TextBlock { FontWeight = FontWeights.SemiBold };
            var row = Row(new TextBlock { Text = label, Foreground = Quiet }, value);
            row.Margin = new Thickness(0, 4, 0, 0);
            panel._lines.Children.Add(row);
            return value;
        }
    }

    public static PetPanel ForReport(string name, AwayReport report)
    {
        var panel = new PetPanel();
        string counted = report.Counted < report.Away ? $", {Duration(report.Counted)} counted" : "";
        panel._lines.Children.Add(new TextBlock { Text = $"{name} kept going without you", FontWeight = FontWeights.SemiBold, FontSize = 14, TextWrapping = TextWrapping.Wrap });
        panel._lines.Children.Add(new TextBlock { Text = $"Away for {Duration(report.Away)}{counted}", Foreground = Quiet, TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 4, 0, 8) });
        string levels = report.LevelAfter > report.LevelBefore ? $"Level {report.LevelBefore} → {report.LevelAfter}" : $"Level {report.LevelAfter}";
        panel._lines.Children.Add(Row(
            new TextBlock { Text = $"+{report.Xp} XP", Foreground = SimpleSkin.Glow, FontWeight = FontWeights.SemiBold, FontSize = 16 },
            new TextBlock { Text = levels, FontWeight = FontWeights.SemiBold, FontSize = 16 }));
        return panel;
    }

    public void Refresh() => _refresh();

    /// <summary>Opens at the chosen place, or else above the pet, or beside it when there is no room above.</summary>
    /// <param name="petHeight">In screen pixels, like the position of the pet.</param>
    public void ShowNear(Pet pet, double petHeight, Screen screen, SavedPlace? place)
    {
        Show();
        _area = screen.Area;
        _scale = screen.Scale;
        if (place is not null)
        {
            MoveInside(place.Left, place.Top);
            return;
        }
        double width = ActualWidth * screen.Scale, height = ActualHeight * screen.Scale, gap = Gap * screen.Scale;
        double left = pet.X - width / 2, top = pet.Y - petHeight - gap - height;
        if (top < screen.Area.Top)
        {
            top = screen.Area.Top + gap;
            left = pet.X + petHeight / 2 + gap;
            if (left + width > screen.Area.Right) left = pet.X - petHeight / 2 - gap - width;
        }
        MoveInside(left, top);
    }

    private void MoveInside(double left, double top) => MoveTo(
        Math.Max(_area.Left, Math.Min(left, _area.Right - ActualWidth * _scale)),
        Math.Max(_area.Top, Math.Min(top, _area.Bottom - ActualHeight * _scale)));

    protected override void OnMouseLeftButtonDown(MouseButtonEventArgs e)
    {
        if (!CaptureMouse()) return;
        NativeMethods.GetCursorPos(out var point);
        _pressedAt = point;
        _cornerAtPress = Corner;
        _dragged = false;
    }

    protected override void OnMouseMove(MouseEventArgs e)
    {
        if (_pressedAt is not { } start) return;
        NativeMethods.GetCursorPos(out var now);
        int dx = now.X - start.X, dy = now.Y - start.Y;
        _dragged |= Math.Abs(dx) + Math.Abs(dy) >= PetWindow.DragThreshold;
        if (_dragged) MoveInside(_cornerAtPress.X + dx, _cornerAtPress.Y + dy);
    }

    protected override void OnMouseLeftButtonUp(MouseButtonEventArgs e)
    {
        bool clicked = _pressedAt is not null && !_dragged;
        ReleaseMouseCapture();
        if (clicked) Close();
    }

    protected override void OnLostMouseCapture(MouseEventArgs e)
    {
        if (_pressedAt is null) return;
        _pressedAt = null;
        if (_dragged) Dropped?.Invoke(new SavedPlace { Left = Corner.X, Top = Corner.Y });
    }

    private static string Duration(TimeSpan time) =>
        time.TotalDays >= 2 ? $"{(int)time.TotalDays} days" : time.TotalHours >= 1 ? $"{(int)time.TotalHours} h {time.Minutes:00}" : $"{(int)time.TotalMinutes} min";

    private static DockPanel Row(TextBlock left, TextBlock right)
    {
        DockPanel.SetDock(right, Dock.Right);
        return new DockPanel { Children = { right, left } };
    }

    private static Brush Frozen(string color)
    {
        var brush = new SolidColorBrush((Color)ColorConverter.ConvertFromString(color));
        brush.Freeze();
        return brush;
    }
}
