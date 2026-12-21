; Instalator „Velivo Komunikator” (Windows) - samodzielny program: rozmowy, pliki, rozmowy wideo i serwer (pośrednik), bez przeglądarki Velivo.
; Kompilacja: ISCC.exe installer-komunikator.iss (po dotnet publish do ..\build\komunikator)
#define AppName "Velivo Komunikator"
#ifndef AppVer
  #define AppVer "1.24"
#endif
#ifndef SrcDir
  #define SrcDir "..\build\komunikator"
#endif

[Setup]
AppId={{9B1F7C2E-5A44-4E0B-8D6E-VELIVOKOMUN01}
AppName={#AppName}
AppVersion={#AppVer}
AppVerName={#AppName} {#AppVer} By MichAel
AppPublisher=Velivo Labs - MichAel
AppCopyright=© 2026 Velivo Labs - MichAel. Wszelkie prawa zastrzeżone.
DefaultDirName={localappdata}\Programs\Velivo Komunikator
UsePreviousAppDir=no
DisableDirPage=yes
DisableProgramGroupPage=yes
DisableReadyPage=yes
PrivilegesRequired=lowest
OutputBaseFilename=Velivo-Komunikator-Setup-{#AppVer}
Compression=lzma2/ultra
SolidCompression=yes
WizardStyle=modern
SetupIconFile=..\src\komunikator.ico
UninstallDisplayIcon={app}\VelivoKomunikator.exe
ShowLanguageDialog=yes
ArchitecturesAllowed=x64compatible
ArchitecturesInstallIn64BitMode=x64compatible
CloseApplications=yes

[Languages]
Name: "pl"; MessagesFile: "compiler:Languages\Polish.isl"
Name: "en"; MessagesFile: "compiler:Default.isl"

[CustomMessages]
pl.Skrot=Velivo Komunikator
en.Skrot=Velivo Messenger
pl.DesktopIcon=Skrót na pulpicie
pl.Auto=Uruchamiaj razem z Windows (w tle, ikona przy zegarze)
en.Auto=Start with Windows (in the background, tray icon)
en.DesktopIcon=Desktop shortcut
pl.Network=Sieć:
en.Network=Network:
pl.Firewall=Otwórz porty Velivo w zaporze Windows (polecane) – bez tego rozmowy i pliki nie działają przez internet ani między komputerami. Windows zapyta raz – kliknij „Tak”.
en.Firewall=Open Velivo ports in Windows Firewall (recommended) – without it chats and files do not work over the internet or between computers. Windows will ask once – click "Yes".
pl.RunApp=Uruchom Velivo Komunikator
en.RunApp=Launch Velivo Komunikator
pl.GetWebView=Pobieranie Microsoft Edge WebView2 (rozmowy wideo)…
en.GetWebView=Downloading Microsoft Edge WebView2 (video calls)…
pl.StillRunning=Velivo Komunikator nadal działa i instalator nie może go zamknąć. Zamknij go: ikona przy zegarze → Zamknij komunikator, a potem uruchom instalator ponownie.
en.StillRunning=Velivo Komunikator is still running and the installer cannot close it. Close it: tray icon → Close messenger, then run the installer again.

[Tasks]
Name: "desktopicon"; Description: "{cm:DesktopIcon}"
Name: "firewall"; Description: "{cm:Firewall}"; GroupDescription: "{cm:Network}"
Name: "autostart"; Description: "{cm:Auto}"

#ifdef WspolnyNet
[InstallDelete]
Type: files; Name: "{autoprograms}\Velivo Komunikator.lnk"; Languages: en
Type: files; Name: "{autodesktop}\Velivo Komunikator.lnk"; Languages: en
Type: files; Name: "{autoprograms}\Velivo Messenger.lnk"; Languages: pl
Type: files; Name: "{autodesktop}\Velivo Messenger.lnk"; Languages: pl
; wspolny .NET (1.23): wszystkie biblioteki poprzedniej wersji z wbudowanym .NET - stare kopie obok programu blokowaly start
Type: files; Name: "{app}\*.dll"
Type: files; Name: "{app}\*.json"
Type: files; Name: "{app}\*.pdb"
Type: files; Name: "{app}\createdump.exe"
#endif

[Files]
Source: "{#SrcDir}\*"; DestDir: "{app}"; Flags: ignoreversion recursesubdirs createallsubdirs

[Icons]
; własna ikona i osobny identyfikator - po przypięciu własny przycisk na pasku zadań
Name: "{autoprograms}\{cm:Skrot}"; Filename: "{app}\VelivoKomunikator.exe"; IconFilename: "{app}\komunikator.ico"; AppUserModelID: "Velivo.KomunikatorApp"
Name: "{autodesktop}\{cm:Skrot}"; Filename: "{app}\VelivoKomunikator.exe"; IconFilename: "{app}\komunikator.ico"; AppUserModelID: "Velivo.KomunikatorApp"; Tasks: desktopicon

[Registry]
Root: HKCU; Subkey: "Software\Velivo\Wspolne"; ValueType: string; ValueName: "jezyk"; ValueData: "{language}"
; 🧩 spis programów Velivo - każdy program wie o innych (przed instalacją i po deinstalacji); deinstalator wykreśla tylko siebie
Root: HKCU; Subkey: "Software\Velivo\Programy\VelivoKomunikator"; ValueType: string; ValueName: "Exe"; ValueData: "{app}\VelivoKomunikator.exe"; Flags: uninsdeletekey
Root: HKCU; Subkey: "Software\Velivo\Programy\VelivoKomunikator"; ValueType: string; ValueName: "Nazwa"; ValueData: "{#AppName}"
Root: HKCU; Subkey: "Software\Velivo\Programy\VelivoKomunikator"; ValueType: string; ValueName: "Wersja"; ValueData: "{#AppVer}"
Root: HKCU; Subkey: "Software\Velivo"; ValueType: string; ValueName: "Dane"; ValueData: "{localappdata}\Velivo\Dane"
; ▶ start z Windows: program włącza go sam przy pierwszym uruchomieniu (domyślnie), wyłącznik w menu programu - aktualizacja nie włącza go z powrotem; przy odinstalowaniu wpis znika
Root: HKCU; Subkey: "Software\Microsoft\Windows\CurrentVersion\Run"; ValueType: none; ValueName: "Velivo Komunikator"; Flags: uninsdeletevalue
Root: HKCU; Subkey: "Software\Microsoft\Windows\CurrentVersion\Run"; ValueType: string; ValueName: "Velivo Komunikator"; ValueData: """{app}\VelivoKomunikator.exe"" --autostart"; Tasks: autostart; Flags: uninsdeletevalue

[Run]
Filename: "{app}\VelivoKomunikator.exe"; Description: "{cm:RunApp}"; Flags: nowait postinstall skipifsilent
; ciche instalowanie z pakietu: rusza od razu w tle (ikona przy zegarze, bez okna)
Filename: "{app}\VelivoKomunikator.exe"; Parameters: "--autostart"; Flags: nowait runasoriginaluser; Tasks: autostart; Check: WizardSilent

[UninstallRun]
Filename: "{sys}\taskkill.exe"; Parameters: "/F /IM VelivoKomunikator.exe"; Flags: runhidden; RunOnceId: "ZamknijKomunikator"

[UninstallDelete]
Type: files; Name: "{app}\unins*.old-*"

#ifdef WspolnyNet
#include "..\src\dotnet10.iss"
#endif

[Code]
function HasWebView2: Boolean;
var v: String;
begin
  Result :=
    RegQueryStringValue(HKLM, 'SOFTWARE\WOW6432Node\Microsoft\EdgeUpdate\Clients\{F3017226-FE2A-4295-8BDF-00C3A9A7E4C5}', 'pv', v) or
    RegQueryStringValue(HKCU, 'Software\Microsoft\EdgeUpdate\Clients\{F3017226-FE2A-4295-8BDF-00C3A9A7E4C5}', 'pv', v);
  Result := Result and (v <> '') and (v <> '0.0.0.0');
end;

function Running(Exe: String): Boolean;
var Code: Integer;
begin
  Exec(ExpandConstant('{cmd}'), '/C tasklist /FI "IMAGENAME eq ' + Exe + '" | find /I "' + Exe + '"', '', SW_HIDE, ewWaitUntilTerminated, Code);
  Result := Code = 0;
end;

// plik deinstalatora trzymany przez antywirusa (Bitdefender) - odkładany na bok jak w instalatorze Velivo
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
var Code, I: Integer;
begin
  Result := '';
#ifdef WspolnyNet
  Result := InstallDotnet10;   // wspolny .NET 10 (1.23)
  if Result <> '' then exit;
#endif
  if not HasWebView2 then
  begin
    WizardForm.StatusLabel.Caption := CustomMessage('GetWebView');
    try
      DownloadTemporaryFile('https://go.microsoft.com/fwlink/p/?LinkId=2124703', 'webview2-setup.exe', '', nil);
      ShellExec('', ExpandConstant('{tmp}\webview2-setup.exe'), '/silent /install', '', SW_SHOW, ewWaitUntilTerminated, Code);
    except
    end;
  end;
  // stara wersja Komunikatora - zamknięta, póki pliki się nie zwolnią (do 10 s)
  for I := 1 to 20 do
  begin
    Exec(ExpandConstant('{sys}\taskkill.exe'), '/F /T /IM VelivoKomunikator.exe', '', SW_HIDE, ewWaitUntilTerminated, Code);
    Sleep(500);
    if not Running('VelivoKomunikator.exe') then break;
  end;
  if Running('VelivoKomunikator.exe') then begin Result := CustomMessage('StillRunning'); exit; end;
  MoveAsideUninstallFiles;
end;

// 🛡 zapora Windows: ten program przyjmuje połączenia w każdej sieci (kabel, Wi-Fi) - jedno „Tak” przy instalacji, gdy właściciel jest przy komputerze;
// kasowana tylko własna reguła (wcześniej wszystkie reguły programu – gdy dodanie nowej się nie udało, Velivo zostawało bez żadnej i nic nie przechodziło)
procedure OpenFirewall(Exe: String);
var Code: Integer;
begin
  ShellExec('runas', ExpandConstant('{cmd}'), '/c "netsh advfirewall firewall delete rule name="' + ExtractFileName(Exe) + ' - Velivo" & netsh advfirewall firewall add rule name="' + ExtractFileName(Exe) + ' - Velivo" dir=in action=allow program="' + Exe + '" enable=yes profile=any' + ' & netsh advfirewall firewall delete rule name="Velivo - porty TCP" & netsh advfirewall firewall add rule name="Velivo - porty TCP" dir=in action=allow protocol=TCP localport=41914,41916-41929,41940,443 enable=yes profile=any' + ' & netsh advfirewall firewall delete rule name="Velivo - porty UDP" & netsh advfirewall firewall add rule name="Velivo - porty UDP" dir=in action=allow protocol=UDP localport=41914,41916-41919 enable=yes profile=any"', '', SW_HIDE, ewWaitUntilTerminated, Code);   // porty Velivo i komunikatora zawsze otwarte (każda sieć), także niezależnie od ścieżki programu
end;

procedure CurStepChanged(CurStep: TSetupStep);
begin
  if CurStep = ssPostInstall then
  begin
    SaveStringToFile(ExpandConstant('{app}\language.txt'), ActiveLanguage, False);   // język wybrany w instalatorze
    if WizardIsTaskSelected('firewall') then OpenFirewall(ExpandConstant('{app}\VelivoKomunikator.exe'));
  end;
end;

#define OdFoldery "Dane\Komunikator-WebView"
#define OdKlucze "Software\Velivo\Komunikator"
#include "..\src\odinstaluj.iss"
