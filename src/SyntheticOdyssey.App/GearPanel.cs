using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Documents;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Shapes;
using System.Windows.Threading;
using SyntheticOdyssey.Core;

namespace SyntheticOdyssey.App;

/// <summary>What the menu can do to the game.</summary>
internal sealed record MenuActions(Func<Settings> Settings, Action<Settings> Apply, Func<bool> Paused, Action TogglePause, Action Quit, Action? StartOver);

/// <summary>
/// The page of the pet: its stats and what it wears on the left, its bag and the menu on the right.
/// It can be dragged, and only takes the keyboard when it is clicked.
/// </summary>
internal sealed class GearPanel : PanelWindow
{
    private const double StatsWidth = 324, SideWidth = 452, Cut = 18;
    private static readonly string[] StatNames = ["Health", "Attack", "Defense", "Speed", "Luck"];
    private static readonly Brush Tile = Theme.Gradient("#465368", "#333D4E"), TileOver = Theme.Gradient("#55647C", "#3F4B5F"), Stage = Theme.Gradient("#232B37", "#12161D");

    private readonly Progress _progress;
    private readonly Inventory _inventory;
    private readonly MenuActions _menu;
    private readonly ItemPictures _pictures = new();
    private readonly Border _stats, _side;
    private readonly Border _message = new() { Background = Theme.Dark, BorderThickness = new Thickness(4, 0, 0, 0), Padding = new Thickness(12, 5, 14, 6), CornerRadius = new CornerRadius(4), HorizontalAlignment = HorizontalAlignment.Center, Visibility = Visibility.Hidden, MinHeight = 34 };
    private readonly DispatcherTimer _messageTimer = new() { Interval = TimeSpan.FromSeconds(5) };

    private Item? _selected;
    private bool _confirmRecycle, _confirmStartOver, _menuShown, _sideShown = true;
    private BitmapSource? _doll;
    private Outfit? _dollOutfit;
    private TextBox? _name;

    public GearPanel(Progress progress, Inventory inventory, MenuActions menu, bool showMenu) : base(takesKeyboard: true)
    {
        (_progress, _inventory, _menu, _menuShown) = (progress, inventory, menu, showMenu);
        FontFamily = Theme.Font;
        FontSize = 15;
        Foreground = Theme.Text;
        UseLayoutRounding = true;
        Typography.SetNumeralAlignment(this, FontNumeralAlignment.Tabular);

        _stats = new Border { Width = StatsWidth, Background = Theme.Dark, Padding = new Thickness(16, 12, 16, 16) };
        _stats.SizeChanged += (_, e) => _stats.Clip = Corners(e.NewSize, bottomLeft: true);
        _side = new Border { Width = SideWidth, Background = Theme.Side, BorderBrush = Theme.Color("#050709"), BorderThickness = new Thickness(2, 0, 0, 0) };
        _side.SizeChanged += (_, e) => _side.Clip = Corners(e.NewSize, bottomLeft: false);
        Content = new StackPanel
        {
            Children = { new StackPanel { Orientation = Orientation.Horizontal, Children = { _stats, _side } }, _message.At(top: 8) },
        };

        _messageTimer.Tick += (_, _) =>
        {
            _messageTimer.Stop();
            _message.Visibility = Visibility.Hidden;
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
        if (!_menuShown) DrawSide(); // the owner may be typing in the menu
    }

    public void ShowMenu()
    {
        _sideShown = _menuShown = true;
        DrawStats();
        DrawSide();
    }

    /// <summary>Tells what the pet just found.</summary>
    public void Announce(Find find)
    {
        if (find.Item is not { } item)
        {
            Say($"Found: {find.Scrap} scrap{(find.Cores > 0 ? $", {Cores(find.Cores)}" : "")}", Theme.Glow);
            return;
        }
        string text = find.Equipped ? $"{item.Name} found and equipped" : $"Found: {item.Name}, {Theme.NameOf(item.Rarity)}";
        if (find.Recycled is { } recycled) text += $". Bag full: {(recycled == item ? "it was" : recycled.Name)} recycled";
        Say(text, Theme.Of(item.Rarity));
    }

    public void Say(string text, Brush color)
    {
        _message.Child = Theme.Write(text);
        _message.BorderBrush = color;
        _message.Visibility = Visibility.Visible;
        _messageTimer.Stop();
        _messageTimer.Start();
    }

    private static Geometry Corners(Size size, bool bottomLeft)
    {
        double w = size.Width, h = size.Height;
        Point[] points = bottomLeft ? [new(0, 0), new(w, 0), new(w, h), new(Cut, h), new(0, h - Cut)] : [new(0, 0), new(w - Cut, 0), new(w, Cut), new(w, h), new(0, h)];
        var shape = new StreamGeometry();
        using (var context = shape.Open())
        {
            context.BeginFigure(points[0], isFilled: true, isClosed: true);
            context.PolyLineTo(points[1..], isStroked: false, isSmoothJoin: false);
        }
        shape.Freeze();
        return shape;
    }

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

        int[] own = Values(_progress.Stats), total = Values(_inventory.Total(_progress.Stats));
        var table = new Grid { ColumnDefinitions = { new ColumnDefinition(), new ColumnDefinition { Width = GridLength.Auto }, new ColumnDefinition { Width = new GridLength(62) } } }.At(top: 5, bottom: 10);
        for (int i = 0; i < own.Length; i++)
            AddRow(table, 1.5, Theme.Write(StatNames[i], Theme.Label), Theme.Write($"{total[i]}", bold: true), Theme.Write(total[i] > own[i] ? $"+{total[i] - own[i]}" : "", Theme.Up));
        page.Children.Add(table);

        page.Children.Add(new FlatButton(_sideShown ? "Hide inventory" : "Inventory and menu", () =>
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

        var tabs = new StackPanel { Orientation = Orientation.Horizontal, Children = { Tab("Inventory", false), Tab("Menu", true) } };
        var close = new FlatButton("×", Close, Brushes.Transparent) { FontSize = 26, Width = 36, Padding = new Thickness(0, -4, 0, 0) }.At(right: 8);
        AutomationProperties.SetName(close, "Close");
        var top = Theme.Ends(tabs, close).At(14, 12, 14);
        DockPanel.SetDock(top, Dock.Top);
        _side.Child = new DockPanel { Children = { top, _menuShown ? MakeMenu() : MakeInventory() } };

        FlatButton Tab(string text, bool menu) => new(text, () =>
        {
            _menuShown = menu;
            _confirmStartOver = _confirmRecycle = false;
            DrawSide();
        }, _menuShown == menu ? Theme.Color("#2F3A4A") : Brushes.Transparent) { MinHeight = 36, Margin = new Thickness(0, 0, 4, 0), Foreground = _menuShown == menu ? Theme.Text : Theme.Label };
    }

    private UIElement MakeInventory()
    {
        var bag = _inventory.Bag;
        var purse = new StackPanel { Orientation = Orientation.Horizontal, Children = { Amount(Theme.ScrapIcon(16), _inventory.Scrap, "Scrap"), Amount(Theme.CoreIcon(17), _inventory.Cores, "Cores") } };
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

        static StackPanel Amount(UIElement icon, int amount, string name) => new StackPanel
        {
            Orientation = Orientation.Horizontal,
            Children = { icon, Theme.Write($"{amount}", bold: true).At(6, 0, 5), Theme.Write(name, Theme.Quiet) },
        }.At(right: 18);
    }

    private UIElement MakeDetail(Item item)
    {
        bool worn = _inventory.Worn.Contains(item), max = item.FullyUpgraded;
        var now = _inventory[item.Slot];

        var title = Theme.Write(Titled(item), size: 19);
        title.FontWeight = FontWeights.Bold;
        var rarity = new StackPanel { Orientation = Orientation.Horizontal, Children = { Theme.Pips(item.Rarity), Theme.Write(Theme.NameOf(item.Rarity), Theme.Of(item.Rarity), bold: true).At(5) } };
        ((FrameworkElement)rarity.Children[0]).VerticalAlignment = VerticalAlignment.Center;
        var about = new StackPanel { Children = { title, rarity, Theme.Write(worn ? "Equipped" : $"Replaces: {Titled(now)}", Theme.Quiet, 13) } }.At(14);
        if (item.Weapon is { } weapon) about.Children.Add(Theme.Write($"{weapon.SpecialName}: {weapon.SpecialText}", Theme.Label, 13));
        if (item.Skill is { } skill)
            about.Children.Add(Theme.Write($"{SkillInfo.Of(skill).Name}: {SkillInfo.Describe(skill, item.Rarity)}. Recharges in {SkillInfo.Of(skill).Delays[(int)item.Rarity]} s of fight", Theme.Label, 13));
        if (item.Locked) about.Children.Add(Theme.Write("Locked: kept until you unlock it", Theme.Quiet, 13));
        var picture = MakeTile(item, 92, button: false);
        DockPanel.SetDock(picture, Dock.Left);
        var head = new DockPanel { Children = { picture, about } };

        // For a worn piece, what the next upgrade gives. For another one, what changes with it.
        int[] before = Values(now.Stats), after = Values(!worn ? item.Stats : max ? item.Stats : item.StatsAt(item.Upgrade + 1));
        var table = new Grid { ColumnDefinitions = { new ColumnDefinition { Width = new GridLength(1.1, GridUnitType.Star) }, new ColumnDefinition { Width = new GridLength(0.7, GridUnitType.Star) }, new ColumnDefinition { Width = new GridLength(1.2, GridUnitType.Star) }, new ColumnDefinition { Width = new GridLength(0.9, GridUnitType.Star) } } }.At(top: 8);
        AddRow(table, 1, Theme.Write(""), Theme.Write("Now", Theme.Quiet, 13), Theme.Write(worn ? max ? "Max level" : "Upgraded" : "With this item", Theme.Quiet, 13), Theme.Write("Change", Theme.Quiet, 13));
        for (int i = 0; i < before.Length; i++)
        {
            if (before[i] == 0 && after[i] == 0) continue;
            int change = after[i] - before[i];
            AddRow(table, 1.5, Theme.Write(StatNames[i], Theme.Label), Theme.Write(Number(before[i]), bold: true), Theme.Write(worn && max ? "–" : Number(after[i]), bold: true),
                Theme.Write(change > 0 ? $"▲ {change}" : change < 0 ? $"▼ {-change}" : "=", change > 0 ? Theme.Up : change < 0 ? Theme.Down : null, bold: true));
        }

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
            string gain = item.RecycledCores > 0 ? $"+{Cores(item.RecycledCores)}" : $"+{item.RecycledScrap} scrap";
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

        static string Number(int value) => value == 0 ? "–" : $"{value}";
        static string Titled(Item item) => item.Name + (item.Upgrade > 0 ? $" +{item.Upgrade}" : "");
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
        _menuShown = false;
        _sideShown = true;
        Do(() => _inventory.MarkSeen(item));
    }

    /// <param name="size">In a grid, NaN takes the size of the cell.</param>
    private ContentControl MakeTile(Item item, double size, bool button = true)
    {
        var picture = new Image { Source = _pictures[item], Margin = new Thickness(2) };
        RenderOptions.SetBitmapScalingMode(picture, BitmapScalingMode.HighQuality);
        var face = new Grid { Children = { picture, Theme.Pips(item.Rarity).At(4, 3) } };
        face.Children.Add(new Border { Height = 4, Background = Theme.Of(item.Rarity), VerticalAlignment = VerticalAlignment.Bottom, CornerRadius = new CornerRadius(0, 0, 3, 3) });
        if (item.Upgrade > 0)
        {
            var level = Theme.Write($"+{item.Upgrade}", size: 13, bold: true).At(right: 4);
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
        if (!button) return new ContentControl { Width = size, Height = size, Focusable = false, Content = new Border { Background = Tile, CornerRadius = new CornerRadius(4), Child = face } };

        var tile = new FlatButton(face, () => Select(item), Tile, TileOver)
        {
            Width = size, Height = size, MinHeight = 0, Padding = default, HorizontalContentAlignment = HorizontalAlignment.Stretch, VerticalContentAlignment = VerticalAlignment.Stretch,
            BorderBrush = item == _selected && !_menuShown && _sideShown ? Theme.Text : null,
        };
        AutomationProperties.SetName(tile, $"{item.Name}, {Theme.NameOf(item.Rarity)}{(item.Locked ? ", locked" : "")}{(item.IsNew ? ", new" : "")}");
        return tile;
    }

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
                    Theme.Write($"{_menu.Settings().PetName} goes back to level 1 with its first equipment. Its {_progress.Level} levels, its {_inventory.Bag.Count + 5} items, its scrap and its cores are lost. This cannot be undone. Your settings stay.", Theme.Label).At(top: 4, bottom: 12),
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

    private static string Cores(int count) => count == 1 ? "1 core" : $"{count} cores";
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
