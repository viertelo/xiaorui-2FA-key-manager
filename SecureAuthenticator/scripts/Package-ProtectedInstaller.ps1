param(
    [string]$Version = '',
    [string]$ThemidaPath = '',
    [string]$ProjectTmd = '',
    [switch]$SkipThemida,
    [switch]$SkipTests,
    [switch]$OpenThemidaGui,
    [switch]$RequireNode
)

$ErrorActionPreference = 'Stop'
$solutionRoot = Split-Path $PSScriptRoot -Parent

if (-not $Version) {
    [xml]$propsXml = Get-Content -LiteralPath (Join-Path $solutionRoot 'Directory.Build.props') -Raw -Encoding utf8
    $Version = ($propsXml.Project.PropertyGroup.Version | Where-Object { $_ } | Select-Object -First 1).Trim()
}

if ($Version -notmatch '^\d+\.\d+\.\d+([.-][a-zA-Z0-9.-]+)?$') {
    throw "Invalid version format: $Version. Expected semver like '0.2.2'."
}

# Assert extension version parity with product version
$extManifest = Get-Content -LiteralPath (Join-Path $solutionRoot 'extension/manifest.json') -Raw -Encoding utf8 | ConvertFrom-Json
$extPkg = Get-Content -LiteralPath (Join-Path $solutionRoot 'extension/package.json') -Raw -Encoding utf8 | ConvertFrom-Json
$extLock = Get-Content -LiteralPath (Join-Path $solutionRoot 'extension/package-lock.json') -Raw -Encoding utf8 | ConvertFrom-Json -AsHashtable
if ($extManifest.version -ne $Version -or $extPkg.version -ne $Version -or $extLock['version'] -ne $Version) {
    throw "Version drift detected: Directory.Build.props=$Version, manifest=$($extManifest.version), package.json=$($extPkg.version), package-lock=$($extLock['version'])."
}

$artifacts = Join-Path $solutionRoot 'artifacts'
New-Item -ItemType Directory -Force -Path $artifacts | Out-Null

Write-Host "==========================================================" -ForegroundColor Cyan
Write-Host " Secure Authenticator High-Security Installer Pipeline" -ForegroundColor Green
Write-Host " Version: $Version" -ForegroundColor Yellow
Write-Host "==========================================================" -ForegroundColor Cyan

# Step 1: Solution Build and Automated Testing
if (-not $SkipTests) {
    Write-Host "[1/5] Building solution and executing test suite..." -ForegroundColor Cyan
    & (Join-Path $PSScriptRoot 'Build.ps1') -RequireNode:$RequireNode
    if ($LASTEXITCODE -ne 0) {
        throw 'Build or test verification failed. Aborting package creation.'
    }
} else {
    Write-Host "[1/5] Skipping tests as requested (-SkipTests)..." -ForegroundColor Yellow
}

# Step 2: Staging Application Release Binaries
Write-Host "[2/5] Publishing Self-Contained Desktop & Browser Host..." -ForegroundColor Cyan
$stagingGuid = [Guid]::NewGuid().ToString('N')
$staging = Join-Path $artifacts "installer-staging-$stagingGuid"
New-Item -ItemType Directory -Force -Path $staging | Out-Null

try {
    # Publish WinUI 3 Desktop App
    $winuiProject = Join-Path $solutionRoot 'src/SecureAuthenticator.WinUI/SecureAuthenticator.WinUI.csproj'
    Write-Host "  -> Publishing SecureAuthenticator.WinUI (win-x64 Release)..." -ForegroundColor Gray
    dotnet publish $winuiProject -c Release -r win-x64 --self-contained true `
        "-p:Version=$Version" "-p:DebugType=None" "-p:GenerateResourcePriorities=false" `
        -o $staging
    if ($LASTEXITCODE -ne 0) { throw 'WinUI publish failed.' }

    $winuiPri = Join-Path $staging 'SecureAuthenticator.WinUI.pri'
    if (-not (Test-Path -LiteralPath $winuiPri)) {
        throw 'Published XAML resource index (SecureAuthenticator.WinUI.pri) is missing.'
    }

    # Publish BrowserHost Native Messaging App
    $hostProject = Join-Path $solutionRoot 'src/SecureAuthenticator.BrowserHost/SecureAuthenticator.BrowserHost.csproj'
    $hostStaging = Join-Path $staging 'BrowserHost'
    Write-Host "  -> Publishing SecureAuthenticator.BrowserHost (win-x64 Release)..." -ForegroundColor Gray
    dotnet publish $hostProject -c Release -r win-x64 --self-contained true `
        "-p:Version=$Version" "-p:DebugType=None" `
        -o $hostStaging
    if ($LASTEXITCODE -ne 0) { throw 'BrowserHost publish failed.' }

    # Copy Extension Assets
    $extensionStaging = Join-Path $staging 'Extension'
    New-Item -ItemType Directory -Force -Path $extensionStaging | Out-Null
    foreach ($file in @('manifest.json', 'popup.html', 'popup.js')) {
        $extSrc = Join-Path $solutionRoot "extension/$file"
        if (Test-Path -LiteralPath $extSrc) {
            Copy-Item -LiteralPath $extSrc -Destination $extensionStaging
        }
    }
    $extVendor = Join-Path $solutionRoot 'extension/vendor'
    if (Test-Path -LiteralPath $extVendor) {
        Copy-Item -LiteralPath $extVendor -Destination $extensionStaging -Recurse
    }

    # Copy Companion Scripts & Docs (including all offline docs referenced by SECURITY.md)
    Copy-Item -LiteralPath (Join-Path $PSScriptRoot 'Register-BrowserHost.ps1') -Destination $staging
    $docSec = Join-Path $solutionRoot '../SECURITY.md'
    if (Test-Path -LiteralPath $docSec) {
        Copy-Item -LiteralPath $docSec -Destination $staging
    }
    $docsStaging = Join-Path $staging 'docs'
    New-Item -ItemType Directory -Force -Path $docsStaging | Out-Null
    foreach ($doc in @('IMPORT.md', 'SECURITY-REVIEW-2026-09-14.md')) {
        $docSrc = Join-Path $solutionRoot "../docs/$doc"
        if (Test-Path -LiteralPath $docSrc) {
            Copy-Item -LiteralPath $docSrc -Destination $docsStaging
        }
    }
    foreach ($md in @((Join-Path $staging 'SECURITY.md'), (Join-Path $docsStaging 'IMPORT.md'), (Join-Path $docsStaging 'SECURITY-REVIEW-2026-09-14.md'))) {
        if (-not (Test-Path -LiteralPath $md)) { continue }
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
    # Repo-root README.md references developer/design docs not shipped in installer; ship SECURITY.md + docs/*.md only.

    # Remove any unneeded debug/runtime/temporary artifacts
    $unsafeFiles = Get-ChildItem -LiteralPath $staging -Recurse -File |
        Where-Object { $_.Extension -in @('.db', '.sav', '.pfx', '.log', '.pdb') -or $_.Name -eq 'settings.json' }
    if ($unsafeFiles) {
        Write-Warning "Removing $(($unsafeFiles).Count) development/secret/debug files from staging."
        $unsafeFiles | Remove-Item -Force
    }

    # Step 3: Themida High-Security Protection
    Write-Host "[3/5] Applying Themida Security Protection..." -ForegroundColor Cyan

    # Dynamically resolve local confidential configuration if present
    $secretsCandidates = @(
        (Join-Path $solutionRoot 'build.secrets.local.json'),
        (Join-Path $solutionRoot '../build.secrets.local.json'),
        (Join-Path $PSScriptRoot 'build.secrets.local.json')
    )
    $localSecrets = $null
    foreach ($sf in $secretsCandidates) {
        if (Test-Path -LiteralPath $sf) {
            try {
                $localSecrets = Get-Content -LiteralPath $sf -Raw -Encoding utf8 | ConvertFrom-Json
                Write-Host "  -> Loaded confidential local build configuration: $(Split-Path $sf -Leaf)" -ForegroundColor DarkGray
                break
            } catch {
                Write-Warning "Failed to parse configuration from ${sf}: $_"
            }
        }
    }

    if (-not $ThemidaPath) {
        if ($localSecrets -and $localSecrets.Themida -and $localSecrets.Themida.ExecutablePath) {
            $ThemidaPath = $localSecrets.Themida.ExecutablePath
        } elseif ($env:THEMIDA_PATH) {
            $ThemidaPath = $env:THEMIDA_PATH
        } else {
            $defaultLocations = @(
                'C:\Program Files\Themida\Themida.exe',
                'C:\Program Files (x86)\Themida\Themida.exe'
            )
            foreach ($loc in $defaultLocations) {
                if (Test-Path -LiteralPath $loc) { $ThemidaPath = $loc; break }
            }
        }
    }

    if (-not $ProjectTmd -and $localSecrets -and $localSecrets.Themida -and $localSecrets.Themida.ProjectPath) {
        $ProjectTmd = $localSecrets.Themida.ProjectPath
    }

    $tmdCandidates = @()
    if ($ProjectTmd) { $tmdCandidates += $ProjectTmd }
    $tmdCandidates += @(
        (Join-Path $solutionRoot 'SecureAuthenticator.tmd'),
        (Join-Path $PSScriptRoot 'SecureAuthenticator.tmd'),
        (Join-Path $solutionRoot 'SecureAuthenticator/SecureAuthenticator.tmd'),
        (Join-Path $artifacts 'SecureAuthenticator.tmd')
    )

    $resolvedTmd = $null
    foreach ($candidate in $tmdCandidates) {
        if ($candidate -and (Test-Path -LiteralPath $candidate)) {
            $resolvedTmd = (Resolve-Path -LiteralPath $candidate).Path
            break
        }
    }

    if ($SkipThemida) {
        Write-Host "  -> Themida protection skipped via -SkipThemida flag." -ForegroundColor Yellow
    } elseif (-not $ThemidaPath -or -not (Test-Path -LiteralPath $ThemidaPath)) {
        Write-Warning "Themida executable not found. (Configured path: '$ThemidaPath')"
        Write-Warning "Configure 'Themida.ExecutablePath' in build.secrets.local.json or pass -ThemidaPath."
    } elseif (-not $resolvedTmd) {
        Write-Warning "================================================================"
        Write-Warning " Themida project file (.tmd) not found!"
        Write-Warning " Themida requires a .tmd project file to store the high-security"
        Write-Warning " protection options (Multi-VM, Anti-Debug, Memory Protection)."
        Write-Warning "================================================================"
        Write-Host "  Expected location: $(Join-Path $solutionRoot 'SecureAuthenticator.tmd')" -ForegroundColor Yellow
        Write-Host "  Guide: See docs/THEMIDA_PROTECTION_GUIDE.md for recommended settings." -ForegroundColor Yellow

        if ($OpenThemidaGui) {
            Write-Host "  -> Launching Themida GUI for one-time configuration..." -ForegroundColor Cyan
            $mainExeToProtect = Join-Path $staging 'SecureAuthenticator.WinUI.exe'
            Start-Process -FilePath $ThemidaPath -ArgumentList "`"$mainExeToProtect`""
            Write-Host "  Please configure your high-protection settings in Themida and save as:" -ForegroundColor Green
            Write-Host "  $((Join-Path $solutionRoot 'SecureAuthenticator.tmd'))" -ForegroundColor White
            Read-Host "  Press Enter after saving the .tmd project file to continue..."

            if (Test-Path -LiteralPath (Join-Path $solutionRoot 'SecureAuthenticator.tmd')) {
                $resolvedTmd = (Join-Path $solutionRoot 'SecureAuthenticator.tmd')
            }
        }

        if (-not $resolvedTmd) {
            Write-Warning "Proceeding with packaging without Themida. (Use -OpenThemidaGui to create .tmd)"
        }
    }

    $themidaApplied = $false
    if (-not $SkipThemida -and $ThemidaPath -and (Test-Path -LiteralPath $ThemidaPath) -and $resolvedTmd -and (Test-Path -LiteralPath $resolvedTmd)) {
        Write-Host "  -> Found Themida project: $resolvedTmd" -ForegroundColor Green
        $themidaReturnCodes = @{
            0 = 'Protection successful'
            1 = 'Project file does not exist or is invalid'
            2 = 'File to protect cannot be opened'
            3 = 'File already protected'
            4 = 'Error in inserted SecureEngine macros'
            5 = 'Internal protection error'
            6 = 'Cannot write protected file to disk'
            7 = 'Error opening/reading splash file'
            8 = 'Taggant certificate cannot be applied'
        }

        # Protect SecureAuthenticator.WinUI.exe
        $targetWinUI = Join-Path $staging 'SecureAuthenticator.WinUI.exe'
        $unprotectedWinUI = Join-Path $staging 'SecureAuthenticator.WinUI.unprotected.exe'
        Copy-Item -LiteralPath $targetWinUI -Destination $unprotectedWinUI -Force
        
        Write-Host "  -> Protecting SecureAuthenticator.WinUI.exe with Themida..." -ForegroundColor Gray
        $proc = Start-Process -FilePath $ThemidaPath `
            -ArgumentList @('/protect', "`"$resolvedTmd`"", '/inputfile', "`"$unprotectedWinUI`"", '/outputfile', "`"$targetWinUI`"", '/shareconsole', '/q') `
            -Wait -PassThru -NoNewWindow

        $msg = if ($themidaReturnCodes.ContainsKey($proc.ExitCode)) { $themidaReturnCodes[$proc.ExitCode] } else { "Unknown code $($proc.ExitCode)" }
        if ($proc.ExitCode -ne 0) {
            Write-Warning "Themida protection for WinUI failed with exit code $($proc.ExitCode): $msg."
            Move-Item -LiteralPath $unprotectedWinUI -Destination $targetWinUI -Force
        } else {
            Write-Host "  [OK] SecureAuthenticator.WinUI.exe successfully protected by Themida!" -ForegroundColor Green
            $themidaApplied = $true
            Remove-Item -LiteralPath $unprotectedWinUI -Force -ErrorAction SilentlyContinue
        }

        # Protect SecureAuthenticator.BrowserHost.exe
        $targetHost = Join-Path $hostStaging 'SecureAuthenticator.BrowserHost.exe'
        if (Test-Path -LiteralPath $targetHost) {
            $unprotectedHost = Join-Path $hostStaging 'SecureAuthenticator.BrowserHost.unprotected.exe'
            Copy-Item -LiteralPath $targetHost -Destination $unprotectedHost -Force

            Write-Host "  -> Protecting SecureAuthenticator.BrowserHost.exe with Themida..." -ForegroundColor Gray
            $procHost = Start-Process -FilePath $ThemidaPath `
                -ArgumentList @('/protect', "`"$resolvedTmd`"", '/inputfile', "`"$unprotectedHost`"", '/outputfile', "`"$targetHost`"", '/shareconsole', '/q') `
                -Wait -PassThru -NoNewWindow

            if ($procHost.ExitCode -eq 0) {
                Write-Host "  [OK] SecureAuthenticator.BrowserHost.exe successfully protected by Themida!" -ForegroundColor Green
                Remove-Item -LiteralPath $unprotectedHost -Force -ErrorAction SilentlyContinue
            } else {
                Write-Warning "Themida protection for BrowserHost returned code $($procHost.ExitCode). Keeping original executable."
                Move-Item -LiteralPath $unprotectedHost -Destination $targetHost -Force
            }
        }
    }

    # Step 4: Compile Windows Installer (.exe)
    Write-Host "[4/5] Compiling Windows Setup Installer with Inno Setup..." -ForegroundColor Cyan

    $iscc = $null
    $isccCommand = Get-Command iscc -ErrorAction SilentlyContinue
    if ($isccCommand) {
        $iscc = $isccCommand.Source
    } else {
        $isccCandidates = @(
            "$env:LOCALAPPDATA\Programs\Inno Setup 6\iscc.exe",
            "$env:ProgramFiles\Inno Setup 6\iscc.exe",
            "${env:ProgramFiles(x86)}\Inno Setup 6\iscc.exe",
            "C:\Users\$env:USERNAME\scoop\apps\inno-setup\current\iscc.exe",
            "C:\Users\$env:USERNAME\scoop\shims\iscc.exe"
        )
        foreach ($c in $isccCandidates) {
            if (Test-Path -LiteralPath $c) { $iscc = $c; break }
        }
    }

    $setupBaseName = "SecureAuthenticator-$Version-win-x64-Setup"
    $setupExePath = Join-Path $artifacts "$setupBaseName.exe"
    $appIconPath = Join-Path $solutionRoot 'src/SecureAuthenticator.WinUI/Assets/AppIcon.ico'
    $issScript = Join-Path $PSScriptRoot 'installer.iss'

    if ($iscc -and (Test-Path -LiteralPath $iscc)) {
        Write-Host "  -> Using Inno Setup Compiler: $iscc" -ForegroundColor Gray
        $isccArgs = @(
            "/DMyAppVersion=$Version",
            "/DMySourceDir=$staging",
            "/DMyOutputDir=$artifacts",
            "/DMyOutputBaseFilename=$setupBaseName",
            "/DMyAppIcon=$appIconPath",
            "/Q",
            $issScript
        )
        $isccProc = Start-Process -FilePath $iscc -ArgumentList $isccArgs -Wait -PassThru -NoNewWindow
        if ($isccProc.ExitCode -ne 0) {
            throw "Inno Setup compilation failed with exit code $($isccProc.ExitCode)."
        }
    } else {
        # Fallback: Create 7-Zip SFX installer
        Write-Host "  -> Inno Setup not found. Falling back to 7-Zip Self-Extracting GUI Package..." -ForegroundColor Yellow
        $7zCmd = Get-Command 7z -ErrorAction SilentlyContinue
        $7zExe = if ($7zCmd) { $7zCmd.Source } else { $null }
        if (-not $7zExe) {
            $7zExe = "C:\Users\$env:USERNAME\scoop\apps\7zip\current\7z.exe"
        }
        $sfxModule = "C:\Users\$env:USERNAME\scoop\apps\7zip\current\7z.sfx"

        if ((Test-Path -LiteralPath $7zExe) -and (Test-Path -LiteralPath $sfxModule)) {
            $temp7z = Join-Path $artifacts "app-$stagingGuid.7z"
            & $7zExe a -t7z $temp7z "$staging\*" -mx=9 -ms=on | Out-Null

            $sfxConfig = Join-Path $artifacts "sfx-config-$stagingGuid.txt"
            Set-Content -Path $sfxConfig -Value ";!@Install@!UTF-8!`nTitle=`"Secure Authenticator v$Version`"`nBeginPrompt=`"Do you want to install Secure Authenticator v$Version?`"`nRunProgram=`"SecureAuthenticator.WinUI.exe`"`n;!@InstallEnd@!" -Encoding UTF8

            cmd.exe /c "copy /b `"$sfxModule`" + `"$sfxConfig`" + `"$temp7z`" `"$setupExePath`"" | Out-Null
            Remove-Item -Path $temp7z, $sfxConfig -Force -ErrorAction SilentlyContinue
        } else {
            throw 'Neither Inno Setup (iscc.exe) nor 7-Zip SFX module found.'
        }
    }

    if (-not (Test-Path -LiteralPath $setupExePath)) {
        throw "Setup package was not generated at '$setupExePath'."
    }

    # Step 5: Verification and Checksum Generation
    Write-Host "[5/5] Verifying installer package and generating checksums..." -ForegroundColor Cyan
    $setupItem = Get-Item -LiteralPath $setupExePath
    $sizeMb = [math]::Round($setupItem.Length / 1MB, 2)
    $sha256 = (Get-FileHash -LiteralPath $setupExePath -Algorithm SHA256).Hash.ToLowerInvariant()
    Set-Content -LiteralPath "$setupExePath.sha256" -Value "$sha256  $($setupItem.Name)" -Encoding ascii

    Write-Host "`n==========================================================" -ForegroundColor Green
    Write-Host " BUILD AND PACKAGING COMPLETED SUCCESSFULLY!" -ForegroundColor Green
    Write-Host "==========================================================" -ForegroundColor Green
    Write-Host " Installer: $setupExePath" -ForegroundColor White
    Write-Host " File Size: $sizeMb MB ($($setupItem.Length) bytes)" -ForegroundColor White
    Write-Host " SHA-256:   $sha256" -ForegroundColor White
    Write-Host " Checksum:  $setupExePath.sha256" -ForegroundColor White
    Write-Host "==========================================================`n" -ForegroundColor Green

    return [PSCustomObject]@{
        InstallerPath = $setupExePath
        SizeMB        = $sizeMb
        SHA256        = $sha256
        ThemidaUsed   = $themidaApplied
    }

} finally {
    if (Test-Path -LiteralPath $staging) {
        Remove-Item -LiteralPath $staging -Recurse -Force -ErrorAction SilentlyContinue
    }
}
