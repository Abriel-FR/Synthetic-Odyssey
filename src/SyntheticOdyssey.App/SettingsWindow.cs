using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using SyntheticOdyssey.Core;

namespace SyntheticOdyssey.App;

/// <summary>Shown at the first launch only. After that, the settings are in the menu of the pet.</summary>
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
    public SettingsWindow(Settings current, Action<Settings> save)
    {
        _current = current;
        _save = save;
        Title = "Welcome to Synthetic Odyssey";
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

        var ok = new Button { Content = "Start", IsDefault = true, MinWidth = 96, Padding = new Thickness(12, 6, 12, 6) };
        var cancel = new Button { Content = "Quit", MinWidth = 96, Padding = new Thickness(12, 6, 12, 6), Margin = new Thickness(8, 0, 0, 0) };
        ok.Click += (_, _) => Save();
        cancel.Click += (_, _) => Close();
        _name.TextChanged += (_, _) => ok.IsEnabled = _name.Text.Trim().Length > 0;
        KeyDown += (_, e) => { if (e.Key == Key.Escape) Close(); };

        var buttons = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right, Margin = new Thickness(0, 24, 0, 0) };
        buttons.Children.Add(ok);
        buttons.Children.Add(cancel);

        var page = new StackPanel { Margin = new Thickness(24, 16, 24, 20) };
        page.Children.Add(Portrait());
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
        foreach (var (text, name) in ScreenChoices(_current.Screen))
        {
            var item = new ComboBoxItem { Content = text, Tag = name };
            _screen.Items.Add(item);
            if (name == _current.Screen) _screen.SelectedItem = item;
        }
    }

    /// <summary>The screens, with their name in the save.</summary>
    public static List<(string Text, string Name)> ScreenChoices(string current)
    {
        // The main screen has no name in the save, so that the pet follows it if it changes.
        var choices = new List<(string Text, string Name)>();
        foreach (var screen in Screens.All())
        {
            string size = $"{screen.Bounds.Width} × {screen.Bounds.Height}";
            choices.Add(($"Screen {choices.Count + 1}, {size}{(screen.IsMain ? " (main)" : "")}", screen.IsMain ? "" : screen.Name));
        }
        if (!choices.Exists(choice => choice.Name == current)) choices.Add(("The screen chosen before (unplugged)", current));
        return choices;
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

    /// <summary>The pet, happy to be there.</summary>
    private static Image Portrait() =>
        new() { Source = SpriteSheet.Load("Pet").Picture("happyR", 0), Height = SpriteSheet.PetHeight, Stretch = Stretch.Uniform };
}
