; 🔧 Velivo-Napraw-Wszystko: jeden plik na każdy komputer, bez klikania (właściciel 2026-12-22: „podaj mi aplikację, która to wszystko naprawi, na każdym komputerze”).
; Podmienia na nowe TYLKO te programy, które są zainstalowane; dane i ustawienia zostają; na końcu „Napraw Velivo” sprząta resztki.
#define Inst "..\build\instalator"
[Setup]
AppName=Napraw Velivo
AppVersion=1.24
AppPublisher=Velivo Labs - MichAel
VersionInfoVersion=1.24.0.0
CreateAppDir=no
Uninstallable=no
PrivilegesRequired=lowest
OutputBaseFilename=Velivo-Napraw-Wszystko-1.24
SetupIconFile=..\velivo-centrum\napraw.ico
Compression=none
WizardStyle=modern
DisableWelcomePage=yes
DisableReadyPage=yes
DisableFinishedPage=yes
ShowLanguageDialog=no
ArchitecturesAllowed=x64compatible
ArchitecturesInstallIn64BitMode=x64compatible

[Languages]
Name: "pl"; MessagesFile: "compiler:Languages\Polish.isl"
Name: "en"; MessagesFile: "compiler:Default.isl"

[CustomMessages]
pl.Robie=Naprawiam: %1…
en.Robie=Repairing: %1…

[Files]
#define P(str Plik, str Folder) 'Source: "' + Inst + '\Velivo-' + Plik + '-Setup-1.24.exe"; DestDir: "{tmp}"; Flags: deleteafterinstall; Check: Jest(''' + Folder + ''')'
#emit P("Centrum", "Velivo Centrum")
#emit P("Kopia", "Velivo Kopia")
#emit P("Przegladarka", "Velivo Przeglądarka")
#emit P("Klawiatura", "Velivo Klawiatura")
#emit P("Odtwarzacz", "Velivo Odtwarzacz")
#emit P("Serwer", "Velivo Serwer filmów")
#emit P("Komunikator", "Velivo Komunikator")
Source: "{#Inst}\Velivo-Napraw-1.24.exe"; DestDir: "{%TEMP}"; Flags: ignoreversion

[Run]
#define R(str Plik, str Folder) 'Filename: "{tmp}\Velivo-' + Plik + '-Setup-1.24.exe"; Parameters: "/VERYSILENT /SUPPRESSMSGBOXES /NORESTART"; StatusMsg: "{cm:Robie,' + Folder + '}"; Check: Jest(''' + Folder + ''')'
#emit R("Centrum", "Velivo Centrum")
#emit R("Kopia", "Velivo Kopia")
#emit R("Przegladarka", "Velivo Przeglądarka")
#emit R("Klawiatura", "Velivo Klawiatura")
#emit R("Odtwarzacz", "Velivo Odtwarzacz")
#emit R("Serwer", "Velivo Serwer filmów")
#emit R("Komunikator", "Velivo Komunikator")
Filename: "{%TEMP}\Velivo-Napraw-1.24.exe"; Flags: nowait

[Code]
// bez klikania: kreator zawsze zatrzymuje się na stronie „Gotowy” - program sam naciska jej przycisk
function PostMessage(H: HWND; Msg: UINT; W, L: LongInt): Boolean; external 'PostMessageW@user32.dll stdcall';
procedure CurPageChanged(CurPageID: Integer);
begin
  if CurPageID = wpReady then PostMessage(WizardForm.NextButton.Handle, $00F5, 0, 0);   // BM_CLICK
end;

// program zainstalowany = jest jego deinstalator (sam pusty folder po odinstalowaniu się nie liczy)
function Jest(Folder: String): Boolean;
var F: TFindRec;
begin
  Result := FindFirst(ExpandConstant('{localappdata}\Programs\') + Folder + '\unins*.exe', F);
  if Result then FindClose(F);
end;
