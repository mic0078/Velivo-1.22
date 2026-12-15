; 📦 Velivo – pakiet: jeden instalator, wybór programów (Pełny / Typowy / Własny) - dokumentacja/makieta-instalator-pakiet.html.
; W środku gotowe instalatory programów z build\instalator (budowane wcześniej przez zbuduj.ps1 i zbuduj-*.ps1); każdy instaluje się
; po cichu jak osobno (własna ikona, własne odinstalowanie, wspólne dane). Już zainstalowane programy zaznaczone same (aktualizacja).
#ifndef AppVer
  #define AppVer "1.24"
#endif
; Monitor, Kursory, Centrum, Procesor, Firewall, Kopia, Schowek, Echo Sync - .NET Framework z Windows (bez .NET 10), wersja 1.24 (właściciel 2026-11-25)
#define Fw "1.24"
#define Src "..\build\instalator\"

[Setup]
AppId={{2F6A9C31-7E4B-4D52-9B10-VELIVOPAKIET}
AppName=Velivo – pakiet
AppVersion={#AppVer}
AppVerName=Velivo {#AppVer} – pakiet By MichAel
AppPublisher=Velivo Labs - MichAel
AppCopyright=© 2026 Velivo Labs - MichAel. Wszelkie prawa zastrzeżone.
DefaultDirName={localappdata}\Programs\Velivo Pakiet
DisableDirPage=yes
DisableProgramGroupPage=yes
PrivilegesRequired=lowest
OutputBaseFilename=Velivo-Pakiet-Setup-{#AppVer}
SetupIconFile=..\src\app.ico
Compression=lzma2/fast
SolidCompression=no
WizardStyle=modern
Uninstallable=no
CreateUninstallRegKey=no

[Languages]
Name: "pl"; MessagesFile: "compiler:Languages\Polish.isl"
Name: "en"; MessagesFile: "compiler:Default.isl"

[CustomMessages]
pl.SrvAuto=Uruchamiaj Serwer filmów razem z Windows (w tle – Twoje komputery i telefon widzą bibliotekę)
en.SrvAuto=Start the Movie server with Windows (in the background – your computers and phone see the library)
pl.NieZamkniete=Nie udało się zamknąć wszystkich programów Velivo (prawdopodobnie któryś działa jako administrator). Uruchom komputer ponownie i zainstaluj jeszcze raz.
en.NieZamkniete=Could not close all Velivo programs (one is probably running as administrator). Restart the computer and install again.
pl.TFull=Pełny – Velivo w jednym programie, wszystkie moduły i Serwer filmów
en.TFull=Full – Velivo in one program, all modules and the Movie server
pl.TTyp=Typowy – Velivo w jednym programie i moduły do codziennej pracy
pl.TSep=Osobne programy – Odtwarzacz, Przeglądarka, Klawiatura i Komunikator osobno (zamiast pełnego Velivo) i moduły do codziennej pracy
en.TTyp=Typical – Velivo in one program and everyday modules
en.TSep=Separate programs – Player, Browser, Keyboard and Messenger separately (instead of full Velivo) and everyday modules
pl.TOwn=Własny – wybierz sam
en.TOwn=Custom – choose yourself
pl.CVelivo=Velivo – pełne (przeglądarka, filmy, TV, klawiatura i komunikator w jednym programie – albo osobne programy niżej)
en.CVelivo=Velivo – full (browser, films, TV, keyboard and messenger in one program – or the separate programs below)
pl.CPlayer=Odtwarzacz filmów
en.CPlayer=Video player
pl.CIptv=Telewizja IPTV
en.CIptv=IPTV television
pl.CAb=Velivo Audio Balance (wyrównywanie głośności)
en.CAb=Velivo Audio Balance (volume levelling)
pl.CMon=Velivo Monitor (sieć, procesor na pasku)
en.CMon=Velivo Monitor (network, CPU on the taskbar)
pl.CKur=Velivo Kursory
en.CKur=Velivo Cursors
pl.CProc=Velivo Procesor (cicho, wydajnie – sam dobiera moc procesora)
en.CProc=Velivo Processor (quiet, efficient – adjusts CPU power itself)
pl.CFire=Velivo Firewall (które programy mają internet – blokada jednym kliknięciem)
en.CFire=Velivo Firewall (which programs have internet – block with one click)
pl.CPriv=Velivo Privacy (VPN, ochrona prywatności – instalacja z prawami administratora)
en.CPriv=Velivo Privacy (VPN, privacy protection – installed with administrator rights)
pl.CCen=Velivo Centrum (wszystkie programy w jednym miejscu i „Odinstaluj Velivo” – zawsze)
en.CCen=Velivo Centre (all programs in one place and “Uninstall Velivo” – always)
pl.CKop=Velivo Kopia (kopia i przywracanie wszystkich programów, kopia sama)
en.CKop=Velivo Backup (backup and restore of all programs, automatic backups)
pl.CSch=Velivo Schowek (wspólne foldery, schowek i pliki z telefonem – w domu i przez internet)
en.CSch=Velivo Clipboard (shared folders, clipboard and files with the phone – at home and over the internet)
pl.CEcho=Velivo Echo Sync (synchronizacja i kopie lustrzane folderów – dyski lokalne i sieciowe)
en.CEcho=Velivo Echo Sync (folder synchronization and mirror copies – local and network drives)
pl.CSep=Programy Velivo osobno (każdy działa sam; zamiast pełnego Velivo)
en.CSep=Velivo programs separately (each works on its own; instead of full Velivo)
pl.COdt=Velivo Odtwarzacz (sam odtwarzacz)
en.COdt=Velivo Player (player only)
pl.CPrz=Velivo Przeglądarka (sama przeglądarka)
en.CPrz=Velivo Browser (browser only)
pl.CKla=Velivo Klawiatura (sama klawiatura)
en.CKla=Velivo Keyboard (keyboard only)
pl.CKom=Velivo Komunikator (sam komunikator)
en.CKom=Velivo Messenger (messenger only)
pl.CSrv=Velivo Serwer filmów (biblioteka dla moich komputerów)
en.CSrv=Velivo Movie Server (library for my computers)
pl.ObceKonto=Uruchomiono jako administrator – programy Velivo zainstalują się dla konta: %1 (nie dla konta, na którym pracujesz, jeśli wpisano hasło innego konta).%n%nKażde konto ma własne Velivo. Uruchom instalator zwykłym dwuklikiem, bez „Uruchom jako administrator”.%n%nInstalować mimo to dla konta %1?
pl.Inst=Instaluję: %1…
pl.Dubel=Pełne Velivo ma już w sobie przeglądarkę, odtwarzacz, klawiaturę i komunikator. Zaznaczone są też osobno:%1%n%nWybierz jedno: pełne Velivo ALBO osobne programy (zestaw „Osobne programy”).
en.ObceKonto=Started as administrator – Velivo will be installed for the account: %1 (not for the account you are working on, if another account’s password was entered).%n%nEach account has its own Velivo. Start the installer with a normal double-click, without “Run as administrator”.%n%nInstall anyway for the account %1?
en.Inst=Installing: %1…
en.Dubel=Full Velivo already contains the browser, player, keyboard and messenger. Also selected separately:%1%n%nChoose one: full Velivo OR the separate programs (“Separate programs” type).

[Types]
Name: "pelny"; Description: "{cm:TFull}"
Name: "typowy"; Description: "{cm:TTyp}"
Name: "osobno"; Description: "{cm:TSep}"
Name: "wlasny"; Description: "{cm:TOwn}"; Flags: iscustom

[Components]
Name: "velivo"; Description: "{cm:CVelivo}"; Types: pelny typowy
Name: "velivo\player"; Description: "{cm:CPlayer}"; Types: pelny typowy
Name: "velivo\player\iptv"; Description: "{cm:CIptv}"; Types: pelny; Flags: dontinheritcheck
Name: "ab"; Description: "{cm:CAb}"; Types: pelny typowy osobno
Name: "monitor"; Description: "{cm:CMon}"; Types: pelny typowy osobno
Name: "kursory"; Description: "{cm:CKur}"; Types: pelny
Name: "procesor"; Description: "{cm:CProc}"; Types: pelny typowy osobno
Name: "firewall"; Description: "{cm:CFire}"; Types: pelny
Name: "privacy"; Description: "{cm:CPriv}"; Types: pelny
Name: "centrum"; Description: "{cm:CCen}"; Types: pelny typowy osobno; Flags: fixed
Name: "kopia"; Description: "{cm:CKop}"; Types: pelny typowy osobno
Name: "schowek"; Description: "{cm:CSch}"; Types: pelny typowy osobno
Name: "echosync"; Description: "{cm:CEcho}"; Types: pelny
Name: "osobne"; Description: "{cm:CSep}"; Types: pelny osobno
Name: "osobne\odtwarzacz"; Types: osobno; Description: "{cm:COdt}"; Flags: dontinheritcheck
Name: "osobne\przegladarka"; Types: osobno; Description: "{cm:CPrz}"; Flags: dontinheritcheck
Name: "osobne\klawiatura"; Types: osobno; Description: "{cm:CKla}"; Flags: dontinheritcheck
Name: "osobne\komunikator"; Types: osobno; Description: "{cm:CKom}"; Flags: dontinheritcheck
Name: "osobne\serwer"; Types: pelny; Description: "{cm:CSrv}"; Flags: dontinheritcheck

[Tasks]
; ▶ wszystkie programy startują z Windows same i cicho (w tle, bez okien); pytanie tylko o serwer filmów (właściciel 2026-11-25)
Name: "serwerauto"; Description: "{cm:SrvAuto}"; Components: osobne\serwer

[Files]
Source: "{#Src}Velivo-Setup-{#AppVer}.exe"; DestDir: "{tmp}"; Components: velivo; Flags: deleteafterinstall
Source: "{#Src}Velivo-AudioBalance-for-Windows-Setup-{#AppVer}.exe"; DestDir: "{tmp}"; Components: ab; Flags: deleteafterinstall
Source: "{#Src}Velivo-Monitor-Setup-{#Fw}.exe"; DestDir: "{tmp}"; Components: monitor; Flags: deleteafterinstall
Source: "{#Src}Velivo-Kursory-Setup-{#Fw}.exe"; DestDir: "{tmp}"; Components: kursory; Flags: deleteafterinstall
Source: "{#Src}Velivo-Procesor-Setup-{#Fw}.exe"; DestDir: "{tmp}"; Components: procesor; Flags: deleteafterinstall
Source: "{#Src}Velivo-Firewall-Setup-{#Fw}.exe"; DestDir: "{tmp}"; Components: firewall; Flags: deleteafterinstall
Source: "{#Src}Velivo-Privacy-Setup-{#Fw}.exe"; DestDir: "{tmp}"; Components: privacy; Flags: deleteafterinstall
Source: "{#Src}Velivo-Centrum-Setup-{#Fw}.exe"; DestDir: "{tmp}"; Components: centrum; Flags: deleteafterinstall
Source: "{#Src}Velivo-Kopia-Setup-{#Fw}.exe"; DestDir: "{tmp}"; Components: kopia; Flags: deleteafterinstall
Source: "{#Src}Velivo-Schowek-Setup-{#Fw}.exe"; DestDir: "{tmp}"; Components: schowek; Flags: deleteafterinstall
Source: "{#Src}Velivo-EchoSync-Setup-{#Fw}.exe"; DestDir: "{tmp}"; Components: echosync; Flags: deleteafterinstall
Source: "{#Src}Velivo-Odtwarzacz-Setup-{#AppVer}.exe"; DestDir: "{tmp}"; Components: osobne\odtwarzacz; Flags: deleteafterinstall
Source: "{#Src}Velivo-Przegladarka-Setup-{#AppVer}.exe"; DestDir: "{tmp}"; Components: osobne\przegladarka; Flags: deleteafterinstall
Source: "{#Src}Velivo-Klawiatura-Setup-{#AppVer}.exe"; DestDir: "{tmp}"; Components: osobne\klawiatura; Flags: deleteafterinstall
Source: "{#Src}Velivo-Komunikator-Setup-{#AppVer}.exe"; DestDir: "{tmp}"; Components: osobne\komunikator; Flags: deleteafterinstall
Source: "{#Src}Velivo-Serwer-Setup-{#AppVer}.exe"; DestDir: "{tmp}"; Components: osobne\serwer; Flags: deleteafterinstall

; 🎞 FFmpeg (kodery i dekodery: napisy wbudowane dla lektora, pobieranie filmów, MP3) - obowiązkowo z każdym programem z filmami;
; do folderu narzędzi Velivo (ten sam, do którego program pobierał go sam); istniejący zostaje
Source: "..\build\dodatki\ffmpeg.exe"; DestDir: "{code:NarzDir}"; Components: velivo osobne\odtwarzacz osobne\serwer; Flags: onlyifdoesntexist

[InstallDelete]
; dawny deinstalator-skrypt PowerShell - teraz „Odinstaluj Velivo” w Velivo Centrum (skrót o tej samej nazwie zakłada instalator Centrum)
Type: files; Name: "{app}\odinstaluj-velivo.ps1"
Type: files; Name: "{app}\odinstaluj.ico"

[Dirs]
; 📋 dziennik każdej instalacji z pakietu (co zostało zamknięte, podmienione, uruchomione) - przyczyna bez zgadywania
Name: "{localappdata}\Velivo\Instalacja"

[Run]
; każdy po kolei, po cichu; zadania jak domyślnie w jego własnym instalatorze (zapora, skróty, start z Windows)
Filename: "{tmp}\Velivo-Setup-{#AppVer}.exe"; Parameters: "/VERYSILENT /LANG={language} /SUPPRESSMSGBOXES /NORESTART /LOG=""{localappdata}\Velivo\Instalacja\Velivo.log"" /TASKS=""{code:VelivoTasks}"""; StatusMsg: "{cm:Inst,Velivo}"; Components: velivo
Filename: "{tmp}\Velivo-AudioBalance-for-Windows-Setup-{#AppVer}.exe"; Parameters: "/VERYSILENT /LANG={language} /SUPPRESSMSGBOXES /NORESTART /LOG=""{localappdata}\Velivo\Instalacja\Velivo-AudioBalance-for-Windows.log"" /TASKS=""desktopicon,filtr,autostart"""; StatusMsg: "{cm:Inst,Audio Balance}"; Components: ab
Filename: "{tmp}\Velivo-Monitor-Setup-{#Fw}.exe"; Parameters: "/VERYSILENT /LANG={language} /SUPPRESSMSGBOXES /NORESTART /LOG=""{localappdata}\Velivo\Instalacja\Velivo-Monitor.log"" /TASKS=""autostart"""; StatusMsg: "{cm:Inst,Monitor}"; Components: monitor
Filename: "{tmp}\Velivo-Kursory-Setup-{#Fw}.exe"; Parameters: "/VERYSILENT /LANG={language} /SUPPRESSMSGBOXES /NORESTART /LOG=""{localappdata}\Velivo\Instalacja\Velivo-Kursory.log"" /TASKS=""zastosuj,autostart"""; StatusMsg: "{cm:Inst,Kursory}"; Components: kursory
Filename: "{tmp}\Velivo-Procesor-Setup-{#Fw}.exe"; Parameters: "/VERYSILENT /LANG={language} /SUPPRESSMSGBOXES /NORESTART /LOG=""{localappdata}\Velivo\Instalacja\Velivo-Procesor.log"" /TASKS=""autostart"""; StatusMsg: "{cm:Inst,Procesor}"; Components: procesor
Filename: "{tmp}\Velivo-Firewall-Setup-{#Fw}.exe"; Parameters: "/VERYSILENT /LANG={language} /SUPPRESSMSGBOXES /NORESTART /LOG=""{localappdata}\Velivo\Instalacja\Velivo-Firewall.log"" /TASKS=""autostart,menu"""; StatusMsg: "{cm:Inst,Firewall}"; Components: firewall
; Velivo Privacy wymaga praw administratora - shellexec: Windows zapyta (UAC), pakiet sam działa bez nich
Filename: "{tmp}\Velivo-Privacy-Setup-{#Fw}.exe"; Parameters: "/VERYSILENT /LANG={language} /SUPPRESSMSGBOXES /NORESTART"; StatusMsg: "{cm:Inst,Privacy}"; Components: privacy; Flags: shellexec waituntilterminated
Filename: "{tmp}\Velivo-Centrum-Setup-{#Fw}.exe"; Parameters: "/VERYSILENT /LANG={language} /SUPPRESSMSGBOXES /NORESTART /LOG=""{localappdata}\Velivo\Instalacja\Velivo-Centrum.log"" /TASKS=""autostart"""; StatusMsg: "{cm:Inst,Centrum}"; Components: centrum
Filename: "{tmp}\Velivo-Kopia-Setup-{#Fw}.exe"; Parameters: "/VERYSILENT /LANG={language} /SUPPRESSMSGBOXES /NORESTART /LOG=""{localappdata}\Velivo\Instalacja\Velivo-Kopia.log"" /TASKS=""autostart"""; StatusMsg: "{cm:Inst,Kopia}"; Components: kopia
Filename: "{tmp}\Velivo-Schowek-Setup-{#Fw}.exe"; Parameters: "/VERYSILENT /LANG={language} /SUPPRESSMSGBOXES /NORESTART /LOG=""{localappdata}\Velivo\Instalacja\Velivo-Schowek.log"" /TASKS=""autostart,zapora"""; StatusMsg: "{cm:Inst,Schowek}"; Components: schowek
Filename: "{tmp}\Velivo-EchoSync-Setup-{#Fw}.exe"; Parameters: "/VERYSILENT /LANG={language} /SUPPRESSMSGBOXES /NORESTART /LOG=""{localappdata}\Velivo\Instalacja\Velivo-EchoSync.log"" /TASKS=""autostart"""; StatusMsg: "{cm:Inst,Echo Sync}"; Components: echosync
Filename: "{tmp}\Velivo-Odtwarzacz-Setup-{#AppVer}.exe"; Parameters: "/VERYSILENT /LANG={language} /SUPPRESSMSGBOXES /NORESTART /LOG=""{localappdata}\Velivo\Instalacja\Velivo-Odtwarzacz.log"" /TASKS=""desktopicon,firewall,autostart,videoplayer,videoplayer\iptv"""; StatusMsg: "{cm:Inst,Odtwarzacz}"; Components: osobne\odtwarzacz
Filename: "{tmp}\Velivo-Przegladarka-Setup-{#AppVer}.exe"; Parameters: "/VERYSILENT /LANG={language} /SUPPRESSMSGBOXES /NORESTART /LOG=""{localappdata}\Velivo\Instalacja\Velivo-Przegladarka.log"" /TASKS=""desktopicon,firewall,autostart"""; StatusMsg: "{cm:Inst,Przeglądarka}"; Components: osobne\przegladarka
Filename: "{tmp}\Velivo-Klawiatura-Setup-{#AppVer}.exe"; Parameters: "/VERYSILENT /LANG={language} /SUPPRESSMSGBOXES /NORESTART /LOG=""{localappdata}\Velivo\Instalacja\Velivo-Klawiatura.log"" /TASKS=""desktopicon,autostart"""; StatusMsg: "{cm:Inst,Klawiatura}"; Components: osobne\klawiatura
Filename: "{tmp}\Velivo-Komunikator-Setup-{#AppVer}.exe"; Parameters: "/VERYSILENT /LANG={language} /SUPPRESSMSGBOXES /NORESTART /LOG=""{localappdata}\Velivo\Instalacja\Velivo-Komunikator.log"" /TASKS=""desktopicon,firewall,autostart"""; StatusMsg: "{cm:Inst,Komunikator}"; Components: osobne\komunikator
Filename: "{tmp}\Velivo-Serwer-Setup-{#AppVer}.exe"; Parameters: "/VERYSILENT /LANG={language} /SUPPRESSMSGBOXES /NORESTART /LOG=""{localappdata}\Velivo\Instalacja\Velivo-Serwer.log"" /TASKS=""desktopicon,firewall{code:SrvAuto}"""; StatusMsg: "{cm:Inst,Serwer}"; Components: osobne\serwer

#include "..\src\kopia-przed.iss"

[Code]

// 🛡 instalacja per konto: „Uruchom jako administrator” (albo hasło innego konta) instalowało Velivo na CUDZYM koncie (2026-11-22: Testowe → andro) - pytamy, domyślnie Nie
function KontoOk: Boolean;
begin
  Result := True;
  if IsAdmin and not WizardSilent then
    Result := MsgBox(FmtMessage(CustomMessage('ObceKonto'), [GetUserNameString]), mbConfirmation, MB_YESNO or MB_DEFBUTTON2) = IDYES;
end;

function InitializeSetup: Boolean;
begin
  Result := KontoOk;
end;

// 🧹 przed instalacją WSZYSTKIE programy Velivo zamknięte (właściciel 2026-11-25): zadanie Procesora z uprawnieniami zatrzymane, każdy proces z podrzędnymi
//    (WebView2, odtwarzacz) zakończony, czekanie aż naprawdę znikną (do 15 s) - potem czysta podmiana plików; dane użytkownika zostają
const VelivoProcs = 'Velivo.exe VelivoOdtwarzacz.exe VelivoPrzegladarka.exe VelivoKlawiatura.exe VelivoSerwer.exe VelivoKomunikator.exe VelivoAudioBalance.exe VelivoMonitor.exe VelivoKursory.exe VelivoProcesor.exe VelivoFirewall.exe VelivoCentrum.exe VelivoKopia.exe VelivoSchowek.exe VelivoEchoSync.exe';
// tylko programy z listy (instalator pakietu też ma „Velivo” w nazwie - nie może czekać sam na siebie)
function VelivoDziala: Boolean;
var L, S, R: Variant; Lista, N, Q: String;
begin
  Result := False;
  Lista := VelivoProcs + ' '; Q := '';
  while Pos(' ', Lista) > 0 do
  begin
    N := Copy(Lista, 1, Pos(' ', Lista) - 1); Delete(Lista, 1, Pos(' ', Lista));
    if N <> '' then begin if Q <> '' then Q := Q + ' OR '; Q := Q + 'Name = ''' + N + ''''; end;
  end;
  try
    L := CreateOleObject('WbemScripting.SWbemLocator'); S := L.ConnectServer('.', 'root\CIMV2');
    R := S.ExecQuery('SELECT ProcessId FROM Win32_Process WHERE ' + Q);
    Result := R.Count > 0;
  except
  end;
end;
function PrepareToInstall(var NeedsRestart: Boolean): String;
var Code, I: Integer; Lista, N: String;
begin
  Result := KopiaAlboStop; if Result <> '' then exit;   // 🛡 kopia danych przed aktualizacją - zanim cokolwiek zostanie zamknięte
  Exec(ExpandConstant('{sys}\schtasks.exe'), '/end /tn "Velivo Procesor"', '', SW_HIDE, ewWaitUntilTerminated, Code);
  Exec(ExpandConstant('{sys}\schtasks.exe'), '/end /tn "Velivo Firewall"', '', SW_HIDE, ewWaitUntilTerminated, Code);
  for I := 1 to 30 do
  begin
    Lista := VelivoProcs + ' ';
    while Pos(' ', Lista) > 0 do
    begin
      N := Copy(Lista, 1, Pos(' ', Lista) - 1); Delete(Lista, 1, Pos(' ', Lista));
      if N <> '' then Exec(ExpandConstant('{sys}\taskkill.exe'), '/F /T /IM ' + N, '', SW_HIDE, ewWaitUntilTerminated, Code);
    end;
    Sleep(500);
    if not VelivoDziala then break;
  end;
  if VelivoDziala then Result := CustomMessage('NieZamkniete');
end;
// serwer filmów z Windows - tylko gdy zaznaczone na stronie zadań pakietu
function SrvAuto(P: String): String;
begin
  if WizardIsTaskSelected('serwerauto') then Result := ',autostart' else Result := ',!autostart';
end;
function VelivoTasks(P: String): String;
begin
  Result := 'desktopicon,komunikatoricon,firewall,autostart,videoplayer';   // odtwarzacz filmów (kodeki VLC) zawsze
  if WizardIsComponentSelected('velivo\player\iptv') then Result := Result + ',videoplayer\iptv' else Result := Result + ',!videoplayer\iptv';
end;

// folder narzędzi Velivo (ffmpeg, yt-dlp): folder danych ze spisu Velivo (HKCU\Software\Velivo „Dane”), zapasowo domyślny
function NarzDir(P: String): String;
var D: String;
begin
  if not (RegQueryStringValue(HKCU, 'Software\Velivo', 'Dane', D) and DirExists(D)) then D := ExpandConstant('{localappdata}\Velivo\Dane');
  Result := AddBackslash(D) + 'narzedzia';
end;

function Installed(Id: String): Boolean;
begin
  Result := RegKeyExists(HKCU, 'Software\Microsoft\Windows\CurrentVersion\Uninstall\' + Id + '_is1');
end;

// już zainstalowane programy - zaznaczone same (pakiet służy też do aktualizacji); pierwsza instalacja - Typowy
var Done: Boolean;
procedure CurPageChanged(CurPageID: Integer);
var S: String;
begin
  if (CurPageID <> wpSelectComponents) or Done then exit;
  Done := True;
  S := '';
  if Installed('{6E4C2B7A-3F1D-4C8E-9A51-PRZEGLADARKA01}') then S := S + ',velivo';
  if FileExists(ExpandConstant('{localappdata}\Programs\Velivo\vlc\libvlc.dll')) then S := S + ',velivo\player';
  if Installed('{4C2E8A1F-7B3D-4E9A-A6C5-VELIVOAUDBAL1}') then S := S + ',ab';
  if Installed('{7A3C1E52-9D4B-4F86-B1E2-VELIVOMONIT1}') then S := S + ',monitor';
  if Installed('{5B8E2F14-3C7A-4D91-A6E0-VELIVOKURSOR}') then S := S + ',kursory';
  if Installed('{6D2B9F41-8C3A-4E75-A0D1-VELIVOPROCES}') then S := S + ',procesor';
  if Installed('{2C9E4A71-5D3B-4F82-B6C4-VELIVOFIREWL}') then S := S + ',firewall';
  if RegKeyExists(HKLM, 'Software\Microsoft\Windows\CurrentVersion\Uninstall\{75E3EA8A-1C64-4943-A647-2B186B8744AB}_is1') then S := S + ',privacy';   // Velivo Privacy instaluje się dla całego komputera (HKLM)
  if Installed('{8B4D2F63-AE5C-4A97-C2F3-VELIVOCENTR1}') then S := S + ',centrum';
  if Installed('{3E7A9C15-B2D4-4F68-9E01-VELIVOKOPIA1}') then S := S + ',kopia';
  if Installed('{4F1A7C93-2B6E-4D58-9A13-VELIVOSCHOWK}') then S := S + ',schowek';
  if Installed('{8D4F2B61-3C7A-4E95-A1D8-VELIVOECHOSY}') or Installed('{B7E2C1A4-5D3F-4E8B-9C21-ECHOSYNC0001}') then S := S + ',echosync';   // także dawny samodzielny Echo Sync 2.4
  if Installed('{6E4C2B7A-3F1D-4C8E-9A51-ODTWARZACZ01}') then S := S + ',osobne\odtwarzacz';
  if Installed('{6E4C2B7A-3F1D-4C8E-9A51-PRZEGLADARKA02}') then S := S + ',osobne\przegladarka';
  if Installed('{6E4C2B7A-3F1D-4C8E-9A51-KLAWIATURA1}') then S := S + ',osobne\klawiatura';
  if Installed('{9B1F7C2E-5A44-4E0B-8D6E-VELIVOKOMUN01}') then S := S + ',osobne\komunikator';
  if Installed('{6E4C2B7A-3F1D-4C8E-9A51-SERWERFILMY}') then S := S + ',osobne\serwer';
  if not Installed('{6E4C2B7A-3F1D-4C8E-9A51-PRZEGLADARKA01}') and ((Pos('osobne\odtwarzacz', S) > 0) or (Pos('osobne\przegladarka', S) > 0) or (Pos('osobne\klawiatura', S) > 0) or (Pos('osobne\komunikator', S) > 0)) then S := S + ',!velivo,!velivo\player,!velivo\player\iptv';   // są osobne programy, nie ma pełnego - nie dokładaj pełnego obok
  if S <> '' then WizardSelectComponents(Copy(S, 2, Length(S)));
end;

// 🚫 pełne Velivo ALBO osobne programy - te same funkcje dwa razy = dwie przeglądarki, dwa komunikatory i programy wchodzące sobie w drogę; wyjątek: oba już zainstalowane (sama aktualizacja)
function Dubel(Comp, Id, Opis: String): String;
begin
  Result := '';
  if WizardIsComponentSelected(Comp) and not (Installed(Id) and Installed('{6E4C2B7A-3F1D-4C8E-9A51-PRZEGLADARKA01}')) then Result := #13#10 + '• ' + CustomMessage(Opis);
end;
function NextButtonClick(CurPageID: Integer): Boolean;
var N: String;
begin
  Result := True;
  if (CurPageID <> wpSelectComponents) or not WizardIsComponentSelected('velivo') then exit;
  N := Dubel('osobne\odtwarzacz', '{6E4C2B7A-3F1D-4C8E-9A51-ODTWARZACZ01}', 'COdt') + Dubel('osobne\przegladarka', '{6E4C2B7A-3F1D-4C8E-9A51-PRZEGLADARKA02}', 'CPrz')
     + Dubel('osobne\klawiatura', '{6E4C2B7A-3F1D-4C8E-9A51-KLAWIATURA1}', 'CKla') + Dubel('osobne\komunikator', '{9B1F7C2E-5A44-4E0B-8D6E-VELIVOKOMUN01}', 'CKom');
  if N <> '' then begin SuppressibleMsgBox(FmtMessage(CustomMessage('Dubel'), [N]), mbError, MB_OK, IDOK); Result := False; end;
end;
