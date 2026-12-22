#ifndef KopiaPrzed
  #include AddBackslash(ExtractFilePath(__PATHFILENAME__)) + "kopia-przed.iss"
#endif
#ifndef OdFoldery
  #define OdFoldery ""
#endif
#ifndef OdKlucze
  #define OdKlucze ""
#endif
[CustomMessages]
; 🧹 odinstalowanie każdego programu Velivo (właściciel 2026-12-06): pytanie „usunąć też dane?” (domyślnie Tak), najpierw kopia, potem dane i wpisy
; w rejestrze tego programu; wspólne dane Velivo i HKCU\Software\Velivo usuwa dopiero ostatni odinstalowany program Velivo (pozostałe z nich korzystają).
; Odinstalowanie ciche (/VERYSILENT) bez /DANE=1 - dane zostają; /KOPIA=0 - kopię zrobił już wywołujący (Velivo Centrum).
pl.OdPytanie=Usunąć też dane i ustawienia programu %1 oraz jego wpisy w rejestrze?%n%nNajpierw powstanie kopia (folder kopii Velivo, zwykle Dokumenty\Velivo - kopie).%n%nTak – kopia, potem usunięcie danych i wpisów%nNie – dane zostają (np. do ponownej instalacji)
en.OdPytanie=Also remove the data and settings of %1 and its registry entries?%n%nA backup is made first (Velivo backup folder, usually Documents\Velivo - kopie).%n%nYes – backup, then remove data and entries%nNo – keep the data (e.g. for reinstalling)
pl.OdOstatni=%n%nTo ostatni program Velivo na tym komputerze – usunięte zostaną WSZYSTKIE dane Velivo (zakładki, hasła, rozmowy, biblioteka filmów, ustawienia) i wszystkie wpisy Velivo w rejestrze.
en.OdOstatni=%n%nThis is the last Velivo program on this computer – ALL Velivo data (bookmarks, passwords, conversations, film library, settings) and all Velivo registry entries will be removed.
pl.OdKopiaBlad=Kopia przed usunięciem danych nie powstała: %1%n%nUsunąć dane mimo to?%n%n(Nie – dane zostają, program zostanie odinstalowany)
en.OdKopiaBlad=The backup before removing the data was not created: %1%n%nRemove the data anyway?%n%n(No – the data stays, the program will be uninstalled)
pl.OdKopiaFolder=nie udało się utworzyć folderu kopii %1
en.OdKopiaFolder=could not create the backup folder %1
pl.OdKopiaPliki=nie udało się skopiować %1
en.OdKopiaPliki=could not copy %1

[Code]
const
  OdUninst = 'Software\Microsoft\Windows\CurrentVersion\Uninstall\';
  // wszystkie programy Velivo (identyfikatory instalatorów) - te same co w pakiecie
  OdIds = '{6E4C2B7A-3F1D-4C8E-9A51-PRZEGLADARKA01}|{6E4C2B7A-3F1D-4C8E-9A51-PRZEGLADARKA02}|{6E4C2B7A-3F1D-4C8E-9A51-ODTWARZACZ01}|{6E4C2B7A-3F1D-4C8E-9A51-KLAWIATURA1}|{6E4C2B7A-3F1D-4C8E-9A51-SERWERFILMY}|{9B1F7C2E-5A44-4E0B-8D6E-VELIVOKOMUN01}|{4C2E8A1F-7B3D-4E9A-A6C5-VELIVOAUDBAL1}|{8B4D2F63-AE5C-4A97-C2F3-VELIVOCENTR1}|{8D4F2B61-3C7A-4E95-A1D8-VELIVOECHOSY}|{2C9E4A71-5D3B-4F82-B6C4-VELIVOFIREWL}|{3E7A9C15-B2D4-4F68-9E01-VELIVOKOPIA1}|{5B8E2F14-3C7A-4D91-A6E0-VELIVOKURSOR}|{7A3C1E52-9D4B-4F86-B1E2-VELIVOMONIT1}|{6D2B9F41-8C3A-4E75-A0D1-VELIVOPROCES}|{4F1A7C93-2B6E-4D58-9A13-VELIVOSCHOWK}';

var
  OdUsun: Boolean;
  OdKatDane: String;

// inny program Velivo zainstalowany na tym komputerze - wtedy wspólne dane zostają
function OdInnyVelivo: Boolean;
var S, K, Ja: String; P: Integer;
begin
  Result := False;
#ifdef AppIdV
  Ja := '{#AppIdV}';
#else
  Ja := '{#SetupSetting("AppId")}';
#endif
  StringChangeEx(Ja, '{{', '{', True);
  S := OdIds;
  while S <> '' do
  begin
    P := Pos('|', S);
    if P = 0 then begin K := S; S := ''; end else begin K := Copy(S, 1, P - 1); S := Copy(S, P + 1, Length(S)); end;
    if (CompareText(K, Ja) <> 0) and (RegKeyExists(HKCU, OdUninst + K + '_is1') or RegKeyExists(HKLM, OdUninst + K + '_is1')) then
    begin
      Result := True;
      exit;
    end;
  end;
end;

// folder kopii - ten sam co w Velivo Kopia i Centrum
function OdKopieDir: String;
begin
  if not (RegQueryStringValue(HKCU, 'Software\Velivo\Kopia', 'kopia-folder', Result) and (Result <> '')) then
    Result := ExpandConstant('{userdocs}\Velivo - kopie');
  Result := RemoveBackslash(Result);
end;

// „Dane\…” - w folderze danych Velivo (może być przeniesiony), inaczej w %LOCALAPPDATA%\Velivo
function OdSciezka(T: String): String;
begin
  if CompareText(Copy(T, 1, 5), 'Dane\') = 0 then Result := AddBackslash(OdKatDane) + Copy(T, 6, Length(T))
  else Result := ExpandConstant('{localappdata}\Velivo\') + T;
end;

// kolejny element listy „a|b|c”
function OdNastepny(var L: String): String;
var P: Integer;
begin
  P := Pos('|', L);
  if P = 0 then begin Result := L; L := ''; end else begin Result := Copy(L, 1, P - 1); L := Copy(L, P + 1, Length(L)); end;
end;

function OdRobocopy(Zrodlo, Cel: String): Boolean;
var Code: Integer;
begin
  Result := True;
  if not DirExists(Zrodlo) then exit;
  // pamięć podręczna przeglądarki do kopii nie trafia; folder kopii nigdy nie kopiuje się sam w siebie
  Result := Exec(ExpandConstant('{sys}\robocopy.exe'), '"' + RemoveBackslash(Zrodlo) + '" "' + RemoveBackslash(Cel) + '" /E /R:1 /W:1 /NP /NFL /NDL /XD Cache "Code Cache" GPUCache "' + OdKopieDir + '"',
    '', SW_HIDE, ewWaitUntilTerminated, Code) and (Code < 8);
end;

// kopia przed usunięciem: '' = gotowa; inaczej powód słowami
function OdKopia(Ostatni: Boolean): String;
var Cel, L, T: String; Code: Integer;
begin
  Result := '';
  Cel := OdKopieDir + '\Odinstalowanie ' + GetDateTimeString('yyyy/mm/dd hh:nn', '-', '.') + ' - {#AppName}';
  if not ForceDirectories(Cel) then begin Result := FmtMessage(CustomMessage('OdKopiaFolder'), [Cel]); exit; end;
  Exec(ExpandConstant('{sys}\reg.exe'), 'export HKCU\Software\Velivo "' + Cel + '\rejestr-velivo.reg" /y', '', SW_HIDE, ewWaitUntilTerminated, Code);   // wpisy Velivo w rejestrze - zawsze
  if Ostatni and (KopiaSilnik <> '') then   // usuwany jeden program - kopia tylko jego danych (niżej), nie wszystkich danych Velivo (właściciel 2026-12-22: 46 minut)
  begin   // kopia silnikiem Velivo (ta sama co przed aktualizacją) - przywracana w Velivo Kopia, obejmuje każdy folder w %LOCALAPPDATA%\Velivo
    Result := KopiaPrzedAktualizacja;
    exit;
  end;
  // kopia plików, które zaraz zostaną usunięte
  if Ostatni then
  begin
    if not OdRobocopy(ExpandConstant('{localappdata}\Velivo'), Cel + '\Velivo') then Result := FmtMessage(CustomMessage('OdKopiaPliki'), [ExpandConstant('{localappdata}\Velivo')])
    else if (Pos(LowerCase(ExpandConstant('{localappdata}\Velivo\')), LowerCase(AddBackslash(OdKatDane))) <> 1) and not OdRobocopy(OdKatDane, Cel + '\Dane') then Result := FmtMessage(CustomMessage('OdKopiaPliki'), [OdKatDane]);
    exit;
  end;
  L := '{#OdFoldery}';
  while L <> '' do
  begin
    T := OdNastepny(L);
    if (T <> '') and not OdRobocopy(OdSciezka(T), Cel + '\' + T) then begin Result := FmtMessage(CustomMessage('OdKopiaPliki'), [OdSciezka(T)]); exit; end;
  end;
end;

// ostatni program Velivo: cały %LOCALAPPDATA%\Velivo (poza folderem kopii, gdy jest w środku), dane w przeniesionym folderze i HKCU\Software\Velivo
procedure OdUsunWszystko;
var Root, Kop, P: String; FR: TFindRec;
begin
  Root := ExpandConstant('{localappdata}\Velivo');
  Kop := LowerCase(AddBackslash(OdKopieDir));
  if FindFirst(Root + '\*', FR) then
  try
    repeat
      if (FR.Name <> '.') and (FR.Name <> '..') then
      begin
        P := Root + '\' + FR.Name;
        if Pos(LowerCase(AddBackslash(P)), Kop) <> 1 then
        begin
          if (FR.Attributes and FILE_ATTRIBUTE_DIRECTORY) <> 0 then DelTree(P, True, True, True) else DeleteFile(P);
        end;
      end;
    until not FindNext(FR);
  finally
    FindClose(FR);
  end;
  RemoveDir(Root);
  // przeniesiony folder danych - tylko folder Velivo „Dane” (nigdy dowolny folder użytkownika)
  if DirExists(OdKatDane) and (CompareText(ExtractFileName(RemoveBackslash(OdKatDane)), 'Dane') = 0) and (Pos(Kop, LowerCase(AddBackslash(OdKatDane))) <> 1) then
    DelTree(OdKatDane, True, True, True);
  RegDeleteKeyIncludingSubkeys(HKCU, 'Software\Velivo');
end;

procedure CurUninstallStepChanged(CurUninstallStep: TUninstallStep);
var R, Pyt, L, T: String; Ostatni: Boolean;
begin
  if CurUninstallStep = usUninstall then
  begin
    OdUsun := False;
    if not (RegQueryStringValue(HKCU, 'Software\Velivo', 'Dane', OdKatDane) and DirExists(OdKatDane)) then OdKatDane := ExpandConstant('{localappdata}\Velivo\Dane');
    OdKatDane := RemoveBackslash(OdKatDane);
    Ostatni := not OdInnyVelivo;
    if UninstallSilent then
      OdUsun := ExpandConstant('{param:DANE|0}') = '1'
    else
    begin
      Pyt := FmtMessage(CustomMessage('OdPytanie'), ['{#AppName}']);
      if Ostatni then Pyt := Pyt + FmtMessage(CustomMessage('OdOstatni'), ['']);
      OdUsun := MsgBox(Pyt, mbConfirmation, MB_YESNO) = IDYES;
    end;
    if OdUsun and (ExpandConstant('{param:KOPIA|1}') <> '0') then
    begin
      R := OdKopia(Ostatni);
      if R <> '' then
      begin
        if UninstallSilent then OdUsun := False   // bez kopii nic nie jest usuwane po cichu
        else OdUsun := MsgBox(FmtMessage(CustomMessage('OdKopiaBlad'), [R]), mbError, MB_YESNO or MB_DEFBUTTON2) = IDYES;
      end;
    end;
  end
  else if (CurUninstallStep = usPostUninstall) and OdUsun then
  begin
    L := '{#OdFoldery}';
    while L <> '' do
    begin
      T := OdNastepny(L);
      if T <> '' then DelTree(OdSciezka(T), True, True, True);
    end;
    L := '{#OdKlucze}';
    while L <> '' do
    begin
      T := OdNastepny(L);
      if T <> '' then RegDeleteKeyIncludingSubkeys(HKCU, T);
    end;
    if not OdInnyVelivo then OdUsunWszystko;
  end;
end;
