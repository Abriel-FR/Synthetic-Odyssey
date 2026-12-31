At $r 430 185; At $r 680 600; Shot 'ask' $r; At $r 680 600; Shot 'recycled' $r
Stop-Process -Id $pet.Id
$g = "$PWD\e"; mkdir $g | Out-Null; '{ "Version": 1, "Settings": { "PetName": "Ody" }, "Progress": { "Level": 7, "Xp": 41 }, "PetPosition": 0.1 }' | Set-Content $g\save.json
Start-Pet $g @('--idle')
function Mem($t) { $x = Get-Process -Id $pet.Id; "MEMORY $t private $([int]($x.PrivateMemorySize64/1MB)) working $([int]($x.WorkingSet64/1MB)) cpu $($x.CPU)" }
Mem closed; Start-Sleep 10; Mem closed
$p = Rect 'SyntheticOdysseySprite*'; [W]::Click($p[0] + 33, $p[3] - 100); Shot 'old' (Rect 'HwndWrapper*')
Mem open; At (Rect 'HwndWrapper*') 735 32; Start-Sleep 5; Mem after
Start-Sleep 5; [W]::Click($p[0] + 33, $p[3] - 100); At (Rect 'HwndWrapper*') 467 32; At (Rect 'HwndWrapper*') 660 358; Start-Sleep 2
"quit by itself: $($pet.HasExited)"; Get-Content $g\save.json -Raw | ConvertFrom-Json | ConvertTo-Json -Depth 5 -Compress
