param([string]$Root)

# Downloads each package of the list into its own folder, one at a time,
# and compares it with the checksum from its manifest. Nothing is run.
$ErrorActionPreference = 'Continue'
$ProgressPreference = 'SilentlyContinue'
(Get-Process -Id $PID).PriorityClass = 'BelowNormal'

$list = Import-Csv (Join-Path $Root 'out\download-list.csv')
$result = @()
$i = 0

foreach ($p in $list) {
    $i++
    $dir = Join-Path $Root ("packages\{0:D3}" -f $i)
    New-Item -ItemType Directory -Force $dir | Out-Null
    $file = Join-Path $dir 'package.bin'
    $status = 'ok'
    $size = 0
    $hash = ''

    try {
        if (-not (Test-Path $file)) {
            Invoke-WebRequest -Uri $p.Url -OutFile $file -TimeoutSec 600 -UserAgent 'plugin-usage-scan'
        }

        $size = (Get-Item $file).Length
        $algo = if ($p.ChecksumType) { $p.ChecksumType } else { 'SHA256' }
        $hash = (Get-FileHash $file -Algorithm $algo).Hash

        if ($hash -ne $p.Checksum.ToUpperInvariant()) {
            $status = 'checksum mismatch'
        }
    } catch {
        $status = 'download failed: ' + $_.Exception.Message
        if (Test-Path $file) { Remove-Item $file -Force }
    }

    $result += [pscustomobject]@{
        Index = $i; Id = $p.Id; Name = $p.Name; Version = $p.Version
        Type = $p.Type; Size = $size; Status = $status; Folder = $dir
    }
    "{0,3} {1,-45} {2,10:N0} {3}" -f $i, $p.Name, $size, $status
}

$result | Export-Csv (Join-Path $Root 'out\download-result.csv') -NoTypeInformation -Encoding utf8
"done: {0} ok, {1} not ok, {2:N1} MB" -f @($result | Where-Object Status -eq 'ok').Count, @($result | Where-Object Status -ne 'ok').Count, (($result | Measure-Object Size -Sum).Sum / 1MB)
