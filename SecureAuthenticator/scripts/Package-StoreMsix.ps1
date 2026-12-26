param(
    [string]$MsixVersion = '',
    [string]$StoreIdentityName = '',
    [string]$StorePublisher = '',
    [string]$StorePublisherDisplayName = '',
    [switch]$SkipTests,
    [switch]$RequireNode
)

$ErrorActionPreference = 'Stop'
$solutionRoot = Split-Path $PSScriptRoot -Parent
$winuiProj = Join-Path $solutionRoot 'src/SecureAuthenticator.WinUI/SecureAuthenticator.WinUI.csproj'
$manifestPath = Join-Path $solutionRoot 'src/SecureAuthenticator.WinUI/Package.appxmanifest'
$artifactsDir = Join-Path $solutionRoot 'artifacts'
$outDir = Join-Path $artifactsDir 'store-msix'

if (-not $MsixVersion) {
    [xml]$propsXml = Get-Content -LiteralPath (Join-Path $solutionRoot 'Directory.Build.props') -Raw -Encoding utf8
    $ver = ($propsXml.Project.PropertyGroup.Version | Where-Object { $_ } | Select-Object -First 1).Trim()
    $MsixVersion = if ($ver -match '^\d+\.\d+\.\d+$') { "$ver.0" } else { $ver }
}
if ($MsixVersion -notmatch '^\d+\.\d+\.\d+\.\d+$') {
    throw "Invalid MSIX 4-part version: '$MsixVersion' (expected Major.Minor.Build.Revision, e.g. 0.2.2.0)."
}

if (-not $SkipTests) {
    & (Join-Path $PSScriptRoot 'Build.ps1') -RequireNode:$RequireNode
    if ($LASTEXITCODE -ne 0) { throw 'Build or regression tests failed.' }
}

# Locate Visual Studio MSBuild (required for MSIX / Appx packaging targets)
$msbuild = $null
$vswhere = "${env:ProgramFiles(x86)}\Microsoft Visual Studio\Installer\vswhere.exe"
if (Test-Path -LiteralPath $vswhere) {
    $msbuild = (& $vswhere -latest -requires Microsoft.Component.MSBuild -find 'MSBuild\**\Bin\MSBuild.exe' | Select-Object -First 1)
}
if (-not $msbuild -or -not (Test-Path -LiteralPath $msbuild)) {
    throw 'Visual Studio MSBuild.exe not found. Please install Visual Studio with Windows App SDK / MSIX build tools.'
}

# Optionally update Package.appxmanifest Identity/Version (or restore if not explicitly provided)
$manifestOriginal = Get-Content -LiteralPath $manifestPath -Raw -Encoding utf8
[xml]$manifestXml = $manifestOriginal
$identity = $manifestXml.Package.Identity
$identity.Version = $MsixVersion
if ($StoreIdentityName) { $identity.Name = $StoreIdentityName }
if ($StorePublisher) { $identity.Publisher = $StorePublisher }
if ($StorePublisherDisplayName) { $manifestXml.Package.Properties.PublisherDisplayName = $StorePublisherDisplayName }

$isPlaceholderIdentity = ($identity.Publisher -eq 'CN=AppPublisher')
$manifestModified = ($StoreIdentityName -or $StorePublisher -or $StorePublisherDisplayName -or ($manifestOriginal -notmatch "Version=`"$([regex]::Escape($MsixVersion))`""))

if ($manifestModified) {
    $manifestXml.Save($manifestPath)
}

New-Item -ItemType Directory -Force -Path $outDir | Out-Null
# Clean prior store-msix outputs so the new package is unambiguous
Get-ChildItem -LiteralPath $outDir -Force | Remove-Item -Recurse -Force -ErrorAction SilentlyContinue

try {
    Write-Host "Building Microsoft Store MSIX package ($MsixVersion) via $msbuild ..." -ForegroundColor Cyan
    $msbuildArgs = @(
        $winuiProj,
        '/t:Restore,Build',
        '/p:Configuration=Release',
        '/p:Platform=x64',
        '/p:RuntimeIdentifier=win-x64',
        '/p:BuildMsix=true',
        '/p:GenerateAppxPackageOnBuild=true',
        '/p:UapAppxPackageBuildMode=StoreUpload',
        '/p:AppxBundle=Never',
        '/p:AppxPackageSigningEnabled=false',
        "/p:AppxPackageDir=$outDir\",
        '/v:minimal'
    )
    & $msbuild @msbuildArgs
    if ($LASTEXITCODE -ne 0) { throw "MSBuild MSIX packaging failed with exit code $LASTEXITCODE." }
} finally {
    # If caller did not explicitly pass Store identity parameters, restore manifest to avoid dirty working tree
    if ($manifestModified -and -not ($StoreIdentityName -or $StorePublisher -or $StorePublisherDisplayName)) {
        Set-Content -LiteralPath $manifestPath -Value $manifestOriginal -Encoding utf8 -NoNewline
    }
}

$msixUpload = Get-ChildItem -LiteralPath $outDir -Recurse -Filter '*.msixupload' | Select-Object -First 1
$msixFile = Get-ChildItem -LiteralPath $outDir -Recurse -Filter '*.msix' | Select-Object -First 1

if (-not $msixUpload -and -not $msixFile) {
    throw "No .msixupload or .msix package found under '$outDir'."
}

if ($msixUpload) {
    $hash = (Get-FileHash -LiteralPath $msixUpload.FullName -Algorithm SHA256).Hash.ToLowerInvariant()
    Set-Content -LiteralPath "$($msixUpload.FullName).sha256" -Value "$hash  $($msixUpload.Name)" -Encoding ascii
    Write-Output "MSIXUPLOAD: $($msixUpload.FullName) ($([math]::Round($msixUpload.Length / 1MB, 2)) MB)"
    Write-Output "SHA256: $hash"
}
if ($msixFile) {
    $hash2 = (Get-FileHash -LiteralPath $msixFile.FullName -Algorithm SHA256).Hash.ToLowerInvariant()
    Set-Content -LiteralPath "$($msixFile.FullName).sha256" -Value "$hash2  $($msixFile.Name)" -Encoding ascii
    Write-Output "MSIX: $($msixFile.FullName) ($([math]::Round($msixFile.Length / 1MB, 2)) MB)"
    Write-Output "SHA256: $hash2"
}
if ($isPlaceholderIdentity) {
    Write-Warning "Package.appxmanifest still uses placeholder Publisher 'CN=AppPublisher'. Before uploading to Microsoft Partner Center, pass -StoreIdentityName and -StorePublisher (from Partner Center -> Product Identity), or associate the app in Visual Studio."
}
