<#
Measures the RAM, CPU and GPU use of the pet: resting, walking and paused. Takes about one minute.
Add '--hardware --idle' to the options to compare with drawing by the graphics card.
It starts its own pets with a temporary save, so yours can stay open and is not changed.
#>
param(
    [string]$Exe = "$PSScriptRoot\..\src\SyntheticOdyssey.App\bin\Release\net10.0-windows\SyntheticOdyssey.exe",
    [int]$Seconds = 12,
    [string[]]$Options = @('--idle', '--walk', '--paused')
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
New-Item -ItemType Directory $data | Out-Null
'{ "Version": 1 }' | Out-File "$data\save.json" -Encoding ascii # skips the first launch screen

foreach ($option in $Options) {
    $pet = Start-Process $Exe -ArgumentList "$option --data `"$data`"" -PassThru
    Start-Sleep -Seconds 4 # let it fall on the taskbar and get up

    $gpu1 = Read-GpuTime $pet.Id
    $pet.Refresh(); $cpu1 = $pet.TotalProcessorTime; $clock = [Diagnostics.Stopwatch]::StartNew()
    Start-Sleep -Seconds $Seconds
    $pet.Refresh(); $cpu2 = $pet.TotalProcessorTime; $elapsed = $clock.Elapsed
    $gpu2 = Read-GpuTime $pet.Id
    $memory = Get-CimInstance Win32_PerfRawData_PerfProc_Process -Filter "IDProcess=$($pet.Id)"

    [pscustomobject]@{
        Options          = $option
        'RAM (MB)'       = [math]::Round($memory.WorkingSetPrivate / 1MB, 1)
        'Total WS (MB)'  = [math]::Round($pet.WorkingSet64 / 1MB, 1)
        'CPU (% of one core)' = [math]::Round(100 * ($cpu2 - $cpu1).TotalSeconds / $elapsed.TotalSeconds, 2)
        'GPU (%)'        = if ($gpu2.Time -gt $gpu1.Time) { [math]::Round(100 * ($gpu2.Busy - $gpu1.Busy) / ($gpu2.Time - $gpu1.Time), 2) } else { 0 }
    }
    Stop-Process -Id $pet.Id
    $pet.WaitForExit()
}
Remove-Item -Recurse $data
