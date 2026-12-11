; Script de Instalação do SteamSave Migrator (Edição Pessoal com OAuth Pré-Configurado)
; Contém credenciais privadas e token de login do Google Drive para restauração rápida pós-formatação

#ifndef MyAppVersion
#define MyAppVersion "1.5.2"
#endif

#ifndef PublishDir
#define PublishDir "dist\publish_personal"
#endif

#ifndef AuthDir
#define AuthDir "dist\personal_auth"
#endif

#define MyAppName "SteamSave Migrator"
#define MyAppPublisher "SteamSave Migrator Team"
#define MyAppExeName "SteamSaveMigrator.Wpf.exe"

[Setup]
AppId={{8B41D17A-7CF5-4309-9E6D-EFE4CEB077C1}}
AppName={#MyAppName}
AppVersion={#MyAppVersion}
AppVerName={#MyAppName} v{#MyAppVersion} (Edição Pessoal Pré-Configurada)
AppPublisher={#MyAppPublisher}
DefaultDirName={autopf}\SteamSaveMigrator
DefaultGroupName={#MyAppName}
AllowNoIcons=yes
OutputDir=dist
OutputBaseFilename=SteamSaveMigrator_v{#MyAppVersion}_Setup_Pessoal_Com_OAuth
SetupIconFile=src\SteamSaveMigrator.Wpf\Assets\app_icon.ico
UninstallDisplayIcon={app}\{#MyAppExeName}
Compression=lzma2/ultra64
SolidCompression=yes
WizardStyle=modern
ArchitecturesInstallIn64BitMode=x64compatible
PrivilegesRequired=lowest
PrivilegesRequiredOverridesAllowed=dialog

[Languages]
Name: "brazilianportuguese"; MessagesFile: "compiler:Languages\BrazilianPortuguese.isl"

[Tasks]
Name: "desktopicon"; Description: "{cm:CreateDesktopIcon}"; GroupDescription: "{cm:AdditionalIcons}"

[Files]
; Binários do aplicativo
Source: "{#PublishDir}\*"; DestDir: "{app}"; Flags: ignoreversion recursesubdirs createallsubdirs

; Injeta os arquivos OAuth diretamente no AppData do usuário que está instalando
Source: "{#AuthDir}\*"; DestDir: "{userappdata}\SteamSaveMigrator\GoogleDriveAuth"; Flags: ignoreversion
Source: "{#AuthDir}\*"; DestDir: "{app}"; Flags: ignoreversion

[Icons]
Name: "{group}\{#MyAppName}"; Filename: "{app}\{#MyAppExeName}"; IconFilename: "{app}\{#MyAppExeName}"
Name: "{group}\{cm:UninstallProgram,{#MyAppName}}"; Filename: "{uninstallexe}"
Name: "{autodesktop}\{#MyAppName}"; Filename: "{app}\{#MyAppExeName}"; Tasks: desktopicon; IconFilename: "{app}\{#MyAppExeName}"

[Run]
Filename: "{app}\{#MyAppExeName}"; Description: "{cm:LaunchProgram,{#StringChange(MyAppName, '&', '&&')}}"; Flags: nowait postinstall skipifsilent
