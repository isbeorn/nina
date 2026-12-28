<#
.SYNOPSIS
Measures the image pipeline with BenchmarkDotNet, for two published builds in one table or for the current source.

.EXAMPLE
./NINA.Benchmark/Compare-ImagePipeline.ps1 -Corpus corpus -Baseline bin/baseline -Current bin/current

.EXAMPLE
./NINA.Benchmark/Compare-ImagePipeline.ps1 -Corpus corpus -Filter '*StageBenchmark*' -Frames mono.fits -Stages save-fits/rice -Setups LowPower
#>
param(
    [Parameter(Mandatory)][string]$Corpus,
    # Directories with published NINA.Benchmark builds. Without them the current source is measured.
    [string]$Baseline,
    [string]$Current,
    # '*FrameBenchmark*' only measures complete frames and '*StageBenchmark*' only single stages.
    [string]$Filter = '*ImagePipeline*Benchmark*',
    # Image specs and stage names, see "NINA.Benchmark --image-pipeline". They replace the default combinations.
    [string[]]$Frames,
    [string[]]$Stages,
    [ValidateSet('LowPower', 'Normal')][string[]]$Setups,
    [string]$OutputDirectory = 'TestResults/image-pipeline/benchmark'
)

$ErrorActionPreference = 'Stop'

$project = Join-Path $PSScriptRoot 'NINA.Benchmark.csproj'
$variables = @{
    NINA_BENCHMARK_CORPUS = (Resolve-Path -LiteralPath $Corpus).Path
    NINA_BENCHMARK_BASELINE = if ($Baseline) { (Resolve-Path -LiteralPath $Baseline).Path }
    NINA_BENCHMARK_CURRENT = if ($Current) { (Resolve-Path -LiteralPath $Current).Path }
    NINA_BENCHMARK_FRAMES = $Frames -join ';'
    NINA_BENCHMARK_STAGES = $Stages -join ';'
    NINA_BENCHMARK_SETUPS = $Setups -join ';'
}

$build = @('-c', 'Release', '-p:UseSharedCompilation=false', '-p:GeneratePackageOnBuild=false', '-p:RunPostBuildEvent=Never')
dotnet build $project @build
if ($LASTEXITCODE -ne 0) { exit $LASTEXITCODE }

$previous = @{}
foreach ($name in $variables.Keys) { $previous[$name] = [Environment]::GetEnvironmentVariable($name) }
try {
    foreach ($name in $variables.Keys) { [Environment]::SetEnvironmentVariable($name, $variables[$name]) }
    dotnet run --project $project -c Release --no-build -- --filter $Filter --artifacts $OutputDirectory
    $exitCode = $LASTEXITCODE
} finally {
    foreach ($name in $previous.Keys) { [Environment]::SetEnvironmentVariable($name, $previous[$name]) }
}
exit $exitCode
