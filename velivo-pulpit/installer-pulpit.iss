; Instalator „Velivo Pulpit” - komputer w kręgach zamiast okien (wersja próbna, etap 1; osobny program, uruchamiany ręcznie, niczego w Windows nie zmienia).
; Kompilacja: ISCC.exe installer-pulpit.iss (po dotnet build do ..\build\pulpit)
#define AppName "Velivo Pulpit"
#define AppVer "1.24"
#ifndef SrcDir
  #define SrcDir "..\build\pulpit"
#endif

[Setup]
AppId={{C4E81B57-93AD-4F20-B6D8-VELIVOPULPIT}
AppName={#AppName}
AppVersion={#AppVer}
AppVerName={#AppName} {#AppVer} By MichAel
AppPublisher=Velivo Labs - MichAel
AppCopyright=© 2026 Velivo Labs - MichAel. Wszelkie prawa zastrzeżone.
DefaultDirName={localappdata}\Programs\Velivo Pulpit
DisableDirPage=yes
DisableProgramGroupPage=yes
DisableReadyPage=yes
PrivilegesRequired=lowest
OutputBaseFilename=Velivo-Pulpit-Setup-{#AppVer}
Compression=lzma2/ultra
SolidCompression=yes
WizardStyle=modern
SetupIconFile=pulpit.ico
UninstallDisplayIcon={app}\VelivoPulpit.exe
ArchitecturesAllowed=x64compatible
ArchitecturesInstallIn64BitMode=x64compatible
CloseApplications=yes

[Languages]
Name: "pl"; MessagesFile: "compiler:Languages\Polish.isl"
Name: "en"; MessagesFile: "compiler:Default.isl"

[CustomMessages]
pl.Skrot=Velivo Pulpit
en.Skrot=Velivo Pulpit
pl.RunApp=Uruchom Velivo Pulpit
en.RunApp=Launch Velivo Pulpit

[Files]
Source: "{#SrcDir}\*"; DestDir: "{app}"; Flags: ignoreversion recursesubdirs createallsubdirs

[Icons]
Name: "{autoprograms}\{cm:Skrot}"; Filename: "{app}\VelivoPulpit.exe"
Name: "{autodesktop}\{cm:Skrot}"; Filename: "{app}\VelivoPulpit.exe"

[Registry]
Root: HKCU; Subkey: "Software\Velivo\Wspolne"; ValueType: string; ValueName: "jezyk"; ValueData: "{language}"
; spis programów Velivo - Velivo Centrum znajduje program po tym wpisie
Root: HKCU; Subkey: "Software\Velivo\Programy\VelivoPulpit"; ValueType: string; ValueName: "Exe"; ValueData: "{app}\VelivoPulpit.exe"; Flags: uninsdeletekey
Root: HKCU; Subkey: "Software\Velivo\Programy\VelivoPulpit"; ValueType: string; ValueName: "Nazwa"; ValueData: "{#AppName}"
Root: HKCU; Subkey: "Software\Velivo\Programy\VelivoPulpit"; ValueType: string; ValueName: "Wersja"; ValueData: "{#AppVer}"

[Run]
Filename: "{app}\VelivoPulpit.exe"; Description: "{cm:RunApp}"; Flags: nowait postinstall skipifsilent

[UninstallRun]
Filename: "{sys}\taskkill.exe"; Parameters: "/F /IM VelivoPulpit.exe"; Flags: runhidden; RunOnceId: "ZamknijPulpit"

[Code]
// otwarty program trzyma swój plik - zamykamy go przed kopiowaniem (układ kręgów jest już na dysku)
function PrepareToInstall(var NeedsRestart: Boolean): String;
var Code, I: Integer;
begin
  Result := '';
  for I := 1 to 10 do
  begin
    Exec(ExpandConstant('{sys}\taskkill.exe'), '/F /IM VelivoPulpit.exe', '', SW_HIDE, ewWaitUntilTerminated, Code);
    if Code <> 0 then break;
    Sleep(300);
  end;
  Sleep(500);
end;


#define OdFoldery "Pulpit"
#include "..\src\odinstaluj.iss"
