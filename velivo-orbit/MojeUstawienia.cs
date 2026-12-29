using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text;
using System.Threading;
using System.Web.Script.Serialization;
using static Velivo.Jezyk;

namespace VelivoOrbit
{
    // 💾 własne zestawy ustawień (właściciel 2026-12-27: „możliwość zapisu własnych ustawień wszystkich orbita, bo przecież użytkowników może być wielu”). Każdy zestaw to osobny plik z całym układem i nazwą; zmiana działa od razu, bez ponownego uruchamiania, i da się ją cofnąć.
    // Nie wchodzi do zestawu to, co należy do komputera albo dzieje się samo (Osobne). Kontroler wchodzi (właściciel 2026-12-27: „kontroler też to nie przeszkadza”)
    sealed class ZapisaneUstawienia
    {
        public string Nazwa { get; set; } public string Kiedy { get; set; } public Uklad U { get; set; } internal string Plik;
        internal static string Folder = Path.Combine(Dziennik.Folder, "ustawienia"); internal const int Najwiecej = 12;
        static readonly HashSet<string> Osobne = new HashSet<string> { "Rogi", "DobraneDla", "Poznane", "Prowadz", "Zna", "ZnaPowrot", "NoweDomyslne", "KoszZOrbity", "Zestaw", "PodkladGrane", "ChorNaStart", "OknaTunelu", "NowePliki", "NoweUkryte" }, Rzeczy = new HashSet<string> { "Miejsca", "Przypiete", "Stoi", "Zdjete", "Nazwy", "Kolejnosc", "Ukryte", "Usuniete", "Wlasne", "FolderySkrotow", "Skroty", "Kolka", "Dawne", "KolejKolek", "NaGlownym", "ObokUlubione", "ObokL", "ObokP", "PodkladPlik", "Historia", "Pulpity", "Listwa", "SteryGrupy", "KolejSterow", "KolejUlubionych", "BezOkienka", "Narzedzia", "Wolne", "WOknie" }, Same = new HashSet<string> { "ObokL", "ObokP", "PodkladStoi", "TonStoi", "RuchStoi", "Dawne", "Listwa", "SteryGrupy", "MiejscaOkien", "Narzedzia" };   // Same - zmieniają się także bez decyzji użytkownika, więc nie są powodem do pytania
        static JavaScriptSerializer Js => new JavaScriptSerializer { MaxJsonLength = int.MaxValue };
        static IEnumerable<PropertyInfo> Pola => typeof(Uklad).GetProperties(BindingFlags.Public | BindingFlags.Instance).Where(p => !Osobne.Contains(p.Name));

        internal static string Zrzut(Uklad u) => Js.Serialize(u);
        internal static Uklad ZeZrzutu(string t) => Uklad.Popraw(Js.Deserialize<Uklad>(t));
        // ten sam obiekt dostaje nowe wartości, więc nic w programie nie trzyma starych
        internal static void Przepisz(Uklad skad, Uklad dokad) { foreach (var p in Pola) p.SetValue(dokad, p.GetValue(skad)); }
        // Orbit jak po pierwszym uruchomieniu; bez „od nowa” zostają rzeczy ułożone przez użytkownika: planety, skróty, ulubione i Stery
        internal static Uklad Domyslne(Uklad teraz, bool odNowa, int moc)
        {
            var u = new Uklad { NoweDomyslne = true, KoszZOrbity = true, ChorNaStart = true }; if (!odNowa) foreach (var p in Pola.Where(p => Rzeczy.Contains(p.Name))) p.SetValue(u, p.GetValue(teraz)); Okno.Dobierz(u, moc); if (!System.Windows.SystemParameters.ClientAreaAnimation) u.RuchMimo.Clear(); return u;
        }
        // same wybory, bez list rzeczy i liczników: tylko ich zmiana jest zmianą ustawienia
        internal static string Wybory(Uklad u) => string.Join("|", Pola.Where(p => !Rzeczy.Contains(p.Name) && !Same.Contains(p.Name)).Select(p => Js.Serialize(p.GetValue(u))));
        internal static bool Rozne(Uklad a, Uklad b) { a = ZeZrzutu(Zrzut(a)); return Pola.Where(p => !Same.Contains(p.Name)).Any(p => Js.Serialize(p.GetValue(a)) != Js.Serialize(p.GetValue(b))); }

        internal static List<ZapisaneUstawienia> Lista()
        {
            var l = new List<ZapisaneUstawienia>(); if (!Directory.Exists(Folder)) return l;
            foreach (var f in Directory.GetFiles(Folder, "*.json")) try { var z = Js.Deserialize<ZapisaneUstawienia>(File.ReadAllText(f, Encoding.UTF8)); if (z?.U == null || string.IsNullOrWhiteSpace(z.Nazwa)) continue; z.U = Uklad.Popraw(z.U); z.Plik = f; l.Add(z); } catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException || ex is ArgumentException || ex is InvalidOperationException || ex is FormatException) { Dziennik.Blad(ex, "zestaw ustawień"); }
            return l.OrderBy(z => z.Nazwa, StringComparer.CurrentCultureIgnoreCase).ToList();
        }
        internal string Id => Path.GetFileNameWithoutExtension(Plik); string KlatkaFilmu => Path.ChangeExtension(Plik, ".jpg");
        // false = nie zapisano
        internal bool Zapisz()
        {
            try
            {
                Directory.CreateDirectory(Folder); if (Plik == null) Plik = Path.Combine(Folder, Guid.NewGuid().ToString("N") + ".json"); var t = Plik + ".tmp"; File.WriteAllText(t, Js.Serialize(this), new UTF8Encoding(false)); if (File.Exists(Plik)) File.Replace(t, Plik, null); else File.Move(t, Plik);
                if (FilmTla.ToFilm(U.TloPlik) && File.Exists(FilmTla.Klatka)) File.Copy(FilmTla.Klatka, KlatkaFilmu, true); return true;
            }
            catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException) { Dziennik.Blad(ex, "zestaw ustawień"); return false; }
        }
        // obraz spod filmu wraca razem z zestawem, bo na komputerze jest zawsze tylko jeden
        internal void OddajKlatke() { try { if (File.Exists(KlatkaFilmu)) File.Copy(KlatkaFilmu, FilmTla.Klatka, true); } catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException) { Dziennik.Blad(ex, "film tła"); } }
        // plik do pokazania (właściciel: „jak Ci go pokażę, będziesz wiedział, co ustawiłem”): same wybory, po jednym w wierszu; nazw programów, plików i folderów w nim nie ma
        internal string Opis()
        {
            var swoje = new HashSet<string>(Uklad.Stale); bool Zwykly(string k) => !k.StartsWith("r:", StringComparison.Ordinal) && !k.StartsWith("w:", StringComparison.Ordinal) && (!k.StartsWith("g:", StringComparison.Ordinal) || k == "g:*" || swoje.Contains(k.Substring(2))); var s = new StringBuilder("Velivo Orbit 1.24\r\n");
            foreach (var p in Pola) { var v = p.GetValue(U); if (v is int || v is bool || v is double) s.Append(p.Name + " = " + Js.Serialize(v) + "\r\n"); }
            void L(string n, IEnumerable<string> l) => s.Append(n + " = " + string.Join(", ", l) + "\r\n"); L("Kolejnosc", U.Kolejnosc.Where(swoje.Contains)); L("Ukryte", U.Ukryte.Where(swoje.Contains)); L("Wyglady", U.Wyglady.Where(x => swoje.Contains(x.Key) && int.TryParse(x.Value, out _)).Select(x => x.Key + ":" + x.Value)); L("RuchMimo", U.RuchMimo); L("RuchBez", U.RuchBez); L("KolejSterow", U.KolejSterow.Where(Zwykly)); L("WlasneTlo", new[] { U.TloPlik == "" ? "nie" : FilmTla.ToFilm(U.TloPlik) ? "film" : "obraz" }); return s.ToString();
        }
        // na pulpit; null = nie zapisano
        internal string DoPliku(string pulpit)
        {
            var n = new string(Nazwa.Where(c => !Path.GetInvalidFileNameChars().Contains(c)).ToArray()).Trim(' ', '.'); var f = Path.Combine(pulpit, ("Orbit - ustawienia - " + n).TrimEnd(' ', '-') + ".txt"); try { File.WriteAllText(f, Opis(), new UTF8Encoding(true)); return f; } catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException) { Dziennik.Blad(ex, "zestaw do pliku"); return null; }
        }
        internal bool Usun() { try { File.Delete(Plik); File.Delete(KlatkaFilmu); return true; } catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException) { Dziennik.Blad(ex, "zestaw ustawień"); return false; } }
    }

    sealed partial class Okno
    {
        void MojeUstawienia()
        {
            var l = ZapisaneUstawienia.Lista(); var teraz = l.FindIndex(z => z.Id == U.Zestaw); var m = l.Select(z => (z.Nazwa, (Action)(() => MenuZestawu(z)))).ToList(); var rys = l.Select(z => "p-konto").ToList(); m.Add((Tr("Zapisz obecne"), ZapiszZestaw)); rys.Add("o-dodaj"); m.Add((Tr("Przywróć domyślne"), PrzywrocDomyslne)); rys.Add("u-odnowa");
            Wybierz(Tr("Moje ustawienia"), teraz, m, rys.ToArray()); if (l.Count == 0) Powiedz(Tr("Zapisz swoje ustawienia pod własną nazwą. Każdy domownik może mieć swoje"));
        }
        // z „Pod ręką”: bez zestawu od razu pytanie o nazwę, z zestawem - gdzie zapisać
        void ZapiszPodReka(ZapisaneUstawienia moj)
        {
            if (moj == null) { ZapiszZestaw(); return; }
            Krag(Srodek(), Tr("Zapisać ustawienia?"), new List<(string, Action)> { (Tr("Zapisz: ") + moj.Nazwa, () => Zachowaj(moj)), (Tr("Pod nową nazwą"), ZapiszZestaw), (Tr("Wczytaj inne"), MojeUstawienia) }, true, "u-odnowa", "o-dodaj", "o-otworz");
        }
        void ZapiszZestaw()
        {
            var l = ZapisaneUstawienia.Lista(); if (l.Count >= ZapisaneUstawienia.Najwiecej) { Powiedz(Tr("Zapisanych ustawień jest już 12. Najpierw usuń któreś")); return; }
            Wpisz(Tr("Czyje to ustawienia?"), "", n =>
            {
                n = n.Trim(); if (n == "") return; var byl = l.FirstOrDefault(z => z.Nazwa.Equals(n, StringComparison.CurrentCultureIgnoreCase)); if (byl == null) Zachowaj(new ZapisaneUstawienia { Nazwa = n }); else Pytanie("„" + byl.Nazwa + "” " + Tr("już jest. Zastąpić je obecnymi ustawieniami?"), Tr("Zastąp"), () => Zachowaj(byl));
            });
        }
        void Zachowaj(ZapisaneUstawienia z, bool cicho = false)
        {
            z.Kiedy = DateTime.Now.ToString("yyyy-MM-dd HH:mm"); z.U = ZapisaneUstawienia.ZeZrzutu(ZapisaneUstawienia.Zrzut(U)); if (!z.Zapisz()) { Powiedz(Tr("Nie udało się zapisać ustawień. Sprawdź miejsce na dysku")); return; } U.Zestaw = z.Id; Zapisz(); if (cicho) return; Melduj(Meldunki.Gotowe, Tr("Ustawienia zapisane"), z.Nazwa); if (w.T == Typ.Dostosuj || w.T == Typ.Reka) Rysuj(null, false);
        }
        void MenuZestawu(ZapisaneUstawienia z) => Krag(Srodek(), z.Nazwa + "\n" + z.Kiedy, new List<(string, Action)>
        {
            (Tr("Wczytaj"), () => ZmienZestaw(z)),
            (Tr("Zapisz tu obecne"), () => Pytanie(Tr("Zastąpić obecnymi ustawieniami to, co zapisane jako") + " „" + z.Nazwa + "”?", Tr("Zastąp"), () => Zachowaj(z))),
            (Tr("Zmień nazwę"), () => Wpisz(Tr("Czyje to ustawienia?"), z.Nazwa, n => { n = n.Trim(); if (n == "" || n == z.Nazwa) return; if (ZapisaneUstawienia.Lista().Any(x => x.Id != z.Id && x.Nazwa.Equals(n, StringComparison.CurrentCultureIgnoreCase))) { Powiedz("„" + n + "” " + Tr("już jest. Wybierz inną nazwę")); return; } z.Nazwa = n; if (z.Zapisz()) MojeUstawienia(); else Powiedz(Tr("Nie udało się zapisać ustawień. Sprawdź miejsce na dysku")); })),
            (Tr("Zapisz do pliku"), () => { var f = z.DoPliku(Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory)); Powiedz(f == null ? Tr("Nie udało się zapisać pliku na pulpicie. Sprawdź miejsce na dysku") : Tr("Plik leży na pulpicie: ") + Path.GetFileName(f)); }),
            (Tr("Usuń zapisane"), () => Pytanie(Tr("Usunąć zapisane ustawienia") + " „" + z.Nazwa + "”? " + Tr("Orbit zostanie taki, jak teraz."), Tr("Usuń"), () => { if (!z.Usun()) { Powiedz(Tr("Nie udało się usunąć. Spróbuj jeszcze raz za chwilę")); return; } if (U.Zestaw == z.Id) { U.Zestaw = ""; Zapisz(); } Zrobione(Tr("Usunięte: ") + z.Nazwa); if (w.T == Typ.Dostosuj) Rysuj(null, false); })),
        }, true, "o-otworz", "u-odnowa", "o-olowek", "praca", "o-zdejmij");
        // zmiany zrobione od ostatniego zapisu nie przepadają po cichu
        void ZmienZestaw(ZapisaneUstawienia z)
        {
            var moj = ZapisaneUstawienia.Lista().FirstOrDefault(x => x.Id == U.Zestaw); if (moj == null || !ZapisaneUstawienia.Rozne(U, moj.U)) { WczytajZestaw(z); return; }
            if (moj.Id == z.Id) { Pytanie(Tr("Wrócić do zapisanych ustawień") + " „" + z.Nazwa + "”? " + Tr("Zmiany zrobione od zapisu znikną."), Tr("Wróć do nich"), () => WczytajZestaw(z)); return; }
            Krag(Srodek(), Tr("Masz nowe zmiany:") + " " + moj.Nazwa, new List<(string, Action)> { (Tr("Zapisz i zmień"), () => { Zachowaj(moj, true); if (U.Zestaw == moj.Id) WczytajZestaw(z); }), (Tr("Zmień bez zapisu"), () => WczytajZestaw(z)) }, true, "o-dodaj", "o-otworz");
        }
        void WczytajZestaw(ZapisaneUstawienia z) => ZmienUstawienia(z.U, z.Id, z.Nazwa, z.OddajKlatke);
        // najpierw możliwości komputera, potem podstawowy wygląd (właściciel 2026-12-27)
        void PrzywrocDomyslne()
        {
            Powiedz(Tr("Sprawdzam ten komputer…")); ThreadPool.QueueUserWorkItem(_ =>
            {
                Komputer k; try { k = Komputer.Rozpoznaj(); } catch (Exception ex) { Dziennik.Blad(ex, "komputer"); k = new Komputer(); }
                Dispatcher.BeginInvoke(new Action(() => { if (!zamyka) PytajODomyslne(k); }));
            });
        }
        void PytajODomyslne(Komputer k)
        {
            int moc = k.Karta == "" ? Komputer.Sredni : k.Moc; var moj = ZapisaneUstawienia.Lista().FirstOrDefault(x => x.Id == U.Zestaw);
            void Ustaw(bool odNowa) { if (U.DobraneDla != "*" && k.Karta != "") U.DobraneDla = k.Podpis; var u = ZapisaneUstawienia.Domyslne(U, odNowa, moc); if (odNowa) u.Listwa = Wszystko.Where(r => r.Pasek && r.Program).Select(r => r.Id).ToList(); ZmienUstawienia(u, "", Tr("Domyślne, ruch dobrany do komputera"), null); }
            var l = new List<(string, Action)> { (Tr("Wygląd i działanie"), () => Pytanie(Tr("Przywrócić podstawowy wygląd, dźwięki i ruch dobrany do komputera? Twoje planety, skróty i ulubione zostaną."), Tr("Przywróć"), () => Ustaw(false))), (Tr("Wszystko od nowa"), () => Pytanie(Tr("Ustawić cały Orbit jak na początku? Zniknie też Twoje układanie: planety, skróty i ulubione. Programy, pliki i zapisane ustawienia zostaną."), Tr("Od nowa"), () => Ustaw(true))) }; var rys = new List<string> { "u-odnowa", "u-odnowa" };
            if (moj == null || ZapisaneUstawienia.Rozne(U, moj.U)) { l.Add((Tr("Najpierw zapisz obecne"), () => ZapiszPodReka(moj))); rys.Add("o-dodaj"); }
            Krag(Srodek(), Tr("Co przywrócić?"), l, true, rys.ToArray());
        }
        void ZmienUstawienia(Uklad nowe, string noweId, string nazwa, Action przed)
        {
            var dawne = ZapisaneUstawienia.Zrzut(U); var id = U.Zestaw; byte[] kl = null; try { if (File.Exists(FilmTla.Klatka)) kl = File.ReadAllBytes(FilmTla.Klatka); } catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException) { Dziennik.Blad(ex, "film tła"); }
            przed?.Invoke(); Zastosuj(nowe, noweId); if (meldunek?.Tytul == Tr("Ustawienia zapisane")) meldunek.Zamknij();   // „Cofnij” nie czeka w kolejce
            Melduj(Meldunki.Gotowe, Tr("Ustawienia zmienione"), nazwa, Tr("Cofnij"), () => { try { if (kl != null) File.WriteAllBytes(FilmTla.Klatka, kl); } catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException) { Dziennik.Blad(ex, "film tła"); } Zastosuj(ZapisaneUstawienia.ZeZrzutu(dawne), id); Zrobione(Tr("Jest jak było")); });
        }
        // wszystko, co przy zwykłej zmianie robi każde ustawienie osobno
        void Zastosuj(Uklad nowe, string id)
        {
            bool zwykle = U.ZwykleOkna, pad = U.Pad; film?.Zamknij(); film = null; ZapisaneUstawienia.Przepisz(ZapisaneUstawienia.ZeZrzutu(ZapisaneUstawienia.Zrzut(nowe)), U); U.Zestaw = id;
            Zestaw.Realne = U.ObrazkiRealne; Czytnik.Ukryte = U.UkrytePliki; TloKosmosu.ZapomnijWlasne(); TloKosmosu.Start(U.Tlo, U.TloPlik); Dzwiek.Glosnosc = U.Dzwieki; BlaskPrzyciskow.Stoi = RuchuNieMa; KulaCentralna.Zapomnij();
            KursorOrbita.Zywe = false; KursorOrbita.UstawWielkosc(Math.Max(0, Math.Min(2, U.KursorWielkosc))); KursorOrbita.Wlacz(U.Kursor); KursorOrbita.WlaczWWindows(U.KursorWindows); KursorOrbita.Zywe = Rusza("kursor");
            listaIkon.Clear(); ikonyTla.Clear(); foreach (var r in Wszystko.Concat(dyski)) r.Ikona = null; gdzie.Clear(); if (zL != null) { zL.Wszystkie = zP.Wszystkie = null; }
            droga.Clear(); w = new Widok(); szukaj.Text = ""; PierwszeGrupy(); Odnow(); if (zwykle != U.ZwykleOkna) { if (U.ZwykleOkna) Wylacz(); else Wlacz(); } if (przestrzen != null) Usypianie.Ustaw(U.Usypia); UstawOknaRogow(); PokazLampki(); WlaczPodklad(); if (pad != U.Pad) WlaczPada(); Wczytaj(); if (!pad && U.Pad) DrugiPad(() => { });
        }
    }
}
