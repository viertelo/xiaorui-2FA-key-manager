param([string]$Version = '0.2.1')
$ErrorActionPreference = 'Stop'
if ($Version -notmatch '^\d+\.\d+\.\d+([.-][a-zA-Z0-9.-]+)?$') { throw 'Invalid version.' }
$solutionRoot = Split-Path $PSScriptRoot -Parent
& (Join-Path $PSScriptRoot 'Build.ps1')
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
Copy-Item -LiteralPath (Join-Path $solutionRoot '../docs/PORTABLE.md') -Destination (Join-Path $package '使用说明.md')
Copy-Item -LiteralPath (Join-Path $solutionRoot '../SECURITY.md') -Destination $package
$unsafe = Get-ChildItem -LiteralPath $package -Recurse -File | Where-Object { $_.Extension -in @('.db','.sav','.pfx','.log','.pdb') -or $_.Name -eq 'settings.json' }
if ($unsafe) { throw 'Unexpected local data, credentials or debug files in package.' }
$zip = Join-Path $artifacts "$name.zip"
$tempZip = Join-Path $artifacts "$name.$([Guid]::NewGuid().ToString('N')).zip"
[IO.Compression.ZipFile]::CreateFromDirectory($staging, $tempZip, [IO.Compression.CompressionLevel]::Optimal, $false)
# Reopen and verify required entries before replacing a previous package.
$archive = [IO.Compression.ZipFile]::OpenRead($tempZip)
try {
    foreach ($required in @('SecureAuthenticator.WinUI.exe','SecureAuthenticator.WinUI.pri','portable.mode','BrowserHost/SecureAuthenticator.BrowserHost.exe','Extension/manifest.json')) {
        if (-not $archive.GetEntry("$name/$required")) { throw "ZIP entry missing: $required" }
    }
} finally { $archive.Dispose() }
Move-Item -LiteralPath $tempZip -Destination $zip -Force
$hash = (Get-FileHash -LiteralPath $zip -Algorithm SHA256).Hash.ToLowerInvariant()
Set-Content -LiteralPath "$zip.sha256" -Value "$hash  $name.zip" -Encoding ascii
Write-Output "Portable ZIP: $zip"
Write-Output "SHA256: $hash"
Write-Output "Staging directory for verification: $package"
