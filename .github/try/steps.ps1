At $r 551 118; At $r 584 600; At $r 584 600; Shot 'recycled' $r
At $r 490 118; At $r 370 600; Shot 'equipped' $r
At $r 44 235; At $r 460 600; Shot 'upgraded' $r
Stop-Process -Id $pet.Id
$g = "$PWD\e"; mkdir $g | Out-Null; Copy-Item .github\try\save.json $g\save.json
Start-Pet $g @('--loot', '--idle')
$p = Rect 'SyntheticOdysseySprite*'; [W]::Click([int](($p[0] + $p[2]) / 2), $p[1] + 55)
$c = Rect 'HwndWrapper*'
1..3 | ForEach-Object { Start-Sleep 4; Shot "loot$_" $c }
$x = Get-Process -Id $pet.Id; "MEMORY private $($x.PrivateMemorySize64/1MB) working $($x.WorkingSet64/1MB)"
At $c 750 30; Windows
