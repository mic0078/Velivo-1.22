; Instalator „Velivo Firewall” - dostęp programów do internetu (blokada w Zaporze Windows jednym kliknięciem, menu po prawym przycisku z Shift). Samodzielny, bez Velivo.
; Kompilacja: ISCC.exe installer-firewall.iss (po dotnet build do ..\build\firewall)
#define AppName "Velivo Firewall"
#ifndef AppVer
  #define AppVer "1.24"
#endif
#ifndef SrcDir
  #define SrcDir "..\build\firewall"
#endif

[Setup]
UsePreviousTasks=no
AppId={{2C9E4A71-5D3B-4F82-B6C4-VELIVOFIREWL}
AppName={#AppName}
AppVersion={#AppVer}
AppVerName={#AppName} {#AppVer} By MichAel
AppPublisher=Velivo Labs - MichAel
AppCopyright=© 2026 Velivo Labs - MichAel. Wszelkie prawa zastrzeżone.
DefaultDirName={localappdata}\Programs\Velivo Firewall
DisableDirPage=yes
DisableProgramGroupPage=yes
DisableReadyPage=yes
PrivilegesRequired=lowest
OutputBaseFilename=Velivo-Firewall-Setup-{#AppVer}
Compression=lzma2/ultra
SolidCompression=yes
WizardStyle=modern
SetupIconFile=firewall.ico
UninstallDisplayIcon={app}\VelivoFirewall.exe
ArchitecturesAllowed=x64compatible
ArchitecturesInstallIn64BitMode=x64compatible
CloseApplications=yes

[Languages]
Name: "pl"; MessagesFile: "compiler:Languages\Polish.isl"
Name: "en"; MessagesFile: "compiler:Default.isl"

[CustomMessages]
pl.Auto=Uruchamiaj z Windows (polecenia z menu po prawym przycisku działają od razu)
en.Auto=Start with Windows (right-click menu commands work at once)
pl.Menu=Menu po prawym przycisku (z Shift) na programie, skrócie i folderze: zablokuj / odblokuj internet
en.Menu=Right-click menu (with Shift) on programs, shortcuts and folders: block / unblock internet
pl.Blokuj=Velivo Firewall: zablokuj internet
en.Blokuj=Velivo Firewall: block internet
pl.Odblokuj=Velivo Firewall: odblokuj internet
en.Odblokuj=Velivo Firewall: unblock internet
pl.RunApp=Uruchom Velivo Firewall
en.RunApp=Launch Velivo Firewall

[Tasks]
Name: "autostart"; Description: "{cm:Auto}"
Name: "menu"; Description: "{cm:Menu}"

[Files]
Source: "{#SrcDir}\*"; DestDir: "{app}"; Flags: ignoreversion recursesubdirs createallsubdirs

[Icons]
Name: "{autoprograms}\{#AppName}"; Filename: "{app}\VelivoFirewall.exe"
Name: "{autodesktop}\{#AppName}"; Filename: "{app}\VelivoFirewall.exe"

[Registry]
Root: HKCU; Subkey: "Software\Velivo\Wspolne"; ValueType: string; ValueName: "jezyk"; ValueData: "{language}"
; spis programów Velivo - Velivo Centrum znajduje program po tym wpisie
Root: HKCU; Subkey: "Software\Velivo\Programy\VelivoFirewall"; ValueType: string; ValueName: "Exe"; ValueData: "{app}\VelivoFirewall.exe"; Flags: uninsdeletekey
Root: HKCU; Subkey: "Software\Velivo\Programy\VelivoFirewall"; ValueType: string; ValueName: "Nazwa"; ValueData: "{#AppName}"
Root: HKCU; Subkey: "Software\Velivo\Programy\VelivoFirewall"; ValueType: string; ValueName: "Wersja"; ValueData: "{#AppVer}"
Root: HKCU; Subkey: "Software\Microsoft\Windows\CurrentVersion\Run"; ValueType: string; ValueName: "VelivoFirewall"; ValueData: """{app}\VelivoFirewall.exe"" --zasobnik"; Tasks: autostart; Flags: uninsdeletevalue
Root: HKCU; Subkey: "Software\Microsoft\Windows\CurrentVersion\Run"; ValueType: none; ValueName: "VelivoFirewall"; Flags: uninsdeletevalue
; wybór start z Windows zrobiony w instalatorze - program nie ustawia go sam od nowa
Root: HKCU; Subkey: "Software\Velivo\Firewall"; ValueType: string; ValueName: "autostart-ustawiony"; ValueData: "1"; Flags: uninsdeletekey
; 🖱 menu po prawym przycisku (Extended = widoczne z Shift): plik .exe, skrót .lnk, folder - konto użytkownika (bez System32 i bez uprawnień)
Root: HKCU; Subkey: "Software\Classes\exefile\shell\VelivoFirewallBlokuj"; ValueType: string; ValueName: "MUIVerb"; ValueData: "{cm:Blokuj}"; Tasks: menu; Flags: uninsdeletekey
Root: HKCU; Subkey: "Software\Classes\exefile\shell\VelivoFirewallBlokuj"; ValueType: string; ValueName: "Icon"; ValueData: "{app}\VelivoFirewall.exe"; Tasks: menu
Root: HKCU; Subkey: "Software\Classes\exefile\shell\VelivoFirewallBlokuj"; ValueType: string; ValueName: "Extended"; ValueData: ""; Tasks: menu
Root: HKCU; Subkey: "Software\Classes\exefile\shell\VelivoFirewallBlokuj\command"; ValueType: string; ValueName: ""; ValueData: """{app}\VelivoFirewall.exe"" --blokuj ""%1"""; Tasks: menu
Root: HKCU; Subkey: "Software\Classes\exefile\shell\VelivoFirewallOdblokuj"; ValueType: string; ValueName: "MUIVerb"; ValueData: "{cm:Odblokuj}"; Tasks: menu; Flags: uninsdeletekey
Root: HKCU; Subkey: "Software\Classes\exefile\shell\VelivoFirewallOdblokuj"; ValueType: string; ValueName: "Icon"; ValueData: "{app}\VelivoFirewall.exe"; Tasks: menu
Root: HKCU; Subkey: "Software\Classes\exefile\shell\VelivoFirewallOdblokuj"; ValueType: string; ValueName: "Extended"; ValueData: ""; Tasks: menu
Root: HKCU; Subkey: "Software\Classes\exefile\shell\VelivoFirewallOdblokuj\command"; ValueType: string; ValueName: ""; ValueData: """{app}\VelivoFirewall.exe"" --odblokuj ""%1"""; Tasks: menu
Root: HKCU; Subkey: "Software\Classes\lnkfile\shell\VelivoFirewallBlokuj"; ValueType: string; ValueName: "MUIVerb"; ValueData: "{cm:Blokuj}"; Tasks: menu; Flags: uninsdeletekey
Root: HKCU; Subkey: "Software\Classes\lnkfile\shell\VelivoFirewallBlokuj"; ValueType: string; ValueName: "Icon"; ValueData: "{app}\VelivoFirewall.exe"; Tasks: menu
Root: HKCU; Subkey: "Software\Classes\lnkfile\shell\VelivoFirewallBlokuj"; ValueType: string; ValueName: "Extended"; ValueData: ""; Tasks: menu
Root: HKCU; Subkey: "Software\Classes\lnkfile\shell\VelivoFirewallBlokuj\command"; ValueType: string; ValueName: ""; ValueData: """{app}\VelivoFirewall.exe"" --blokuj ""%1"""; Tasks: menu
Root: HKCU; Subkey: "Software\Classes\lnkfile\shell\VelivoFirewallOdblokuj"; ValueType: string; ValueName: "MUIVerb"; ValueData: "{cm:Odblokuj}"; Tasks: menu; Flags: uninsdeletekey
Root: HKCU; Subkey: "Software\Classes\lnkfile\shell\VelivoFirewallOdblokuj"; ValueType: string; ValueName: "Icon"; ValueData: "{app}\VelivoFirewall.exe"; Tasks: menu
Root: HKCU; Subkey: "Software\Classes\lnkfile\shell\VelivoFirewallOdblokuj"; ValueType: string; ValueName: "Extended"; ValueData: ""; Tasks: menu
Root: HKCU; Subkey: "Software\Classes\lnkfile\shell\VelivoFirewallOdblokuj\command"; ValueType: string; ValueName: ""; ValueData: """{app}\VelivoFirewall.exe"" --odblokuj ""%1"""; Tasks: menu
Root: HKCU; Subkey: "Software\Classes\Directory\shell\VelivoFirewallBlokuj"; ValueType: string; ValueName: "MUIVerb"; ValueData: "{cm:Blokuj}"; Tasks: menu; Flags: uninsdeletekey
Root: HKCU; Subkey: "Software\Classes\Directory\shell\VelivoFirewallBlokuj"; ValueType: string; ValueName: "Icon"; ValueData: "{app}\VelivoFirewall.exe"; Tasks: menu
Root: HKCU; Subkey: "Software\Classes\Directory\shell\VelivoFirewallBlokuj"; ValueType: string; ValueName: "Extended"; ValueData: ""; Tasks: menu
Root: HKCU; Subkey: "Software\Classes\Directory\shell\VelivoFirewallBlokuj\command"; ValueType: string; ValueName: ""; ValueData: """{app}\VelivoFirewall.exe"" --blokuj ""%1"""; Tasks: menu
Root: HKCU; Subkey: "Software\Classes\Directory\shell\VelivoFirewallOdblokuj"; ValueType: string; ValueName: "MUIVerb"; ValueData: "{cm:Odblokuj}"; Tasks: menu; Flags: uninsdeletekey
Root: HKCU; Subkey: "Software\Classes\Directory\shell\VelivoFirewallOdblokuj"; ValueType: string; ValueName: "Icon"; ValueData: "{app}\VelivoFirewall.exe"; Tasks: menu
Root: HKCU; Subkey: "Software\Classes\Directory\shell\VelivoFirewallOdblokuj"; ValueType: string; ValueName: "Extended"; ValueData: ""; Tasks: menu
Root: HKCU; Subkey: "Software\Classes\Directory\shell\VelivoFirewallOdblokuj\command"; ValueType: string; ValueName: ""; ValueData: """{app}\VelivoFirewall.exe"" --odblokuj ""%1"""; Tasks: menu

[Run]
Filename: "{app}\VelivoFirewall.exe"; Description: "{cm:RunApp}"; Flags: nowait postinstall skipifsilent
; instalacja cicha (pakiet Velivo): program startuje od razu przy zegarze, gdy ma startować z Windows
Filename: "{app}\VelivoFirewall.exe"; Parameters: "--zasobnik"; Flags: nowait; Tasks: autostart; Check: WizardSilent

[UninstallRun]
Filename: "{sys}\schtasks.exe"; Parameters: "/end /tn ""Velivo Firewall"""; Flags: runhidden; RunOnceId: "ZatrzymajZadanie"
Filename: "{sys}\taskkill.exe"; Parameters: "/F /IM VelivoFirewall.exe"; Flags: runhidden; RunOnceId: "ZamknijFirewall"
; blokady Velivo usuwane z Zapory Windows (Windows pyta o zgodę administratora); stare reguły „BLOCKED_*” ze skryptu zostają
Filename: "{app}\VelivoFirewall.exe"; Parameters: "--przywroc"; Flags: waituntilterminated; RunOnceId: "UsunBlokady"
Filename: "{sys}\schtasks.exe"; Parameters: "/delete /tn ""Velivo Firewall"" /f"; Flags: runhidden; RunOnceId: "UsunZadanie"

[Code]
// program działa przy zegarze (często z uprawnieniami - zadanie) - zatrzymujemy zadanie i proces przed podmianą pliku
function PrepareToInstall(var NeedsRestart: Boolean): String;
var Code, I: Integer;
begin
  Result := '';
  Exec(ExpandConstant('{sys}\schtasks.exe'), '/end /tn "Velivo Firewall"', '', SW_HIDE, ewWaitUntilTerminated, Code);
  Sleep(500);
  for I := 1 to 10 do
  begin
    Exec(ExpandConstant('{sys}\taskkill.exe'), '/F /IM VelivoFirewall.exe', '', SW_HIDE, ewWaitUntilTerminated, Code);
    if Code <> 0 then break;
    Sleep(300);
  end;
  Sleep(500);
end;

#define OdFoldery "Firewall"
#include "..\src\odinstaluj.iss"
