param(
    [Parameter(Mandatory)]
    [string]$PackageDirectory,
    [Parameter(Mandatory)]
    [string]$CertThumbprint,
    [string]$TimestampUrl = 'http://time.certum.pl',
    [string]$CertificateStoreName = 'My',
    [string]$CertificateStoreLocation = 'CurrentUser',
    [int]$MaxRetries = 3
)

$ErrorActionPreference = 'Stop'

if ($MaxRetries -lt 1) {
    throw 'MaxRetries must be at least 1.'
}

$resolvedPackageDir = (Resolve-Path -LiteralPath $PackageDirectory).Path
$nupkgFiles = @(Get-ChildItem -LiteralPath $resolvedPackageDir -Filter '*.nupkg' -File | Sort-Object Name)
$snupkgFiles = @(Get-ChildItem -LiteralPath $resolvedPackageDir -Filter '*.snupkg' -File | Sort-Object Name)

if ($nupkgFiles.Count -eq 0) {
    throw "No .nupkg files were found in $resolvedPackageDir."
}

$normalizedThumbprint = ($CertThumbprint -replace '\s+', '').ToUpperInvariant()
if ($normalizedThumbprint -match '^[0-9A-F]{64}$') {
    $sha256Fingerprint = $normalizedThumbprint
} elseif ($normalizedThumbprint -match '^[0-9A-F]{40}$') {
    $certPath = "Cert:\$CertificateStoreLocation\$CertificateStoreName\$normalizedThumbprint"
    if (-not (Test-Path -LiteralPath $certPath)) {
        throw "Certificate not found in Windows certificate store at $certPath."
    }

    $certificate = Get-Item -LiteralPath $certPath
    if (-not $certificate.HasPrivateKey) {
        throw "Certificate at $certPath does not expose an accessible private key."
    }

    $sha256Fingerprint = $certificate.GetCertHashString('SHA256').ToUpperInvariant()
} else {
    throw "CertThumbprint must be a 40-character SHA-1 or 64-character SHA-256 hexadecimal fingerprint. Received length: $($normalizedThumbprint.Length)."
}

$packages = @($nupkgFiles + $snupkgFiles)
Write-Host "Signing $($packages.Count) NuGet package(s) ($($nupkgFiles.Count) .nupkg, $($snupkgFiles.Count) .snupkg)..."

$PSNativeCommandUseErrorActionPreference = $false

foreach ($package in $packages) {
    $signed = $false
    for ($attempt = 1; $attempt -le $MaxRetries; $attempt++) {
        Write-Host "Signing $($package.Name) (attempt $attempt of $MaxRetries)..."
        & dotnet nuget sign $package.FullName `
            --certificate-fingerprint $sha256Fingerprint `
            --certificate-store-name $CertificateStoreName `
            --certificate-store-location $CertificateStoreLocation `
            --hash-algorithm SHA256 `
            --timestamper $TimestampUrl `
            --timestamp-hash-algorithm SHA256 `
            --overwrite

        if ($LASTEXITCODE -eq 0) {
            $signed = $true
            break
        }

        if ($attempt -lt $MaxRetries) {
            $delaySeconds = 5 * $attempt
            Write-Warning "dotnet nuget sign failed for $($package.Name) (exit code $LASTEXITCODE). Waiting ${delaySeconds}s before retrying..."
            Start-Sleep -Seconds $delaySeconds
        }
    }

    if (-not $signed) {
        throw "Failed to sign NuGet package $($package.Name) after $MaxRetries attempt(s)."
    }

    & dotnet nuget verify --all --certificate-fingerprint $sha256Fingerprint $package.FullName
    if ($LASTEXITCODE -ne 0) {
        throw "NuGet signature verification failed for $($package.Name) (exit code $LASTEXITCODE)."
    }
}

Write-Host "Successfully signed and verified $($packages.Count) NuGet package(s)."
