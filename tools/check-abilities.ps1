<#
Lets three pets use their abilities for 70 seconds, next to a window that only the double jump, the hook or the boots can reach.
It fails when a pet stops, or when the first one never stays up there.
It does not look at the pictures, nor tell which ability was used: the tests of the rules do that.
#>
param(
    [Parameter(Mandatory)][string]$Exe,
    [Parameter(Mandatory)][string]$Outfit, # a folder where a pet with the same equipment got dressed, so that these ones are ready at once
    [int]$Seconds = 70
)

. "$PSScriptRoot\sprites.ps1"
Add-Type -AssemblyName System.Windows.Forms

# An ordinary jump reaches 360 pixels. The top of this window is 500 pixels above the taskbar, and the boots can walk under it.
$area = [Windows.Forms.Screen]::PrimaryScreen.WorkingArea
$form = [Windows.Forms.Form]@{ Text = 'Somewhere to climb'; StartPosition = 'Manual'; Left = $area.Left + $area.Width / 2 - 200; Top = $area.Bottom - 500; Width = 400; Height = 220 }
$form.Show()

$data = Join-Path ([IO.Path]::GetTempPath()) "SyntheticOdyssey-abilities-$PID"
$runs = foreach ($name in 'abilities', 'fight', 'thief') {
    $folder = Join-Path $data $name
    New-Item -ItemType Directory $folder | Out-Null
    Copy-Item -Recurse $Outfit (Join-Path $folder 'Outfit')
    '{ "Version": 1 }' | Out-File "$folder\save.json" -Encoding ascii
    $pet = Start-Process $Exe -ArgumentList "--abilities --$name --data `"$folder`"" -PassThru
    # The window of the pet is the first one. It is left alone, since a click opens its page.
    $clock = [Diagnostics.Stopwatch]::StartNew()
    do { Start-Sleep -Milliseconds 50; $windows = [Sprites]::Of($pet.Id) } until ($windows.Count -or $pet.HasExited -or $clock.Elapsed.TotalSeconds -gt 20)
    [pscustomobject]@{ Name = $name; Pet = $pet; Window = $windows | Select-Object -First 1; Places = [Collections.Generic.List[int]]::new() }
}

try {
    $clock = [Diagnostics.Stopwatch]::StartNew()
    while ($clock.Elapsed.TotalSeconds -lt $Seconds) {
        [Windows.Forms.Application]::DoEvents()
        foreach ($run in $runs) {
            if ($run.Pet.HasExited) { continue }
            $run.Places.Add([Sprites]::Top($run.Window))
            # The thief only runs once it has been clicked, and a tackle needs it to run.
            if ($run.Name -eq 'thief') {
                foreach ($window in [Sprites]::Of($run.Pet.Id)) { if ($window -ne $run.Window -and [Sprites]::TakesClicks($window)) { [Sprites]::Click($window) } }
            }
        }
        Start-Sleep -Milliseconds 500
    }

    $failed = foreach ($run in $runs) {
        $ground = ($run.Places | Measure-Object -Maximum).Maximum
        $up = @($run.Places | Where-Object { $ground - $_ -gt 200 }).Count
        "$($run.Name): $up of $($run.Places.Count) times up on the window or under it, stopped $($run.Pet.HasExited)" | Out-Host
        if ($run.Pet.HasExited -or ($run.Name -eq 'abilities' -and $up -lt 6)) { $run.Name }
    }
}
finally {
    foreach ($run in $runs) {
        if (-not $run.Pet.HasExited) { Stop-Process -Id $run.Pet.Id; $run.Pet.WaitForExit() }
    }
    $form.Close()
    Remove-Item -Recurse $data
}
if ($failed) { throw "These pets stopped or never climbed: $failed" }
