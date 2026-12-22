#define KopiaPrzed
[CustomMessages]
; (plik wstawiany po dotnet10.iss, który kończy się w [Code] - nagłówek sekcji musi być pierwszą linią, inaczej komentarz „;” trafia do kodu Pascala)
; kopia danych silnikiem Velivo - tylko przy odinstalowaniu ostatniego programu z usunięciem danych (odinstaluj.iss). Przed aktualizacją jej nie ma: instalacja danych nie rusza,
; a kopia wszystkiego mieliła dysk na stronie „Przygotowanie do instalacji” (właściciel 2026-12-22); kopie wg harmonogramu robi Velivo Kopia
pl.KopiaNieOdp=Velivo nie odpowiada (starsza wersja nie zna kopii przed aktualizacją)
en.KopiaNieOdp=Velivo does not respond (an older version does not know the pre-update backup)

[Code]
// program Velivo, który robi kopię (spis programów Velivo): pełne, Przeglądarka, Odtwarzacz, Klawiatura
function KopiaSilnik: String;
var P: array[0..3] of String; I: Integer; E: String;
begin
  Result := '';
  P[0] := 'Velivo'; P[1] := 'VelivoPrzegladarka'; P[2] := 'VelivoOdtwarzacz'; P[3] := 'VelivoKlawiatura';
  for I := 0 to 3 do
    if RegQueryStringValue(HKCU, 'Software\Velivo\Programy\' + P[I], 'Exe', E) and FileExists(E) then begin Result := E; exit; end;
end;

// '' = kopia gotowa albo niepotrzebna (pierwsza instalacja); inaczej powód słowami
function KopiaPrzedAktualizacja: String;
var Exe, D, F: String; S, Ost: AnsiString; Code, Cisza, Razem: Integer;
begin
  Result := '';
  Exe := KopiaSilnik; if Exe = '' then exit;
  if not (RegQueryStringValue(HKCU, 'Software\Velivo', 'Dane', D) and DirExists(D)) then D := ExpandConstant('{localappdata}\Velivo\Dane');
  if not DirExists(D) then exit;
  F := AddBackslash(D) + 'kopia-stan.txt'; DeleteFile(F);
  if not Exec(Exe, '--kopia przyrost', ExtractFileDir(Exe), SW_SHOWMINNOACTIVE, ewNoWait, Code) then begin Result := SysErrorMessage(Code); exit; end;
  Cisza := 0; Razem := 0; Ost := '';
  while (Cisza < 180) and (Razem < 2400) do   // bez postępu najwyżej 90 s, razem najwyżej 20 min
  begin
    Sleep(500); Cisza := Cisza + 1; Razem := Razem + 1;
    if (Ost = '') and (Razem >= 120) and not FileExists(F) then begin Result := CustomMessage('KopiaNieOdp'); exit; end;   // 60 s bez śladu kopii (Velivo uruchomione do kopii potrzebuje czasu na start): starsza wersja nie przyjęła polecenia
    if LoadStringFromFile(F, S) then
    begin
      if Copy(S, 1, 6) = 'gotowe' then exit;
      if Copy(S, 1, 4) = 'blad' then begin Result := Copy(S, 6, 300); exit; end;
      if S <> Ost then begin Ost := S; Cisza := 0; end;   // „trwa|N” - liczba plików rośnie
    end;
  end;
  Result := CustomMessage('KopiaNieOdp');
end;
