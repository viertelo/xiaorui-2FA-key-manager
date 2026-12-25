param(
    [string]$Version = '',
    [switch]$RequireNode
)
$ErrorActionPreference = 'Stop'
$solutionRoot = Split-Path $PSScriptRoot -Parent

# Single version source of truth: SecureAuthenticator/Directory.Build.props
$propsPath = Join-Path $solutionRoot 'Directory.Build.props'
if (-not $Version) {
    [xml]$propsXml = Get-Content -LiteralPath $propsPath -Raw -Encoding utf8
    $Version = ($propsXml.Project.PropertyGroup.Version | Where-Object { $_ } | Select-Object -First 1).Trim()
}
if ($Version -notmatch '^\d+\.\d+\.\d+([.-][a-zA-Z0-9.-]+)?$') { throw "Invalid version: '$Version'." }

# Assert extension version parity with product version
$extManifest = Get-Content -LiteralPath (Join-Path $solutionRoot 'extension/manifest.json') -Raw -Encoding utf8 | ConvertFrom-Json
$extPkg = Get-Content -LiteralPath (Join-Path $solutionRoot 'extension/package.json') -Raw -Encoding utf8 | ConvertFrom-Json
$extLock = Get-Content -LiteralPath (Join-Path $solutionRoot 'extension/package-lock.json') -Raw -Encoding utf8 | ConvertFrom-Json -AsHashtable
if ($extManifest.version -ne $Version -or $extPkg.version -ne $Version -or $extLock['version'] -ne $Version) {
    throw "Version drift detected: Directory.Build.props=$Version, manifest=$($extManifest.version), package.json=$($extPkg.version), package-lock=$($extLock['version'])."
}

& (Join-Path $PSScriptRoot 'Build.ps1') -RequireNode:$RequireNode
if ($LASTEXITCODE -ne 0) { throw 'Build or tests failed.' }

$artifacts = Join-Path $solutionRoot 'artifacts'
New-Item -ItemType Directory -Force $artifacts | Out-Null
$name = "SecureAuthenticator-$Version-win-x64-portable"
$staging = Join-Path $artifacts ("portable-staging-" + [Guid]::NewGuid().ToString('N'))
$package = Join-Path $staging $name
New-Item -ItemType Directory -Force $package | Out-Null

dotnet publish (Join-Path $solutionRoot 'src/SecureAuthenticator.WinUI/SecureAuthenticator.WinUI.csproj') -c Release -r win-x64 --self-contained true "-p:Version=$Version" "-p:DebugType=None" -o $package
if ($LASTEXITCODE -ne 0) { throw 'Desktop publish failed.' }
if (-not (Test-Path -LiteralPath (Join-Path $package 'SecureAuthenticator.WinUI.pri'))) { throw 'Published XAML resource index missing.' }

dotnet publish (Join-Path $solutionRoot 'src/SecureAuthenticator.BrowserHost/SecureAuthenticator.BrowserHost.csproj') -c Release -r win-x64 --self-contained true "-p:Version=$Version" "-p:DebugType=None" -o (Join-Path $package 'BrowserHost')
if ($LASTEXITCODE -ne 0) { throw 'Browser host publish failed.' }

Set-Content -LiteralPath (Join-Path $package 'portable.mode') -Value 'Data is stored beside this application.' -Encoding utf8

$extension = Join-Path $package 'Extension'
New-Item -ItemType Directory -Force $extension | Out-Null
foreach ($file in @('manifest.json','popup.html','popup.js')) {
    Copy-Item -LiteralPath (Join-Path $solutionRoot "extension/$file") -Destination $extension
}
Copy-Item -LiteralPath (Join-Path $solutionRoot 'extension/vendor') -Destination $extension -Recurse
Copy-Item -LiteralPath (Join-Path $PSScriptRoot 'Register-BrowserHost.ps1') -Destination $package

# Bundle SECURITY.md and all offline docs referenced by it
Copy-Item -LiteralPath (Join-Path $solutionRoot '../SECURITY.md') -Destination $package
$portableDoc = (Get-Content -LiteralPath (Join-Path $solutionRoot '../docs/PORTABLE.md') -Raw -Encoding utf8) -replace '\(\.\./SECURITY\.md\)', '(SECURITY.md)'
Set-Content -LiteralPath (Join-Path $package '使用说明.md') -Value $portableDoc -Encoding utf8 -NoNewline
$docsOut = Join-Path $package 'docs'
New-Item -ItemType Directory -Force $docsOut | Out-Null
foreach ($doc in @('IMPORT.md', 'SECURITY-REVIEW-2026-09-14.md')) {
    Copy-Item -LiteralPath (Join-Path $solutionRoot "../docs/$doc") -Destination $docsOut
}

# Validate offline relative markdown links inside packaged docs
$mdFiles = @((Join-Path $package 'SECURITY.md'), (Join-Path $package '使用说明.md'), (Join-Path $docsOut 'IMPORT.md'), (Join-Path $docsOut 'SECURITY-REVIEW-2026-09-14.md'))
foreach ($md in $mdFiles) {
    $text = Get-Content -LiteralPath $md -Raw -Encoding utf8
    foreach ($m in [regex]::Matches($text, '\[[^\]]+\]\(([^)]+)\)')) {
        $target = $m.Groups[1].Value.Trim()
        if ($target -match '^(https?://|mailto:|#)') { continue }
        $pathOnly = ($target -split '#')[0]
        if (-not $pathOnly.EndsWith('.md', [StringComparison]::OrdinalIgnoreCase)) { continue }
        $resolved = Join-Path (Split-Path $md -Parent) $pathOnly
        if (-not (Test-Path -LiteralPath $resolved)) {
            throw "Broken offline doc link in $(Split-Path $md -Leaf): '$target' -> '$resolved'"
        }
    }
}

$unsafe = Get-ChildItem -LiteralPath $package -Recurse -File | Where-Object { $_.Extension -in @('.db','.sav','.pfx','.log','.pdb') -or $_.Name -eq 'settings.json' }
if ($unsafe) { throw 'Unexpected local data, credentials or debug files in package.' }

$zip = Join-Path $artifacts "$name.zip"
$tempZip = Join-Path $artifacts "$name.$([Guid]::NewGuid().ToString('N')).zip"
[IO.Compression.ZipFile]::CreateFromDirectory($staging, $tempZip, [IO.Compression.CompressionLevel]::Optimal, $false)
# Reopen and verify required entries before replacing a previous package.
$archive = [IO.Compression.ZipFile]::OpenRead($tempZip)
try {
    foreach ($required in @('SecureAuthenticator.WinUI.exe','SecureAuthenticator.WinUI.pri','portable.mode','BrowserHost/SecureAuthenticator.BrowserHost.exe','Extension/manifest.json','SECURITY.md','docs/IMPORT.md','docs/SECURITY-REVIEW-2026-09-14.md')) {
        if (-not $archive.GetEntry("$name/$required")) { throw "ZIP entry missing: $required" }
    }
} finally { $archive.Dispose() }
Move-Item -LiteralPath $tempZip -Destination $zip -Force
$hash = (Get-FileHash -LiteralPath $zip -Algorithm SHA256).Hash.ToLowerInvariant()
Set-Content -LiteralPath "$zip.sha256" -Value "$hash  $name.zip" -Encoding ascii
Write-Output "Portable ZIP: $zip"
Write-Output "SHA256: $hash"
Write-Output "Staging directory for verification: $package"
