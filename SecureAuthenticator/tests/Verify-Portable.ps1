param([string]$ZipPath = '')
$ErrorActionPreference = 'Stop'
if (-not $ZipPath) {
    [xml]$propsXml = Get-Content -LiteralPath (Join-Path $PSScriptRoot '../Directory.Build.props') -Raw -Encoding utf8
    $version = ($propsXml.Project.PropertyGroup.Version | Where-Object { $_ } | Select-Object -First 1).Trim()
    $ZipPath = Join-Path $PSScriptRoot "../artifacts/SecureAuthenticator-$version-win-x64-portable.zip"
}
$zip = (Resolve-Path -LiteralPath $ZipPath).Path
$root = Join-Path (Split-Path $zip -Parent) ('portable-verify-' + [Guid]::NewGuid().ToString('N'))
[IO.Compression.ZipFile]::ExtractToDirectory($zip, $root)
$package = (Get-ChildItem -LiteralPath $root -Directory | Select-Object -First 1).FullName
$info = [Diagnostics.ProcessStartInfo]::new((Join-Path $package 'SecureAuthenticator.WinUI.exe'))
$info.UseShellExecute = $false
$info.WorkingDirectory = $package
$info.Environment.Remove('SECUREAUTHENTICATOR_VAULT_PATH') | Out-Null
$process = [Diagnostics.Process]::Start($info)
try {
    if ($process.WaitForExit(10000)) { throw "Portable app exited early: $($process.ExitCode)" }
    $dataFile = Join-Path $package 'Data/vault.db'
    if (-not (Test-Path -LiteralPath $dataFile)) { throw 'Portable app did not initialize its local Data directory.' }
    Write-Output "PASS: extracted portable app stays running (PID $($process.Id))"
    Write-Output "PASS: vault initialized beside executable: $dataFile"
    & (Join-Path $PSScriptRoot 'Verify-BrowserHost.ps1') -HostPath (Join-Path $package 'BrowserHost/SecureAuthenticator.BrowserHost.exe')
    Write-Output "Verified extraction: $package"
} finally {
    if (-not $process.HasExited) {
        $process.CloseMainWindow() | Out-Null
        if (-not $process.WaitForExit(3000)) { $process.Kill(); $process.WaitForExit() }
    }
    $process.Dispose()
}
