<#
Measures the RAM, CPU and GPU use of the pet: resting, walking, fighting without a stop and paused.
The pets run at the same time, each on its own, so it takes about half a minute.
Add '--hardware --idle' to the options to compare with drawing by the graphics card.
It starts its own pets with temporary saves, so yours can stay open and is not changed.
#>
param(
    [string]$Exe = "$PSScriptRoot\..\src\SyntheticOdyssey.App\bin\Release\net10.0-windows\SyntheticOdyssey.exe",
    [int]$Seconds = 24,
    [string[]]$Options = @('--idle', '--walk', '--fight', '--paused')
)

# Busy time of each GPU engine used by the process, in units of 100 ns.
function Read-GpuTime([int]$Id) {
    $rows = @(Get-CimInstance Win32_PerfRawData_GPUPerformanceCounters_GPUEngine -Filter "Name LIKE 'pid[_]$Id[_]%'")
    [pscustomobject]@{
        Busy = ($rows | Measure-Object UtilizationPercentage -Sum).Sum
        Time = if ($rows) { $rows[0].Timestamp_Sys100NS } else { 0 }
    }
}

$data = Join-Path ([IO.Path]::GetTempPath()) "SyntheticOdyssey-measure-$PID"
$runs = foreach ($option in $Options) {
    $folder = Join-Path $data ($option -replace '\W')
    New-Item -ItemType Directory $folder | Out-Null
    '{ "Version": 1 }' | Out-File "$folder\save.json" -Encoding ascii # skips the first launch screen
    [pscustomobject]@{ Option = $option; Pet = Start-Process $Exe -ArgumentList "$option --data `"$folder`"" -PassThru; Gpu = $null; Cpu = $null; Clock = $null }
}
Start-Sleep -Seconds 5 # let them fall on the taskbar and get up

foreach ($run in $runs) {
    $run.Gpu = Read-GpuTime $run.Pet.Id
    $run.Pet.Refresh(); $run.Cpu = $run.Pet.TotalProcessorTime; $run.Clock = [Diagnostics.Stopwatch]::StartNew()
}
Start-Sleep -Seconds $Seconds

foreach ($run in $runs) {
    $pet = $run.Pet
    $pet.Refresh(); $cpu = $pet.TotalProcessorTime; $elapsed = $run.Clock.Elapsed
    $gpu = Read-GpuTime $pet.Id
    $memory = Get-CimInstance Win32_PerfRawData_PerfProc_Process -Filter "IDProcess=$($pet.Id)"

    [pscustomobject]@{
        Options          = $run.Option
        'RAM (MB)'       = [math]::Round($memory.WorkingSetPrivate / 1MB, 1)
        'Total WS (MB)'  = [math]::Round($pet.WorkingSet64 / 1MB, 1)
        'CPU (% of one core)' = [math]::Round(100 * ($cpu - $run.Cpu).TotalSeconds / $elapsed.TotalSeconds, 2)
        'GPU (%)'        = if ($gpu.Time -gt $run.Gpu.Time) { [math]::Round(100 * ($gpu.Busy - $run.Gpu.Busy) / ($gpu.Time - $run.Gpu.Time), 2) } else { 0 }
    }
}
foreach ($run in $runs) {
    Stop-Process -Id $run.Pet.Id
    $run.Pet.WaitForExit()
}
Remove-Item -Recurse $data
