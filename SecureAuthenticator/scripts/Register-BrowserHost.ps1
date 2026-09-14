param(
    [Parameter(Mandatory)][ValidateSet('Chrome','Edge','Firefox')][string]$Browser,
    [Parameter(Mandatory)][string]$ExtensionId,
    [string]$HostPath
)
$ErrorActionPreference = 'Stop'
if (-not $HostPath) {
    $portableHost = Join-Path $PSScriptRoot 'BrowserHost/SecureAuthenticator.BrowserHost.exe'
    $HostPath = if (Test-Path -LiteralPath $portableHost) { $portableHost } else { Join-Path (Split-Path $PSScriptRoot -Parent) 'artifacts/browser-host/SecureAuthenticator.BrowserHost.exe' }
}
if ($Browser -ne 'Firefox' -and $ExtensionId -notmatch '^[a-p]{32}$') { throw 'Copy the 32-letter extension ID from the browser extensions page.' }
if ($Browser -eq 'Firefox' -and $ExtensionId -ne 'secure-authenticator@local') { throw 'Firefox ID must be secure-authenticator@local.' }
$resolvedHost = (Resolve-Path -LiteralPath $HostPath).Path
$manifest = [ordered]@{ name='com.secureauthenticator.host'; description='Secure Authenticator local bridge'; path=$resolvedHost; type='stdio' }
if ($Browser -eq 'Firefox') { $manifest.allowed_extensions = @($ExtensionId) }
else { $manifest.allowed_origins = @("chrome-extension://$ExtensionId/") }
$folder = Join-Path $env:LOCALAPPDATA 'SecureAuthenticator/NativeMessaging'
New-Item -ItemType Directory -Force $folder | Out-Null
$manifestPath = Join-Path $folder "$Browser.json"
$manifest | ConvertTo-Json -Depth 5 | Set-Content -LiteralPath $manifestPath -Encoding utf8
$vendor = switch ($Browser) { 'Chrome' { 'Google/Chrome' }; 'Edge' { 'Microsoft/Edge' }; 'Firefox' { 'Mozilla' } }
$registry = "HKCU:\Software\$($vendor.Replace('/','\'))\NativeMessagingHosts\com.secureauthenticator.host"
New-Item -Path $registry -Force | Out-Null
Set-Item -LiteralPath $registry -Value $manifestPath
Write-Host "Registered $Browser host for the current Windows user."
