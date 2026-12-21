; Instalator „Velivo Echo Sync” - synchronizacja i kopie lustrzane folderów (dawny samodzielny Echo Sync 2.4). Samodzielny, bez Velivo.
; Kompilacja: ISCC.exe installer-echosync.iss (po dotnet build do ..\build\echosync)
; Zadania dawnego Echo Sync przenosi sam program przy pierwszym starcie (%LOCALAPPDATA%\Velivo\Echo Sync) i po cichu odinstalowuje stary program.
#define AppName "Velivo Echo Sync"
#ifndef AppVer
  #define AppVer "1.24"
#endif
#ifndef SrcDir
  #define SrcDir "..\build\echosync"
#endif

[Setup]
UsePreviousTasks=no
AppId={{8D4F2B61-3C7A-4E95-A1D8-VELIVOECHOSY}
AppName={#AppName}
AppVersion={#AppVer}
AppVerName={#AppName} {#AppVer} By MichAel
AppPublisher=Velivo Labs - MichAel
AppCopyright=© 2026 Velivo Labs - MichAel. Wszelkie prawa zastrzeżone.
DefaultDirName={localappdata}\Programs\Velivo Echo Sync
DisableDirPage=yes
DisableProgramGroupPage=yes
DisableReadyPage=yes
PrivilegesRequired=lowest
OutputBaseFilename=Velivo-EchoSync-Setup-{#AppVer}
Compression=lzma2/ultra
SolidCompression=yes
WizardStyle=modern
SetupIconFile=echosync.ico
UninstallDisplayIcon={app}\VelivoEchoSync.exe
ArchitecturesAllowed=x64compatible
ArchitecturesInstallIn64BitMode=x64compatible
CloseApplications=yes

[Languages]
Name: "pl"; MessagesFile: "compiler:Languages\Polish.isl"
Name: "en"; MessagesFile: "compiler:Default.isl"

[CustomMessages]
pl.Auto=Uruchamiaj z Windows (ikona przy zegarze, automatyczne synchronizacje)
en.Auto=Start with Windows (icon by the clock, automatic synchronization)
pl.RunApp=Uruchom Velivo Echo Sync
en.RunApp=Launch Velivo Echo Sync

[Tasks]
Name: "autostart"; Description: "{cm:Auto}"

[Files]
Source: "{#SrcDir}\*"; DestDir: "{app}"; Flags: ignoreversion recursesubdirs createallsubdirs

[Icons]
Name: "{autoprograms}\{#AppName}"; Filename: "{app}\VelivoEchoSync.exe"
Name: "{autodesktop}\{#AppName}"; Filename: "{app}\VelivoEchoSync.exe"

[Registry]
Root: HKCU; Subkey: "Software\Velivo\Wspolne"; ValueType: string; ValueName: "jezyk"; ValueData: "{language}"
; spis programów Velivo - Velivo Centrum znajduje program po tym wpisie
Root: HKCU; Subkey: "Software\Velivo\Programy\VelivoEchoSync"; ValueType: string; ValueName: "Exe"; ValueData: "{app}\VelivoEchoSync.exe"; Flags: uninsdeletekey
Root: HKCU; Subkey: "Software\Velivo\Programy\VelivoEchoSync"; ValueType: string; ValueName: "Nazwa"; ValueData: "{#AppName}"
Root: HKCU; Subkey: "Software\Velivo\Programy\VelivoEchoSync"; ValueType: string; ValueName: "Wersja"; ValueData: "{#AppVer}"
; ten sam wpis co przełącznik „Uruchamiaj z Windows” w programie
Root: HKCU; Subkey: "Software\Microsoft\Windows\CurrentVersion\Run"; ValueType: string; ValueName: "VelivoEchoSync"; ValueData: """{app}\VelivoEchoSync.exe"" /tray"; Tasks: autostart; Flags: uninsdeletevalue
Root: HKCU; Subkey: "Software\Microsoft\Windows\CurrentVersion\Run"; ValueType: none; ValueName: "VelivoEchoSync"; Flags: uninsdeletevalue

[Run]
Filename: "{app}\VelivoEchoSync.exe"; Description: "{cm:RunApp}"; Flags: nowait postinstall skipifsilent
; instalacja cicha (pakiet Velivo): program startuje od razu przy zegarze, gdy ma startować z Windows
Filename: "{app}\VelivoEchoSync.exe"; Parameters: "/tray"; Flags: nowait; Tasks: autostart; Check: WizardSilent

[UninstallRun]
Filename: "{sys}\taskkill.exe"; Parameters: "/F /IM VelivoEchoSync.exe"; Flags: runhidden; RunOnceId: "ZamknijEchoSync"

[Code]
// działający program trzyma plik i blokadę jednej kopii - zamykamy go przed podmianą; dawny Echo Sync (EchoSync.exe) też,
// inaczej jego blokada jednej kopii nie wpuściłaby nowego programu (zadania przeniesie nowy program przy starcie)
function PrepareToInstall(var NeedsRestart: Boolean): String;
var Code, I: Integer;
begin
  Result := '';
  for I := 1 to 10 do
  begin
    Exec(ExpandConstant('{sys}\taskkill.exe'), '/F /IM VelivoEchoSync.exe /IM EchoSync.exe', '', SW_HIDE, ewWaitUntilTerminated, Code);
    if Code <> 0 then break;
    Sleep(300);
  end;
  Sleep(500);
end;

#define OdFoldery "Echo Sync"
#include "..\src\odinstaluj.iss"
