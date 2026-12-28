<#
.SYNOPSIS
Measures or fingerprints the image pipeline of one published benchmark build, or compares two of them.

.DESCRIPTION
Runs one probe process at a time. With two builds every image and stage group alternates A, B, A, B.
Exit code with two builds: 0 identical output, 1 star measurements differ within the tolerance, 2 different output.

.EXAMPLE
./NINA.Benchmark/Measure-ImagePipeline.ps1 -A bin/baseline -B bin/current -Corpus corpus -OutputDirectory results/run1

.EXAMPLE
./NINA.Benchmark/Measure-ImagePipeline.ps1 -Reference results/baseline/A -B bin/current -Corpus corpus -OutputDirectory results/golden -Fingerprint
#>
param(
    # Directories with published NINA.Benchmark builds.
    [string]$A,
    [string]$B,
    # Result files of an earlier run that take the place of build A. Meant for fingerprints, because timings drift.
    [string]$Reference,
    [Parameter(Mandatory)][string]$Corpus,
    [Parameter(Mandatory)][string]$OutputDirectory,
    # LowPower approximates an Intel J4005: two physical cores and no AVX, AVX2 or FMA for managed code.
    [ValidateSet('LowPower', 'Normal')][string]$Mode = 'LowPower',
    # Image specs, see "NINA.Benchmark --image-pipeline". Replaces the default set. Also accepts one string separated by ";".
    [string[]]$Images,
    # Stage names or groups. Every element runs in a process of its own and can list several names separated by commas.
    # Also accepts one string separated by ";", for example 'end-to-end;statistics,render'.
    [string[]]$Stages,
    [ValidateRange(1, 50)][int]$Rounds = 3,
    [ValidateRange(0, 1048576)][int]$HeapLimitMB = 0,
    # Only records output fingerprints. The default set then covers the whole corpus instead of the timing frames.
    [switch]$Fingerprint,
    # Repetitions within one process in fingerprint mode. Two or more reveal results that are not repeatable.
    [ValidateRange(1, 10)][int]$Repeat = 1,
    [double]$Tolerance = 1e-6,
    # Further options of the probe, for example '--stage-seconds;1'.
    [string[]]$ProbeArguments,
    # Replaces the affinity mask of the mode, for example 0x500000.
    [ValidatePattern('^(0x[0-9a-fA-F]{1,16})?$')][string]$Affinity,
    # Command that starts each probe process, for example a machine-wide lock: 'python;lock.py'.
    [string[]]$Launcher,
    # Includes the time the launcher waits.
    [ValidateRange(1, 1440)][int]$TimeoutMinutes = 60
)

$ErrorActionPreference = 'Stop'

$Images = @($Images -split ';' | Where-Object { $_ })
$Stages = @($Stages -split ';' | Where-Object { $_ })
$Launcher = @($Launcher -split ';' | Where-Object { $_ })
$ProbeArguments = @($ProbeArguments -split ';' | Where-Object { $_ })
if ([bool]$A -eq [bool]$Reference -or ($Reference -and !$B)) { throw 'Specify -A with an optional -B, or -Reference with -B.' }
$corpusPath = (Resolve-Path -LiteralPath $Corpus).Path
$outputPath = [IO.Path]::GetFullPath($OutputDirectory, (Get-Location).Path)
if (Test-Path -LiteralPath $outputPath) { throw 'Use a new output directory to preserve previous measurements.' }

$builds = @()
if ($A) { $builds += [pscustomobject]@{ Name = 'A'; Path = (Resolve-Path -LiteralPath $A).Path } }
if ($B) { $builds += [pscustomobject]@{ Name = 'B'; Path = (Resolve-Path -LiteralPath $B).Path } }
foreach ($build in $builds) {
    if (!(Test-Path -LiteralPath (Join-Path $build.Path 'NINA.Benchmark.exe'))) { throw "Missing NINA.Benchmark.exe: $($build.Path)" }
}

function Get-DefaultTimingPlan {
    $groups = @(
        'end-to-end',
        'load/source,load/fits,load/fits-rice,load/xisf,load/xisf-lz4-shuffle,load/tiff',
        'ingest,statistics,render',
        'detect/normal-none,detect/high-none,detect/highest-none',
        'detect/high-normal,detect/high-median',
        'detect/autofocus-crop,detect/autofocus-ring-brightest',
        'annotate,thumbnail,bahtinov,contrast/sobel-none,contrast/laplace-none',
        'save-fits/legacy,save-fits/none,save-fits/rice,save-tiff',
        'save-xisf/none,save-xisf/lz4,save-xisf/lz4-shuffle,save-xisf/zstd-shuffle,save-xisf-checksum/sha256'
    )
    New-Plan @('mono_6224x4168_lowers_ha_01.fits', 'osc_rggb_6224x4168_altair_02.xisf') $groups
    New-Plan @('dslr_550d_milkyway_01.cr2') @('end-to-end', 'load/source,ingest/raw,ingest/raw-bitscaling,save-raw')
}

function Get-DefaultFingerprintPlan {
    $small = @(
        'mono_750x500_ninatest_jelly.xisf',
        'mono_3126x2088_efits_01.fits@crop=1553x1001',
        'mono_3126x2088_efits_01.fits@crop=1552x1000',
        'mono_3126x2088_efits_01.fits@crop=1551x999',
        'osc_rggb_4144x2822_asi294mc_01.fits@crop=1553x1001+1+0',
        'osc_rggb_4144x2822_asi294mc_01.fits@crop=1551x999+0+1'
    )
    New-Plan $small @('')

    $representative = @('mono_6224x4168_lowers_ha_01.fits', 'osc_rggb_6224x4168_altair_02.xisf', 'dslr_550d_milkyway_01.cr2')
    New-Plan $representative @('load,ingest', 'detect-matrix,contrast', 'save-fits,save-tiff', 'save-xisf,save-xisf-checksum')

    $large = @('mono_6224x4168_lowers_ha_01.fits@tile=9576x6388', 'osc_rggb_6224x4168_altair_02.xisf@tile=9576x6388')
    New-Plan $large @('statistics,render,detect/high-none,detect/normal-normal,annotate/200', 'thumbnail,save-fits/legacy,save-fits/rice,save-xisf/lz4-shuffle,end-to-end')

    # Processed Float32 masters are no camera frames.
    $masters = Get-ChildItem -LiteralPath $corpusPath -File -Filter 'cal_*.xisf' | ForEach-Object Name
    New-Plan $masters @('load/source')

    $frames = Get-ChildItem -LiteralPath $corpusPath -File |
        Where-Object { $_.Extension -in '.fits', '.fit', '.xisf', '.tif', '.cr2' -and $_.Name -notlike 'cal_*' } |
        ForEach-Object Name
    New-Plan $frames @('load/source,statistics,render,detect,annotate,thumbnail,contrast/sobel-none,contrast/laplace-normal,bahtinov,save-fits/legacy,save-xisf/lz4-shuffle,save-raw,end-to-end')
}

function New-Plan([string[]]$frames, [string[]]$groups) {
    foreach ($frame in $frames) {
        foreach ($group in $groups) {
            [pscustomobject]@{ Image = $frame; Stages = $group }
        }
    }
}

function Get-Affinity {
    # A cast would read masks with bit 31 set as negative numbers.
    if ($Affinity) { return [Convert]::ToInt64($Affinity, 16) }

    $processors = Get-CimInstance Win32_Processor
    $cores = ($processors | Measure-Object NumberOfCores -Sum).Sum
    $logical = ($processors | Measure-Object NumberOfLogicalProcessors -Sum).Sum
    $threadsPerCore = [int][Math]::Max(1, $logical / $cores)

    # The first cores handle most interrupts, so they are only used on small machines.
    if ($Mode -eq 'LowPower') {
        $firstCore = if ($cores -ge 4) { 2 } else { 0 }
        return ([long]1 -shl ($firstCore * $threadsPerCore)) -bor ([long]1 -shl (($firstCore + 1) * $threadsPerCore))
    }
    $firstLogical = if ($logical -ge 16) { 8 } else { 0 }
    return ([long]((1 -shl [Math]::Min(8, $logical)) - 1)) -shl $firstLogical
}

function Assert-Environment($header) {
    if (!$header.Optimized) { throw "The build is not optimized: $($header.BuildDirectory)" }
    if ($header.ServerGc -or $header.GcLatencyMode -ne 'Interactive') { throw 'NINA uses the concurrent workstation GC.' }
    if ($Mode -ne 'LowPower') { return }
    if ($header.LogicalProcessors -ne 2 -or $header.PhysicalCores -ne 2) {
        throw "Low power mode needs two physical cores, got $($header.LogicalProcessors) logical processors on $($header.PhysicalCores) cores."
    }
    $sets = $header.InstructionSets
    if ($sets.AVX -or $sets.AVX2 -or $sets.FMA -or $header.VectorByteCount -ne 16) { throw 'AVX is still active in low power mode.' }
}

function Invoke-Probe($build, $step, [int]$round) {
    $label = ('{0}-{1}-r{2:D2}' -f $step.Image, $(if ($step.Stages) { $step.Stages } else { 'all' }), $round) -replace '[^\w.\-+=]', '_'
    if ($label.Length -gt 120) { $label = $label.Substring(0, 100) + '-' + [Convert]::ToHexString([Security.Cryptography.SHA256]::HashData([Text.Encoding]::UTF8.GetBytes($label))).Substring(0, 8) + $label.Substring($label.Length - 4) }
    $directory = Join-Path $outputPath $build.Name
    $resultPath = Join-Path $directory "$label.json"
    $workPath = Join-Path $outputPath 'work'

    $command = $Launcher + (Join-Path $build.Path 'NINA.Benchmark.exe')
    $startInfo = [Diagnostics.ProcessStartInfo]::new($command[0])
    $startInfo.WorkingDirectory = $directory
    $startInfo.UseShellExecute = $false
    $startInfo.CreateNoWindow = $true
    $startInfo.RedirectStandardOutput = $true
    $startInfo.RedirectStandardError = $true
    $arguments = @('--image-pipeline', '--corpus', $corpusPath, '--images', $step.Image, '--stages', $step.Stages, '--output', $resultPath, '--work', $workPath)
    if ($Fingerprint) { $arguments += '--fingerprint-only', '--repeat', $Repeat }
    foreach ($argument in @($command | Select-Object -Skip 1) + $arguments + $ProbeArguments) { $startInfo.ArgumentList.Add([string]$argument) }

    foreach ($name in @($startInfo.Environment.Keys | Where-Object { $_ -like 'DOTNET_*' -and $_ -ne 'DOTNET_ROOT' })) { [void]$startInfo.Environment.Remove($name) }
    $startInfo.Environment['DOTNET_gcServer'] = '0'
    if ($Mode -eq 'LowPower') { $startInfo.Environment['DOTNET_EnableAVX'] = '0' }
    if ($HeapLimitMB -gt 0) { $startInfo.Environment['DOTNET_GCHeapHardLimit'] = '0x{0:X}' -f ([long]$HeapLimitMB * 1MB) }

    # The affinity is inherited at process creation. The runtime derives its processor count from it at startup.
    $self = [Diagnostics.Process]::GetCurrentProcess()
    $previousAffinity = $self.ProcessorAffinity
    $watch = [Diagnostics.Stopwatch]::StartNew()
    try {
        $self.ProcessorAffinity = [IntPtr]$processAffinity
        $process = [Diagnostics.Process]::Start($startInfo)
    } finally {
        $self.ProcessorAffinity = $previousAffinity
    }

    try {
        $output = $process.StandardOutput.ReadToEndAsync()
        $errors = $process.StandardError.ReadToEndAsync()
        if (!$process.WaitForExit($TimeoutMinutes * 60000)) {
            $process.Kill($true)
            throw "Timed out: $($build.Name) $label"
        }
        $process.WaitForExit()
        Set-Content -LiteralPath (Join-Path $directory "$label.txt") -Value ($output.Result + $errors.Result)
        if ($process.ExitCode -ne 0) { throw "Probe failed with exit code $($process.ExitCode): $(Join-Path $directory "$label.txt")" }
    } finally {
        $process.Dispose()
        Remove-Item -LiteralPath $workPath -Recurse -Force -ErrorAction SilentlyContinue
    }

    $header = (Get-Content -LiteralPath $resultPath -Raw | ConvertFrom-Json).Header
    Assert-Environment $header
    if (!$script:headerShown) {
        $sets = ($header.InstructionSets.PSObject.Properties | ForEach-Object { "$($_.Name) $(if ($_.Value) { 'on' } else { 'off' })" }) -join ', '
        Write-Host "$Mode mode: affinity $($header.Affinity) = $($header.LogicalProcessors) logical processors on $($header.PhysicalCores) physical cores; Vector<byte>.Count $($header.VectorByteCount); $sets; $($header.GcLatencyMode) workstation GC; heap limit $($header.GcHeapHardLimitBytes / 1MB) MB"
        $script:headerShown = $true
    }
    Write-Host ('{0,6:F1} s  {1}  {2}' -f $watch.Elapsed.TotalSeconds, $build.Name, $label)
}

$processAffinity = Get-Affinity
$headerShown = $false
$plan = if ($Fingerprint) { @(Get-DefaultFingerprintPlan) } else { @(Get-DefaultTimingPlan) }
if ($Images -or $Stages) {
    if (!$Images) { $Images = @($plan | ForEach-Object Image | Select-Object -Unique) }
    if (!$Stages) { $Stages = @($plan | Where-Object Image -in $Images | ForEach-Object Stages | Select-Object -Unique) }
    if (!$Stages) { $Stages = @($plan | ForEach-Object Stages | Select-Object -Unique) }
    $plan = @(New-Plan $Images $Stages)
}
if ($Fingerprint) { $Rounds = 1 }

foreach ($build in $builds) { New-Item -ItemType Directory -Path (Join-Path $outputPath $build.Name) | Out-Null }
foreach ($step in $plan) {
    foreach ($round in 1..$Rounds) {
        foreach ($build in $builds) { Invoke-Probe $build $step $round }
    }
}

$probe = Join-Path $builds[-1].Path 'NINA.Benchmark.exe'
$directories = @(if ($Reference) { (Resolve-Path -LiteralPath $Reference).Path }) + @($builds | ForEach-Object { Join-Path $outputPath $_.Name })
if ($B) {
    & $probe --image-pipeline --compare $directories[0] $directories[1] --tolerance $Tolerance.ToString([cultureinfo]::InvariantCulture) | Tee-Object (Join-Path $outputPath 'comparison.md')
} else {
    & $probe --image-pipeline --report $directories[0] | Tee-Object (Join-Path $outputPath 'report.md')
}
exit $LASTEXITCODE
