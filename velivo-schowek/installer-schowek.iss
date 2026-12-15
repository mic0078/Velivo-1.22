; Instalator „Velivo Schowek” - wspólne foldery i wspólny schowek moich komputerów (wersja próbna). Samodzielny, bez Velivo.
; Kompilacja: ISCC.exe installer-schowek.iss (po dotnet build do ..\build\schowek)
#define AppName "Velivo Schowek"
#ifndef AppVer
  #define AppVer "1.24"
#endif
#ifndef SrcDir
  #define SrcDir "..\build\schowek"
#endif

[Setup]
UsePreviousTasks=no
AppId={{4F1A7C93-2B6E-4D58-9A13-VELIVOSCHOWK}
AppName={#AppName}
AppVersion={#AppVer}
AppVerName={#AppName} {#AppVer} By MichAel
AppPublisher=Velivo Labs - MichAel
AppCopyright=© 2026 Velivo Labs - MichAel. Wszelkie prawa zastrzeżone.
DefaultDirName={localappdata}\Programs\Velivo Schowek
DisableDirPage=yes
DisableProgramGroupPage=yes
DisableReadyPage=yes
PrivilegesRequired=lowest
OutputBaseFilename=Velivo-Schowek-Setup-{#AppVer}
Compression=lzma2/ultra
SolidCompression=yes
WizardStyle=modern
SetupIconFile=schowek.ico
UninstallDisplayIcon={app}\VelivoSchowek.exe
ArchitecturesAllowed=x64compatible
ArchitecturesInstallIn64BitMode=x64compatible
CloseApplications=yes

[Languages]
Name: "pl"; MessagesFile: "compiler:Languages\Polish.isl"
Name: "en"; MessagesFile: "compiler:Default.isl"

[CustomMessages]
pl.Skrot=Velivo Schowek
en.Skrot=Velivo Clipboard
pl.Auto=Uruchamiaj z Windows (foldery i schowek synchronizują się w tle)
en.Auto=Start with Windows (folders and clipboard sync in the background)
pl.Zapora=Otwórz Velivo Schowek w zaporze Windows (polecane) – bez tego inne komputery nie dostaną plików z tego. Windows zapyta raz – kliknij „Tak”.
en.Zapora=Allow Velivo Schowek in Windows Firewall (recommended) – without it other computers cannot get files from this one. Windows asks once – click "Yes".
pl.Menu=Menu po prawym przycisku na pliku i folderze: „wyślij do wspólnego folderu”, „kopiuj na moje urządzenia”, „poprzednie wersje”
en.Menu=Right-click menu on files and folders: “send to shared folder”, “copy to my devices”, “previous versions”
pl.Wyslij=Velivo Schowek: wyślij do wspólnego folderu
en.Wyslij=Velivo Schowek: send to shared folder
pl.Kopiuj=Velivo Schowek: kopiuj na moje urządzenia
en.Kopiuj=Velivo Schowek: copy to my devices
pl.Wersje=Velivo Schowek: poprzednie wersje i usunięte (Kosz)
en.Wersje=Velivo Schowek: previous versions and deleted (Bin)
pl.RunApp=Uruchom Velivo Schowek
en.RunApp=Launch Velivo Schowek

[Tasks]
Name: "autostart"; Description: "{cm:Auto}"
Name: "zapora"; Description: "{cm:Zapora}"
Name: "menu"; Description: "{cm:Menu}"

[Files]
Source: "{#SrcDir}\*"; DestDir: "{app}"; Flags: ignoreversion recursesubdirs createallsubdirs

[InstallDelete]
Type: files; Name: "{autoprograms}\Velivo Schowek.lnk"; Languages: en
Type: files; Name: "{autodesktop}\Velivo Schowek.lnk"; Languages: en
Type: files; Name: "{autoprograms}\Velivo Clipboard.lnk"; Languages: pl
Type: files; Name: "{autodesktop}\Velivo Clipboard.lnk"; Languages: pl

[Icons]
Name: "{autoprograms}\{cm:Skrot}"; Filename: "{app}\VelivoSchowek.exe"
Name: "{autodesktop}\{cm:Skrot}"; Filename: "{app}\VelivoSchowek.exe"

[Registry]
Root: HKCU; Subkey: "Software\Velivo\Wspolne"; ValueType: string; ValueName: "jezyk"; ValueData: "{language}"
; spis programów Velivo - Velivo Centrum znajduje program po tym wpisie
Root: HKCU; Subkey: "Software\Velivo\Programy\VelivoSchowek"; ValueType: string; ValueName: "Exe"; ValueData: "{app}\VelivoSchowek.exe"; Flags: uninsdeletekey
Root: HKCU; Subkey: "Software\Velivo\Programy\VelivoSchowek"; ValueType: string; ValueName: "Nazwa"; ValueData: "{#AppName}"
Root: HKCU; Subkey: "Software\Velivo\Programy\VelivoSchowek"; ValueType: string; ValueName: "Wersja"; ValueData: "{#AppVer}"
Root: HKCU; Subkey: "Software\Microsoft\Windows\CurrentVersion\Run"; ValueType: string; ValueName: "VelivoSchowek"; ValueData: """{app}\VelivoSchowek.exe"" --zasobnik"; Tasks: autostart; Flags: uninsdeletevalue
Root: HKCU; Subkey: "Software\Microsoft\Windows\CurrentVersion\Run"; ValueType: none; ValueName: "VelivoSchowek"; Flags: uninsdeletevalue
Root: HKCU; Subkey: "Software\Velivo\Schowek"; ValueType: string; ValueName: "autostart-ustawiony"; ValueData: "1"
; 🖱 Eksplorator: plik i folder → „wyślij do wspólnego folderu”
Root: HKCU; Subkey: "Software\Classes\*\shell\VelivoSchowek"; ValueType: string; ValueName: "MUIVerb"; ValueData: "{cm:Wyslij}"; Tasks: menu; Flags: uninsdeletekey
Root: HKCU; Subkey: "Software\Classes\*\shell\VelivoSchowek"; ValueType: string; ValueName: "Icon"; ValueData: "{app}\VelivoSchowek.exe"; Tasks: menu
Root: HKCU; Subkey: "Software\Classes\*\shell\VelivoSchowek\command"; ValueType: string; ValueName: ""; ValueData: """{app}\VelivoSchowek.exe"" --wyslij ""%1"""; Tasks: menu
Root: HKCU; Subkey: "Software\Classes\Directory\shell\VelivoSchowek"; ValueType: string; ValueName: "MUIVerb"; ValueData: "{cm:Wyslij}"; Tasks: menu; Flags: uninsdeletekey
Root: HKCU; Subkey: "Software\Classes\Directory\shell\VelivoSchowek"; ValueType: string; ValueName: "Icon"; ValueData: "{app}\VelivoSchowek.exe"; Tasks: menu
Root: HKCU; Subkey: "Software\Classes\Directory\shell\VelivoSchowek\command"; ValueType: string; ValueName: ""; ValueData: """{app}\VelivoSchowek.exe"" --wyslij ""%1"""; Tasks: menu

Root: HKCU; Subkey: "Software\Classes\*\shell\VelivoSchowekKopiuj"; ValueType: string; ValueName: "MUIVerb"; ValueData: "{cm:Kopiuj}"; Tasks: menu; Flags: uninsdeletekey
Root: HKCU; Subkey: "Software\Classes\*\shell\VelivoSchowekKopiuj"; ValueType: string; ValueName: "Icon"; ValueData: "{app}\VelivoSchowek.exe"; Tasks: menu
Root: HKCU; Subkey: "Software\Classes\*\shell\VelivoSchowekKopiuj\command"; ValueType: string; ValueName: ""; ValueData: """{app}\VelivoSchowek.exe"" --kopiuj ""%1"""; Tasks: menu
Root: HKCU; Subkey: "Software\Classes\Directory\shell\VelivoSchowekKopiuj"; ValueType: string; ValueName: "MUIVerb"; ValueData: "{cm:Kopiuj}"; Tasks: menu; Flags: uninsdeletekey
Root: HKCU; Subkey: "Software\Classes\Directory\shell\VelivoSchowekKopiuj"; ValueType: string; ValueName: "Icon"; ValueData: "{app}\VelivoSchowek.exe"; Tasks: menu
Root: HKCU; Subkey: "Software\Classes\Directory\shell\VelivoSchowekKopiuj\command"; ValueType: string; ValueName: ""; ValueData: """{app}\VelivoSchowek.exe"" --kopiuj ""%1"""; Tasks: menu
Root: HKCU; Subkey: "Software\Classes\*\shell\VelivoSchowekWersje"; ValueType: string; ValueName: "MUIVerb"; ValueData: "{cm:Wersje}"; Tasks: menu; Flags: uninsdeletekey
Root: HKCU; Subkey: "Software\Classes\*\shell\VelivoSchowekWersje"; ValueType: string; ValueName: "Icon"; ValueData: "{app}\VelivoSchowek.exe"; Tasks: menu
Root: HKCU; Subkey: "Software\Classes\*\shell\VelivoSchowekWersje\command"; ValueType: string; ValueName: ""; ValueData: """{app}\VelivoSchowek.exe"" --wersje ""%1"""; Tasks: menu

[Run]
; 🛡 zapora: sam program (C#, reguła dla tego pliku) z uprawnieniami administratora - jedno „Tak”, także przy instalacji cichej
Filename: "{app}\VelivoSchowek.exe"; Parameters: "--zapora"; Verb: "runas"; Flags: shellexec waituntilterminated; Tasks: zapora
Filename: "{app}\VelivoSchowek.exe"; Description: "{cm:RunApp}"; Flags: nowait postinstall skipifsilent
Filename: "{app}\VelivoSchowek.exe"; Parameters: "--zasobnik"; Flags: nowait; Tasks: autostart; Check: WizardSilent

[UninstallRun]
Filename: "{sys}\taskkill.exe"; Parameters: "/F /IM VelivoSchowek.exe"; Flags: runhidden; RunOnceId: "ZamknijSchowek"

[Code]
// program działa przy zegarze - zamykamy go przed podmianą pliku
function PrepareToInstall(var NeedsRestart: Boolean): String;
var Code, I: Integer;
begin
  Result := '';
  for I := 1 to 10 do
  begin
    Exec(ExpandConstant('{sys}\taskkill.exe'), '/F /IM VelivoSchowek.exe', '', SW_HIDE, ewWaitUntilTerminated, Code);
    if Code <> 0 then break;
    Sleep(300);
  end;
  Sleep(300);
end;

#define OdFoldery "Schowek"
#define OdKlucze "Software\Velivo\Schowek"
#include "..\src\odinstaluj.iss"
