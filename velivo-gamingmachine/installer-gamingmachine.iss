; Instalator „Velivo Gaming Machine” - zapisy gier (Save Vault), RAM-dysk i shadery w jednym programie (osobny, niezależny program).
; Kompilacja: ISCC.exe installer-gamingmachine.iss (po dotnet build do ..\build\gamingmachine)
#define AppName "Velivo Gaming Machine"
#define AppVer "1.24"
#ifndef SrcDir
  #define SrcDir "..\build\gamingmachine"
#endif

[Setup]
UsePreviousTasks=no
AppId={{3A9D57C2-E1B4-4C86-8F70-VELIVOGAMING}
AppName={#AppName}
AppVersion={#AppVer}
AppVerName={#AppName} {#AppVer} By MichAel
AppPublisher=Velivo Labs - MichAel
AppCopyright=© 2026 Velivo Labs - MichAel. Wszelkie prawa zastrzeżone.
DefaultDirName={localappdata}\Programs\Velivo Gaming Machine
DisableDirPage=yes
DisableProgramGroupPage=yes
DisableReadyPage=yes
PrivilegesRequired=lowest
OutputBaseFilename=Velivo-GamingMachine-Setup-{#AppVer}
Compression=lzma2/ultra
SolidCompression=yes
WizardStyle=modern
SetupIconFile=gamingmachine.ico
UninstallDisplayIcon={app}\VelivoGamingMachine.exe
ArchitecturesAllowed=x64compatible
ArchitecturesInstallIn64BitMode=x64compatible
CloseApplications=yes

[Languages]
Name: "pl"; MessagesFile: "compiler:Languages\Polish.isl"
Name: "en"; MessagesFile: "compiler:Default.isl"

[CustomMessages]
pl.Skrot=Velivo Gaming Machine
en.Skrot=Velivo Gaming Machine
pl.Auto=Uruchamiaj z Windows (kopie zapisów i RAM-dysk działają same)
en.Auto=Start with Windows (save backups and the RAM disk run by themselves)
pl.RunApp=Uruchom Velivo Gaming Machine
en.RunApp=Launch Velivo Gaming Machine

pl.Osobne=Usuń osobne programy Save Vault i Game Cache (są już w tym programie; ustawienia i kopie zostają)
en.Osobne=Remove the separate Save Vault and Game Cache programs (included here; settings and backups stay)

[Tasks]
Name: "osobne"; Description: "{cm:Osobne}"; Check: SaOsobne
Name: "autostart"; Description: "{cm:Auto}"

[Files]
Source: "{#SrcDir}\*"; DestDir: "{app}"; Flags: ignoreversion recursesubdirs createallsubdirs

[Icons]
Name: "{autoprograms}\{cm:Skrot}"; Filename: "{app}\VelivoGamingMachine.exe"
Name: "{autodesktop}\{cm:Skrot}"; Filename: "{app}\VelivoGamingMachine.exe"

[Registry]
Root: HKCU; Subkey: "Software\Velivo\Wspolne"; ValueType: string; ValueName: "jezyk"; ValueData: "{language}"
; spis programów Velivo - Velivo Centrum znajduje program po tym wpisie
Root: HKCU; Subkey: "Software\Velivo\Programy\VelivoGamingMachine"; ValueType: string; ValueName: "Exe"; ValueData: "{app}\VelivoGamingMachine.exe"; Flags: uninsdeletekey
Root: HKCU; Subkey: "Software\Velivo\Programy\VelivoGamingMachine"; ValueType: string; ValueName: "Nazwa"; ValueData: "{#AppName}"
Root: HKCU; Subkey: "Software\Velivo\Programy\VelivoGamingMachine"; ValueType: string; ValueName: "Wersja"; ValueData: "{#AppVer}"
Root: HKCU; Subkey: "Software\Microsoft\Windows\CurrentVersion\Run"; ValueType: string; ValueName: "VelivoGamingMachine"; ValueData: """{app}\VelivoGamingMachine.exe"" --zasobnik"; Tasks: autostart; Flags: uninsdeletevalue
Root: HKCU; Subkey: "Software\Microsoft\Windows\CurrentVersion\Run"; ValueType: none; ValueName: "VelivoGamingMachine"; Flags: uninsdeletevalue

[Run]
Filename: "{app}\VelivoGamingMachine.exe"; Description: "{cm:RunApp}"; Flags: nowait postinstall skipifsilent
; instalacja cicha (pakiet Velivo): program startuje od razu przy zegarze, gdy ma startować z Windows
Filename: "{app}\VelivoGamingMachine.exe"; Parameters: "--zasobnik"; Flags: nowait; Tasks: autostart; Check: WizardSilent

[UninstallRun]
Filename: "{sys}\taskkill.exe"; Parameters: "/F /IM VelivoGamingMachine.exe"; Flags: runhidden; RunOnceId: "ZamknijGaming"
; foldery przeglądarek i poprzednie miejsce plików tymczasowych wracają na SSD, zanim znikną pliki programu
Filename: "{app}\VelivoGamingMachine.exe"; Parameters: "--przywroc"; RunOnceId: "PrzywrocGaming"

[Code]
const
  UnKlucz = 'Software\Microsoft\Windows\CurrentVersion\Uninstall\';
  IdSaveVault = '{5D1C8E37-A4F2-4B69-8E05-VELIVOSAVEVA}_is1';
  IdRamDysk = '{7B2E94D1-C5A8-4F37-9D16-VELIVORAMDYS}_is1';

function SaOsobne: Boolean;
begin
  Result := RegKeyExists(HKCU, UnKlucz + IdSaveVault) or RegKeyExists(HKCU, UnKlucz + IdRamDysk);
end;

// osobny program usuwa jego własny deinstalator (bez /DANE=1 - ustawienia i kopie zostają); najwyżej 20 s, instalacja nigdy na nim nie staje
procedure UsunOsobny(Id: String);
var S: String; Code, I: Integer;
begin
  if not RegQueryStringValue(HKCU, UnKlucz + Id, 'UninstallString', S) then exit;
  if not Exec(RemoveQuotes(S), '/VERYSILENT /SUPPRESSMSGBOXES /NORESTART', '', SW_HIDE, ewNoWait, Code) then exit;
  for I := 1 to 80 do
  begin
    if not RegKeyExists(HKCU, UnKlucz + Id) then break;
    Sleep(250);
  end;
end;

procedure UsunOsobne;
var Dysk: String;
begin
  UsunOsobny(IdSaveVault);
  // dysk utworzony w RAM-dysku przechodzi do tego programu: jego deinstalator ma go nie kasować
  if RegQueryStringValue(HKCU, 'Software\Velivo\RAM-dysk', 'dysk', Dysk) then RegDeleteValue(HKCU, 'Software\Velivo\RAM-dysk', 'dysk');
  UsunOsobny(IdRamDysk);
  if Dysk <> '' then RegWriteStringValue(HKCU, 'Software\Velivo\RAM-dysk', 'dysk', Dysk);
end;

// program działa przy zegarze bez okna - Windows nie umie go zamknąć sam (Odmowa dostępu przy podmianie pliku); zamykamy go przed kopiowaniem
function PrepareToInstall(var NeedsRestart: Boolean): String;
var Code, I: Integer;
begin
  Result := '';
  for I := 1 to 10 do
  begin
    Exec(ExpandConstant('{sys}\taskkill.exe'), '/F /IM VelivoGamingMachine.exe', '', SW_HIDE, ewWaitUntilTerminated, Code);
    if Code <> 0 then break;
    Sleep(300);
  end;
  Sleep(500);
  if WizardIsTaskSelected('osobne') then UsunOsobne;
end;


#define OdFoldery "Save Vault|RAM-dysk|Kontroler"
#include "..\src\odinstaluj.iss"
