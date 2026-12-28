param(
    [string[]]$Files,
    [string]$PublishDirectory,
    [string]$CertThumbprint,
    [string]$TimestampUrl = 'http://time.certum.pl',
    [string]$SignToolPath,
    [int]$MaxRetries = 3,
    [switch]$AllowFailure
)

$ErrorActionPreference = 'Stop'

function Resolve-SignToolPath {
    param([string]$ExplicitPath)

    if (-not [string]::IsNullOrWhiteSpace($ExplicitPath)) {
        if (-not (Test-Path -LiteralPath $ExplicitPath)) {
            throw "Specified signtool.exe path does not exist: $ExplicitPath"
        }

        return (Resolve-Path -LiteralPath $ExplicitPath).Path
    }

    $command = Get-Command signtool.exe -ErrorAction SilentlyContinue
    if ($command) {
        return $command.Source
    }

    $kitsRoot = Join-Path ${env:ProgramFiles(x86)} 'Windows Kits\10\bin'
    if (Test-Path -LiteralPath $kitsRoot) {
        $candidate = Get-ChildItem -Path $kitsRoot -Filter 'signtool.exe' -Recurse -ErrorAction SilentlyContinue |
            Where-Object { $_.Directory.Name -eq 'x64' } |
            Sort-Object FullName -Descending |
            Select-Object -First 1
        if ($candidate) {
            return $candidate.FullName
        }
    }

    return $null
}

function Test-AuthenticodeSignature {
    param(
        [string]$ToolPath,
        [string]$FilePath
    )

    $PSNativeCommandUseErrorActionPreference = $false
    & $ToolPath verify /pa $FilePath 2>&1 | Out-Null
    return ($LASTEXITCODE -eq 0)
}

function Invoke-SignTool {
    param(
        [string]$ToolPath,
        [string[]]$SelectorArgs,
        [string]$TimestampServer,
        [string[]]$TargetPaths
    )

    $PSNativeCommandUseErrorActionPreference = $false
    & $ToolPath sign @SelectorArgs /fd SHA256 /tr $TimestampServer /td SHA256 /v @TargetPaths | Out-Host
    return ($LASTEXITCODE -eq 0)
}

if ($MaxRetries -lt 1) {
    throw 'MaxRetries must be at least 1.'
}

$targetSet = [System.Collections.Generic.HashSet[string]]::new([System.StringComparer]::OrdinalIgnoreCase)

if (-not [string]::IsNullOrWhiteSpace($PublishDirectory)) {
    $resolvedPublishDir = (Resolve-Path -LiteralPath $PublishDirectory).Path
    # Recurse to include the translation assemblies in the culture folders.
    $publishedFiles = Get-ChildItem -LiteralPath $resolvedPublishDir -File -Recurse | Where-Object {
        $_.Name -like 'NINA*.dll' -or $_.Name -in @('NINA.exe', 'Accord.Imaging.dll', 'nikoncswrapper.dll')
    }
    foreach ($file in $publishedFiles) {
        [void]$targetSet.Add($file.FullName)
    }
}

foreach ($filePath in $Files) {
    if ([string]::IsNullOrWhiteSpace($filePath)) {
        continue
    }

    if (-not (Test-Path -LiteralPath $filePath)) {
        throw "File to sign does not exist: $filePath"
    }

    [void]$targetSet.Add((Resolve-Path -LiteralPath $filePath).Path)
}

$targets = @($targetSet | Sort-Object)
if ($targets.Count -eq 0) {
    throw 'No target files were provided or discovered for signing.'
}

$resolvedSignTool = Resolve-SignToolPath -ExplicitPath $SignToolPath
if (-not $resolvedSignTool) {
    if ($AllowFailure) {
        Write-Warning 'signtool.exe is unavailable. Skipping optional code signing.'
        exit 0
    }

    throw 'signtool.exe was not found on PATH or in Windows Kits.'
}

$selectorArgs = @('/i', 'Certum', '/a')
if (-not [string]::IsNullOrWhiteSpace($CertThumbprint)) {
    $normalizedThumbprint = ($CertThumbprint -replace '\s+', '').ToUpperInvariant()
    if ($normalizedThumbprint -notmatch '^[0-9A-F]{40}$') {
        throw "CertThumbprint must be a 40-character hexadecimal SHA-1 thumbprint. Received length: $($normalizedThumbprint.Length)."
    }

    $selectorArgs = @('/sha1', $normalizedThumbprint)
}

Write-Host "Signing $($targets.Count) file(s) using $resolvedSignTool..."

$pending = @($targets)
for ($attempt = 1; $attempt -le $MaxRetries -and $pending.Count -gt 0; $attempt++) {
    if ($attempt -eq 1) {
        $batchSucceeded = Invoke-SignTool `
            -ToolPath $resolvedSignTool `
            -SelectorArgs $selectorArgs `
            -TimestampServer $TimestampUrl `
            -TargetPaths $pending
        if ($batchSucceeded) {
            $pending = @()
            break
        }
    } else {
        Write-Warning "Retrying signing for $($pending.Count) remaining file(s) (attempt $attempt of $MaxRetries)..."
        foreach ($filePath in $pending) {
            [void](Invoke-SignTool `
                -ToolPath $resolvedSignTool `
                -SelectorArgs $selectorArgs `
                -TimestampServer $TimestampUrl `
                -TargetPaths @($filePath))
        }
    }

    $pending = @($pending | Where-Object { -not (Test-AuthenticodeSignature -ToolPath $resolvedSignTool -FilePath $_) })
    if ($pending.Count -gt 0 -and $attempt -lt $MaxRetries) {
        $delaySeconds = 5 * $attempt
        Write-Warning "$($pending.Count) file(s) still unsigned after attempt $attempt. Waiting ${delaySeconds}s before retrying..."
        Start-Sleep -Seconds $delaySeconds
    }
}

$unverified = @()
foreach ($filePath in $targets) {
    if (-not (Test-AuthenticodeSignature -ToolPath $resolvedSignTool -FilePath $filePath)) {
        $unverified += $filePath
    }
}

if ($unverified.Count -gt 0) {
    $summary = ($unverified | ForEach-Object { [IO.Path]::GetFileName($_) }) -join ', '
    if ($AllowFailure) {
        Write-Warning "Optional code signing or verification failed for: $summary"
        exit 0
    }

    throw "Code signing or Authenticode verification failed for: $summary"
}

Write-Host "Successfully signed and verified $($targets.Count) file(s)."
