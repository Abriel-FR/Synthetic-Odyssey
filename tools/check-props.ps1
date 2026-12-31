<#
Throws and breaks the props of running pets, and fails when one of them stays whole.
It moves the mouse, so it is made for the machine that builds the release.
Start each pet with --idle and the option of a place, such as --alley: its props then come at once.
#>
param([Parameter(Mandatory)][Diagnostics.Process[]]$Pets)

. "$PSScriptRoot\sprites.ps1"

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
