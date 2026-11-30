; Instalator „Velivo Audio Balance for Windows” - całkowicie samodzielny program (bez przeglądarki Velivo): cały dźwięk Windows przez silnik Audio Balance (kompresor, LUFS, limiter).
; 🎚 Dźwięk Windows przez Audio Balance: filtr Velivo (APO) wpięty w prawdziwe głośniki - bez VB-CABLE.
; Kompilacja: ISCC.exe installer-audiobalance.iss (po dotnet publish do ..\build\audiobalance)
#define AppName "Velivo Audio Balance for Windows"
#ifndef AppVer
  #define AppVer "1.22"
#endif
#ifndef SrcDir
  #define SrcDir "..\build\audiobalance"
#endif

[Setup]
AppId={{4C2E8A1F-7B3D-4E9A-A6C5-VELIVOAUDBAL1}
AppName={#AppName}
AppVersion={#AppVer}
AppVerName={#AppName} {#AppVer} By MichAel
AppPublisher=MichAel
DefaultDirName={localappdata}\Programs\Velivo Audio Balance for Windows
UsePreviousAppDir=no
DisableDirPage=yes
DisableProgramGroupPage=yes
DisableReadyPage=yes
PrivilegesRequired=lowest
OutputBaseFilename=Velivo-AudioBalance-for-Windows-Setup-{#AppVer}
Compression=lzma2/ultra
SolidCompression=yes
WizardStyle=modern
SetupIconFile=audiobalance.ico
UninstallDisplayIcon={app}\VelivoAudioBalance.exe
ShowLanguageDialog=yes
ArchitecturesAllowed=x64compatible
ArchitecturesInstallIn64BitMode=x64compatible
CloseApplications=yes

[Languages]
Name: "pl"; MessagesFile: "compiler:Languages\Polish.isl"
Name: "en"; MessagesFile: "compiler:Default.isl"

[CustomMessages]
pl.DesktopIcon=Skrót na pulpicie
en.DesktopIcon=Desktop shortcut
pl.RunApp=Uruchom Velivo Audio Balance for Windows
pl.Filtr=Włącz filtr Velivo (zalecane) – cały dźwięk Windows przechodzi przez Audio Balance, bez wirtualnego kabla. Windows zapyta raz o zgodę administratora.
en.Filtr=Turn on the Velivo filter (recommended) – all Windows sound goes through Audio Balance, no virtual cable. Windows asks once for administrator consent.
pl.FiltrGroup=Dźwięk Windows:
en.FiltrGroup=Windows sound:
pl.FiltrInst=Wpinam filtr Velivo w głośniki i słuchawki…
en.FiltrInst=Plugging the Velivo filter into speakers and headphones…
pl.Auto=Uruchamiaj razem z Windows (w zasobniku)
en.Auto=Start with Windows (in the tray)
en.RunApp=Launch Velivo Audio Balance for Windows

[Tasks]
Name: "desktopicon"; Description: "{cm:DesktopIcon}"
Name: "filtr"; Description: "{cm:Filtr}"; GroupDescription: "{cm:FiltrGroup}"
Name: "autostart"; Description: "{cm:Auto}"

#ifdef WspolnyNet
[InstallDelete]
; wspolny .NET (1.23): wszystkie biblioteki poprzedniej wersji z wbudowanym .NET - stare kopie obok programu blokowaly start
Type: files; Name: "{app}\*.dll"
Type: files; Name: "{app}\*.json"
Type: files; Name: "{app}\*.pdb"
Type: files; Name: "{app}\createdump.exe"
#endif

[Files]
Source: "{#SrcDir}\*"; DestDir: "{app}"; Flags: ignoreversion recursesubdirs createallsubdirs

[Icons]
Name: "{autoprograms}\{#AppName}"; Filename: "{app}\VelivoAudioBalance.exe"; AppUserModelID: "Velivo.AudioBalanceApp"
Name: "{autodesktop}\{#AppName}"; Filename: "{app}\VelivoAudioBalance.exe"; AppUserModelID: "Velivo.AudioBalanceApp"; Tasks: desktopicon

[Run]
Filename: "{app}\VelivoAudioBalance.exe"; Description: "{cm:RunApp}"; Flags: nowait postinstall skipifsilent
; instalacja cicha (pakiet Velivo): start od razu w zasobniku - dźwięk Windows od razu przez Audio Balance
Filename: "{app}\VelivoAudioBalance.exe"; Parameters: "--zasobnik"; Flags: nowait; Tasks: autostart; Check: WizardSilent

[UninstallRun]
; filtr Velivo wypięty ze wszystkich głośników (ustawienia dźwięku jak przed wpięciem); dawny kabel: Windows wraca do Twoich głośników
Filename: "{app}\VelivoApoInstalator.exe"; Parameters: "--usun-wszystkie"; Verb: "runas"; Flags: shellexec waituntilterminated; RunOnceId: "UsunFiltr"
Filename: "{app}\VelivoAudioBalance.exe"; Parameters: "--przywroc"; Flags: runhidden waituntilterminated; RunOnceId: "PrzywrocGlosniki"
Filename: "{sys}\taskkill.exe"; Parameters: "/F /IM VelivoAudioBalance.exe"; Flags: runhidden; RunOnceId: "ZamknijAudioBalance"

[UninstallDelete]
Type: files; Name: "{app}\unins*.old-*"
Type: dirifempty; Name: "{app}"

[Registry]
; 🧩 spis programów Velivo - każdy program wie o innych (przed instalacją i po deinstalacji); deinstalator wykreśla tylko siebie
Root: HKCU; Subkey: "Software\Velivo\Programy\VelivoAudioBalance"; ValueType: string; ValueName: "Exe"; ValueData: "{app}\VelivoAudioBalance.exe"; Flags: uninsdeletekey
Root: HKCU; Subkey: "Software\Velivo\Programy\VelivoAudioBalance"; ValueType: string; ValueName: "Nazwa"; ValueData: "{#AppName}"
Root: HKCU; Subkey: "Software\Velivo\Programy\VelivoAudioBalance"; ValueType: string; ValueName: "Wersja"; ValueData: "{#AppVer}"
Root: HKCU; Subkey: "Software\Velivo"; ValueType: string; ValueName: "Dane"; ValueData: "{localappdata}\Velivo\Dane"
; wpis startu z Windows tworzy sam program (pole w oknie) - przy odinstalowaniu usuwany
Root: HKCU; Subkey: "Software\Microsoft\Windows\CurrentVersion\Run"; ValueType: string; ValueName: "VelivoAudioBalance"; ValueData: """{app}\VelivoAudioBalance.exe"" --zasobnik"; Tasks: autostart; Flags: uninsdeletevalue
Root: HKCU; Subkey: "Software\Microsoft\Windows\CurrentVersion\Run"; ValueType: none; ValueName: "VelivoAudioBalance"; Flags: uninsdeletevalue

#ifdef WspolnyNet
#include "..\src\dotnet10.iss"
#endif

[Code]
// plik deinstalatora (unins000.dat) trzymany przez antywirusa (Bitdefender) albo indeksowanie - „Proces nie może uzyskać dostępu”;
// jak w instalatorze Velivo: stare pliki deinstalatora odkładane na bok przed instalacją
procedure MoveAsideUninstallFiles;
var FindRec: TFindRec; Dir, Stamp: String; Names: TStringList; I: Integer;
begin
  Dir := ExpandConstant('{app}');
  if FindFirst(Dir + '\unins*.old-*', FindRec) then
  begin
    repeat DeleteFile(Dir + '\' + FindRec.Name); until not FindNext(FindRec);
    FindClose(FindRec);
  end;
  Stamp := GetDateTimeString('yyyymmddhhnnss', #0, #0);
  // najpierw lista, potem zmiana nazw - zmiana w trakcie przegladania katalogu moglaby trafic drugi raz na ten sam plik
  Names := TStringList.Create;
  try
    if FindFirst(Dir + '\unins???.*', FindRec) then
    begin
      repeat
        if Pos('.old-', FindRec.Name) = 0 then Names.Add(FindRec.Name);
      until not FindNext(FindRec);
      FindClose(FindRec);
    end;
    for I := 0 to Names.Count - 1 do
      RenameFile(Dir + '\' + Names[I], Dir + '\' + Names[I] + '.old-' + Stamp);
  finally
    Names.Free;
  end;
end;

function PrepareToInstall(var NeedsRestart: Boolean): String;
var Code: Integer; Exe: String;
begin
  Result := '';
#ifdef WspolnyNet
  Result := InstallDotnet10;   // wspolny .NET 10 (1.23)
  if Result <> '' then exit;
#endif
  // aktualizacja: działający program kieruje cały dźwięk na kabel - najpierw Windows wraca do głośników (muzyka gra dalej, bez ciszy),
  // potem program jest zamykany; nowa wersja po uruchomieniu sama kieruje dźwięk z powrotem przez Audio Balance
  Exe := ExpandConstant('{app}\VelivoAudioBalance.exe');
  if FileExists(Exe) then
  begin
    Exec(Exe, '--aktualizacja', '', SW_HIDE, ewWaitUntilTerminated, Code);
    Exec(ExpandConstant('{sys}\taskkill.exe'), '/F /IM VelivoAudioBalance.exe', '', SW_HIDE, ewWaitUntilTerminated, Code);
  end;
  MoveAsideUninstallFiles;
end;

// 🎚 filtr Velivo we wszystkie prawdziwe wyjścia (instalator filtra jako administrator; instalacja Audio Balance jest bez uprawnień)
procedure CurStepChanged(CurStep: TSetupStep);
var Code: Integer;
begin
  if (CurStep = ssPostInstall) and WizardIsTaskSelected('filtr') and FileExists(ExpandConstant('{app}\VelivoApoInstalator.exe')) then
  begin
    WizardForm.StatusLabel.Caption := CustomMessage('FiltrInst');
    ShellExec('runas', ExpandConstant('{app}\VelivoApoInstalator.exe'), '--wszystkie', ExpandConstant('{app}'), SW_SHOW, ewWaitUntilTerminated, Code);
  end;
end;
