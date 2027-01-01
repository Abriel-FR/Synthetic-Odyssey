using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Documents;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Shapes;
using SyntheticOdyssey.Core;

namespace SyntheticOdyssey.App;

/// <summary>What the menu can do to the game.</summary>
internal sealed record MenuActions(Func<Settings> Settings, Action<Settings> Apply, Func<bool> Paused, Action TogglePause, Action Quit, Action? StartOver);

/// <summary>
/// The page of the pet: its stats and what it wears on the left, its bag, its abilities and the menu on the right.
/// It can be dragged, and only takes the keyboard when it is clicked.
/// </summary>
internal sealed class GearPanel : PanelWindow
{
    private enum Side { Bag, Abilities, Menu }

    private const double StatsWidth = 324, SideWidth = 452;
    private static readonly Brush Stage = Theme.Gradient("#232B37", "#12161D");

    private readonly Progress _progress;
    private readonly Inventory _inventory;
    private readonly MenuActions _menu;
    private readonly ItemViews _views = new();
    private readonly Border _stats, _side;
    private readonly Message _message = new();
    private readonly AbilitiesPage _abilities;

    private Item? _selected;
    private int _boostMinutes;
    private bool _confirmRecycle, _confirmStartOver, _sideShown = true;
    private Side _shown;
    private BitmapSource? _doll;
    private Outfit? _dollOutfit;
    private TextBox? _name;

    public GearPanel(Progress progress, Inventory inventory, MenuActions menu, bool showMenu) : base(takesKeyboard: true)
    {
        (_progress, _inventory, _menu, _shown) = (progress, inventory, menu, showMenu ? Side.Menu : Side.Bag);
        _abilities = new AbilitiesPage(inventory, progress, _views, Do, Say);
        FontFamily = Theme.Font;
        FontSize = 15;
        Foreground = Theme.Text;
        UseLayoutRounding = true;
        Typography.SetNumeralAlignment(this, FontNumeralAlignment.Tabular);

        _stats = new Border { Width = StatsWidth, Background = Theme.Dark, Padding = new Thickness(16, 12, 16, 16) };
        _stats.SizeChanged += (_, e) => _stats.Clip = Theme.Corners(e.NewSize, bottomLeft: true);
        _side = new Border { Width = SideWidth, Background = Theme.Side, BorderBrush = Theme.Color("#050709"), BorderThickness = new Thickness(2, 0, 0, 0) };
        _side.SizeChanged += (_, e) => _side.Clip = Theme.Corners(e.NewSize, topRight: true);
        Content = new StackPanel
        {
            Children = { new StackPanel { Orientation = Orientation.Horizontal, Children = { _stats, _side } }, _message.At(top: 8) },
        };

        KeyDown += (_, e) => { if (e.Key == Key.Escape) Close(); };
        Closing += (_, _) => KeepName();
        _selected = inventory.Bag.FirstOrDefault() ?? inventory[Slot.Weapon];
        DrawStats();
        DrawSide();
    }

    /// <summary>To call when the level or the equipment changed.</summary>
    public void Refresh()
    {
        if (_selected is not null && !_inventory.Bag.Contains(_selected) && !_inventory.Worn.Contains(_selected)) _selected = _inventory.Bag.FirstOrDefault();
        DrawStats();
        if (_shown != Side.Menu) DrawSide(); // the owner may be typing in the menu
    }

    /// <summary>To call often: it only draws the time of the boosts again when it changed.</summary>
    public void Update()
    {
        if (ItemViews.BoostMinutes(_inventory) != _boostMinutes) DrawStats();
    }

    public void ShowMenu()
    {
        (_sideShown, _shown) = (true, Side.Menu);
        DrawStats();
        DrawSide();
    }

    /// <summary>Tells what the pet just found.</summary>
    public void Announce(Find find)
    {
        if (find.Item is not { } item)
        {
            string[] parts = [find.Scrap > 0 ? $"{find.Scrap} scrap" : "", find.Cores > 0 ? ItemViews.Cores(find.Cores) : "", find.Credits > 0 ? ItemViews.Credits(find.Credits) : ""];
            Say($"Found: {string.Join(", ", parts.Where(part => part.Length > 0))}", Theme.Glow);
            return;
        }
        string text = find.Equipped ? $"{item.Name} found and equipped" : $"Found: {item.Name}, {Theme.NameOf(item.Rarity)}";
        if (find.Recycled is { } recycled) text += $". Bag full: {(recycled == item ? "it was" : recycled.Name)} recycled";
        Say(text, Theme.Of(item.Rarity));
    }

    public void Say(string text, Brush color) => _message.Say(text, color);

    // The left side.

    private void DrawStats()
    {
        var page = new StackPanel();
        var name = Theme.Write(_menu.Settings().PetName, size: 22);
        name.FontWeight = FontWeights.Bold;
        name.TextWrapping = TextWrapping.NoWrap;
        name.TextTrimming = TextTrimming.CharacterEllipsis;
        page.Children.Add(Theme.Ends(name, new TextBlock { Text = $"Level {_progress.Level}", Foreground = Theme.Glow, FontSize = 17, FontWeight = FontWeights.SemiBold, VerticalAlignment = VerticalAlignment.Bottom }.At(8, bottom: 3)));

        const int parts = 20;
        var bar = new UniformGrid { Rows = 1, Height = 9 }.At(3, 5, 0, 3);
        int full = (int)((double)_progress.Xp / _progress.XpToNext * parts);
        for (int i = 0; i < parts; i++)
            bar.Children.Add(new Rectangle { Fill = i < full ? Theme.Glow : Theme.Line, RenderTransform = new SkewTransform(-28, 0, 0, 4.5) }.At(right: 3));
        page.Children.Add(bar);
        page.Children.Add(Theme.Write($"{_progress.Xp} / {_progress.XpToNext} XP", Theme.Quiet, 13));

        if (_dollOutfit != _inventory.Outfit) _doll = Doll.Picture(_dollOutfit = _inventory.Outfit);
        var doll = new Image { Source = _doll, Height = 316, HorizontalAlignment = HorizontalAlignment.Left }.At(88);
        RenderOptions.SetBitmapScalingMode(doll, BitmapScalingMode.HighQuality);
        var slots = new StackPanel { HorizontalAlignment = HorizontalAlignment.Left }.At(16, 8);
        foreach (var slot in new[] { Slot.Helmet, Slot.Torso, Slot.Legs, Slot.Weapon, Slot.Module })
        {
            var tile = MakeTile(_inventory[slot], 56);
            tile.Margin = new Thickness(0, 0, 0, 5);
            slots.Children.Add(tile);
        }
        page.Children.Add(new Grid { Background = Stage, Children = { doll, slots } }.At(-16, 4, -16));

        var (set, pieces) = _inventory.MainSet;
        bool complete = pieces == 5;
        page.Children.Add(new Border
        {
            BorderBrush = Theme.Line, BorderThickness = new Thickness(0, 1, 0, 0), Padding = new Thickness(0, 6, 0, 0),
            Child = Theme.Ends(
                Theme.Write($"{set.Name} set {pieces}/5", Theme.Quiet, 13),
                Theme.Write($"+{_inventory.Tuning.SetBonus:0%} {Inventory.BonusStat(set)}{(complete ? "" : " when complete")}", complete ? Theme.Up : Theme.Quiet, 13)),
        });

        page.Children.Add(ItemViews.Totals(_progress.Stats, _inventory.Total(_progress.Stats)));
        _boostMinutes = ItemViews.BoostMinutes(_inventory);
        if (ItemViews.Boosts(_inventory) is { } boosts) page.Children.Add(boosts.At(bottom: 6));

        page.Children.Add(new FlatButton(_sideShown ? "Hide inventory" : "Inventory, abilities and menu", () =>
        {
            _sideShown = !_sideShown;
            DrawStats();
            DrawSide();
        }));
        _stats.Child = page;
    }

    // The right side.

    private void DrawSide()
    {
        KeepName();
        _name = null;
        _side.Visibility = _sideShown ? Visibility.Visible : Visibility.Collapsed;
        if (!_sideShown) return;

        var tabs = new StackPanel { Orientation = Orientation.Horizontal, Children = { Tab("Inventory", Side.Bag), Tab(Abilities(), Side.Abilities), Tab("Menu", Side.Menu) } };
        var close = new FlatButton("×", Close, Brushes.Transparent) { FontSize = 26, Width = 36, Padding = new Thickness(0, -4, 0, 0) }.At(right: 8);
        AutomationProperties.SetName(close, "Close");
        var top = Theme.Ends(tabs, close).At(14, 12, 14);
        DockPanel.SetDock(top, Dock.Top);
        _side.Child = new DockPanel { Children = { top, _shown switch { Side.Menu => MakeMenu(), Side.Abilities => _abilities.Draw(), _ => MakeInventory() } } };

        FlatButton Tab(object text, Side side) => new(text, () =>
        {
            _shown = side;
            _confirmStartOver = _confirmRecycle = false;
            DrawSide();
        }, _shown == side ? Theme.Color("#2F3A4A") : Brushes.Transparent) { MinHeight = 36, Margin = new Thickness(0, 0, 4, 0), Foreground = _shown == side ? Theme.Text : Theme.Label };

        // A dot when there are enough cores for a new rank.
        object Abilities() => !AbilitiesPage.HasOffer(_inventory, _progress.Level) ? "Abilities" : new StackPanel
        {
            Orientation = Orientation.Horizontal, ToolTip = "An ability can be unlocked or improved.",
            Children = { new TextBlock { Text = "Abilities" }, new Ellipse { Width = 8, Height = 8, Fill = Theme.Glow, VerticalAlignment = VerticalAlignment.Center }.At(6, 2) },
        };
    }

    private UIElement MakeInventory()
    {
        var bag = _inventory.Bag;
        var purse = new StackPanel { Orientation = Orientation.Horizontal, Children = { ItemViews.Amount(Theme.ScrapIcon(16), _inventory.Scrap, "Scrap"), ItemViews.Amount(Theme.CoreIcon(17), _inventory.Cores, "Cores").At(18), ItemViews.Amount(Theme.CreditIcon(18), _inventory.Credits, "Credits").At(18) } };
        var line = Theme.Ends(purse, Theme.Write($"{bag.Count} / {Inventory.Capacity}", bold: true)).At(16, 10, 16, 8);

        const int columns = 7;
        var grid = new UniformGrid { Columns = columns };
        foreach (var item in bag)
        {
            var tile = MakeTile(item, double.NaN);
            tile.Margin = new Thickness(2.5);
            // The pieces that could take the place of the selected one stand out.
            if (_selected is { } worn && _inventory.Worn.Contains(worn) && worn.Slot != item.Slot) tile.Opacity = 0.32;
            tile.MouseDoubleClick += (_, _) => Equip(item);
            grid.Children.Add(tile);
        }
        int cells = Math.Max(Inventory.Capacity + 1, (bag.Count + columns - 1) / columns * columns);
        for (int i = bag.Count; i < cells; i++)
            grid.Children.Add(new Border { Background = i < Inventory.Capacity ? Theme.Empty : null, CornerRadius = new CornerRadius(4), Margin = new Thickness(2.5) });
        const double cell = (SideWidth - 2 - 27) / columns;
        grid.Height = cells / columns * cell;
        // More than three rows only happens with a bag full of legendary or locked pieces.
        var scroll = new ScrollViewer { Content = grid, Height = 3 * cell, VerticalScrollBarVisibility = cells > 21 ? ScrollBarVisibility.Auto : ScrollBarVisibility.Disabled }.At(13.5, 0, 13.5);

        var detail = new Border { Background = Theme.Dark, Padding = new Thickness(16, 12, 16, 16), Child = _selected is { } selected ? MakeDetail(selected) : Theme.Write("Pick an item to see what it does.", Theme.Quiet) }.At(top: 12);
        foreach (var part in new FrameworkElement[] { line, scroll }) DockPanel.SetDock(part, Dock.Top);
        return new DockPanel { Children = { line, scroll, detail } };
    }

    private UIElement MakeDetail(Item item)
    {
        bool worn = _inventory.Worn.Contains(item), max = item.FullyUpgraded;
        var now = _inventory[item.Slot];

        var about = ItemViews.MakeTitle(item, worn ? "Equipped" : $"Replaces: {ItemViews.Titled(now)}").At(14);
        if (item.Weapon is { } weapon) about.Children.Add(Theme.Write($"{weapon.SpecialName}: {weapon.SpecialText}", Theme.Label, 13));
        if (item.Skill is { } skill)
            about.Children.Add(Theme.Write($"{SkillInfo.Of(skill).Name}: {SkillInfo.Describe(skill, item.Rarity)}. Recharges in {SkillInfo.Of(skill).Delays[(int)item.Rarity]} s of fight", Theme.Label, 13));
        if (item.Locked) about.Children.Add(Theme.Write("Locked: kept until you unlock it", Theme.Quiet, 13));
        var picture = _views.MakeTile(item, 92);
        DockPanel.SetDock(picture, Dock.Left);
        var head = new DockPanel { Children = { picture, about } };

        // For a worn piece, what the next upgrade gives. For another one, what changes with it.
        var table = ItemViews.Compare(now.Stats, !worn ? item.Stats : max ? null : item.StatsAt(item.Upgrade + 1), worn ? max ? "Max level" : "Upgraded" : "With this item");

        var actions = new WrapPanel { VerticalAlignment = VerticalAlignment.Bottom, Margin = new Thickness(-3, 0, -3, -3) };
        if (!worn) Add(new FlatButton("Equip", () => Equip(item), Theme.Glow, Theme.GlowOver) { Foreground = Theme.Ink });
        Add(new FlatButton(item.Locked ? "Unlock" : "Lock", () => Do(() => _inventory.ToggleLock(item))));
        int missing = item.UpgradeCost - _inventory.Scrap;
        Add(new FlatButton(max ? "Fully upgraded" : missing > 0 ? $"Upgrade: {missing} scrap short" : $"Upgrade: {item.UpgradeCost} scrap", () =>
        {
            Do(() => _inventory.Upgrade(item));
            Say($"{item.Name} is now +{item.Upgrade}", Theme.Of(item.Rarity));
        }) { IsEnabled = _inventory.CanUpgrade(item) });
        if (!worn)
        {
            string gain = item.RecycledCores > 0 ? $"+{ItemViews.Cores(item.RecycledCores)}" : $"+{item.RecycledScrap} scrap";
            if (item.Locked) Add(new FlatButton("Recycle: locked", () => { }) { IsEnabled = false });
            else if (_confirmRecycle) Add(new FlatButton($"Confirm: {gain}", () => Recycle(item), Theme.Down, Theme.Color("#FFB0AA")) { Foreground = Theme.Color("#1A0806") });
            else Add(new FlatButton($"Recycle: {gain}", () => { _confirmRecycle = true; DrawSide(); }));
        }

        foreach (var part in new FrameworkElement[] { head, table }) DockPanel.SetDock(part, Dock.Top);
        return new DockPanel { MinHeight = 280, Children = { head, table, actions } };

        void Add(FlatButton key)
        {
            key.Margin = new Thickness(3);
            actions.Children.Add(key);
        }
    }

    /// <summary>Changes the inventory. The game sees it and saves it.</summary>
    private void Do(Action change)
    {
        _confirmRecycle = false;
        change();
        Refresh();
    }

    private void Equip(Item item)
    {
        if (!_inventory.Bag.Contains(item)) return;
        Do(() => _inventory.Equip(item));
        Say($"{item.Name} equipped and locked", Theme.Of(item.Rarity));
    }

    private void Recycle(Item item)
    {
        int place = 0;
        while (_inventory.Bag[place] != item) place++;
        _inventory.Recycle(item);
        _selected = _inventory.Bag.Count > 0 ? _inventory.Bag[Math.Min(place, _inventory.Bag.Count - 1)] : _inventory[item.Slot];
        Do(() => { });
        Say($"{item.Name} recycled", Theme.Of(item.Rarity));
    }

    private void Select(Item item)
    {
        _selected = item;
        _shown = Side.Bag;
        _sideShown = true;
        Do(() => _inventory.MarkSeen(item));
    }

    private ContentControl MakeTile(Item item, double size) => _views.MakeTile(item, size, () => Select(item), item == _selected && _shown == Side.Bag && _sideShown);

    // The menu. Each choice applies at once.

    private UIElement MakeMenu()
    {
        var page = new StackPanel().At(16, 14, 16, 16);
        var settings = _menu.Settings();
        page.Children.Add(Theme.Write("Name of your pet", Theme.Label));
        _name = new TextBox
        {
            Text = settings.PetName, MaxLength = Settings.MaxNameLength, FontSize = 16, Foreground = Theme.Text, CaretBrush = Theme.Text, Background = Theme.Field,
            BorderThickness = default, Padding = new Thickness(10, 8, 10, 8),
        }.At(top: 4, bottom: 14);
        AutomationProperties.SetName(_name, "Name of your pet");
        _name.LostKeyboardFocus += (_, _) => KeepName();
        _name.KeyDown += (_, e) => { if (e.Key == Key.Enter) KeepName(); };
        page.Children.Add(_name);

        page.Children.Add(Theme.Write("Screen it lives on", Theme.Label));
        var screens = SettingsWindow.ScreenChoices(settings.Screen);
        int current = Math.Max(0, screens.FindIndex(screen => screen.Name == settings.Screen));
        // One click goes to the next screen: the pet moves there at once.
        page.Children.Add(new FlatButton(screens[current].Text, () => Try(() =>
        {
            _menu.Apply(_menu.Settings() with { Screen = screens[(current + 1) % screens.Count].Name });
            if (IsVisible) DrawSide();
        }), Theme.Field)
        {
            IsHitTestVisible = screens.Count > 1, HorizontalContentAlignment = HorizontalAlignment.Left, FontWeight = FontWeights.Normal, FontSize = 16, Margin = new Thickness(0, 4, 0, 14),
        });

        page.Children.Add(Check("Sounds", settings.Sounds, on => _menu.Apply(_menu.Settings() with { Sounds = on })));
        page.Children.Add(Theme.Write("The pet is silent for now. Sounds will come later.", Theme.Quiet, 13).At(26));
        page.Children.Add(Check("Start with Windows", Autostart.IsOn, Autostart.Set));

        var buttons = new UniformGrid { Rows = 1, Margin = new Thickness(-4, 20, -4, 0) };
        buttons.Children.Add(new FlatButton(_menu.Paused() ? "Resume" : "Pause", () => { _menu.TogglePause(); if (IsVisible) DrawSide(); }) { Margin = new Thickness(4, 0, 4, 0) });
        buttons.Children.Add(new FlatButton("Quit", _menu.Quit) { Margin = new Thickness(4, 0, 4, 0) });
        page.Children.Add(buttons);

        var bottom = MakeStartOver().At(16, 0, 16, 16);
        DockPanel.SetDock(bottom, Dock.Bottom);
        return new DockPanel { LastChildFill = false, Children = { bottom, Docked(page) } };

        static UIElement Docked(UIElement element)
        {
            DockPanel.SetDock(element, Dock.Top);
            return element;
        }

        CheckBox Check(string text, bool on, Action<bool> set)
        {
            var box = new CheckBox { Content = text, IsChecked = on, Foreground = Theme.Text, FontSize = 15, VerticalContentAlignment = VerticalAlignment.Center, Cursor = Cursors.Hand }.At(top: 10);
            box.Click += (_, _) => Try(() => set(box.IsChecked == true));
            return box;
        }
    }

    private FrameworkElement MakeStartOver()
    {
        if (!_confirmStartOver)
        {
            return new FlatButton("Reset progress...", () => { _confirmStartOver = true; DrawSide(); }, Theme.Side, Theme.KeyOver)
            {
                Foreground = Theme.Down, BorderBrush = Theme.Line, IsEnabled = _menu.StartOver is not null,
            };
        }

        var cancel = new FlatButton("Cancel", () => { _confirmStartOver = false; DrawSide(); }) { Margin = new Thickness(0, 0, 4, 0) };
        var reset = new FlatButton("Erase and start over", () => Try(_menu.StartOver!), Theme.Down, Theme.Color("#FFB0AA")) { Foreground = Theme.Color("#1A0806"), Margin = new Thickness(4, 0, 0, 0) };
        return new Border
        {
            Background = Theme.Dark, BorderBrush = Theme.Down, BorderThickness = new Thickness(4, 0, 0, 0), Padding = new Thickness(14, 10, 14, 14),
            Child = new StackPanel
            {
                Children =
                {
                    Theme.Write("Erase all progress?", size: 17, bold: true),
                    Theme.Write($"{_menu.Settings().PetName} goes back to level 1 with its first equipment. Its {_progress.Level} levels, its {_inventory.Bag.Count + 5} items, its scrap, its cores and its credits are lost. This cannot be undone. Your settings stay.", Theme.Label).At(top: 4, bottom: 12),
                    new UniformGrid { Rows = 1, Children = { cancel, reset } },
                },
            },
        };
    }

    /// <summary>Saves the name when it changed. An empty one is ignored.</summary>
    private void KeepName()
    {
        if (_name?.Text.Trim() is not { Length: > 0 } name || name == _menu.Settings().PetName) return;
        Try(() => _menu.Apply(_menu.Settings() with { PetName = name }));
        DrawStats();
    }

    private void Try(Action action)
    {
        try { action(); }
        catch (Exception e) when (e is System.IO.IOException or UnauthorizedAccessException) { Say($"This could not be saved. {e.Message}", Theme.Down); }
    }
}
