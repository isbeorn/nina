param(
    [Parameter(Mandatory)]
    [string]$OutputDirectory,
    [ValidateSet('Baseline', 'ReadyToRun', 'ReadyToRunComposite')]
    [string]$Mode = 'ReadyToRun',
    [ValidateSet('Release', 'SignedRelease')]
    [string]$Configuration = 'Release',
    [switch]$Sign,
    [string]$CertThumbprint,
    [string]$TimestampUrl = 'http://time.certum.pl',
    [string]$SignToolPath,
    [switch]$RequireSign
)

$ErrorActionPreference = 'Stop'
$repositoryRoot = (Resolve-Path (Join-Path $PSScriptRoot '../..')).Path
$outputPath = [IO.Path]::GetFullPath($OutputDirectory)
if ((Test-Path -LiteralPath $outputPath) -and (Get-ChildItem -LiteralPath $outputPath -Force | Select-Object -First 1)) {
    throw 'Use an empty output directory so stale files cannot enter the published application.'
}

$arguments = @(
    'publish', (Join-Path $repositoryRoot 'NINA/NINA.csproj'),
    '-c', $Configuration, '-r', 'win-x64', '--self-contained', 'true',
    '-o', $outputPath, '-m:1', '-p:UseSharedCompilation=false',
    '-p:GeneratePackageOnBuild=false'
)
if ($Mode -eq 'Baseline') {
    $arguments += @('-p:PublishReadyToRun=false', '-p:PublishReadyToRunComposite=false')
} else {
    $arguments += "-p:PublishProfile=$Mode"
}

$timer = [Diagnostics.Stopwatch]::StartNew()
& dotnet @arguments
if ($LASTEXITCODE -ne 0) { throw "Application publishing failed with exit code $LASTEXITCODE." }

if ($Mode -eq 'ReadyToRun') {
    # ReadyToRun.pubxml relies on SDK-internal targets to leave third-party assemblies untouched.
    # Newtonsoft.Json ships signed, so a missing signature means that the filter no longer applies.
    $signature = Get-AuthenticodeSignature -LiteralPath (Join-Path $outputPath 'Newtonsoft.Json.dll')
    if ($signature.Status -eq 'NotSigned') {
        throw 'ReadyToRun stripped the vendor signature from Newtonsoft.Json.dll. Check LimitReadyToRunToOwnAssemblies in ReadyToRun.pubxml.'
    }
}

# These private SDK assets are copied by the existing post-build event, not by publish items.
foreach ($vendor in @('Canon', 'Nikon')) {
    $source = Join-Path $repositoryRoot "NINA/External/x64/$vendor"
    if (Test-Path -LiteralPath $source) {
        $destination = Join-Path $outputPath "External/x64/$vendor"
        New-Item -ItemType Directory -Path $destination -Force | Out-Null
        Get-ChildItem -LiteralPath $source | Copy-Item -Destination $destination -Recurse -Force
    }
}

if ($Sign) {
    # R2R rewrites assemblies. Sign the final published outputs via the shared Certum signing helper.
    $signScript = Join-Path $PSScriptRoot 'sign-files.ps1'
    $signArgs = @{
        PublishDirectory = $outputPath
        TimestampUrl     = $TimestampUrl
    }
    if (-not [string]::IsNullOrWhiteSpace($CertThumbprint)) {
        $signArgs['CertThumbprint'] = $CertThumbprint
    }
    if (-not [string]::IsNullOrWhiteSpace($SignToolPath)) {
        $signArgs['SignToolPath'] = $SignToolPath
    }
    if (-not $RequireSign) {
        $signArgs['AllowFailure'] = $true
    }

    & $signScript @signArgs
}

$timer.Stop()
$files = Get-ChildItem -LiteralPath $outputPath -File -Recurse
[pscustomobject]@{
    Mode = $Mode
    Configuration = $Configuration
    OutputDirectory = $outputPath
    PublishSeconds = $timer.Elapsed.TotalSeconds
    FileCount = $files.Count
    TotalBytes = ($files | Measure-Object Length -Sum).Sum
    PayloadBytesWithoutSymbols = ($files | Where-Object Extension -ne '.pdb' | Measure-Object Length -Sum).Sum
} | ConvertTo-Json | Set-Content -LiteralPath ($outputPath + '.publish.json')

# GitHub's pwsh wrapper must not propagate an optional SignTool failure as the publish result.
exit 0
