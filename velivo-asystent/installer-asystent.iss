; Instalator „Velivo Asystent” - Windows dla słabo widzących: ikona przy zegarze, duże kafelki, (krok 2) komendy głosem. Samodzielny, bez Velivo.
; Kompilacja: ISCC.exe installer-asystent.iss (po dotnet build do ..\build\asystent)
#define AppName "Velivo Asystent"
#define AppVer "1.24"
#ifndef SrcDir
  #define SrcDir "..\build\asystent"
#endif

[Setup]
UsePreviousTasks=no
AppId={{5B2E9C41-7A3D-4F18-8E60-VELIVOASYSTENT}
AppName={#AppName}
AppVersion={#AppVer}
AppVerName={#AppName} {#AppVer} By MichAel
AppPublisher=Velivo Labs - MichAel
AppCopyright=© 2026 Velivo Labs - MichAel. Wszelkie prawa zastrzeżone.
DefaultDirName={localappdata}\Programs\Velivo Asystent
DisableDirPage=yes
DisableProgramGroupPage=yes
DisableReadyPage=yes
PrivilegesRequired=lowest
OutputBaseFilename=Velivo-Asystent-Setup-{#AppVer}
Compression=lzma2/ultra
SolidCompression=yes
WizardStyle=modern
SetupIconFile=asystent.ico
UninstallDisplayIcon={app}\VelivoAsystent.exe
ArchitecturesAllowed=x64compatible
ArchitecturesInstallIn64BitMode=x64compatible
CloseApplications=yes
CloseApplicationsFilter=VelivoAsystent.exe
ShowLanguageDialog=yes

[Languages]
Name: "pl"; MessagesFile: "compiler:Languages\Polish.isl"
Name: "en"; MessagesFile: "compiler:Default.isl"

[CustomMessages]
pl.Auto=Uruchamiaj z Windows (ikona przy zegarze)
en.Auto=Start with Windows (tray icon)
pl.Whisper=Lepsze rozumienie mowy – całe zdania i niewyraźna wymowa (Whisper, na tym komputerze, bez internetu; pobiera raz ok. 260 MB)
en.Whisper=Better speech understanding – whole sentences and unclear speech (Whisper, on this computer, offline; downloads about 260 MB once)
pl.RunApp=Otwórz Velivo Asystent
en.RunApp=Open Velivo Assistant

[Tasks]
Name: "autostart"; Description: "{cm:Auto}"
Name: "whisper"; Description: "{cm:Whisper}"

; biblioteki nieużywanego modelu AI z wersji 22.12.2026
[InstallDelete]
Type: filesandordirs; Name: "{app}\runtimes\win-x64\native"
Type: files; Name: "{app}\LLamaSharp.dll"

[Files]
Source: "{#SrcDir}\*"; DestDir: "{app}"; Flags: ignoreversion recursesubdirs createallsubdirs

[Icons]
Name: "{autoprograms}\{#AppName}"; Filename: "{app}\VelivoAsystent.exe"
Name: "{autodesktop}\{#AppName}"; Filename: "{app}\VelivoAsystent.exe"

[Registry]
Root: HKCU; Subkey: "Software\Velivo\Wspolne"; ValueType: string; ValueName: "jezyk"; ValueData: "{language}"
Root: HKCU; Subkey: "Software\Velivo\Asystent"; ValueType: string; ValueName: "jezyk"; ValueData: "{language}"; Flags: uninsdeletekey
Root: HKCU; Subkey: "Software\Velivo\Asystent"; ValueType: string; ValueName: "whisper"; ValueData: "1"; Tasks: whisper
Root: HKCU; Subkey: "Software\Velivo\Asystent"; ValueType: string; ValueName: "whisper"; ValueData: "0"; Tasks: not whisper
Root: HKCU; Subkey: "Software\Velivo\Programy\VelivoAsystent"; ValueType: string; ValueName: "Exe"; ValueData: "{app}\VelivoAsystent.exe"; Flags: uninsdeletekey
Root: HKCU; Subkey: "Software\Velivo\Programy\VelivoAsystent"; ValueType: string; ValueName: "Nazwa"; ValueData: "{#AppName}"
Root: HKCU; Subkey: "Software\Microsoft\Windows\CurrentVersion\Run"; ValueType: string; ValueName: "VelivoAsystent"; ValueData: """{app}\VelivoAsystent.exe"" --autostart"; Tasks: autostart; Flags: uninsdeletevalue
Root: HKCU; Subkey: "Software\Microsoft\Windows\CurrentVersion\Run"; ValueType: none; ValueName: "VelivoAsystent"; Flags: uninsdeletevalue

[Run]
Filename: "{app}\VelivoAsystent.exe"; Description: "{cm:RunApp}"; Flags: nowait postinstall skipifsilent
Filename: "{app}\VelivoAsystent.exe"; Parameters: "--autostart"; Flags: nowait runhidden; Tasks: autostart; Check: WizardSilent

[UninstallRun]
Filename: "{sys}\taskkill.exe"; Parameters: "/F /IM VelivoAsystent.exe"; Flags: runhidden; RunOnceId: "ZamknijAsystent"

[Code]
// działający program (ikona przy zegarze) trzyma plik - zamykamy go przed podmianą
function PrepareToInstall(var NeedsRestart: Boolean): String;
var Code, I: Integer;
begin
  Result := '';
  for I := 1 to 10 do
  begin
    Exec(ExpandConstant('{sys}\taskkill.exe'), '/F /IM VelivoAsystent.exe', '', SW_HIDE, ewWaitUntilTerminated, Code);
    if Code <> 0 then break;
    Sleep(300);
  end;
  Sleep(300);
end;

#define OdKlucze "Software\Velivo\Asystent"
#include "..\src\odinstaluj.iss"
