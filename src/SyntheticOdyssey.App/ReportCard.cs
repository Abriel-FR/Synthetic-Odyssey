using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using SyntheticOdyssey.Core;

namespace SyntheticOdyssey.App;

/// <summary>A small card that tells what the pet did while it was away. A click closes it. It never takes the keyboard.</summary>
internal sealed class ReportCard : PanelWindow
{
    public ReportCard(string name, AwayReport report, IReadOnlyList<Find> finds) : base(takesKeyboard: false)
    {
        FontFamily = Theme.Font;
        Cursor = Cursors.Hand;
        var lines = new StackPanel { Width = 250 }.At(16, 12, 16, 14);
        string counted = report.Counted < report.Away ? $", {Duration(report.Counted)} counted" : "";
        lines.Children.Add(Theme.Write($"{name} kept going without you", bold: true));
        lines.Children.Add(Theme.Write($"Away for {Duration(report.Away)}{counted}", Theme.Quiet, 13).At(top: 2, bottom: 6));
        string levels = report.LevelAfter > report.LevelBefore ? $"Level {report.LevelBefore} → {report.LevelAfter}" : $"Level {report.LevelAfter}";
        lines.Children.Add(Theme.Ends(Theme.Write($"+{report.Xp} XP", Theme.Glow, 17, bold: true), Theme.Write(levels, size: 17, bold: true)));

        int scrap = finds.Sum(find => find.Scrap + (find.Recycled?.RecycledScrap ?? 0));
        if (scrap > 0) lines.Children.Add(Theme.Write($"+{scrap} scrap"));
        int credits = finds.Sum(find => find.Credits);
        if (credits > 0) lines.Children.Add(Theme.Write($"+{credits} credits"));
        foreach (var find in finds)
            if (find.Item is { } item) lines.Children.Add(Theme.Write(item.Name + (find.Equipped ? ", equipped" : ""), Theme.Of(item.Rarity), bold: true));
        Content = new Border { Background = Theme.Dark, BorderBrush = Theme.Glow, BorderThickness = new Thickness(0, 0, 0, 3), Child = lines };
    }

    protected override void OnClick() => Close();

    private static string Duration(TimeSpan time) =>
        time.TotalDays >= 2 ? $"{(int)time.TotalDays} days" : time.TotalHours >= 1 ? $"{(int)time.TotalHours} h {time.Minutes:00}" : $"{(int)time.TotalMinutes} min";
}
