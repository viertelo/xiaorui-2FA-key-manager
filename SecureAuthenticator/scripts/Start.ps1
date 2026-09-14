$ErrorActionPreference = 'Stop'
$solutionRoot = Split-Path $PSScriptRoot -Parent
$candidates = @(
    'artifacts/desktop/SecureAuthenticator.WinUI.exe',
    'src/SecureAuthenticator.WinUI/bin/x64/Release/net10.0-windows10.0.26100.0/win-x64/SecureAuthenticator.WinUI.exe'
)
$executable = $candidates | ForEach-Object { Join-Path $solutionRoot $_ } | Where-Object { Test-Path -LiteralPath $_ } | Select-Object -First 1
if (-not $executable) { throw 'Run scripts/Build.ps1 -Publish first.' }
Start-Process -FilePath $executable
