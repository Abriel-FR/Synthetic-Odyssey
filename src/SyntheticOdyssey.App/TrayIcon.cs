using System.Runtime.InteropServices;
using static SyntheticOdyssey.App.NativeMethods;

namespace SyntheticOdyssey.App;

/// <summary>The icon next to the clock. Its clicks reach the owner window as <see cref="Message"/>.</summary>
internal sealed class TrayIcon : IDisposable
{
    public const int Message = 0x8001; // WM_APP + 1

    /// <summary>Sent to every window when the taskbar starts again and has lost its icons.</summary>
    public static readonly int TaskbarCreated = (int)RegisterWindowMessageW("TaskbarCreated");

    private NotifyIconData _data;

    public TrayIcon(nint owner, string text)
    {
        const int applicationIcon = 32512;
        nint icon = LoadImageW(GetModuleHandleW(null), applicationIcon, 1, GetSystemMetrics(49), GetSystemMetrics(50), 0);
        _data = new NotifyIconData
        {
            Size = Marshal.SizeOf<NotifyIconData>(),
            Window = owner,
            Id = 1,
            Flags = 1 | 2 | 4, // message, icon and text
            CallbackMessage = Message,
            Icon = icon != 0 ? icon : LoadIconW(0, applicationIcon),
            Text = text,
        };
        Add();
    }

    public void Add() => Shell_NotifyIconW(0, ref _data);

    public void SetText(string text)
    {
        _data.Text = text;
        Shell_NotifyIconW(1, ref _data);
    }

    public void Dispose() => Shell_NotifyIconW(2, ref _data);
}
