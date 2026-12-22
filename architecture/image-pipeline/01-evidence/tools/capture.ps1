param(
    [Parameter(Mandatory)] [int]$NinaPid,
    [Parameter(Mandatory)] [string]$OutDir,
    [int]$WarmupFrames = 3,
    [int]$TraceSeconds = 180,
    [int]$WaitMinutes = 45,
    [int]$QuietSeconds = 25
)

$ErrorActionPreference = 'Stop'
New-Item -ItemType Directory -Force $OutDir | Out-Null
$markers = Join-Path $OutDir 'markers.txt'

function Mark([string]$m) {
    $line = '{0:o}|{1}' -f (Get-Date), $m
    Add-Content -Path $markers -Value $line
    Write-Output $line
}

function Read-Shared([string]$path) {
    $fs = [IO.File]::Open($path, 'Open', 'Read', 'ReadWrite')
    try {
        $sr = New-Object IO.StreamReader($fs)
        return $sr.ReadToEnd()
    } finally {
        $fs.Dispose()
    }
}

function Count-Frames([string]$path) {
    return ([regex]::Matches((Read-Shared $path), '\|Starting Exposure - ')).Count
}

function Nina-Alive {
    return $null -ne (Get-Process -Id $NinaPid -ErrorAction SilentlyContinue)
}

$log = Get-ChildItem "$env:LOCALAPPDATA\NINA\Logs" -Filter "*.$NinaPid-*.log" | Sort-Object LastWriteTime -Descending | Select-Object -First 1
if (-not $log) { throw "No NINA log found for pid $NinaPid" }
Mark "watching $($log.FullName)"

# Lightweight process sampler for the whole session
$procCsv = Join-Path $OutDir 'process.csv'
$stopFile = Join-Path $OutDir 'stop.flag'
Remove-Item $stopFile -ErrorAction SilentlyContinue
$sampler = Start-ThreadJob -ScriptBlock {
    param($id, $csv, $stop)
    'time,privateMB,workingSetMB,cpuSeconds,handles,threads' | Set-Content $csv
    while (-not (Test-Path $stop)) {
        $p = Get-Process -Id $id -ErrorAction SilentlyContinue
        if (-not $p) { break }
        [string]::Format([System.Globalization.CultureInfo]::InvariantCulture, '{0:o},{1:F1},{2:F1},{3:F2},{4},{5}', (Get-Date), ($p.PrivateMemorySize64 / 1MB), ($p.WorkingSet64 / 1MB), $p.TotalProcessorTime.TotalSeconds, $p.HandleCount, $p.Threads.Count) | Add-Content $csv
        Start-Sleep -Milliseconds 1000
    }
} -ArgumentList $NinaPid, $procCsv, $stopFile

try {
    $base = Count-Frames $log.FullName
    $deadline = (Get-Date).AddMinutes($WaitMinutes)
    Mark "waiting for $WarmupFrames exposures (baseline count $base)"
    while ((Count-Frames $log.FullName) - $base -lt $WarmupFrames) {
        if (-not (Nina-Alive)) { throw 'NINA exited before capture started' }
        if ((Get-Date) -gt $deadline) { throw "No exposures seen within $WaitMinutes minutes" }
        Start-Sleep -Milliseconds 500
    }

    Mark 'gcdump A start'
    & dotnet-gcdump collect -p $NinaPid -o (Join-Path $OutDir 'A.gcdump') *> (Join-Path $OutDir 'gcdumpA.log')
    Mark "gcdump A done exit=$LASTEXITCODE"

    $counterSpan = [TimeSpan]::FromSeconds($TraceSeconds + 90)
    $counterDur = '{0:00}:{1:00}:{2:00}:{3:00}' -f $counterSpan.Days, $counterSpan.Hours, $counterSpan.Minutes, $counterSpan.Seconds
    $counters = Start-Process dotnet-counters -WindowStyle Hidden -PassThru -ArgumentList @(
        'collect', '-p', $NinaPid, '--counters', 'System.Runtime', '--refresh-interval', '1', '--format', 'csv',
        '-o', "`"$(Join-Path $OutDir 'counters.csv')`"", '--duration', $counterDur
    ) -RedirectStandardOutput (Join-Path $OutDir 'counters.log')

    $traceSpan = [TimeSpan]::FromSeconds($TraceSeconds)
    $traceDur = '{0:00}:{1:00}:{2:00}:{3:00}' -f $traceSpan.Days, $traceSpan.Hours, $traceSpan.Minutes, $traceSpan.Seconds
    Mark "trace start duration=$traceDur frames=$((Count-Frames $log.FullName) - $base)"
    & dotnet-trace collect -p $NinaPid --profile 'dotnet-common,dotnet-sampled-thread-time' --providers 'Microsoft-Windows-DotNETRuntime:0x100003801D:5' --buffersize 1024 --duration $traceDur -o (Join-Path $OutDir 'trace.nettrace') *> (Join-Path $OutDir 'trace.log')
    Mark "trace done exit=$LASTEXITCODE frames=$((Count-Frames $log.FullName) - $base)"

    # Wait for the sequence to go quiet before the second heap snapshot
    $quietDeadline = (Get-Date).AddMinutes(10)
    $last = Count-Frames $log.FullName
    $lastChange = Get-Date
    while (((Get-Date) - $lastChange).TotalSeconds -lt $QuietSeconds -and (Get-Date) -lt $quietDeadline -and (Nina-Alive)) {
        Start-Sleep -Seconds 2
        $now = Count-Frames $log.FullName
        if ($now -ne $last) {
            $last = $now
            $lastChange = Get-Date
        }
    }

    Mark "quiet reached frames=$($last - $base)"
    if (Nina-Alive) {
        Mark 'gcdump B start'
        & dotnet-gcdump collect -p $NinaPid -o (Join-Path $OutDir 'B.gcdump') *> (Join-Path $OutDir 'gcdumpB.log')
        Mark "gcdump B done exit=$LASTEXITCODE"
    }

    if (-not $counters.HasExited) { $counters.WaitForExit(120000) | Out-Null }
    [IO.File]::WriteAllText((Join-Path $OutDir 'nina.log'), (Read-Shared $log.FullName))
    Mark 'capture complete'
} catch {
    Mark "FAILED: $($_.Exception.Message)"
    throw
} finally {
    New-Item -ItemType File -Force $stopFile | Out-Null
    Wait-Job $sampler -Timeout 5 | Out-Null
    Remove-Job $sampler -Force -ErrorAction SilentlyContinue
}
