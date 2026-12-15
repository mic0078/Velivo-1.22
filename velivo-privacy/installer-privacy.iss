; Instalator „Velivo Privacy” – całkowicie osobna aplikacja (VPN WireGuard, Kill Switch, opcjonalnie telewizja Velivo łączem domu).
; Instalacja i usuwanie z prawami administratora: usługa ochrony i tunel to elementy Windows, więc zakłada je i SPRAWDZONE usuwa sam instalator.
; Odinstalowanie: najpierw „VelivoPrivacy.exe --odinstaluj” (usługa, filtry, tunel, WireGuard – każdy krok sprawdzony); gdy coś zostało – deinstalator przerywa
; i zostawia program (z „odblokuj internet”), zamiast skasować narzędzie i zostawić Windows z blokadą.
#define AppName "Velivo Privacy"
#ifndef AppVer
  #define AppVer "1.24"
#endif
#define SrcDir "..\build\privacy"

[Setup]
AppId={{75E3EA8A-1C64-4943-A647-2B186B8744AB}
AppName={#AppName}
AppVersion={#AppVer}
AppVerName={#AppName} {#AppVer} By MichAel
AppPublisher=Velivo Labs - MichAel
AppCopyright=© 2026 Velivo Labs - MichAel. Wszelkie prawa zastrzeżone.
DefaultDirName={autopf}\Velivo Privacy
DisableDirPage=yes
DisableProgramGroupPage=yes
DisableReadyPage=yes
PrivilegesRequired=admin
UsedUserAreasWarning=no
OutputBaseFilename=Velivo-Privacy-Setup-{#AppVer}
Compression=lzma2/ultra
SolidCompression=yes
WizardStyle=modern
SetupIconFile=privacy.ico
UninstallDisplayIcon={app}\VelivoPrivacy.exe
UninstallDisplayName={#AppName}
ArchitecturesAllowed=x64compatible
ArchitecturesInstallIn64BitMode=x64compatible
CloseApplications=no
RestartApplications=no

[Languages]
Name: "pl"; MessagesFile: "compiler:Languages\Polish.isl"
Name: "en"; MessagesFile: "compiler:Default.isl"

[CustomMessages]
pl.RunApp=Uruchom Velivo Privacy
en.RunApp=Launch Velivo Privacy
pl.Odblokuj=Velivo Privacy - odblokuj internet
en.Odblokuj=Velivo Privacy - unblock the internet
pl.UslugaBlad=Usługa ochrony (Kill Switch) nie uruchomiła się (kod %1). VPN działa bez niej; Kill Switch naprawisz w oknie programu (Windows zapyta o zgodę).
en.UslugaBlad=The protection service (Kill Switch) did not start (code %1). The VPN works without it; repair the Kill Switch in the program window (Windows will ask for consent).
pl.UsunBlad=Velivo Privacy NIE został usunięty.%n%nNie udało się zdjąć wszystkiego z Windows (kod %1), a usunięcie programu zostawiłoby Cię bez narzędzia do zdjęcia blokady.%n%nPrzebieg: %2%n%nUruchom „Velivo Privacy - odblokuj internet” z menu Start albo uruchom komputer ponownie i spróbuj usunąć program jeszcze raz.
en.UsunBlad=Velivo Privacy was NOT removed.%n%nNot everything could be removed from Windows (code %1), and removing the program would leave you without the tool that lifts the block.%n%nDetails: %2%n%nRun “Velivo Privacy - unblock the internet” from the Start menu or restart the computer and try removing the program again.
pl.UsunBrak=Nie udało się uruchomić sprzątania Velivo Privacy (brak pliku programu?).%n%nUsunąć program mimo to? Jeśli potem internet nie będzie działał, uruchom komputer ponownie – blokada Velivo Privacy nie przetrwa restartu.
en.UsunBrak=The Velivo Privacy cleanup could not be started (program file missing?).%n%nRemove the program anyway? If the internet does not work afterwards, restart the computer – the Velivo Privacy block does not survive a restart.
pl.UsunSiec=Velivo Privacy usunął z Windows wszystko, co założył, ale internet teraz nie odpowiada.%n%nPrzebieg: %1%n%nSprawdź kabel / Wi-Fi albo uruchom komputer ponownie.
en.UsunSiec=Velivo Privacy removed everything it had set up in Windows, but the internet does not respond right now.%n%nDetails: %1%n%nCheck the cable / Wi-Fi or restart the computer.
pl.UsunAnul=Odinstalowanie przerwane. VPN i Kill Switch zostały już wyłączone – włącz je w oknie Velivo Privacy, jeśli ich potrzebujesz.
en.UsunAnul=Uninstall cancelled. The VPN and Kill Switch had already been turned off – turn them on in the Velivo Privacy window if you need them.
pl.UsunDane=Usunąć też zapisane lokalizacje VPN (pliki .conf z kluczami) i ustawienia Velivo Privacy?%n%nNie – zostaną w %1 na wypadek ponownej instalacji.
en.UsunDane=Also delete the saved VPN locations (.conf files with keys) and the Velivo Privacy settings?%n%nNo – they stay in %1 in case you reinstall.

[Files]
Source: "{#SrcDir}\*"; DestDir: "{app}"; Flags: ignoreversion recursesubdirs createallsubdirs

[Icons]
Name: "{autoprograms}\{#AppName}"; Filename: "{app}\VelivoPrivacy.exe"
Name: "{autoprograms}\{cm:Odblokuj}"; Filename: "{app}\VelivoPrivacy.exe"; Parameters: "--odblokuj"
Name: "{autodesktop}\{#AppName}"; Filename: "{app}\VelivoPrivacy.exe"

[Registry]
Root: HKCU; Subkey: "Software\Velivo\Wspolne"; ValueType: string; ValueName: "jezyk"; ValueData: "{language}"
;; start z Windows zakłada i zdejmuje sam program (menu ikony przy zegarze, domyślnie włączony) - deinstalator tylko sprząta wpis i wybór
Root: HKCU; Subkey: "Software\Microsoft\Windows\CurrentVersion\Run"; ValueType: none; ValueName: "VelivoPrivacy"; Flags: uninsdeletevalue
Root: HKCU; Subkey: "Software\Velivo Privacy"; ValueType: none; Flags: uninsdeletekey

[Run]
Filename: "{app}\VelivoPrivacy.exe"; Description: "{cm:RunApp}"; Flags: nowait postinstall skipifsilent runasoriginaluser

[UninstallDelete]
Type: files; Name: "{app}\language.txt"

[Code]
// przed podmianą plików: okno programu zamknięte, usługa zatrzymana (jej blokada znika razem z nią - wraca po instalacji)
function PrepareToInstall(var NeedsRestart: Boolean): String;
var Code: Integer;
begin
  Result := '';
  // program sam zamyka swoje procesy (okno, usługa) - bez okienka Windows „zamknij aplikacje” (CloseApplications=no)
  Exec(ExpandConstant('{sys}\net.exe'), 'stop VelivoPrivacyOchrona', '', SW_HIDE, ewWaitUntilTerminated, Code);
  Exec(ExpandConstant('{sys}\taskkill.exe'), '/F /T /IM VelivoPrivacy.exe', '', SW_HIDE, ewWaitUntilTerminated, Code);
  Sleep(1500);
end;

// po skopiowaniu plików: usługa ochrony z folderu programu (Program Files) i sprzątanie po starszej wersji
procedure CurStepChanged(CurStep: TSetupStep);
var Code: Integer;
begin
  if CurStep = ssPostInstall then
  begin
    SaveStringToFile(ExpandConstant('{app}\language.txt'), ActiveLanguage, False);   // język usługi ochrony (działa jako SYSTEM – nie widzi wyboru użytkownika)
    if not Exec(ExpandConstant('{app}\VelivoPrivacy.exe'), '--zainstaluj', '', SW_HIDE, ewWaitUntilTerminated, Code) then Code := -1;
    if Code <> 0 then SuppressibleMsgBox(FmtMessage(CustomMessage('UslugaBlad'), [IntToStr(Code)]), mbInformation, MB_OK, IDOK);
  end;
end;

var Oczyszczono, Usunieto: Boolean;

// 🧹 PRZED usunięciem plików: program sam zdejmuje z Windows wszystko, co założył, i to sprawdza; błąd = deinstalacja przerwana (program zostaje)
function InitializeUninstall(): Boolean;
var Code: Integer; Raport: String;
begin
  Result := True;
  Oczyszczono := False;
  Usunieto := False;
  Raport := AddBackslash(GetEnv('TEMP')) + 'Velivo-Privacy-odinstalowanie.txt';
  if not Exec(ExpandConstant('{app}\VelivoPrivacy.exe'), '--odinstaluj', '', SW_HIDE, ewWaitUntilTerminated, Code) then
  begin
    Result := SuppressibleMsgBox(CustomMessage('UsunBrak'), mbConfirmation, MB_YESNO or MB_DEFBUTTON2, IDNO) = IDYES;
    exit;
  end;
  if Code <> 0 then
  begin
    SuppressibleMsgBox(FmtMessage(CustomMessage('UsunBlad'), [IntToStr(Code), Raport]), mbCriticalError, MB_OK, IDOK);
    Result := False;
  end
  else Oczyszczono := True;
end;

// odinstalowanie anulowane po sprzątaniu („Nie” w pytaniu Windows) - usługa ochrony wraca, program działa dalej
procedure DeinitializeUninstall();
var Code: Integer;
begin
  if Oczyszczono and not Usunieto and FileExists(ExpandConstant('{app}\VelivoPrivacy.exe')) then
  begin
    Exec(ExpandConstant('{app}\VelivoPrivacy.exe'), '--zainstaluj', '', SW_HIDE, ewWaitUntilTerminated, Code);
    SuppressibleMsgBox(CustomMessage('UsunAnul'), mbInformation, MB_OK, IDOK);
  end;
end;

procedure CurUninstallStepChanged(CurUninstallStep: TUninstallStep);
var Dane, Raport: String; Tresc: AnsiString;
begin
  if CurUninstallStep = usUninstall then Usunieto := True;
  if CurUninstallStep <> usPostUninstall then exit;
  RegDeleteValue(HKCU, 'Software\Velivo\Wspolne', 'privacy');
  Raport := AddBackslash(GetEnv('TEMP')) + 'Velivo-Privacy-odinstalowanie.txt';
  if LoadStringFromFile(Raport, Tresc) and (Pos('BRAK INTERNETU', Tresc) > 0) then
    SuppressibleMsgBox(FmtMessage(CustomMessage('UsunSiec'), [Raport]), mbInformation, MB_OK, IDOK);
  Dane := ExpandConstant('{localappdata}\Velivo Privacy');
  if DirExists(Dane) and not UninstallSilent then
    if MsgBox(FmtMessage(CustomMessage('UsunDane'), [Dane]), mbConfirmation, MB_YESNO) = IDYES then DelTree(Dane, True, True, True);
end;
