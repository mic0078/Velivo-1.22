; Instalator „Velivo Game Cache” - RAM-dysk i przenoszenie shaderów (osobny, niezależny program).
; Kompilacja: ISCC.exe installer-ramdysk.iss (po dotnet build do ..\build\ramdysk)
#define AppName "Velivo Game Cache"
#define AppVer "1.24"
#ifndef SrcDir
  #define SrcDir "..\build\ramdysk"
#endif

[Setup]
UsePreviousTasks=no
AppId={{7B2E94D1-C5A8-4F37-9D16-VELIVORAMDYS}
AppName={#AppName}
AppVersion={#AppVer}
AppVerName={#AppName} {#AppVer} By MichAel
AppPublisher=Velivo Labs - MichAel
AppCopyright=© 2026 Velivo Labs - MichAel. Wszelkie prawa zastrzeżone.
DefaultDirName={localappdata}\Programs\Velivo Game Cache
DisableDirPage=yes
DisableProgramGroupPage=yes
DisableReadyPage=yes
PrivilegesRequired=lowest
OutputBaseFilename=Velivo-GameCache-Setup-{#AppVer}
Compression=lzma2/ultra
SolidCompression=yes
WizardStyle=modern
SetupIconFile=ramdysk.ico
UninstallDisplayIcon={app}\VelivoRamDysk.exe
ArchitecturesAllowed=x64compatible
ArchitecturesInstallIn64BitMode=x64compatible
CloseApplications=yes

[Languages]
Name: "pl"; MessagesFile: "compiler:Languages\Polish.isl"
Name: "en"; MessagesFile: "compiler:Default.isl"

[CustomMessages]
pl.Skrot=Velivo Game Cache
en.Skrot=Velivo Game Cache
pl.Auto=Uruchamiaj z Windows (potrzebne, żeby RAM-dysk działał po każdym włączeniu)
en.Auto=Start with Windows (needed for the RAM disk to work after every startup)
pl.RunApp=Uruchom Velivo Game Cache
en.RunApp=Launch Velivo Game Cache

[Tasks]
Name: "autostart"; Description: "{cm:Auto}"

[Files]
Source: "{#SrcDir}\*"; DestDir: "{app}"; Flags: ignoreversion recursesubdirs createallsubdirs

[InstallDelete]
; skróty z dawną nazwą programu (do 2026-12-22)
Type: files; Name: "{autoprograms}\Velivo RAM-dysk.lnk"
Type: files; Name: "{autodesktop}\Velivo RAM-dysk.lnk"

[Icons]
Name: "{autoprograms}\{cm:Skrot}"; Filename: "{app}\VelivoRamDysk.exe"
Name: "{autodesktop}\{cm:Skrot}"; Filename: "{app}\VelivoRamDysk.exe"

[Registry]
Root: HKCU; Subkey: "Software\Velivo\Wspolne"; ValueType: string; ValueName: "jezyk"; ValueData: "{language}"
; spis programów Velivo - Velivo Centrum znajduje program po tym wpisie
Root: HKCU; Subkey: "Software\Velivo\Programy\VelivoRamDysk"; ValueType: string; ValueName: "Exe"; ValueData: "{app}\VelivoRamDysk.exe"; Flags: uninsdeletekey
Root: HKCU; Subkey: "Software\Velivo\Programy\VelivoRamDysk"; ValueType: string; ValueName: "Nazwa"; ValueData: "{#AppName}"
Root: HKCU; Subkey: "Software\Velivo\Programy\VelivoRamDysk"; ValueType: string; ValueName: "Wersja"; ValueData: "{#AppVer}"
Root: HKCU; Subkey: "Software\Microsoft\Windows\CurrentVersion\Run"; ValueType: string; ValueName: "VelivoRamDysk"; ValueData: """{app}\VelivoRamDysk.exe"" --zasobnik"; Tasks: autostart; Flags: uninsdeletevalue
Root: HKCU; Subkey: "Software\Microsoft\Windows\CurrentVersion\Run"; ValueType: none; ValueName: "VelivoRamDysk"; Flags: uninsdeletevalue

[Run]
Filename: "{app}\VelivoRamDysk.exe"; Description: "{cm:RunApp}"; Flags: nowait postinstall skipifsilent
; instalacja cicha (pakiet Velivo): program startuje od razu przy zegarze, gdy ma startować z Windows
Filename: "{app}\VelivoRamDysk.exe"; Parameters: "--zasobnik"; Flags: nowait; Tasks: autostart; Check: WizardSilent

[UninstallRun]
Filename: "{sys}\taskkill.exe"; Parameters: "/F /IM VelivoRamDysk.exe"; Flags: runhidden; RunOnceId: "ZamknijRamDysk"
; foldery przeglądarek i poprzednie miejsce plików tymczasowych wracają na SSD, zanim znikną pliki programu
Filename: "{app}\VelivoRamDysk.exe"; Parameters: "--przywroc"; RunOnceId: "PrzywrocRamDysk"

[Code]
// program działa przy zegarze bez okna - Windows nie umie go zamknąć sam (Odmowa dostępu przy podmianie pliku); zamykamy go przed kopiowaniem
function PrepareToInstall(var NeedsRestart: Boolean): String;
var Code, I: Integer;
begin
  Result := '';
  for I := 1 to 10 do
  begin
    Exec(ExpandConstant('{sys}\taskkill.exe'), '/F /IM VelivoRamDysk.exe', '', SW_HIDE, ewWaitUntilTerminated, Code);
    if Code <> 0 then break;
    Sleep(300);
  end;
  Sleep(500);
end;


#define OdFoldery "RAM-dysk"
#include "..\src\odinstaluj.iss"
