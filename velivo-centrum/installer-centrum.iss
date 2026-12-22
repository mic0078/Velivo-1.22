; Instalator „Velivo Centrum” - jedna ikona przy zegarze i lista programów Velivo. Samodzielny, bez Velivo.
; Kompilacja: ISCC.exe installer-centrum.iss (po dotnet publish do ..\build\centrum)
#define AppName "Velivo Centrum"
#define AppVer "1.24"
#ifndef SrcDir
  #define SrcDir "..\build\centrum"
#endif

[Setup]
UsePreviousTasks=no
AppId={{8B4D2F63-AE5C-4A97-C2F3-VELIVOCENTR1}
AppName={#AppName}
AppVersion={#AppVer}
AppVerName={#AppName} {#AppVer} By MichAel
AppPublisher=Velivo Labs - MichAel
AppCopyright=© 2026 Velivo Labs - MichAel. Wszelkie prawa zastrzeżone.
DefaultDirName={localappdata}\Programs\Velivo Centrum
DisableDirPage=yes
DisableProgramGroupPage=yes
DisableReadyPage=yes
PrivilegesRequired=lowest
OutputBaseFilename=Velivo-Centrum-Setup-{#AppVer}
Compression=lzma2/ultra
SolidCompression=yes
WizardStyle=modern
SetupIconFile=centrum.ico
UninstallDisplayIcon={app}\VelivoCentrum.exe
ArchitecturesAllowed=x64compatible
ArchitecturesInstallIn64BitMode=x64compatible
CloseApplications=yes

[Languages]
Name: "pl"; MessagesFile: "compiler:Languages\Polish.isl"
Name: "en"; MessagesFile: "compiler:Default.isl"

[CustomMessages]
pl.Skrot=Velivo Centrum
en.Skrot=Velivo Center
pl.OdinstNazwa=Odinstaluj Velivo
pl.NaprawNazwa=Napraw Velivo
en.NaprawNazwa=Repair Velivo
en.OdinstNazwa=Uninstall Velivo
pl.Auto=Uruchamiaj z Windows
en.Auto=Start with Windows
pl.RunApp=Uruchom Velivo Centrum
pl.Odinst=Wybierz programy Velivo do usunięcia – z kopią danych i porządkami
en.Odinst=Choose Velivo programs to remove – with a data backup and clean-up
en.RunApp=Launch Velivo Centrum

[Tasks]
Name: "autostart"; Description: "{cm:Auto}"

[Files]
Source: "{#SrcDir}\*"; DestDir: "{app}"; Flags: ignoreversion recursesubdirs createallsubdirs

[InstallDelete]
Type: files; Name: "{autoprograms}\Velivo Centrum.lnk"; Languages: en
Type: files; Name: "{autodesktop}\Velivo Centrum.lnk"; Languages: en
Type: files; Name: "{autoprograms}\Velivo Center.lnk"; Languages: pl
Type: files; Name: "{autodesktop}\Velivo Center.lnk"; Languages: pl
; skrót w drugim języku (instalacja w innym języku niż poprzednio)
Type: files; Name: "{autodesktop}\Odinstaluj Velivo.lnk"; Languages: en
Type: files; Name: "{autoprograms}\Odinstaluj Velivo.lnk"; Languages: en
Type: files; Name: "{autodesktop}\Uninstall Velivo.lnk"; Languages: pl
Type: files; Name: "{autoprograms}\Uninstall Velivo.lnk"; Languages: pl

[Icons]
Name: "{autoprograms}\{cm:Skrot}"; Filename: "{app}\VelivoCentrum.exe"
Name: "{autodesktop}\{cm:Skrot}"; Filename: "{app}\VelivoCentrum.exe"
; 🗑 deinstalator Velivo (wybór programów, kopia danych, porządki) - w Centrum, bez skryptu PowerShell
Name: "{autodesktop}\{cm:OdinstNazwa}"; Filename: "{app}\VelivoCentrum.exe"; Parameters: "--odinstaluj"; IconFilename: "{app}\odinstaluj.ico"; Comment: "{cm:Odinst}"
Name: "{autoprograms}\{cm:OdinstNazwa}"; Filename: "{app}\VelivoCentrum.exe"; Parameters: "--odinstaluj"; IconFilename: "{app}\odinstaluj.ico"; Comment: "{cm:Odinst}"

; 🔧 zawieszony albo niedający się usunąć program Velivo - jeden przycisk
Name: "{autodesktop}\{cm:NaprawNazwa}"; Filename: "{app}\VelivoCentrum.exe"; Parameters: "--napraw"; IconFilename: "{app}\napraw.ico"
Name: "{autoprograms}\{cm:NaprawNazwa}"; Filename: "{app}\VelivoCentrum.exe"; Parameters: "--napraw"; IconFilename: "{app}\napraw.ico"

[Registry]
Root: HKCU; Subkey: "Software\Velivo\Wspolne"; ValueType: string; ValueName: "jezyk"; ValueData: "{language}"
Root: HKCU; Subkey: "Software\Microsoft\Windows\CurrentVersion\Run"; ValueType: string; ValueName: "VelivoCentrum"; ValueData: """{app}\VelivoCentrum.exe"" --zasobnik"; Tasks: autostart; Flags: uninsdeletevalue
Root: HKCU; Subkey: "Software\Microsoft\Windows\CurrentVersion\Run"; ValueType: none; ValueName: "VelivoCentrum"; Flags: uninsdeletevalue

[Run]
Filename: "{app}\VelivoCentrum.exe"; Description: "{cm:RunApp}"; Flags: nowait postinstall skipifsilent
; instalacja cicha (pakiet Velivo): program startuje od razu, gdy ma startować z Windows - bez czekania na ponowne uruchomienie komputera
Filename: "{app}\VelivoCentrum.exe"; Flags: nowait; Tasks: autostart; Check: WizardSilent
; po instalacji naprawa rusza sama (można odznaczyć)
Filename: "{app}\VelivoCentrum.exe"; Parameters: "--napraw"; Description: "{cm:NaprawNazwa}"; Flags: nowait postinstall skipifsilent

[UninstallRun]
Filename: "{sys}\taskkill.exe"; Parameters: "/F /IM VelivoCentrum.exe"; Flags: runhidden; RunOnceId: "ZamknijCentrum"

[Code]
// program działa przy zegarze bez okna - Windows nie umie go zamknąć sam (Odmowa dostępu przy podmianie pliku); zamykamy go przed kopiowaniem
function PrepareToInstall(var NeedsRestart: Boolean): String;
var Code, I: Integer;
begin
  Result := '';
  for I := 1 to 10 do
  begin
    Exec(ExpandConstant('{sys}\taskkill.exe'), '/F /IM VelivoCentrum.exe', '', SW_HIDE, ewWaitUntilTerminated, Code);
    if Code <> 0 then break;
    Sleep(300);
  end;
  Sleep(500);
end;

#include "..\src\odinstaluj.iss"
