; Instalator „Velivo Audio Balance for Windows” - całkowicie samodzielny program (bez przeglądarki Velivo): cały dźwięk Windows przez silnik Audio Balance (kompresor, LUFS, limiter).
; 🎚 Dźwięk Windows przez Audio Balance: silnik dźwięku Velivo (filtr APO) wpięty w prawdziwe głośniki i słuchawki.
; Kompilacja: ISCC.exe installer-audiobalance.iss (po dotnet publish do ..\build\audiobalance)
#define AppName "Velivo Audio Balance for Windows"
#ifndef AppVer
  #define AppVer "1.24"
#endif
#ifndef SrcDir
  #define SrcDir "..\build\audiobalance"
#endif

[Setup]
AppId={{4C2E8A1F-7B3D-4E9A-A6C5-VELIVOAUDBAL1}
AppName={#AppName}
AppVersion={#AppVer}
AppVerName={#AppName} {#AppVer} By MichAel
AppPublisher=Velivo Labs - MichAel
AppCopyright=© 2026 Velivo Labs - MichAel. Wszelkie prawa zastrzeżone.
DefaultDirName={localappdata}\Programs\Velivo Audio Balance for Windows
UsePreviousAppDir=no
DisableDirPage=yes
DisableProgramGroupPage=yes
DisableReadyPage=yes
PrivilegesRequired=lowest
#ifdef BezSonic
OutputBaseFilename=Velivo-AudioBalance-Store-Edition-Setup-{#AppVer}
#else
OutputBaseFilename=Velivo-AudioBalance-for-Windows-Setup-{#AppVer}
#endif
Compression=lzma2/ultra
SolidCompression=yes
WizardStyle=modern
SetupIconFile=audiobalance.ico
UninstallDisplayIcon={app}\VelivoAudioBalance.exe
ShowLanguageDialog=yes
ArchitecturesAllowed=x64compatible
ArchitecturesInstallIn64BitMode=x64compatible
; program zamyka sam instalator (PrepareToInstall) - okienko Windows „zamknij aplikacje” nie działało: Audio Balance przy zamknięciu okna chowa się do zasobnika
CloseApplications=no
RestartApplications=no

[Languages]
Name: "pl"; MessagesFile: "compiler:Languages\Polish.isl"
Name: "en"; MessagesFile: "compiler:Default.isl"

[CustomMessages]
pl.DesktopIcon=Skrót na pulpicie
en.DesktopIcon=Desktop shortcut
pl.RunApp=Uruchom Velivo Audio Balance for Windows
pl.Filtr=Włącz Velivo Sonic (zalecane) – cały dźwięk Windows przechodzi przez Audio Balance. Windows zapyta raz o zgodę administratora.
en.Filtr=Turn on Velivo Sonic (recommended) – all Windows sound goes through Audio Balance. Windows asks once for administrator consent.
pl.FiltrGroup=Dźwięk Windows:
en.FiltrGroup=Windows sound:
pl.FiltrInst=Wpinam Velivo Sonic w głośniki i słuchawki…
en.FiltrInst=Plugging Velivo Sonic into speakers and headphones…
pl.SonicPobierz=Pobierz silnik Velivo Sonic (mic0078.github.io/Velivo-1.22/velivo-sonic.html) – bez niego Audio Balance tylko mierzy dźwięk
en.SonicPobierz=Download the Velivo Sonic engine (mic0078.github.io/Velivo-1.22/velivo-sonic.html) – without it Audio Balance only measures sound
pl.Auto=Uruchamiaj razem z Windows (w zasobniku)
en.Auto=Start with Windows (in the tray)
en.RunApp=Launch Velivo Audio Balance for Windows
pl.AbZajety=Nie udało się zamknąć Velivo Audio Balance. Zamknij go: prawy przycisk na ikonie przy zegarze → Zamknij (albo Menedżer zadań → VelivoAudioBalance → Zakończ zadanie), potem kliknij Wstecz i Dalej.
en.AbZajety=Could not close Velivo Audio Balance. Close it: right-click the icon by the clock → Close (or Task Manager → VelivoAudioBalance → End task), then click Back and Next.
pl.UstTytul=Ustawienia dźwięku
en.UstTytul=Sound settings
pl.UstOpis=Na tym komputerze są już Twoje ustawienia Audio Balance.
en.UstOpis=Your Audio Balance settings are already on this computer.
pl.UstPytanie=Co zrobić z ustawieniami dźwięku po aktualizacji?
en.UstPytanie=What should happen to the sound settings after the update?
pl.UstZachowaj=Zachowaj moje ustawienia (zalecane)
en.UstZachowaj=Keep my settings (recommended)
pl.UstDomyslne=Przywróć ustawienia domyślne (zapisane zestawy kompresora, wtyczki VST3 i widżet zostają)
en.UstDomyslne=Restore default settings (saved compressor presets, VST3 plugins and widget are kept)

[Tasks]
Name: "desktopicon"; Description: "{cm:DesktopIcon}"
#ifndef BezSonic
Name: "filtr"; Description: "{cm:Filtr}"; GroupDescription: "{cm:FiltrGroup}"
#endif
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
#ifdef BezSonic
; Store Edition: silnik Velivo Sonic osobno - strona pobierania z ostatniej strony instalatora (zaznaczone)
Filename: "https://mic0078.github.io/Velivo-1.22/velivo-sonic.html"; Description: "{cm:SonicPobierz}"; Flags: shellexec postinstall nowait skipifsilent
#endif
; instalacja cicha (pakiet Velivo): start od razu w zasobniku - dźwięk Windows od razu przez Audio Balance
Filename: "{app}\VelivoAudioBalance.exe"; Parameters: "--zasobnik"; Flags: nowait; Tasks: autostart; Check: WizardSilent

[UninstallRun]
; Velivo Sonic wypięty ze wszystkich głośników (ustawienia dźwięku jak przed wpięciem)
#ifndef BezSonic
Filename: "{app}\VelivoApoInstalator.exe"; Parameters: "--usun-wszystkie"; Verb: "runas"; Flags: shellexec waituntilterminated; RunOnceId: "UsunFiltr"
#endif
Filename: "{sys}\taskkill.exe"; Parameters: "/F /IM VelivoAudioBalance.exe"; Flags: runhidden; RunOnceId: "ZamknijAudioBalance"

[UninstallDelete]
Type: files; Name: "{app}\unins*.old-*"
Type: dirifempty; Name: "{app}"

[Registry]
Root: HKCU; Subkey: "Software\Velivo\Wspolne"; ValueType: string; ValueName: "jezyk"; ValueData: "{language}"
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

// 🔚 zamykanie działającego Audio Balance: najpierw prośba (zdarzenie „VelivoAudioBalance.Zamknij” - program kończy się porządnie, nagranie zapisane), potem siłą
const EVENT_MODIFY_STATE = $0002;
function OpenEvent(Dostep: DWORD; Dziedzicz: BOOL; Nazwa: String): THandle; external 'OpenEventW@kernel32.dll stdcall';
function SetEvent(Uchwyt: THandle): BOOL; external 'SetEvent@kernel32.dll stdcall';
function CloseHandle(Uchwyt: THandle): BOOL; external 'CloseHandle@kernel32.dll stdcall';
function AbDziala: Boolean;
var Code: Integer;
begin
  // tylko procesy tego użytkownika - Audio Balance na innym koncie Windows (np. drugie konto) nie trzyma plików tej instalacji
  Result := Exec(ExpandConstant('{cmd}'), '/c tasklist /FI "IMAGENAME eq VelivoAudioBalance.exe" /FI "USERNAME eq ' + GetUserNameString + '" /NH | find /I "VelivoAudioBalance.exe" >nul', '', SW_HIDE, ewWaitUntilTerminated, Code) and (Code = 0);
end;
function AbCzekaj(Razy: Integer): Boolean;   // True = już nie działa
var I: Integer;
begin
  for I := 1 to Razy do begin if not AbDziala then break; Sleep(100); end;
  Result := not AbDziala;
end;

function PrepareToInstall(var NeedsRestart: Boolean): String;
var Code: Integer; Exe: String; Ev: THandle;
begin
  Result := '';
#ifdef WspolnyNet
  Result := InstallDotnet10;   // wspolny .NET 10 (1.23)
  if Result <> '' then exit;
#endif
  // aktualizacja: stara wersja sprząta po sobie („--aktualizacja”), potem program jest zamykany; Velivo Sonic przepuszcza dźwięk także w przerwie
  Exe := ExpandConstant('{app}\VelivoAudioBalance.exe');
  if FileExists(Exe) then begin Exec(Exe, '--aktualizacja', '', SW_HIDE, ewNoWait, Code); Sleep(2000); end;   // bez czekania na koniec: starsza wersja nie zna „--aktualizacja” i otwierała okno - instalator stał, aż ktoś je zamknie; działający program zamyka kod niżej
  if AbDziala then
  begin
    Ev := OpenEvent(EVENT_MODIFY_STATE, False, 'VelivoAudioBalance.Zamknij');
    if Ev <> 0 then begin SetEvent(Ev); CloseHandle(Ev); end;
    if not AbCzekaj(30) then
    begin
      Exec(ExpandConstant('{sys}\taskkill.exe'), '/F /IM VelivoAudioBalance.exe /FI "USERNAME eq ' + GetUserNameString + '"', '', SW_HIDE, ewWaitUntilTerminated, Code);
      if not AbCzekaj(30) then   // działa z prawami administratora - zamknięcie też z nimi (jedno „Tak” w oknie Windows)
        ShellExec('runas', ExpandConstant('{sys}\taskkill.exe'), '/F /IM VelivoAudioBalance.exe /FI "USERNAME eq ' + GetUserNameString + '"', '', SW_HIDE, ewWaitUntilTerminated, Code);
      if not AbCzekaj(30) then begin Result := CustomMessage('AbZajety'); exit; end;   // nie instalujemy na działający program (pliki w użyciu)
    end;
  end;
  MoveAsideUninstallFiles;
end;

// ↺ aktualizacja: zachować ustawienia dźwięku czy przywrócić domyślne (strona tylko, gdy ustawienia już są; cicha instalacja - zachowuje)
var UstStrona: TInputOptionWizardPage;
function SaUstawienia: Boolean;
begin
  Result := FileExists(ExpandConstant('{localappdata}\Velivo\Audio Balance for Windows\ustawienia.json')) or FileExists(ExpandConstant('{userappdata}\Velivo Audio Balance for Windows\ustawienia.json'));
end;

procedure InitializeWizard;
begin
  UstStrona := CreateInputOptionPage(wpSelectTasks, CustomMessage('UstTytul'), CustomMessage('UstOpis'), CustomMessage('UstPytanie'), True, False);
  UstStrona.Add(CustomMessage('UstZachowaj'));
  UstStrona.Add(CustomMessage('UstDomyslne'));
  UstStrona.SelectedValueIndex := 0;
end;

function ShouldSkipPage(PageID: Integer): Boolean;
begin
  Result := (UstStrona <> nil) and (PageID = UstStrona.ID) and not SaUstawienia;
end;

// 🎚 Velivo Sonic we wszystkie prawdziwe wyjścia (instalator filtra jako administrator; instalacja Audio Balance jest bez uprawnień)
procedure CurStepChanged(CurStep: TSetupStep);
var Code: Integer;
begin
  if (CurStep = ssPostInstall) and not WizardSilent and (UstStrona <> nil) and (UstStrona.SelectedValueIndex = 1) and SaUstawienia then
    Exec(ExpandConstant('{app}\VelivoAudioBalance.exe'), '--domyslne', '', SW_HIDE, ewWaitUntilTerminated, Code);   // ten sam kod co przycisk w programie
#ifndef BezSonic
  if (CurStep = ssPostInstall) and WizardIsTaskSelected('filtr') and FileExists(ExpandConstant('{app}\VelivoApoInstalator.exe')) then
  begin
    WizardForm.StatusLabel.Caption := CustomMessage('FiltrInst');
    ShellExec('runas', ExpandConstant('{app}\VelivoApoInstalator.exe'), '--wszystkie', ExpandConstant('{app}'), SW_SHOW, ewWaitUntilTerminated, Code);
  end;
#endif
end;

#define OdFoldery "Audio Balance for Windows"
#include "..\src\odinstaluj.iss"
