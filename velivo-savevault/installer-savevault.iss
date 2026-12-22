; Instalator „Velivo Save Vault” - kopie zapisów gier i projektów na bieżąco (osobny, niezależny program).
; Kompilacja: ISCC.exe installer-savevault.iss (po dotnet build do ..\build\savevault)
#define AppName "Velivo Save Vault"
#define AppVer "1.24"
#ifndef SrcDir
  #define SrcDir "..\build\savevault"
#endif

[Setup]
UsePreviousTasks=no
AppId={{5D1C8E37-A4F2-4B69-8E05-VELIVOSAVEVA}
AppName={#AppName}
AppVersion={#AppVer}
AppVerName={#AppName} {#AppVer} By MichAel
AppPublisher=Velivo Labs - MichAel
AppCopyright=© 2026 Velivo Labs - MichAel. Wszelkie prawa zastrzeżone.
DefaultDirName={localappdata}\Programs\Velivo Save Vault
DisableDirPage=yes
DisableProgramGroupPage=yes
DisableReadyPage=yes
PrivilegesRequired=lowest
OutputBaseFilename=Velivo-SaveVault-Setup-{#AppVer}
Compression=lzma2/ultra
SolidCompression=yes
WizardStyle=modern
SetupIconFile=savevault.ico
UninstallDisplayIcon={app}\VelivoSaveVault.exe
ArchitecturesAllowed=x64compatible
ArchitecturesInstallIn64BitMode=x64compatible
CloseApplications=yes

[Languages]
Name: "pl"; MessagesFile: "compiler:Languages\Polish.isl"
Name: "en"; MessagesFile: "compiler:Default.isl"

[CustomMessages]
pl.Skrot=Velivo Save Vault
en.Skrot=Velivo Save Vault
pl.Auto=Uruchamiaj z Windows (kopie robią się same)
en.Auto=Start with Windows (backups run by themselves)
pl.RunApp=Uruchom Velivo Save Vault
en.RunApp=Launch Velivo Save Vault

[Tasks]
Name: "autostart"; Description: "{cm:Auto}"

[Files]
Source: "{#SrcDir}\*"; DestDir: "{app}"; Flags: ignoreversion recursesubdirs createallsubdirs

[Icons]
Name: "{autoprograms}\{cm:Skrot}"; Filename: "{app}\VelivoSaveVault.exe"
Name: "{autodesktop}\{cm:Skrot}"; Filename: "{app}\VelivoSaveVault.exe"

[Registry]
Root: HKCU; Subkey: "Software\Velivo\Wspolne"; ValueType: string; ValueName: "jezyk"; ValueData: "{language}"
; spis programów Velivo - Velivo Centrum znajduje program po tym wpisie
Root: HKCU; Subkey: "Software\Velivo\Programy\VelivoSaveVault"; ValueType: string; ValueName: "Exe"; ValueData: "{app}\VelivoSaveVault.exe"; Flags: uninsdeletekey
Root: HKCU; Subkey: "Software\Velivo\Programy\VelivoSaveVault"; ValueType: string; ValueName: "Nazwa"; ValueData: "{#AppName}"
Root: HKCU; Subkey: "Software\Velivo\Programy\VelivoSaveVault"; ValueType: string; ValueName: "Wersja"; ValueData: "{#AppVer}"
Root: HKCU; Subkey: "Software\Microsoft\Windows\CurrentVersion\Run"; ValueType: string; ValueName: "VelivoSaveVault"; ValueData: """{app}\VelivoSaveVault.exe"" --zasobnik"; Tasks: autostart; Flags: uninsdeletevalue
Root: HKCU; Subkey: "Software\Microsoft\Windows\CurrentVersion\Run"; ValueType: none; ValueName: "VelivoSaveVault"; Flags: uninsdeletevalue

[Run]
Filename: "{app}\VelivoSaveVault.exe"; Description: "{cm:RunApp}"; Flags: nowait postinstall skipifsilent
; instalacja cicha (pakiet Velivo): program startuje od razu przy zegarze, gdy ma startować z Windows
Filename: "{app}\VelivoSaveVault.exe"; Parameters: "--zasobnik"; Flags: nowait; Tasks: autostart; Check: WizardSilent

[UninstallRun]
Filename: "{sys}\taskkill.exe"; Parameters: "/F /IM VelivoSaveVault.exe"; Flags: runhidden; RunOnceId: "ZamknijSaveVault"

[Code]
// program działa przy zegarze bez okna - Windows nie umie go zamknąć sam (Odmowa dostępu przy podmianie pliku); zamykamy go przed kopiowaniem
function PrepareToInstall(var NeedsRestart: Boolean): String;
var Code, I: Integer;
begin
  Result := '';
  for I := 1 to 10 do
  begin
    Exec(ExpandConstant('{sys}\taskkill.exe'), '/F /IM VelivoSaveVault.exe', '', SW_HIDE, ewWaitUntilTerminated, Code);
    if Code <> 0 then break;
    Sleep(300);
  end;
  Sleep(500);
end;


#define OdFoldery "Save Vault"
#include "..\src\odinstaluj.iss"
