using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using SyntheticOdyssey.Core;

namespace SyntheticOdyssey.App;

/// <summary>Shown at the first launch, then from the icon next to the clock.</summary>
internal sealed class SettingsWindow : Window
{
    private static readonly Brush Ink = new SolidColorBrush(Color.FromRgb(0x0D, 0x11, 0x19)), Quiet = new SolidColorBrush(Color.FromRgb(0x5A, 0x66, 0x78));

    private readonly Settings _current;
    private readonly Action<Settings> _save;
    private readonly TextBox _name;
    private readonly ComboBox _screen;
    private readonly CheckBox _sounds, _autostart;

    /// <summary>True once the choices were saved, false when the window was closed without saving.</summary>
    public bool Saved { get; private set; }

    /// <param name="save">Keeps the choices. When it fails, the window stays open and says why.</param>
    public SettingsWindow(Settings current, bool firstLaunch, Action<Settings> save)
    {
        _current = current;
        _save = save;
        Title = firstLaunch ? "Welcome to Synthetic Odyssey" : "Synthetic Odyssey settings";
        Width = 400;
        SizeToContent = SizeToContent.Height;
        ResizeMode = ResizeMode.CanMinimize;
        WindowStartupLocation = WindowStartupLocation.CenterScreen;
        Background = new SolidColorBrush(Color.FromRgb(0xF4, 0xF7, 0xFB));
        Foreground = Ink;
        FontSize = 14;

        _name = new TextBox { Text = current.PetName, MaxLength = Settings.MaxNameLength, Padding = new Thickness(6, 5, 6, 5) };
        _screen = new ComboBox { Padding = new Thickness(8, 6, 8, 6) };
        FillScreens();
        _sounds = new CheckBox { Content = "Sounds", IsChecked = current.Sounds, Margin = new Thickness(0, 18, 0, 0) };
        _autostart = new CheckBox { Content = "Start with Windows", IsChecked = Autostart.IsOn, Margin = new Thickness(0, 12, 0, 0) };

        var ok = new Button { Content = firstLaunch ? "Start" : "Save", IsDefault = true, MinWidth = 96, Padding = new Thickness(12, 6, 12, 6) };
        var cancel = new Button { Content = firstLaunch ? "Quit" : "Cancel", MinWidth = 96, Padding = new Thickness(12, 6, 12, 6), Margin = new Thickness(8, 0, 0, 0) };
        ok.Click += (_, _) => Save();
        cancel.Click += (_, _) => Close();
        _name.TextChanged += (_, _) => ok.IsEnabled = _name.Text.Trim().Length > 0;
        KeyDown += (_, e) => { if (e.Key == Key.Escape) Close(); };

        var buttons = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right, Margin = new Thickness(0, 24, 0, 0) };
        buttons.Children.Add(ok);
        buttons.Children.Add(cancel);

        var page = new StackPanel { Margin = new Thickness(24, 16, 24, 20) };
        if (firstLaunch) page.Children.Add(new Portrait());
        page.Children.Add(Label("_Name of your pet", _name));
        page.Children.Add(_name);
        page.Children.Add(Label("S_creen it lives on", _screen));
        page.Children.Add(_screen);
        page.Children.Add(_sounds);
        page.Children.Add(new TextBlock { Text = "The pet is silent for now. Sounds will come later.", FontSize = 12, Foreground = Quiet, Margin = new Thickness(20, 2, 0, 0) });
        page.Children.Add(_autostart);
        page.Children.Add(buttons);
        Content = page;

        Loaded += (_, _) => { _name.Focus(); _name.SelectAll(); };
    }

    private void FillScreens()
    {
        // The main screen has no name in the save, so that the pet follows it if it changes.
        int number = 0;
        foreach (var screen in Screens.All())
        {
            string size = $"{screen.Bounds.Width} × {screen.Bounds.Height}";
            AddScreen($"Screen {++number}, {size}{(screen.IsMain ? " (main)" : "")}", screen.IsMain ? "" : screen.Name);
        }
        if (_screen.SelectedItem is null) AddScreen("The screen chosen before (unplugged)", _current.Screen);
    }

    private void AddScreen(string text, string name)
    {
        var item = new ComboBoxItem { Content = text, Tag = name };
        _screen.Items.Add(item);
        if (name == _current.Screen) _screen.SelectedItem = item;
    }

    private void Save()
    {
        try
        {
            Autostart.Set(_autostart.IsChecked == true);
            _save(_current with
            {
                PetName = _name.Text.Trim(),
                Screen = (string)((ComboBoxItem)_screen.SelectedItem).Tag,
                Sounds = _sounds.IsChecked == true,
            });
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            MessageBox.Show(this, $"The settings could not be saved.\n\n{e.Message}", Title, MessageBoxButton.OK, MessageBoxImage.Warning);
            return;
        }
        Saved = true;
        Close();
    }

    private static Label Label(string text, Control target) =>
        new() { Content = text, Target = target, Foreground = Ink, Padding = new Thickness(0, 14, 0, 5) };

    /// <summary>The pet saying hello.</summary>
    private sealed class Portrait : FrameworkElement
    {
        private const double Unit = 0.42;

        public Portrait() => Height = 330 * Unit;

        protected override void OnRender(DrawingContext dc)
        {
            var pose = new PetPose
            {
                Stretch = 1, NearThigh = 8, NearKnee = 4, FarThigh = -9, FarKnee = 4,
                NearArm = 12, NearElbow = -25, FarArm = -130, FarElbow = -30, Expression = Expression.Happy,
            };
            dc.PushTransform(new MatrixTransform(Unit, 0, 0, Unit, ActualWidth / 2, 326 * Unit));
            new SimpleSkin().Draw(dc, pose);
            dc.Pop();
        }
    }
}
