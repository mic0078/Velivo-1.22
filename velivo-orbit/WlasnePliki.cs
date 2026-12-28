using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading;
using static Velivo.Jezyk;

namespace VelivoOrbit
{
    // 🎵 własna muzyka i własne tła: ile kto chce, każde w swoim katalogu Orbita (właściciel 2026-12-27: „więcej niż jeden własny i te własne podkłady powinny mieć, jakby swój własny katalog”, „tak samo własne tła”).
    // Wybrany plik jest kopiowany, więc działa także po odłączeniu dysku, z którego pochodzi. Plik włożony do katalogu ręcznie też jest na liście
    static class WlasnePliki
    {
        internal const int Najwiecej = 20; internal static string Muzyka = Path.Combine(Dziennik.Folder, "muzyka"), Tla = Path.Combine(Dziennik.Folder, "tla");
        static readonly string[] _obrazy = { ".jpg", ".jpeg", ".png", ".bmp", ".gif", ".tif", ".tiff", ".webp", ".heic" };
        internal static bool Utwor(string p) => Podklad.Rozszerzenia.Contains(Path.GetExtension(p).ToLowerInvariant());
        internal static bool Tlo(string p) => FilmTla.ToFilm(p) || _obrazy.Contains(Path.GetExtension(p).ToLowerInvariant());
        internal static bool Nasz(string p, string folder) => p.StartsWith(folder + "\\", StringComparison.OrdinalIgnoreCase);
        internal static bool TenSam(string a, string b) => string.Equals(a, b, StringComparison.OrdinalIgnoreCase);
        // obecny - wybrany jeszcze przed katalogiem, gdziekolwiek leży; nie sprawdzamy, czy jest, bo odłączony dysk sieciowy zatrzymałby okno
        internal static List<string> Lista(string folder, Func<string, bool> dobry, string obecny)
        {
            var l = new List<string>(); try { if (Directory.Exists(folder)) l = Directory.GetFiles(folder).Where(dobry).OrderBy(Path.GetFileName, StringComparer.CurrentCultureIgnoreCase).ToList(); } catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException) { Dziennik.Blad(ex, folder); }
            if (!string.IsNullOrEmpty(obecny) && !Nasz(obecny, folder)) l.Add(obecny); return l;
        }
        // ścieżka w katalogu; ten sam plik drugi raz nie robi drugiej kopii
        internal static string Dodaj(string folder, string p)
        {
            if (Nasz(p, folder)) return p; Directory.CreateDirectory(folder); string n = Path.GetFileNameWithoutExtension(p), r = Path.GetExtension(p), cel = Path.Combine(folder, n + r); long ile = new FileInfo(p).Length;
            for (int i = 2; File.Exists(cel); i++) { if (new FileInfo(cel).Length == ile) return cel; cel = Path.Combine(folder, n + " (" + i + ")" + r); }
            var t = cel + ".tmp"; try { File.Copy(p, t, true); File.Move(t, cel); } catch { File.Delete(t); throw; } return cel;
        }
        // do kosza Windows; plik przed chwilą grał, więc kilka prób. false = nie udało się
        internal static bool Usun(string p) { for (int i = 0; i < 12; i++) { if (!File.Exists(p) || Win.Usun(p, true) == null) return true; Thread.Sleep(500); } return false; }
    }

    sealed partial class Okno
    {
        List<string> Utwory() => WlasnePliki.Lista(WlasnePliki.Muzyka, WlasnePliki.Utwor, U.PodkladPlik);
        List<string> MojeTla() => WlasnePliki.Lista(WlasnePliki.Tla, WlasnePliki.Tlo, U.TloPlik);
        static string NazwaPliku(string p) { try { return Path.GetFileNameWithoutExtension(p); } catch (ArgumentException) { return p; } }

        void ListaMoich(string tytul, List<string> l, int teraz, string obraz, Action<string> menu, string dodaj, Action dodajA, string folder)
        {
            if (l.Count == 0) { dodajA(); return; } var m = l.Take(WlasnePliki.Najwiecej).Select(p => (NazwaPliku(p), (Action)(() => menu(p)))).ToList(); var rys = m.Select(x => obraz).ToList();
            m.Add((dodaj, () => { if (l.Count >= WlasnePliki.Najwiecej) Powiedz(Tr("Jest już 20 plików. Najpierw usuń któryś")); else dodajA(); })); rys.Add("o-dodaj");
            m.Add((Tr("Otwórz katalog"), () => { try { Directory.CreateDirectory(folder); } catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException) { Dziennik.Blad(ex, folder); } OtworzZarzadce(folder, null); })); rys.Add("o-otworz"); Wybierz(tytul, teraz, m, rys.ToArray());
        }
        // kopiuje obok; ok dostaje ścieżkę w katalogu Orbita
        void DodajPlik(string folder, string p, Action<string> ok)
        {
            Powiedz(Tr("Dodaję: ") + NazwaPliku(p)); ThreadPool.QueueUserWorkItem(_ =>
            {
                string cel = null; try { cel = WlasnePliki.Dodaj(folder, p); } catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException || ex is ArgumentException || ex is NotSupportedException) { Dziennik.Blad(ex, "własny plik"); }
                Dispatcher.BeginInvoke(new Action(() => { if (cel == null) Powiedz(Tr("Nie udało się dodać pliku. Sprawdź, czy jest miejsce na dysku")); else ok(cel); }));
            });
        }
        void UsunPlik(string folder, string p)
        {
            if (!WlasnePliki.Nasz(p, folder)) { Zrobione(Tr("Usunięte z listy. Plik został na dysku")); return; }
            ThreadPool.QueueUserWorkItem(_ => { bool ok = false; try { ok = WlasnePliki.Usun(p); } catch (Exception ex) { Dziennik.Blad(ex, "własny plik"); } Dispatcher.BeginInvoke(new Action(() => Powiedz(ok ? Tr("Przeniesione do kosza: ") + NazwaPliku(p) : Tr("Windows nie pozwolił przenieść tego do kosza")))); });
        }
        void ZamknijWybor() { while (droga.Count > 0 && w.Wybor != null) w = droga.Pop(); Rysuj(null, true); }

        // ---------- muzyka ----------
        void MojaMuzyka() { var l = Utwory(); ListaMoich(Tr("Muzyka pokładowa"), l, U.Podklad == Podklad.Wlasny ? l.FindIndex(p => WlasnePliki.TenSam(p, U.PodkladPlik)) : -1, "muzyka", MenuUtworu, Tr("Dodaj muzykę"), WybierzPodklad, WlasnePliki.Muzyka); }
        void MenuUtworu(string p) => Krag(Srodek(), NazwaPliku(p), new List<(string, Action)> { (Tr("Graj to"), () => GrajMoj(p)), (Tr("Usuń tę muzykę"), () => UsunUtwor(p)) }, Kolo.Rysunek("muzyka"), null, true, "muz-graj", "o-zdejmij");
        void WybierzPodklad() => Wejdz(new Widok { T = Typ.Folder, Tytul = Tr("Co ma grać w tle?"), Muzyka = true, Wybor = r => { ZamknijWybor(); DodajPlik(WlasnePliki.Muzyka, r.Otworz, GrajMoj); } }, null);
        void GrajMoj(string p) { U.PodkladPlik = p; UstawPodklad(Podklad.Wlasny); Powiedz(Tr("Muzyka w tle: ") + NazwaPliku(p)); }
        void UsunUtwor(string p)
        {
            bool gra = Podklad.Teraz == Podklad.Numer(p); if (WlasnePliki.TenSam(p, U.PodkladPlik)) { U.PodkladPlik = ""; if (U.Podklad == Podklad.Wlasny) U.Podklad = Podklad.NaStart; } Zapisz();
            WlaczPodklad(); Podklad.Moje = Podklad.Moje.Where(x => !WlasnePliki.TenSam(x, p)).ToArray(); if (gra) Podklad.OdNowa(); Dzwiek.Graj("odlozenie"); Rysuj(null, false); UsunPlik(WlasnePliki.Muzyka, p);
        }

        // ---------- tła ----------
        void WlasneTlo() { var l = MojeTla(); ListaMoich(Tr("Moje widoki kosmosu"), l, U.Tlo == TloKosmosu.Wlasne ? l.FindIndex(p => WlasnePliki.TenSam(p, U.TloPlik)) : -1, "zdjecia", MenuTla, Tr("Dodaj widok"), WybierzTlo, WlasnePliki.Tla); }
        void MenuTla(string p) => Krag(Srodek(), NazwaPliku(p), new List<(string, Action)> { (Tr("Ustaw ten widok"), () => UstawMojeTlo(p)), (Tr("Usuń ten widok"), () => UsunMojeTlo(p)) }, Kolo.Rysunek("zdjecia"), p, true, "o-otworz", "o-zdejmij");
        void WybierzTlo() => Wejdz(new Widok { T = Typ.Folder, Tytul = Tr("Jakie tło?"), Zdjecia = true, Filmy = true, Wybor = r => SprawdzTlo(r.Otworz, () => { ZamknijWybor(); DodajPlik(WlasnePliki.Tla, r.Otworz, p => PolozTlo(p)); }) }, null);
        void UstawMojeTlo(string p) => SprawdzTlo(p, () => PolozTlo(p));
        // film sprawdza Windows i zapisuje jego klatkę; obraz od razu
        void SprawdzTlo(string p, Action dobre)
        {
            void Wez(bool ok) { if (ok && TloKosmosu.Wczytaj(p)) { dobre(); return; } Powiedz(Tr(FilmTla.ToFilm(p) ? "Windows nie umie odtworzyć tego filmu. Najpewniejszy jest MP4" : "Nie udało się otworzyć tego obrazu. Najpewniejszy jest JPG albo PNG")); if (film == null && FilmWTle) UstawTlo(); }
            if (!FilmTla.ToFilm(p)) { Wez(true); return; } film?.Zamknij(); film = null; Powiedz(Tr("Sprawdzam film…")); FilmTla.Sprawdz(p, Wez);
        }
        void PolozTlo(string p)
        {
            if (!TloKosmosu.Wczytaj(p)) { Powiedz(Tr("Nie udało się otworzyć tego obrazu. Najpewniejszy jest JPG albo PNG")); return; } film?.Zamknij(); film = null; U.TloPlik = p; if (FilmTla.ToFilm(p) && U.RuchTla == 0) U.RuchTla = TloLosowo; UstawWybraneTlo(TloKosmosu.Wlasne); Zapisz(); Powiedz(Tr("Tło: ") + NazwaPliku(p));
        }
        void UsunMojeTlo(string p)
        {
            if (WlasnePliki.TenSam(p, U.TloPlik)) { bool film1 = FilmTla.ToFilm(p); film?.Zamknij(); film = null; U.TloPlik = ""; TloKosmosu.ZapomnijWlasne(); if (U.Tlo == TloKosmosu.Wlasne) U.Tlo = TloKosmosu.Wybrane = 0; if (film1) try { File.Delete(FilmTla.Klatka); } catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException) { Dziennik.Blad(ex, "film tła"); } }
            Dzwiek.Graj("odlozenie"); Zapisz(); Odnow(); UsunPlik(WlasnePliki.Tla, p);
        }
    }
}
