<#
Plays every event for a minute, one pet for each, and fails when one of them stops or shows no event.
It clicks everything a pet shows, twice a second: that breaks the props, begins the event, then fights it.
It does not look at the pictures, nor try to win: the tests of the rules do that.
#>
param(
    [Parameter(Mandatory)][string]$Exe,
    [Parameter(Mandatory)][string]$Outfit, # a folder where a pet with the same equipment got dressed, so that these ones are ready at once
    [int]$Seconds = 70
)

. "$PSScriptRoot\sprites.ps1"

# How many windows that take clicks must come after the 3 props: the event, then its glitches or the next event.
# The cache of the stairs takes no click, so it is found by how long it stays: a piece of scrap is gone in 3 seconds.
$expected = [ordered]@{ stairs = 0; wave = 7; chest = 2; thief = 2; boss = 2; duel = 2; merchant = 1 }

$data = Join-Path ([IO.Path]::GetTempPath()) "SyntheticOdyssey-events-$PID"
$runs = foreach ($kind in $expected.Keys) {
    $folder = Join-Path $data $kind
    New-Item -ItemType Directory $folder | Out-Null
    Copy-Item -Recurse $Outfit (Join-Path $folder 'Outfit')
    '{ "Version": 1 }' | Out-File "$folder\save.json" -Encoding ascii
    $pet = Start-Process $Exe -ArgumentList "--idle --$kind --data `"$folder`"" -PassThru
    # The window of the pet is the first one. It is left alone, since a click opens its page.
    $clock = [Diagnostics.Stopwatch]::StartNew()
    do { Start-Sleep -Milliseconds 50; $windows = [Sprites]::Of($pet.Id) } until ($windows.Count -or $pet.HasExited -or $clock.Elapsed.TotalSeconds -gt 20)
    [pscustomobject]@{ Kind = $kind; Pet = $pet; Window = $windows | Select-Object -First 1; Clicked = @{}; Pictures = @{}; Longest = 0 }
}

try {
    $clock = [Diagnostics.Stopwatch]::StartNew()
    while ($clock.Elapsed.TotalSeconds -lt $Seconds) {
        $now = $clock.Elapsed.TotalSeconds
        foreach ($run in $runs) {
            foreach ($window in [Sprites]::Of($run.Pet.Id)) {
                if ($window -eq $run.Window) { continue }
                if ([Sprites]::TakesClicks($window)) {
                    $run.Clicked[$window] = $true
                    [Sprites]::Click($window)
                }
                else {
                    if (-not $run.Pictures.ContainsKey($window)) { $run.Pictures[$window] = $now }
                    $run.Longest = [Math]::Max($run.Longest, $now - $run.Pictures[$window])
                }
            }
        }
        Start-Sleep -Milliseconds 500
    }

    $failed = foreach ($run in $runs) {
        $count = $run.Clicked.Count - 3
        "$($run.Kind): $count windows after the props, a picture stayed $([int]$run.Longest) s, stopped $($run.Pet.HasExited)" | Out-Host
        $seen = if ($run.Kind -eq 'stairs') { $run.Longest -gt 20 } else { $count -ge $expected[$run.Kind] }
        if ($run.Pet.HasExited -or -not $seen) { $run.Kind }
    }
}
finally {
    foreach ($run in $runs) {
        if (-not $run.Pet.HasExited) { Stop-Process -Id $run.Pet.Id; $run.Pet.WaitForExit() }
    }
    Remove-Item -Recurse $data
}
if ($failed) { throw "These events did not go as expected: $failed" }
