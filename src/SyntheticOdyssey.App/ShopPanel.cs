using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Documents;
using System.Windows.Input;
using System.Windows.Media;
using SyntheticOdyssey.Core;

namespace SyntheticOdyssey.App;

/// <summary>The shop of the merchant: what it sells on one page, and the bag of the pet on the other. Closing it does not send the merchant away.</summary>
internal sealed class ShopPanel : PanelWindow
{
    private const double PanelWidth = 500, Side = 18, ListHeight = 296, Row = 74;
    private const int Columns = 7;

    private readonly MerchantEvent _merchant;
    private readonly Inventory _inventory;
    private readonly ItemViews _views = new();
    private readonly Border _page = new() { Width = PanelWidth, Background = Theme.Side };
    private readonly Message _message = new();
    private readonly TextBlock _time = Theme.Write("", Theme.Label);

    private Offer _offer;
    private Item? _item;
    private bool _selling, _confirmSale;
    private int _drawn, _second = -1, _boostMinutes;

    public ShopPanel(MerchantEvent merchant, Inventory inventory) : base(takesKeyboard: true)
    {
        (_merchant, _inventory, _offer) = (merchant, inventory, merchant.Offers[0]);
        FontFamily = Theme.Font;
        FontSize = 15;
        Foreground = Theme.Text;
        UseLayoutRounding = true;
        Typography.SetNumeralAlignment(this, FontNumeralAlignment.Tabular);
        _page.SizeChanged += (_, e) => _page.Clip = Theme.Corners(e.NewSize, topRight: true, bottomLeft: true);
        Content = new StackPanel { Children = { _page, _message.At(top: 8) } };
        KeyDown += (_, e) => { if (e.Key == Key.Escape) Close(); };
        Closed += (_, _) => merchant.Browsing = false;
        merchant.Browsing = true;
        Draw();
    }

    public MerchantEvent Merchant => _merchant;

    /// <summary>To call often: it only draws what changed.</summary>
    public void Update()
    {
        if (_drawn != _inventory.Version || _boostMinutes != ItemViews.BoostMinutes(_inventory)) Draw();
        int second = (int)Math.Ceiling(_merchant.TimeLeft);
        if (second == _second) return;
        _second = second;
        _time.Text = second > 0 ? $"Leaves in {second / 60}:{second % 60:00}" : "Waiting for you";
    }

    private void Draw()
    {
        _drawn = _inventory.Version;
        _boostMinutes = ItemViews.BoostMinutes(_inventory);

        var title = Theme.Write("Merchant", size: 22);
        title.FontWeight = FontWeights.Bold;
        var close = new FlatButton("×", Close, Brushes.Transparent) { FontSize = 26, Width = 36, MinHeight = 36, Padding = new Thickness(0, -4, 0, 0) }.At(8);
        AutomationProperties.SetName(close, "Close");
        _time.VerticalAlignment = VerticalAlignment.Center;
        (_time.Parent as Panel)?.Children.Remove(_time);
        var top = Theme.Ends(title, new StackPanel { Orientation = Orientation.Horizontal, Children = { _time, close } }).At(Side, 12, Side - 4);

        var tabs = new StackPanel { Orientation = Orientation.Horizontal, Children = { Tab("Buy", false), Tab("Sell", true) } };
        var bar = Theme.Ends(tabs, ItemViews.Amount(Theme.CreditIcon(22), _inventory.Credits, "Credits", 19)).At(Side - 4, 6, Side, 10);

        var page = new StackPanel { Children = { top, bar, new Border { Height = ListHeight, Child = _selling ? MakeBag() : MakeOffers() }.At(Side - 3, 0, Side - 3) } };
        if (ItemViews.Boosts(_inventory) is { } boosts) page.Children.Add(boosts.At(Side, 4, Side));
        page.Children.Add(new Border { Background = Theme.Dark, Padding = new Thickness(Side, 14, Side, Side), MinHeight = 304, Child = _selling ? MakeSale() : MakeOffer() }.At(top: 8));
        _page.Child = page;

        FlatButton Tab(string text, bool selling) => new(text, () =>
        {
            (_selling, _confirmSale) = (selling, false);
            Draw();
        }, _selling == selling ? Theme.Color("#2F3A4A") : Brushes.Transparent) { MinHeight = 36, Padding = new Thickness(16, 0, 16, 0), Margin = new Thickness(0, 0, 4, 0), Foreground = _selling == selling ? Theme.Text : Theme.Label };
    }

    // What it sells.

    private StackPanel MakeOffers()
    {
        var list = new StackPanel();
        foreach (var offer in _merchant.Offers)
        {
            var name = Theme.Write(NameOf(offer), offer.Item is { } item ? Theme.Of(item.Rarity) : null, 17, bold: true);
            string kind = offer.Item is { } piece ? $"{Theme.NameOf(piece.Rarity)} {(piece.Weapon?.Name ?? piece.Slot.ToString()).ToLowerInvariant()}" : offer.Boost is { } boost ? $"{BoostInfo.Of(boost).Text} for 1 hour" : "Rare material";
            var words = new StackPanel { VerticalAlignment = VerticalAlignment.Center, Children = { name, Theme.Write(kind, Theme.Label, 14) } }.At(14);
            FrameworkElement price = offer.Sold ? Theme.Write("Sold", Theme.Label, 17, bold: true) : ItemViews.Amount(Theme.CreditIcon(18), offer.Price, size: 18, color: _inventory.Credits < offer.Price ? Theme.Down : null);
            price.VerticalAlignment = VerticalAlignment.Center;
            var picture = PictureOf(offer, 60);
            DockPanel.SetDock(picture, Dock.Left);
            DockPanel.SetDock(price, Dock.Right);
            var row = new FlatButton(new DockPanel { Children = { picture, price, words } }, () =>
            {
                _offer = offer;
                Draw();
            }, Theme.Color("#222A36"), Theme.Color("#2A3443"))
            {
                Height = Row - 6, Margin = new Thickness(0, 0, 0, 6), Padding = new Thickness(3, 2, 14, 2), HorizontalContentAlignment = HorizontalAlignment.Stretch,
                BorderBrush = offer == _offer ? Theme.Text : null, Opacity = offer.Sold ? 0.5 : 1,
            };
            AutomationProperties.SetName(row, $"{NameOf(offer)}, {(offer.Sold ? "sold" : ItemViews.Credits(offer.Price))}");
            list.Children.Add(row);
        }
        return list;
    }

    private DockPanel MakeOffer()
    {
        int missing = _offer.Price - _inventory.Credits;
        var buy = new FlatButton(_offer.Sold ? "Sold" : missing > 0 ? $"{ItemViews.Credits(missing)} short" : $"Buy for {ItemViews.Credits(_offer.Price)}", Buy, Theme.Glow, Theme.GlowOver) { Foreground = Theme.Ink };
        buy.IsEnabled = _merchant.CanBuy(_offer);
        if (_offer.Item is { } item) return MakeDetail(item, Replaces(item), buy);

        string text = _offer.Boost is { } boost
            ? $"{BoostInfo.Of(boost).Text}. One hour of play: it waits while the pet is away.{(_inventory.BoostLeft(boost) > 0 ? " Already on: this adds one hour." : "")}"
            : "The merchant finds them where the pet cannot go. Keep them for the abilities of the pet.";
        return Stack(PictureOf(_offer, 88), new StackPanel { Children = { Theme.Write(NameOf(_offer), size: 19, bold: true), Theme.Write(text, Theme.Label, 14) } }, null, buy);
    }

    private void Buy()
    {
        if (_merchant.Buy(_offer) is not { } find) return;
        string text = find.Item is not { } item ? _offer.Boost is null ? $"{NameOf(_offer)} bought" : $"{NameOf(_offer)} is on" : $"{item.Name} {(find.Equipped ? "bought and equipped" : "is in your bag")}";
        if (find.Recycled is { } recycled) text += $". Bag full: {recycled.Name} recycled";
        _message.Say(text, find.Item is { } bought ? Theme.Of(bought.Rarity) : Theme.Glow);
        Draw();
    }

    private static string NameOf(Offer offer) => offer.Item?.Name ?? (offer.Boost is { } boost ? BoostInfo.Of(boost).Name : ItemViews.Cores(offer.Cores));

    private ContentControl PictureOf(Offer offer, double size) =>
        offer.Item is { } item ? _views.MakeTile(item, size) : ItemViews.Still(offer.Boost is { } boost ? Theme.BoostIcon(boost, size * 0.84) : Theme.CoreIcon(size * 0.6), size);

    // What it buys.

    private ScrollViewer MakeBag()
    {
        var bag = _inventory.Bag;
        if (_item is null || !bag.Contains(_item)) (_item, _confirmSale) = (bag.FirstOrDefault(item => !item.Locked) ?? bag.FirstOrDefault(), false); // never confirms the sale of another one
        var grid = new UniformGrid { Columns = Columns };
        foreach (var item in bag)
        {
            var tile = _views.MakeTile(item, double.NaN, () =>
            {
                (_item, _confirmSale) = (item, false);
                Draw();
            }, item == _item);
            tile.Margin = new Thickness(2.5);
            grid.Children.Add(tile);
        }
        int cells = Math.Max(4 * Columns, (bag.Count + Columns - 1) / Columns * Columns);
        for (int i = bag.Count; i < cells; i++) grid.Children.Add(new Border { Background = Theme.Empty, CornerRadius = new CornerRadius(4), Margin = new Thickness(2.5) });
        grid.Height = cells / Columns * (PanelWidth - 2 * Side + 6) / Columns;
        return new ScrollViewer { Content = grid, VerticalScrollBarVisibility = cells > 4 * Columns ? ScrollBarVisibility.Auto : ScrollBarVisibility.Disabled };
    }

    private FrameworkElement MakeSale()
    {
        if (_item is not { } item) return Theme.Write("The bag is empty.", Theme.Quiet);
        string price = ItemViews.Credits(item.SellPrice);
        var sell = _confirmSale ? new FlatButton($"Confirm: sell for {price}", () => Sell(item), Theme.Down, Theme.Color("#FFB0AA")) { Foreground = Theme.Color("#1A0806") }
            : new FlatButton(item.Locked ? "Locked" : $"Sell for {price}", () =>
            {
                // A piece that is worth something needs a second click.
                if (item.Rarity < Rarity.VeryRare) Sell(item);
                else
                {
                    _confirmSale = true;
                    Draw();
                }
            }, Theme.Glow, Theme.GlowOver) { Foreground = Theme.Ink };
        sell.IsEnabled = !item.Locked;
        return MakeDetail(item, item.Locked ? "Locked: unlock it in your inventory to sell it" : Replaces(item), sell);
    }

    private void Sell(Item item)
    {
        int place = _inventory.Bag.TakeWhile(other => other != item).Count(), price = item.SellPrice;
        _confirmSale = false;
        if (_merchant.Sell(item))
        {
            _item = _inventory.Bag.Count > 0 ? _inventory.Bag[Math.Min(place, _inventory.Bag.Count - 1)] : null;
            _message.Say($"{item.Name} sold for {ItemViews.Credits(price)}", Theme.Of(item.Rarity));
        }
        Draw();
    }

    private string Replaces(Item item) => $"Replaces: {ItemViews.Titled(_inventory[item.Slot])}";

    private DockPanel MakeDetail(Item item, string about, FlatButton button)
    {
        var words = ItemViews.MakeTitle(item, about);
        if (item.Skill is { } skill) words.Children.Add(Theme.Write($"{SkillInfo.Of(skill).Name}: {SkillInfo.Describe(skill, item.Rarity)}", Theme.Label, 13));
        return Stack(_views.MakeTile(item, 88), words, ItemViews.Compare(_inventory[item.Slot].Stats, item.Stats, "With this item"), button);
    }

    private static DockPanel Stack(FrameworkElement picture, FrameworkElement words, FrameworkElement? table, FlatButton button)
    {
        button.VerticalAlignment = VerticalAlignment.Bottom;
        picture.VerticalAlignment = VerticalAlignment.Top;
        DockPanel.SetDock(picture, Dock.Left);
        var head = new DockPanel { Children = { picture, words.At(14) } };
        DockPanel.SetDock(head, Dock.Top);
        var page = new DockPanel { Children = { head } };
        if (table is not null)
        {
            DockPanel.SetDock(table, Dock.Top);
            page.Children.Add(table);
        }
        page.Children.Add(button.At(top: 12));
        return page;
    }
}
