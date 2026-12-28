; Instalator „Velivo Orbit” - komputer w kręgach zamiast okien (osobny program; pulpit i pasek Windows zostają pod spodem).
; Kompilacja: ISCC.exe installer-orbit.iss (po dotnet build do ..\build\orbit)
#define AppName "Velivo Orbit"
#define AppVer "1.24"
#ifndef SrcDir
  #define SrcDir "..\build\orbit"
#endif

[Setup]
; ten sam identyfikator co pierwsza próba („Velivo Pulpit”) - nowa wersja ją zastępuje
AppId={{C4E81B57-93AD-4F20-B6D8-VELIVOPULPIT}
AppName={#AppName}
AppVersion={#AppVer}
AppVerName={#AppName} {#AppVer} By MichAel
AppPublisher=Velivo Labs - MichAel
AppCopyright=© 2026 Velivo Labs - MichAel. Wszelkie prawa zastrzeżone.
DefaultDirName={localappdata}\Programs\Velivo Orbit
UsePreviousAppDir=no
DisableDirPage=yes
DisableProgramGroupPage=yes
DisableReadyPage=yes
PrivilegesRequired=lowest
OutputBaseFilename=Velivo-Orbit-Setup-{#AppVer}
Compression=lzma2/ultra
SolidCompression=yes
WizardStyle=modern
SetupIconFile=orbit.ico
UninstallDisplayIcon={app}\VelivoOrbit.exe
ArchitecturesAllowed=x64compatible
ArchitecturesInstallIn64BitMode=x64compatible
CloseApplications=yes

[Languages]
Name: "pl"; MessagesFile: "compiler:Languages\Polish.isl"
Name: "en"; MessagesFile: "compiler:Default.isl"

[CustomMessages]
pl.Skrot=Velivo Orbit
en.Skrot=Velivo Orbit
pl.RunApp=Uruchom Velivo Orbit
en.RunApp=Launch Velivo Orbit
pl.Auto=Uruchamiaj razem z Windows, przed innymi programami
en.Auto=Start together with Windows, before other programs

[Tasks]
Name: "autostart"; Description: "{cm:Auto}"

[InstallDelete]
Type: filesandordirs; Name: "{localappdata}\Programs\Velivo Pulpit"
Type: files; Name: "{autoprograms}\Velivo Pulpit.lnk"
Type: files; Name: "{autodesktop}\Velivo Pulpit.lnk"

[Files]
Source: "{#SrcDir}\*"; DestDir: "{app}"; Flags: ignoreversion recursesubdirs createallsubdirs

[Icons]
Name: "{autoprograms}\{cm:Skrot}"; Filename: "{app}\VelivoOrbit.exe"
Name: "{autodesktop}\{cm:Skrot}"; Filename: "{app}\VelivoOrbit.exe"

[Registry]
Root: HKCU; Subkey: "Software\Velivo\Wspolne"; ValueType: string; ValueName: "jezyk"; ValueData: "{language}"
; na komputerze z kilkoma kartami graficznymi Orbit rysuje na najmocniejszej (Ustawienia Windows, Ekran, Grafika); wyboru zmienionego tam przez użytkownika nie ruszamy
Root: HKCU; Subkey: "Software\Microsoft\DirectX\UserGpuPreferences"; ValueType: string; ValueName: "{app}\VelivoOrbit.exe"; ValueData: "GpuPreference=2;"; Flags: createvalueifdoesntexist uninsdeletevalue
; spis programów Velivo - Velivo Centrum znajduje program po tym wpisie
Root: HKCU; Subkey: "Software\Velivo\Programy\VelivoOrbit"; ValueType: string; ValueName: "Exe"; ValueData: "{app}\VelivoOrbit.exe"; Flags: uninsdeletekey
Root: HKCU; Subkey: "Software\Velivo\Programy\VelivoOrbit"; ValueType: string; ValueName: "Nazwa"; ValueData: "{#AppName}"
Root: HKCU; Subkey: "Software\Velivo\Programy\VelivoOrbit"; ValueType: string; ValueName: "Wersja"; ValueData: "{#AppVer}"

Root: HKCU; Subkey: "Software\Velivo\Programy\VelivoPulpit"; ValueType: none; Flags: deletekey

[Run]
Filename: "{app}\VelivoOrbit.exe"; Parameters: "--start-wl"; Flags: runhidden; Tasks: autostart
Filename: "{app}\VelivoOrbit.exe"; Parameters: "--start-wyl"; Flags: runhidden; Tasks: not autostart
Filename: "{app}\VelivoOrbit.exe"; Description: "{cm:RunApp}"; Flags: nowait postinstall skipifsilent

[UninstallRun]
; najpierw prośba: okna programów wracają na swoje miejsca, potem start z Windows wyłączony
Filename: "{app}\VelivoOrbit.exe"; Parameters: "--koniec"; Flags: runhidden; RunOnceId: "KoniecOrbit"
; wyłącznik internetu zwolniony, a o osłony programów pyta użytkownika
Filename: "{app}\VelivoOrbit.exe"; Parameters: "--siec-koniec"; Flags: runhidden; RunOnceId: "SiecOrbit"
Filename: "{app}\VelivoOrbit.exe"; Parameters: "--alarmy-usun"; Flags: runhidden; RunOnceId: "AlarmyOrbit"
Filename: "{app}\VelivoOrbit.exe"; Parameters: "--start-wyl"; Flags: runhidden; RunOnceId: "StartOrbit"
Filename: "{sys}\taskkill.exe"; Parameters: "/F /IM VelivoOrbit.exe"; Flags: runhidden; RunOnceId: "ZamknijOrbit"

[Code]
// otwarty program trzyma swój plik - zamykamy go przed kopiowaniem (układ kręgów jest już na dysku)
function PrepareToInstall(var NeedsRestart: Boolean): String;
var Code, I: Integer;
begin
  Result := '';
  if FileExists(ExpandConstant('{localappdata}\Programs\Velivo Orbit\VelivoOrbit.exe')) then
  begin
    // okna programów wracają na swoje miejsca; Orbit czeka na zamknięcie najwyżej 8 s, my nie dłużej niż 9
    if Exec(ExpandConstant('{localappdata}\Programs\Velivo Orbit\VelivoOrbit.exe'), '--koniec', '', SW_HIDE, ewNoWait, Code) then
      for I := 1 to 45 do
      begin
        Sleep(200);
        if not CheckForMutexes('Velivo.Orbit') then break;
      end;
  end;
  Exec(ExpandConstant('{sys}\taskkill.exe'), '/F /IM VelivoPulpit.exe', '', SW_HIDE, ewWaitUntilTerminated, Code);
  for I := 1 to 10 do
  begin
    Exec(ExpandConstant('{sys}\taskkill.exe'), '/F /IM VelivoOrbit.exe', '', SW_HIDE, ewWaitUntilTerminated, Code);
    if Code <> 0 then break;
    Sleep(300);
  end;
  Sleep(500);
end;


#define OdFoldery "Orbit|Pulpit"
#include "..\src\odinstaluj.iss"
