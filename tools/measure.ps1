<#
Measures the RAM, CPU and GPU use of the pet, resting and walking, drawn by the CPU or by the graphics card.
Quit the pet first. Takes about one minute.
#>
param(
    [string]$Exe = "$PSScriptRoot\..\src\SyntheticOdyssey.App\bin\Release\net10.0-windows\SyntheticOdyssey.exe",
    [int]$Seconds = 12,
    [string[]]$Options = @('--software --idle', '--software --walk', '--hardware --idle', '--hardware --walk')
)

# Busy time of each GPU engine used by the process, in units of 100 ns.
function Read-GpuTime([int]$Id) {
    $rows = @(Get-CimInstance Win32_PerfRawData_GPUPerformanceCounters_GPUEngine -Filter "Name LIKE 'pid[_]$Id[_]%'")
    [pscustomobject]@{
        Busy = ($rows | Measure-Object UtilizationPercentage -Sum).Sum
        Time = if ($rows) { $rows[0].Timestamp_Sys100NS } else { 0 }
    }
}

if (Get-Process SyntheticOdyssey -ErrorAction SilentlyContinue) { throw 'The pet is already running. Quit it first.' }

foreach ($option in $Options) {
    $pet = Start-Process $Exe -ArgumentList $option -PassThru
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
