; Instalator „Velivo Glucose Monitor” - glukoza z sensora FreeStyle Libre (LibreLinkUp): okno, widżet, ikona przy zegarze, alarmy. Samodzielny, bez Velivo.
; Kompilacja: ISCC.exe installer-glukoza.iss (po dotnet build do ..\build\glukoza)
#define AppName "Velivo Glucose Monitor"
#define AppVer "1.24"
#ifndef SrcDir
  #define SrcDir "..\build\glukoza"
#endif

[Setup]
UsePreviousTasks=no
AppId={{8C41D7A2-5E93-4B06-9F1D-VELIVOGLUKOZA}
AppName={#AppName}
AppVersion={#AppVer}
AppVerName={#AppName} {#AppVer} By MichAel
AppPublisher=Velivo Labs - MichAel
AppCopyright=© 2026 Velivo Labs - MichAel. Wszelkie prawa zastrzeżone.
DefaultDirName={localappdata}\Programs\Velivo Glucose Monitor
DisableDirPage=yes
DisableProgramGroupPage=yes
DisableReadyPage=yes
PrivilegesRequired=lowest
OutputBaseFilename=Velivo-GlucoseMonitor-Setup-{#AppVer}
Compression=lzma2/ultra
SolidCompression=yes
WizardStyle=modern
SetupIconFile=glukoza.ico
UninstallDisplayIcon={app}\VelivoGlukoza.exe
ArchitecturesAllowed=x64compatible
ArchitecturesInstallIn64BitMode=x64compatible
CloseApplications=yes
CloseApplicationsFilter=VelivoGlukoza.exe
ShowLanguageDialog=yes

[Languages]
Name: "pl"; MessagesFile: "compiler:Languages\Polish.isl"
Name: "en"; MessagesFile: "compiler:Default.isl"

[CustomMessages]
pl.Auto=Uruchamiaj z Windows (ikona przy zegarze i widżet)
en.Auto=Start with Windows (tray icon and widget)
pl.RunApp=Otwórz Velivo Glucose Monitor
en.RunApp=Open Velivo Glucose Monitor

[Tasks]
Name: "autostart"; Description: "{cm:Auto}"

[Files]
Source: "{#SrcDir}\*"; DestDir: "{app}"; Flags: ignoreversion recursesubdirs createallsubdirs

[Icons]
Name: "{autoprograms}\{#AppName}"; Filename: "{app}\VelivoGlukoza.exe"
Name: "{autodesktop}\{#AppName}"; Filename: "{app}\VelivoGlukoza.exe"

[Registry]
Root: HKCU; Subkey: "Software\Velivo\Wspolne"; ValueType: string; ValueName: "jezyk"; ValueData: "{language}"
Root: HKCU; Subkey: "Software\Velivo\Programy\VelivoGlukoza"; ValueType: string; ValueName: "Exe"; ValueData: "{app}\VelivoGlukoza.exe"; Flags: uninsdeletekey
Root: HKCU; Subkey: "Software\Velivo\Programy\VelivoGlukoza"; ValueType: string; ValueName: "Nazwa"; ValueData: "{#AppName}"
Root: HKCU; Subkey: "Software\Microsoft\Windows\CurrentVersion\Run"; ValueType: string; ValueName: "VelivoGlukoza"; ValueData: """{app}\VelivoGlukoza.exe"" --autostart"; Tasks: autostart; Flags: uninsdeletevalue
Root: HKCU; Subkey: "Software\Microsoft\Windows\CurrentVersion\Run"; ValueType: none; ValueName: "VelivoGlukoza"; Flags: uninsdeletevalue

[Run]
Filename: "{app}\VelivoGlukoza.exe"; Description: "{cm:RunApp}"; Flags: nowait postinstall skipifsilent
Filename: "{app}\VelivoGlukoza.exe"; Parameters: "--autostart"; Flags: nowait runhidden; Tasks: autostart; Check: WizardSilent

[UninstallRun]
Filename: "{sys}\taskkill.exe"; Parameters: "/F /IM VelivoGlukoza.exe"; Flags: runhidden; RunOnceId: "ZamknijGlukoza"

[Code]
// działający program (ikona przy zegarze) trzyma plik - zamykamy go przed podmianą (jak w Velivo Monitor)
function PrepareToInstall(var NeedsRestart: Boolean): String;
var Code, I: Integer;
begin
  Result := '';
  for I := 1 to 10 do
  begin
    Exec(ExpandConstant('{sys}\taskkill.exe'), '/F /IM VelivoGlukoza.exe', '', SW_HIDE, ewWaitUntilTerminated, Code);
    if Code <> 0 then break;
    Sleep(300);
  end;
  Sleep(300);
end;

#define OdFoldery "Glucose Monitor"
#include "..\src\odinstaluj.iss"
