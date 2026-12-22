param([Parameter(Mandatory)] [string]$CaptureDir)

$report = Join-Path $CaptureDir 'report'
$inv = [Globalization.CultureInfo]::InvariantCulture

function Read-Heap([string]$path) {
    $map = @{}
    foreach ($line in Get-Content $path) {
        if ($line -match '^\s*([\d,\.]+)\s+([\d,\.]+)\s+(.+?)\s*$') {
            $bytes = [long](($matches[1]) -replace '[,\.]', '')
            $count = [long](($matches[2]) -replace '[,\.]', '')
            $type = $matches[3] -replace '\s*\(Bytes > \d+[KM]\)', ''
            if (-not $map.ContainsKey($type)) { $map[$type] = [pscustomobject]@{ Bytes = 0L; Count = 0L } }
            $map[$type].Bytes += $bytes
            $map[$type].Count += $count
        }
    }
    return $map
}

$a = Read-Heap (Join-Path $report 'A_heap.txt')
$b = Read-Heap (Join-Path $report 'B_heap.txt')
$rows = foreach ($k in ($a.Keys + $b.Keys | Sort-Object -Unique)) {
    $ab = if ($a.ContainsKey($k)) { $a[$k] } else { [pscustomobject]@{ Bytes = 0L; Count = 0L } }
    $bb = if ($b.ContainsKey($k)) { $b[$k] } else { [pscustomobject]@{ Bytes = 0L; Count = 0L } }
    [pscustomobject]@{ DeltaBytes = $bb.Bytes - $ab.Bytes; DeltaCount = $bb.Count - $ab.Count; BytesA = $ab.Bytes; BytesB = $bb.Bytes; CountA = $ab.Count; CountB = $bb.Count; Type = $k }
}

$out = @()
$out += 'Heap growth by type between snapshot A and B (after-GC live objects), top by bytes'
$out += ($rows | Sort-Object DeltaBytes -Descending | Select-Object -First 45 | Format-Table DeltaBytes, DeltaCount, CountA, CountB, Type -AutoSize | Out-String -Width 260)
$out += 'Top by instance count growth'
$out += ($rows | Sort-Object DeltaCount -Descending | Select-Object -First 45 | Format-Table DeltaCount, DeltaBytes, CountA, CountB, Type -AutoSize | Out-String -Width 260)
$out += 'Largest types in B'
$out += ($rows | Sort-Object BytesB -Descending | Select-Object -First 30 | Format-Table BytesB, CountB, Type -AutoSize | Out-String -Width 260)
$out | Set-Content (Join-Path $report '30_heap_diff.txt')

# process metrics
$p = Import-Csv (Join-Path $CaptureDir 'process.csv')
$pm = @()
$pm += "samples: $($p.Count), from $($p[0].time) to $($p[-1].time)"
$step = [Math]::Max(1, [int]($p.Count / 30))
for ($i = 0; $i -lt $p.Count; $i += $step) {
    $r = $p[$i]
    $pm += ('{0}  private {1,8} MB  ws {2,8} MB  cpu {3,8} s  handles {4,6}  threads {5,4}' -f $r.time.Substring(11, 8), $r.privateMB, $r.workingSetMB, $r.cpuSeconds, $r.handles, $r.threads)
}
$r = $p[-1]
$pm += ('{0}  private {1,8} MB  ws {2,8} MB  cpu {3,8} s  handles {4,6}  threads {5,4}  (last)' -f $r.time.Substring(11, 8), $r.privateMB, $r.workingSetMB, $r.cpuSeconds, $r.handles, $r.threads)
$pm | Set-Content (Join-Path $report '31_process_metrics.txt')

# per frame timing from the NINA log
$log = Get-Content (Join-Path $CaptureDir 'nina.log')
$starts = @()
$saves = @()
foreach ($l in $log) {
    if ($l -match '^(\S+)\|INFO\|CameraVM\.cs\|Capture\|\d+\|Starting Exposure - ') { $starts += [datetime]::Parse($matches[1], $inv) }
    elseif ($l -match '^(\S+)\|INFO\|BaseImageData\.cs\|SaveToDisk\|\d+\|Saved image') { $saves += [datetime]::Parse($matches[1], $inv) }
}
$periods = for ($i = 1; $i -lt $starts.Count; $i++) { ($starts[$i] - $starts[$i - 1]).TotalMilliseconds }
$periods = $periods | Where-Object { $_ -lt 5000 }
$sorted = $periods | Sort-Object
$ft = @()
$ft += "exposure starts: $($starts.Count), saves: $($saves.Count)"
$ft += ('frame period ms: mean {0:F0}, median {1:F0}, p95 {2:F0}, max {3:F0}' -f ($periods | Measure-Object -Average).Average, $sorted[[int]($sorted.Count / 2)], $sorted[[int]($sorted.Count * 0.95)], $sorted[-1])
$chunk = 40
for ($i = 0; $i -lt $periods.Count; $i += $chunk) {
    $seg = $periods[$i..([Math]::Min($i + $chunk - 1, $periods.Count - 1))]
    $ft += ('frames {0,4}-{1,4}: mean period {2:F0} ms' -f $i, ($i + $seg.Count - 1), ($seg | Measure-Object -Average).Average)
}
$ft | Set-Content (Join-Path $report '32_frame_timing.txt')
