; Instalator „Velivo Sonic” - sam silnik dźwięku (filtr APO) dla Velivo Audio Balance z Microsoft Store (paczka ze sklepu nie może instalować składników systemu).
; Zwykły instalator Audio Balance dalej instaluje filtr sam - ten jest tylko dla wersji ze sklepu. Kompilacja: ISCC.exe installer-sonic.iss (po zbuduj-apo.ps1)
#define AppName "Velivo Sonic"
#ifndef AppVer
  #define AppVer "1.24"
#endif
#ifndef SrcDir
  #define SrcDir "..\build\apo"
#endif

[Setup]
AppId={{9B1E4C27-5D3A-4F86-B2E1-VELIVOSONIC01}
AppName={#AppName}
AppVersion={#AppVer}
AppVerName={#AppName} {#AppVer} By MichAel
AppPublisher=Velivo Labs - MichAel
AppCopyright=© 2026 Velivo Labs - MichAel. Wszelkie prawa zastrzeżone.
DefaultDirName={commonpf64}\Velivo\APO
DisableDirPage=yes
DisableProgramGroupPage=yes
DisableReadyPage=yes
PrivilegesRequired=admin
OutputBaseFilename=Velivo-Sonic-Setup-{#AppVer}
Compression=lzma2/ultra
SolidCompression=yes
WizardStyle=modern
SetupIconFile=..\audio-balance-windows\audiobalance.ico
UninstallDisplayIcon={app}\VelivoApoInstalator.exe
ShowLanguageDialog=yes
ArchitecturesAllowed=x64compatible
ArchitecturesInstallIn64BitMode=x64compatible

[Languages]
Name: "pl"; MessagesFile: "compiler:Languages\Polish.isl"
Name: "en"; MessagesFile: "compiler:Default.isl"

[CustomMessages]
pl.Wpinam=Wpinam Velivo Sonic w głośniki i słuchawki…
en.Wpinam=Plugging Velivo Sonic into speakers and headphones…

[Files]
Source: "{#SrcDir}\VelivoApo.dll"; DestDir: "{app}"; Flags: ignoreversion
Source: "{#SrcDir}\VelivoApoInstalator.exe"; DestDir: "{app}"; Flags: ignoreversion
Source: "{#SrcDir}\VelivoApoInstalator.exe.config"; DestDir: "{app}"; Flags: ignoreversion skipifsourcedoesntexist

[Run]
; filtr we wszystkie prawdziwe wyjścia (z kopią ustawień dźwięku) - ten sam program co w zwykłym instalatorze Audio Balance
Filename: "{app}\VelivoApoInstalator.exe"; Parameters: "--wszystkie"; StatusMsg: "{cm:Wpinam}"; Flags: waituntilterminated

[UninstallRun]
; filtr wypięty wszędzie, ustawienia dźwięku jak przed wpięciem - PRZED usunięciem plików
Filename: "{app}\VelivoApoInstalator.exe"; Parameters: "--usun-wszystkie"; Flags: waituntilterminated; RunOnceId: "UsunSonic"
