At $r 44 304; Shot 'weapon' $r; At $r 44 365; Shot 'module' $r
Stop-Process -Id $pet.Id; Start-Sleep 1
Start-Pet $f @('--fight')
for ($i = 0; $i -lt 12; $i++) { $q = Rect 'SyntheticOdysseySprite*'; if ($i % 4 -eq 0) { Shot "fight$i" @([Math]::Max(0, $q[0] - 300), ($q[1] - 60), [Math]::Min(1920, $q[2] + 300), $q[3]) }; Start-Sleep 5 }
