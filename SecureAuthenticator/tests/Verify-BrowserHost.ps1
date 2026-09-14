param([string]$HostPath = (Join-Path $PSScriptRoot '../artifacts/browser-host/SecureAuthenticator.BrowserHost.exe'))
$ErrorActionPreference = 'Stop'
$info = [Diagnostics.ProcessStartInfo]::new((Resolve-Path -LiteralPath $HostPath).Path)
$info.UseShellExecute = $false
$info.CreateNoWindow = $true
$info.RedirectStandardInput = $true
$info.RedirectStandardOutput = $true
$process = [Diagnostics.Process]::Start($info)
function Send-Request([string]$method) {
    $json = @{id=[Guid]::NewGuid().ToString();method=$method} | ConvertTo-Json -Compress
    $body = [Text.Encoding]::UTF8.GetBytes($json)
    $process.StandardInput.BaseStream.Write([BitConverter]::GetBytes($body.Length))
    $process.StandardInput.BaseStream.Write($body)
    $process.StandardInput.BaseStream.Flush()
    $header = [byte[]]::new(4)
    $process.StandardOutput.BaseStream.ReadExactly($header)
    $length = [BitConverter]::ToInt32($header)
    if ($length -lt 1 -or $length -gt 65536) { throw 'Invalid response length' }
    $reply = [byte[]]::new($length)
    $process.StandardOutput.BaseStream.ReadExactly($reply)
    return [Text.Encoding]::UTF8.GetString($reply) | ConvertFrom-Json
}
try {
    $status = Send-Request 'get_status'
    if (-not $status.success) { throw "Desktop bridge unavailable: $($status.error)" }
    Write-Host "PASS: native host to desktop status = $($status.status)"
    if ($status.status -eq 'locked') {
        $add = Send-Request 'add_otp'
        if ($add.error -ne 'VAULT_LOCKED') { throw 'Locked request was not rejected' }
        Write-Host 'PASS: locked desktop rejects browser add request'
    }
    $unsupported = Send-Request 'get_codes'
    if ($unsupported.error -ne 'UNSUPPORTED_METHOD') { throw 'Bulk OTP method exposed' }
    Write-Host 'PASS: unsupported bulk OTP request rejected'
} finally {
    $process.StandardInput.Close()
    if (-not $process.WaitForExit(5000)) { $process.Kill() }
    $process.Dispose()
}
