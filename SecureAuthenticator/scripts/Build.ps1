param(
    [switch]$Publish,
    [switch]$RequireNode
)
$ErrorActionPreference = 'Stop'
$solutionRoot = Split-Path $PSScriptRoot -Parent
Push-Location $solutionRoot
try {
    dotnet build SecureAuthenticator.slnx -c Release -v minimal
    if ($LASTEXITCODE -ne 0) { throw 'Build failed' }
    New-Item -ItemType Directory -Force artifacts | Out-Null
    dotnet tests/SecureAuthenticator.Tests/bin/Release/net10.0/SecureAuthenticator.Tests.dll --qr-fixture artifacts/qr-fixture.json
    if ($LASTEXITCODE -ne 0) { throw 'Regression tests failed' }
    if (Get-Command node -ErrorAction SilentlyContinue) {
        node tests/Verify-Qr.cjs artifacts/qr-fixture.json
        if ($LASTEXITCODE -ne 0) { throw 'Browser QR test failed' }
    } elseif ($RequireNode) {
        throw 'Node.js is required (-RequireNode) to run browser QR decoder verification.'
    } else {
        Write-Warning 'Node.js unavailable: browser decoder test skipped.'
    }
    if ($Publish) {
        dotnet publish src/SecureAuthenticator.WinUI/SecureAuthenticator.WinUI.csproj -c Release -r win-x64 --self-contained true -o artifacts/desktop
        if ($LASTEXITCODE -ne 0) { throw 'Desktop publish failed' }
        if (-not (Test-Path artifacts/desktop/SecureAuthenticator.WinUI.pri)) { throw 'Published XAML resource index missing' }
        dotnet publish src/SecureAuthenticator.BrowserHost/SecureAuthenticator.BrowserHost.csproj -c Release -r win-x64 --self-contained true -o artifacts/browser-host
        if ($LASTEXITCODE -ne 0) { throw 'Host publish failed' }
    }
} finally { Pop-Location }
