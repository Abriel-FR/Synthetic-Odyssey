Stop-Process -Id $pet.Id
$g = "$PWD\e"; mkdir $g | Out-Null; Copy-Item .github\try\save.json $g\save.json
Start-Pet $g @('--loot', '--idle')
$p = Rect 'SyntheticOdysseySprite*'; [W]::Click($p[0] + 33, $p[3] - 100)
$c = Rect 'HwndWrapper*'
1..3 | ForEach-Object { Start-Sleep 4; Shot "loot$_" $c }
$x = Get-Process -Id $pet.Id; "MEMORY private $($x.PrivateMemorySize64/1MB) working $($x.WorkingSet64/1MB)"
At $c 750 30; Windows
