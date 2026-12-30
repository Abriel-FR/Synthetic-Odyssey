using Microsoft.Win32;

namespace SyntheticOdyssey.App;

/// <summary>Starting with Windows, for the current user only.</summary>
internal static class Autostart
{
    private const string Key = @"Software\Microsoft\Windows\CurrentVersion\Run", Name = "SyntheticOdyssey";

    private static string Command => $"\"{Environment.ProcessPath}\"";

    public static bool IsOn
    {
        get
        {
            using var key = Registry.CurrentUser.OpenSubKey(Key);
            return key?.GetValue(Name) is not null;
        }
    }

    public static void Set(bool on)
    {
        using var key = Registry.CurrentUser.CreateSubKey(Key);
        if (on) key.SetValue(Name, Command);
        else key.DeleteValue(Name, throwOnMissingValue: false);
    }

    /// <summary>Follows the program when its folder was moved.</summary>
    public static void Refresh()
    {
        if (IsOn) Set(true);
    }
}
