$ErrorActionPreference = 'Stop'
$solutionRoot = Split-Path $PSScriptRoot -Parent
$output = Join-Path $solutionRoot 'artifacts/extension-firefox'
New-Item -ItemType Directory -Force $output | Out-Null
foreach ($file in @('popup.html','popup.js')) { Copy-Item -LiteralPath (Join-Path $solutionRoot "extension/$file") -Destination $output -Force }
Copy-Item -LiteralPath (Join-Path $solutionRoot 'extension/vendor') -Destination $output -Recurse -Force
$manifest = Get-Content -LiteralPath (Join-Path $solutionRoot 'extension/manifest.json') -Raw | ConvertFrom-Json
$manifest | Add-Member browser_specific_settings @{ gecko = @{ id='secure-authenticator@local'; strict_min_version='140.0'; data_collection_permissions=@{ required=@('none') } } }
$manifest | ConvertTo-Json -Depth 10 | Set-Content -LiteralPath (Join-Path $output 'manifest.json') -Encoding utf8
Write-Host "Firefox extension prepared at $output"
