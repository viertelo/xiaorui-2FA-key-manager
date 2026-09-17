; Inno Setup 6 Script for Secure Authenticator
; Preprocessor definitions expected:
;   #define MyAppName "Secure Authenticator"
;   #define MyAppVersion "0.2.1"
;   #define MyAppPublisher "Xiaorui"
;   #define MyAppURL "https://github.com/viertelo/xiaorui-2FA-key-manager"
;   #define MyAppExeName "SecureAuthenticator.WinUI.exe"
;   #define MySourceDir "..\artifacts\staging"
;   #define MyOutputDir "..\artifacts"
;   #define MyOutputBaseFilename "SecureAuthenticator-0.2.1-win-x64-Setup"
;   #define MyAppIcon "..\src\SecureAuthenticator.WinUI\Assets\AppIcon.ico"

#ifndef MyAppName
  #define MyAppName "Secure Authenticator"
#endif

#ifndef MyAppVersion
  #define MyAppVersion "0.2.1"
#endif

#ifndef MyAppPublisher
  #define MyAppPublisher "Xiaorui"
#endif

#ifndef MyAppURL
  #define MyAppURL "https://github.com/viertelo/xiaorui-2FA-key-manager"
#endif

#ifndef MyAppExeName
  #define MyAppExeName "SecureAuthenticator.WinUI.exe"
#endif

#ifndef MySourceDir
  #define MySourceDir "..\artifacts\desktop"
#endif

#ifndef MyOutputDir
  #define MyOutputDir "..\artifacts"
#endif

#ifndef MyOutputBaseFilename
  #define MyOutputBaseFilename "SecureAuthenticator-Setup"
#endif

#ifndef MyAppIcon
  #define MyAppIcon "..\src\SecureAuthenticator.WinUI\Assets\AppIcon.ico"
#endif

[Setup]
AppId={{C6B500C8-6E2A-4F35-8B90-D07E8AA1D864}
AppName={#MyAppName}
AppVersion={#MyAppVersion}
AppVerName={#MyAppName} v{#MyAppVersion}
AppPublisher={#MyAppPublisher}
AppPublisherURL={#MyAppURL}
AppSupportURL={#MyAppURL}
AppUpdatesURL={#MyAppURL}
DefaultDirName={autopf}\SecureAuthenticator
DefaultGroupName={#MyAppName}
AllowNoIcons=yes
PrivilegesRequired=lowest
PrivilegesRequiredOverridesAllowed=dialog
OutputDir={#MyOutputDir}
OutputBaseFilename={#MyOutputBaseFilename}
SetupIconFile={#MyAppIcon}
SolidCompression=yes
Compression=lzma2/ultra64
LZMAUseSeparateProcess=yes
ArchitecturesInstallIn64BitMode=x64compatible
ArchitecturesAllowed=x64compatible
DisableProgramGroupPage=auto
WizardStyle=modern
UninstallDisplayIcon={app}\{#MyAppExeName}
UninstallDisplayName={#MyAppName} v{#MyAppVersion}
VersionInfoVersion={#MyAppVersion}
VersionInfoCompany={#MyAppPublisher}
VersionInfoDescription={#MyAppName} Installer
VersionInfoProductName={#MyAppName}

[Languages]
Name: "english"; MessagesFile: "compiler:Default.isl"

[Tasks]
Name: "desktopicon"; Description: "{cm:CreateDesktopIcon}"; GroupDescription: "{cm:AdditionalIcons}"; Flags: unchecked
Name: "registerbrowser"; Description: "Register Native Messaging for Chrome / Edge / Firefox extensions"; GroupDescription: "Browser Integration:"; Flags: unchecked

[Files]
Source: "{#MySourceDir}\*"; DestDir: "{app}"; Flags: ignoreversion recursesubdirs createallsubdirs

[Icons]
Name: "{group}\{#MyAppName}"; Filename: "{app}\{#MyAppExeName}"; IconFilename: "{app}\Assets\AppIcon.ico"
Name: "{group}\{cm:UninstallProgram,{#MyAppName}}"; Filename: "{uninstallexe}"
Name: "{autodesktop}\{#MyAppName}"; Filename: "{app}\{#MyAppExeName}"; IconFilename: "{app}\Assets\AppIcon.ico"; Tasks: desktopicon

[Run]
Filename: "powershell.exe"; Parameters: "-ExecutionPolicy Bypass -File ""{app}\Register-BrowserHost.ps1"" -Browser All"; Description: "Register Browser Host Native Messaging"; Flags: runhidden; Tasks: registerbrowser
Filename: "{app}\{#MyAppExeName}"; Description: "{cm:LaunchProgram,{#MyAppName}}"; Flags: nowait postinstall skipifsilent

[UninstallDelete]
Type: filesandordirs; Name: "{app}\Extension"
Type: filesandordirs; Name: "{app}\BrowserHost"
Type: dirifempty; Name: "{app}"
