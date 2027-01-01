$ErrorActionPreference = 'Continue'
. "$PSScriptRoot\..\..\tools\sprites.ps1"
Add-Type -AssemblyName System.Drawing
Add-Type 'using System; using System.Runtime.InteropServices; public static class U { [StructLayout(LayoutKind.Sequential)] public struct R { public int L, T, Ri, B; }
 [DllImport("user32.dll")] public static extern bool GetWindowRect(IntPtr h, out R r); [DllImport("user32.dll")] public static extern bool SetCursorPos(int x, int y);
 [DllImport("user32.dll")] public static extern bool PostMessageW(IntPtr h, uint m, IntPtr w, IntPtr l);
 [DllImport("user32.dll", CharSet = CharSet.Unicode)] public static extern bool SystemParametersInfoW(uint a, uint b, string c, uint d); }'
$out = "$PWD\captured"; mkdir $out -Force | Out-Null
$exe = "$PWD\publish\SyntheticOdyssey.exe"
function Size($w, $h) { Set-DisplayResolution -Width $w -Height $h -Force; Start-Sleep 2; [U]::SystemParametersInfoW(20, 0, "$PSScriptRoot\wall.jpg", 3) | Out-Null; Start-Sleep 1; Get-DisplayResolution }
function Rect($w) { $r = New-Object U+R; if ([U]::GetWindowRect($w, [ref]$r)) { [pscustomobject]@{ X = ($r.L + $r.Ri) / 2; Y = ($r.T + $r.B) / 2; L = $r.L; T = $r.T; R = $r.Ri; B = $r.B } } }
function Glide($x, $y, $ms = 250) { $p = [Windows.Forms.Cursor]::Position; $n = [int]($ms / 15); for ($i = 1; $i -le $n; $i++) { $k = $i / $n; $k = $k * $k * (3 - 2 * $k); [U]::SetCursorPos([int]($p.X + ($x - $p.X) * $k), [int]($p.Y + ($y - $p.Y) * $k)) | Out-Null; Start-Sleep -Milliseconds 15 } }
Add-Type -AssemblyName System.Windows.Forms
function Piece($slot, $look, $rarity = 0, $more = @{}) { @{ Slot = $slot; Look = $look; Rarity = $rarity; Upgrade = 0; Locked = $true } + $more }
function Outfit($look, $rarity, $skill, $type = 0) { @((Piece 0 $look $rarity), (Piece 1 $look $rarity), (Piece 2 $look $rarity), (Piece 3 $look $rarity @{ WeaponType = $type }), (Piece 4 $look $rarity @{ Skill = $skill })) }
function Pet($name, $options, $level, $worn, $at = 0.3) {
  $d = "$env:RUNNER_TEMP\pet-$name"; mkdir $d -Force | Out-Null
  @{ Version = 1; Settings = @{ PetName = 'Ody' }; PetPosition = $at; Progress = @{ Level = $level; Xp = 40 }; Gear = @{ Scrap = 64; Cores = 3; Credits = 120; Worn = $worn } } | ConvertTo-Json -Depth 6 | Out-File "$d\save.json" -Encoding ascii
  $p = Start-Process $exe -ArgumentList "--data `"$d`" $options" -PassThru
  for ($i = 0; $i -lt 120 -and -not (Get-ChildItem "$d\Outfit\*.sprites" -ErrorAction SilentlyContinue); $i++) { Start-Sleep -Milliseconds 500 }
  $p
}
function Record($name, $seconds) { [U]::SetCursorPos(1270, 30) | Out-Null; Start-Process ffmpeg -ArgumentList "-hide_banner -loglevel warning -y -f gdigrab -framerate 30 -t $seconds -i desktop -c:v libx264 -preset ultrafast -crf 8 -pix_fmt yuv444p `"$out\$name.mkv`"" -PassThru -NoNewWindow }
function Scene($name, $options, $level, $worn, $seconds, $act, $at = 0.3) {
  $p = Pet $name $options $level $worn $at
  $r = Record $name $seconds; $t = [Diagnostics.Stopwatch]::StartNew()
  $main = [Sprites]::Of($p.Id) | Select-Object -First 1
  while (-not $r.HasExited) { if ($act) { & $act $p $main $t }; Start-Sleep -Milliseconds 120 }
  "$name : alive $(-not $p.HasExited)"; Stop-Process -Id $p.Id; Start-Sleep 1
}
# Clicks on what the pet faces, at a human pace.
$script:next = 0
$click = { param($p, $main, $t)
  if ($t.Elapsed.TotalSeconds -lt $script:next) { return }
  $w = [Sprites]::Of($p.Id) | Where-Object { $_ -ne $main -and [Sprites]::TakesClicks($_) } | ForEach-Object { $r = Rect $_; if ($r) { [pscustomobject]@{ W = $_; R = $r } } } | Sort-Object { $_.R.B - $_.R.T } -Descending | Select-Object -First 1
  if (-not $w) { $script:next = $t.Elapsed.TotalSeconds + 0.2; return }
  Glide $w.R.X $w.R.Y 150; $r = Rect $w.W; if ($r) { [U]::SetCursorPos([int]$r.X, [int]$r.Y) | Out-Null }; [Sprites]::Click($w.W)
  $script:next = $t.Elapsed.TotalSeconds + 0.55 }
# Throws a prop, which has stayed in place, at a glitch, which moves.
$script:seen = @{}
$throw = { param($p, $main, $t)
  $now = $t.Elapsed.TotalSeconds
  $list = [Sprites]::Of($p.Id) | Where-Object { $_ -ne $main -and [Sprites]::TakesClicks($_) }
  foreach ($w in $list) { $r = Rect $w; if (-not $r) { continue }; if (-not $script:seen[$w]) { $script:seen[$w] = @{ X = $r.X; At = $now; Moved = $false } }; if ([Math]::Abs($r.X - $script:seen[$w].X) -gt 45) { $script:seen[$w].Moved = $true } }
  if ($now -lt $script:next) { return }
  $foe = $list | Where-Object { $script:seen[$_].Moved } | Select-Object -First 1
  if (-not $foe) { return }
  $f = Rect $foe
  $prop = $list | Where-Object { -not $script:seen[$_].Moved -and $now - $script:seen[$_].At -gt 2 } | Sort-Object { [Math]::Abs((Rect $_).X - $f.X) } | Select-Object -First 1
  if (-not $prop) { return }
  $r = Rect $prop; Glide $r.X $r.Y 250
  [U]::PostMessageW($prop, 0x201, 0, 0) | Out-Null; Start-Sleep -Milliseconds 120
  $f = Rect $foe; if (-not $f) { $f = $r }; $side = [Math]::Sign($r.X - $f.X); if ($side -eq 0) { $side = 1 }
  $sx = [Math]::Max(60, [Math]::Min(1220, $f.X + $side * 260)); $sy = $f.Y - 190
  Glide $sx $sy 450; $f = Rect $foe; if (-not $f) { $f = @{ X = $sx - $side * 260; Y = $sy + 190 } }
  for ($i = 1; $i -le 7; $i++) { [U]::SetCursorPos([int]($sx + ($f.X - $sx) * $i * 0.09), [int]($sy + ($f.Y - $sy) * $i * 0.07)) | Out-Null; [U]::PostMessageW($prop, 0x200, 0, 0) | Out-Null; Start-Sleep -Milliseconds 16 }
  [U]::PostMessageW($prop, 0x202, 0, 0) | Out-Null
  "threw at $now"; $script:seen.Remove($prop); $script:next = $now + 3.5 }

(New-Object -ComObject Shell.Application).MinimizeAll(); Start-Sleep 1
if ($env:SCENES -match 'gear') {
  Size 1920 1080
  $p = Pet 'gear' '--idle' 4 (Outfit 'base' 0 0); Start-Sleep 3
  [Sprites]::Click(([Sprites]::Of($p.Id) | Select-Object -First 1)); Start-Sleep 3
  $b = New-Object Drawing.Bitmap 1920, 1080; [Drawing.Graphics]::FromImage($b).CopyFromScreen(0, 0, 0, 0, $b.Size); $b.Save("$out\gear.png"); Stop-Process -Id $p.Id
  foreach ($look in 'salvage', 'military', 'prototype') { $p = Pet "set-$look" '--idle' 25 (Outfit $look 1 0); Start-Sleep 2; Stop-Process -Id $p.Id; Copy-Item "$env:RUNNER_TEMP\pet-set-$look\Outfit\*.sprites" "$out\$look.sprites" }
}
Size 1280 720
if ($env:SCENES -match 'fight') { Scene 'fight' '--fight' 3 (Outfit 'base' 0 0) 100 $null 0.45 }
if ($env:SCENES -match 'click') { $script:next = 0; Scene 'click' '--fight' 6 (Outfit 'base' 0 2) 70 $click 0.45 }
if ($env:SCENES -match 'missile') { Scene 'missile' '--fight' 14 (Outfit 'base' 2 4) 70 $null 0.45 }
if ($env:SCENES -match 'beam') { Scene 'beam' '--fight' 14 (Outfit 'base' 2 3) 60 $null 0.45 }
if ($env:SCENES -match 'props') { $script:next = 0; Scene 'props' '--alley' 8 (Outfit 'base' 1 0) 150 $throw 0.45 }
if ($env:SCENES -match 'thief') { $script:next = 0; Scene 'thief' '--idle --thief' 8 (Outfit 'base' 1 0) 50 $click 0.45 }
if ($env:SCENES -match 'boss') { Scene 'boss' '--idle --boss' 25 (Outfit 'base' 3 4) 80 $click 0.45 }
if ($env:SCENES -match 'merchant') { Scene 'merchant' '--idle --merchant' 8 (Outfit 'base' 1 0) 30 $null 0.45 }
if ($env:SCENES -match 'climb') {
  $w = Start-Process pwsh -ArgumentList "-WindowStyle Hidden -File `"$PSScriptRoot\windows.ps1`"" -PassThru; Start-Sleep 5
  Scene 'climb' '--abilities' 30 (Outfit 'base' 1 0) 170 $null 0.35; Stop-Process -Id $w.Id
}
Get-ChildItem $out | Format-Table Name, Length
