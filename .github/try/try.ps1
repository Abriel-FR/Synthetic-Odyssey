Get-Item publish\* | Format-Table Name, Length
Set-DisplayResolution -Width 1920 -Height 1080 -Force -ErrorAction Continue
Add-Type -AssemblyName System.Drawing, System.Windows.Forms
Add-Type @'
using System; using System.Runtime.InteropServices; using System.Text; using System.Collections.Generic;
public static class W {
  public delegate bool Cb(IntPtr h, IntPtr l);
  [StructLayout(LayoutKind.Sequential)] public struct R { public int L, T, Rr, B; }
  [DllImport("user32.dll")] static extern bool EnumWindows(Cb c, IntPtr l);
  [DllImport("user32.dll")] static extern uint GetWindowThreadProcessId(IntPtr h, out uint p);
  [DllImport("user32.dll")] static extern bool IsWindowVisible(IntPtr h);
  [DllImport("user32.dll")] public static extern bool GetWindowRect(IntPtr h, out R r);
  [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern int GetClassNameW(IntPtr h, StringBuilder s, int n);
  [DllImport("user32.dll")] public static extern bool SetCursorPos(int x, int y);
  [DllImport("user32.dll")] public static extern void mouse_event(uint f, int x, int y, uint d, IntPtr e);
  public static List<string> All(uint pid) { var o = new List<string>(); EnumWindows((h, l) => { uint p; GetWindowThreadProcessId(h, out p); if (p == pid && IsWindowVisible(h)) { var s = new StringBuilder(200); GetClassNameW(h, s, 200); R r; GetWindowRect(h, out r); o.Add(s + "|" + r.L + "|" + r.T + "|" + r.Rr + "|" + r.B); } return true; }, IntPtr.Zero); return o; }
  public static void Click(int x, int y) { SetCursorPos(x, y); System.Threading.Thread.Sleep(80); mouse_event(2, 0, 0, 0, IntPtr.Zero); System.Threading.Thread.Sleep(60); mouse_event(4, 0, 0, 0, IntPtr.Zero); System.Threading.Thread.Sleep(700); }
}
'@
function Windows { [W]::All($script:pet.Id) }
function Rect($like) { $w = Windows | Where-Object { $_ -like $like } | Select-Object -First 1; if (-not $w) { Write-Host "NO WINDOW $like"; Windows; return $null }; $p = $w.Split('|'); return [int[]]$p[-4..-1] }
function Shot($name, $r) {
  if (-not $r) { $r = 0, 0, 1920, 1080 }
  $b = New-Object Drawing.Bitmap ($r[2] - $r[0]), ($r[3] - $r[1]); $g = [Drawing.Graphics]::FromImage($b); $g.CopyFromScreen($r[0], $r[1], 0, 0, $b.Size)
  $m = New-Object IO.MemoryStream; $b.Save($m, [Drawing.Imaging.ImageFormat]::Png); $t = [Convert]::ToBase64String($m.ToArray())
  Write-Host "IMG-BEGIN $name"; for ($i = 0; $i -lt $t.Length; $i += 4000) { Write-Host ("IMG:" + $t.Substring($i, [Math]::Min(4000, $t.Length - $i))) }; Write-Host "IMG-END"
}
function Start-Pet($folder, $more) { $script:pet = Start-Process publish\SyntheticOdyssey.exe -ArgumentList (@('--data', $folder) + $more) -PassThru; Start-Sleep 12 }
function At($r, $x, $y) { [W]::Click($r[0] + $x, $r[1] + $y) }
$f = "$PWD\d"; mkdir $f | Out-Null
Copy-Item .github\try\save.json $f\save.json
Start-Pet $f @('--idle')
$p = Rect 'SyntheticOdysseySprite*'
[W]::Click([int](($p[0] + $p[2]) / 2), $p[1] + 55); Start-Sleep 2
$r = Rect 'HwndWrapper*'; "panel $r"
if ($r.Count -ne 4) { Shot "open" $null; exit 1 }; Shot "open" $r
At $r 44 60; Shot 'more' (Rect 'HwndWrapper*')
. .github\try\steps.ps1
"alive: $(-not $pet.HasExited)"
Stop-Process -Id $pet.Id -ErrorAction SilentlyContinue
Get-ChildItem $f | Format-Table Name, Length
Get-Content $f\save.json
Get-WinEvent -FilterHashtable @{LogName='Application'; ProviderName='.NET Runtime'} -MaxEvents 2 -ErrorAction SilentlyContinue | ForEach-Object Message
