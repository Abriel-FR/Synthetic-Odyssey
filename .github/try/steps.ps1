At $r 44 124; Shot 'worn' $r
At $r 551 124; At $r 420 600
Shot 'bagsel' $r
At $r 430 185; [W]::Click($r[0] + 370, $r[1] + 555); Shot 'equipped' $r
At $r 467 32
At $r 600 115; [Windows.Forms.SendKeys]::SendWait('^a'); [Windows.Forms.SendKeys]::SendWait('Bolt{ENTER}'); Start-Sleep 1
At $r 550 600; Shot 'reset' $r
Get-Content $f\save.json | Select-Object -First 8
At $r 660 600; Start-Sleep 5; Shot 'after' $null
Get-Content $f\save.json
Stop-Process -Id $pet.Id
$g = "$PWD\e"; mkdir $g | Out-Null
$s = Get-Content .github\try\save.json -Raw | ConvertFrom-Json; $s.LastSeen = [DateTimeOffset]::UtcNow.AddHours(-9).ToString('o'); $s | ConvertTo-Json -Depth 9 | Set-Content $g\save.json
Start-Pet $g @('--loot', '--idle')
Shot 'report' @(0, 600, 700, 1080)
$c = Rect 'HwndWrapper*'; if ($c) { At $c 60 40 }
$p = Rect 'SyntheticOdysseySprite*'; [W]::Click([int](($p[0] + $p[2]) / 2), $p[1] + 55); Start-Sleep 9
1..3 | ForEach-Object { Start-Sleep 3; Shot "loot$_" @(0, 200, 900, 1040) }
