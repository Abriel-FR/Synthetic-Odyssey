<#
Throws and breaks the props of running pets, and fails when one of them stays whole.
It moves the mouse, so it is made for the machine that builds the release.
Start each pet with --idle and the option of a place, such as --alley: its props then come at once.
#>
param([Parameter(Mandatory)][Diagnostics.Process[]]$Pets)

Add-Type @'
using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using System.Text;

public static class Sprites
{
    private delegate bool EnumProc(IntPtr window, IntPtr parameter);
    [StructLayout(LayoutKind.Sequential)] private struct Rect { public int Left, Top, Right, Bottom; }
    [DllImport("user32.dll")] private static extern bool EnumWindows(EnumProc callback, IntPtr parameter);
    [DllImport("user32.dll")] private static extern uint GetWindowThreadProcessId(IntPtr window, out uint process);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] private static extern int GetClassNameW(IntPtr window, StringBuilder name, int size);
    [DllImport("user32.dll")] private static extern bool GetWindowRect(IntPtr window, out Rect rect);
    [DllImport("user32.dll")] private static extern bool SetCursorPos(int x, int y);
    [DllImport("user32.dll")] private static extern bool PostMessageW(IntPtr window, uint message, IntPtr w, IntPtr l);
    [DllImport("user32.dll")] public static extern bool IsWindow(IntPtr window);

    /// <summary>The pet and its props: all of them are windows of this class.</summary>
    public static IntPtr[] Of(int process)
    {
        var found = new List<IntPtr>();
        EnumWindows((window, _) =>
        {
            uint owner;
            var name = new StringBuilder(64);
            GetWindowThreadProcessId(window, out owner);
            GetClassNameW(window, name, name.Capacity);
            if (owner == process && name.ToString() == "SyntheticOdysseySprite") found.Add(window);
            return true;
        }, IntPtr.Zero);
        return found.ToArray();
    }

    private static void Post(IntPtr window, uint message) { PostMessageW(window, message, IntPtr.Zero, IntPtr.Zero); }

    public static void Click(IntPtr window) { Post(window, 0x201); Post(window, 0x202); }

    /// <summary>Takes the window by its middle, and lets go of it while the mouse goes up fast.</summary>
    public static void Throw(IntPtr window)
    {
        Rect rect;
        if (!GetWindowRect(window, out rect)) return;
        int x = (rect.Left + rect.Right) / 2, y = (rect.Top + rect.Bottom) / 2;
        SetCursorPos(x, y);
        Post(window, 0x201);
        System.Threading.Thread.Sleep(100);
        for (int i = 1; i <= 10; i++)
        {
            SetCursorPos(x + i * 12, y - i * 24);
            Post(window, 0x200);
            System.Threading.Thread.Sleep(30);
        }
        Post(window, 0x202);
    }
}
'@

$failed = foreach ($pet in $Pets) {
    # One window for the pet, and three for its props. Without its outfit, the pet first gets dressed, which takes a while on a busy machine.
    $clock = [Diagnostics.Stopwatch]::StartNew()
    do { Start-Sleep -Milliseconds 500; $windows = [Sprites]::Of($pet.Id) } until ($windows.Count -ge 4 -or $clock.Elapsed.TotalSeconds -gt 60)
    $waited = $clock.Elapsed.TotalSeconds
    Start-Sleep -Seconds 2 # the pictures of the last prop, and its arrival

    foreach ($window in $windows) { [Sprites]::Throw($window); Start-Sleep -Milliseconds 300 }
    Start-Sleep -Seconds 7 # about 2 s of flight, then 2.3 s for a broken prop to fade away
    $thrown = @($windows | Where-Object { -not [Sprites]::IsWindow($_) }).Count
    foreach ($i in 1..4) {
        foreach ($window in $windows) { if ([Sprites]::IsWindow($window)) { [Sprites]::Click($window) } }
        Start-Sleep -Milliseconds 700
    }
    Start-Sleep -Seconds 3
    $gone = @($windows | Where-Object { -not [Sprites]::IsWindow($_) }).Count

    "Pet $($pet.Id): $($windows.Count) windows after $([int]$waited) s, $thrown props broken by a throw, $gone in all, stopped $($pet.HasExited)" | Out-Host
    if ($pet.HasExited -or $windows.Count -lt 4 -or $thrown -lt 2 -or $gone -lt 3) { $pet.Id }
}
if ($failed) { throw "The props of these pets did not break as expected: $failed" }
