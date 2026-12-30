namespace SyntheticOdyssey.Core.Tests;

public class FullScreenTests
{
    private static readonly Box Screen = new(0, 0, 1920, 1080), Area = new(0, 0, 1920, 1032);
    private static readonly ScreenWindow Game = new(Screen, false, false), Maximized = new(Area, false, true),
        Small = new(new Box(200, 200, 900, 700), false, true), Floating = Small with { StaysOnTop = true },
        OtherScreen = new(new Box(1920, 0, 3840, 1080), false, false);

    private static bool Active(params ScreenWindow[] frontToBack) => FullScreen.IsActive(Screen, Area, frontToBack);

    [Fact] public void Nothing_is_open() => Assert.False(Active());
    [Fact] public void A_game_is_full_screen() => Assert.True(Active(Game, Small));
    [Fact] public void A_maximized_window_is_not() => Assert.False(Active(Maximized));
    [Fact] public void A_window_in_front_of_the_game_ends_it() => Assert.False(Active(Small, Game));
    [Fact] public void A_floating_window_does_not() => Assert.True(Active(Floating, Game));
    [Fact] public void Another_screen_does_not_count() => Assert.False(Active(OtherScreen, Small));
    [Fact] public void Working_on_another_screen_changes_nothing() => Assert.True(Active(OtherScreen, Game));

    [Fact]
    public void With_a_hidden_taskbar_the_title_bar_tells_them_apart()
    {
        Assert.False(FullScreen.IsActive(Screen, Screen, [new(Screen, false, true)]));
        Assert.True(FullScreen.IsActive(Screen, Screen, [Game]));
    }
}
