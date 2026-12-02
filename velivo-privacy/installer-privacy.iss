; Instalator „Velivo Privacy” - pośrednik SOCKS5 dla telewizji Velivo i całego internetu. Samodzielny.
#define AppName "Velivo Privacy"
#ifndef AppVer
  #define AppVer "1.24"
#endif
#define SrcDir "..\build\privacy"

[Setup]
AppId={{7A1D3E55-2B94-4C61-9F08-VELIVOPRIVCY}
AppName={#AppName}
AppVersion={#AppVer}
AppVerName={#AppName} {#AppVer} By MichAel
AppPublisher=MichAel
DefaultDirName={localappdata}\Programs\Velivo Privacy
DisableDirPage=yes
DisableProgramGroupPage=yes
DisableReadyPage=yes
PrivilegesRequired=lowest
OutputBaseFilename=Velivo-Privacy-Setup-{#AppVer}
Compression=lzma2/ultra
SolidCompression=yes
WizardStyle=modern
SetupIconFile=privacy.ico
UninstallDisplayIcon={app}\VelivoPrivacy.exe
ArchitecturesAllowed=x64compatible
ArchitecturesInstallIn64BitMode=x64compatible
CloseApplications=yes

[Languages]
Name: "pl"; MessagesFile: "compiler:Languages\Polish.isl"
Name: "en"; MessagesFile: "compiler:Default.isl"

[CustomMessages]
pl.Auto=Uruchamiaj z Windows (telewizja przez pośrednika działa od razu)
en.Auto=Start with Windows (TV through the proxy works at once)
pl.RunApp=Uruchom Velivo Privacy
en.RunApp=Launch Velivo Privacy

[Tasks]
Name: "autostart"; Description: "{cm:Auto}"

[Files]
Source: "{#SrcDir}\*"; DestDir: "{app}"; Flags: ignoreversion recursesubdirs createallsubdirs

[Icons]
Name: "{autoprograms}\{#AppName}"; Filename: "{app}\VelivoPrivacy.exe"
Name: "{autodesktop}\{#AppName}"; Filename: "{app}\VelivoPrivacy.exe"

[Registry]
Root: HKCU; Subkey: "Software\Velivo\Programy\VelivoPrivacy"; ValueType: string; ValueName: "Exe"; ValueData: "{app}\VelivoPrivacy.exe"; Flags: uninsdeletekey
Root: HKCU; Subkey: "Software\Microsoft\Windows\CurrentVersion\Run"; ValueType: string; ValueName: "VelivoPrivacy"; ValueData: """{app}\VelivoPrivacy.exe"" --zasobnik"; Tasks: autostart; Flags: uninsdeletevalue

[Run]
Filename: "{app}\VelivoPrivacy.exe"; Description: "{cm:RunApp}"; Flags: nowait postinstall skipifsilent

[UninstallRun]
Filename: "{app}\VelivoPrivacy.exe"; Parameters: "--odinstaluj-usluge"; Flags: waituntilterminated; RunOnceId: "UsunOchrone"
Filename: "{sys}\taskkill.exe"; Parameters: "/F /IM VelivoPrivacy.exe"; Flags: runhidden; RunOnceId: "Zamknij"
Filename: "{sys}\reg.exe"; Parameters: "add HKCU\Software\Velivo\Wspolne /v privacy /d 0 /f"; Flags: runhidden; RunOnceId: "TvWprost"

[Code]
function PrepareToInstall(var NeedsRestart: Boolean): String;
var Code: Integer;
begin
  Result := '';
  Exec(ExpandConstant('{sys}\taskkill.exe'), '/F /IM VelivoPrivacy.exe', '', SW_HIDE, ewWaitUntilTerminated, Code);
  Sleep(500);
end;
