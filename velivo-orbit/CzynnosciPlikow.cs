using System;
using System.Collections.Generic;
using System.Collections.Specialized;
using System.IO;
using System.Linq;
using System.Threading;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Threading;
using static Velivo.Jezyk;

namespace VelivoOrbit
{
    // 📋 podstawowe czynności na plikach i folderach, te same w menu każdej kuli i w zarządcy (właściciel 2026-12-25: „podstawowe rzeczy jak w Windows powinny być”): kopiuj, wytnij, wklej, kopiuj do…, przenieś do…, zmień nazwę, do kosza, informacje.
    // Schowek jest wspólny z Windows: skopiowane w Orbicie wkleja się w Eksploratorze i odwrotnie. Kopiowanie idzie w tle, po kolei, a postęp widać na przycisku zarządcy w Sterach
    sealed partial class Okno
    {
        readonly Queue<Kopiowanie> kopieCzekaja = new Queue<Kopiowanie>(); Kopiowanie trwa; DispatcherTimer kopiaZ; double tempoKopii; long bylo; int byloKiedy; string byloDo; bool zgodaZamkniecia;

        static bool NaDysku(string p) => p != null && p.Length > 3 && (p[1] == ':' || p.StartsWith(@"\\", StringComparison.Ordinal));
        // „W Orbicie” - to, co zmienia tylko układ kul, a nie plik na dysku
        List<(string, Action)> MenuPlikow(List<string> l, bool folder, Point p, Action otworz, List<(string, Action)> wOrbicie = null, Rzecz r = null)
        {
            bool jeden = l.Count == 1; var m = new List<(string, Action)> { (Tr("Otwórz"), otworz) }; if (jeden && r == null && !folder) r = new Rzecz { Id = l[0].ToLowerInvariant(), Nazwa = new[] { ".lnk", ".url", ".exe" }.Contains(Path.GetExtension(l[0]).ToLowerInvariant()) ? Path.GetFileNameWithoutExtension(l[0]) : Path.GetFileName(l[0]), Otworz = l[0] };
            if (!jeden) m.Clear(); else { if (JakiPlik(r) != Rodzaj.Nic) m.Add((Tr("Zobacz bez otwierania"), () => Zobacz(r))); if (r != null && Archiwum.Jest(r)) m.Add((Tr("Rozpakuj"), () => RozpakujMenu(r))); }
            if ((!jeden || r == null || !Archiwum.Jest(r)) && l.All(x => x.Length > 3 && Path.GetDirectoryName(x) != null)) m.Add((Tr("Spakuj"), () => Spakuj(l)));
            if (folder || l.Any(DoBiblioteki) || !jeden && l.Any(x => Path.GetExtension(x) == "")) m.Add((Tr("Do biblioteki"), () => DoBibliotekiZMenu(l)));
            m.Add((Tr("Kopiuj"), () => DoSchowka(l, false))); m.Add((Tr("Wytnij"), () => DoSchowka(l, true))); if (jeden && folder && WSchowku()) m.Add((Tr("Wklej tutaj"), () => Wklej(l[0]))); m.Add((Tr("Kopiuj do…"), () => DokadPliki(l, false))); m.Add((Tr("Przenieś do…"), () => DokadPliki(l, true)));
            if (jeden) m.Add((Tr("Zmień nazwę"), () => ZmienNazwePliku(l[0]))); m.Add((Tr("Do kosza"), () => WyrzucPliki(l))); m.Add((Tr("Informacje"), () => Informacje(l)));
            if (w.T != Typ.Zarzadca) m.Add((Tr("Zarządca plików"), () => { if (folder) OtworzZarzadce(l[0]); else OtworzZarzadce(Path.GetDirectoryName(l[0]), l[0]); }));
            if (jeden) { var na = r ?? new Rzecz { Id = l[0].ToLowerInvariant(), Nazwa = Path.GetFileName(l[0]), Otworz = l[0], Folder = true }; m.Insert(1, (Tr("Dodaj na planetę"), () => ZmienKrag(na))); }   // od razu na wierzchu, także w zarządcy (właściciel 2026-12-25: skrót z pulpitu dawało się dodać tylko przez ulubione)
            if (wOrbicie?.Count > 0) m.Add((Tr("W Orbicie"), () => Krag(p, jeden ? Path.GetFileName(l[0]) : "", wOrbicie))); if (jeden) m.Add((Tr("Więcej opcji"), () => WiecejOpcji(l[0], Path.GetFileName(l[0]), p))); return m;
        }
        // menu kuli, która jest plikiem albo folderem: najpierw to, co w Windows, układ kul w jednym „W Orbicie” (zdejmowanie stąd, gdzie leży, jest od razu na wierzchu, bo schowanego nikt nie znajdował - właściciel 2026-12-28); program i dysk dostają tylko zarządcę
        static readonly string[] _wOrbicie = { "Dodaj do ulubionych", "Połóż na środku", "Zmień nazwę", "Usuń skrót", "Na księżyc", "Przypnij tutaj", "Wróć na listę", "Usuń z listy", "Gdzie leży" }, _zastapione = { "Otwórz", "Zobacz bez otwierania", "Rozpakuj", "Spakuj", "Więcej opcji", "Do kosza", "Przełóż" };
        List<(string, Action)> MenuNaDysku(Rzecz r, List<(string t, Action a)> l, string plik, bool zFolderu, Point p)
        {
            if (r.Id.StartsWith("sys:", StringComparison.Ordinal)) return l; if (r.Folder && r.Otworz.Length == 3 && r.Otworz[1] == ':') { if (WSchowku()) l.Insert(1, (Tr("Wklej tutaj"), () => Wklej(r.Otworz))); l.Add((Tr("Informacje"), () => Informacje(new List<string> { r.Otworz }))); l.Add((Tr("Zarządca plików"), () => OtworzZarzadce(r.Otworz))); return l; }
            if (r.Program && !zFolderu) { if (NaDysku(plik)) l.Add((Tr("Zarządca plików"), () => OtworzZarzadce(Path.GetDirectoryName(plik), plik))); return l; } if (!NaDysku(r.Otworz)) return l;
            var orb = new HashSet<string>(_wOrbicie.Select(x => Tr(x))); var bez = new HashSet<string>(_zastapione.Select(x => Tr(x))); var m = MenuPlikow(new List<string> { r.Otworz }, r.Folder, p, l[0].a, l.Where(x => orb.Contains(x.t)).ToList(), r); m.InsertRange(1, l.Where(x => !orb.Contains(x.t) && !bez.Contains(x.t))); return m;
        }
        internal void MenuPusteObok(Bok s, Point p)
        {
            zTu = s; var l = new List<(string, Action)>(); if (s.Folder != null) { var f = s.Folder; if (WSchowku()) l.Add((Tr("Wklej"), () => Wklej(f))); l.Add((Tr("Nowy folder"), NowyObok)); l.Add((Tr("Zaznacz wszystko"), ZaznaczWszystko)); l.Add((Tr("Folder wyżej"), () => Wyzej(s))); } l.Add((Tr("Odśwież"), PoPlikach)); Krag(p, s.Folder == null ? Tr("Miejsca") : NazwaFolderu(s.Folder), l);
        }

        // ---------- schowek Windows ----------
        static bool WSchowku() { try { return Clipboard.ContainsFileDropList(); } catch (System.Runtime.InteropServices.ExternalException) { return true; } }   // zajęty: lepiej pokazać „Wklej” i spróbować
        void DoSchowka(List<string> l, bool wytnij, int proba = 0)
        {
            try { var c = new StringCollection(); c.AddRange(l.ToArray()); var d = new DataObject(); d.SetFileDropList(c); d.SetData("Preferred DropEffect", new MemoryStream(new byte[] { (byte)(wytnij ? 2 : 5), 0, 0, 0 })); Clipboard.SetDataObject(d, true); Dzwiek.Graj("odlozenie"); Powiedz(Tr(wytnij ? "Wycięte. Przeniesie się, gdy wybierzesz „Wklej”: " : "Skopiowane. Teraz wybierz „Wklej” tam, gdzie ma być: ") + CoTo(l)); }
            catch (System.Runtime.InteropServices.ExternalException ex) { if (proba > 8) { Dziennik.Blad(ex, "schowek"); Powiedz(Tr("Nie udało się skopiować. Spróbuj jeszcze raz.")); return; } Potem(120, () => DoSchowka(l, wytnij, proba + 1)); }
        }
        void Wklej(string dokad, int proba = 0)
        {
            try
            {
                if (!Clipboard.ContainsFileDropList()) { Powiedz(Tr("W schowku nie ma plików")); return; } var l = Clipboard.GetFileDropList().Cast<string>().ToList(); bool wytnij = false; if (Clipboard.GetDataObject()?.GetData("Preferred DropEffect") is MemoryStream m) { m.Position = 0; int e = m.ReadByte(); wytnij = (e & 2) != 0 && (e & 1) == 0; }
                KopiujDo(l, dokad, wytnij, () => { if (wytnij) try { Clipboard.Clear(); } catch (System.Runtime.InteropServices.ExternalException) { } });   // wycięte wkleja się tylko raz
            }
            catch (System.Runtime.InteropServices.ExternalException ex) { if (proba > 8) { Dziennik.Blad(ex, "schowek"); Powiedz(Tr("Schowek jest zajęty. Spróbuj jeszcze raz.")); return; } Potem(120, () => Wklej(dokad, proba + 1)); }
        }
        static void Potem(int ms, Action a) { var z = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(ms) }; z.Tick += (s, e) => { z.Stop(); a(); }; z.Start(); }
        static string CoTo(ICollection<string> l) => l.Count == 1 ? Path.GetFileName(l.First()) : Tr("rzeczy: ") + l.Count;

        // „Kopiuj do…”: dysk, folder, podfolder i przycisk „Kopiuj tutaj”
        void DokadPliki(List<string> l, bool przenies) => Wejdz(new Widok { T = Typ.Folder, Tytul = Tr(przenies ? "Dokąd przenieść?" : "Dokąd skopiować?"), Kazdy = true, Cel = true, Tak = Tr(przenies ? "Przenieś tutaj" : "Kopiuj tutaj"), Wybor = f => { if (!f.Folder) return; while (droga.Count > 0 && w.Kazdy) w = droga.Pop(); Rysuj(null, true); KopiujDo(l, f.Otworz, przenies); } }, null);

        // ---------- kopiowanie ----------
        // sprawdzenie idzie w tle, bo uśpiony dysk budzi się kilka sekund; pytanie tylko wtedy, gdy coś o tej nazwie już tam leży
        internal void KopiujDo(List<string> l, string dokad, bool przenies, Action zgoda = null) => ThreadPool.QueueUserWorkItem(_ =>
        {
            string zle; List<string> zaj = null; try { zle = Kopiowanie.Wolno(l, dokad, przenies); if (zle == null) zaj = Kopiowanie.Zajete(l, dokad); } catch (Exception ex) { Dziennik.Blad(ex, "kopiowanie"); zle = Tr("Nie udało się: ") + ex.Message; }
            Dispatcher.BeginInvoke(new Action(() =>
            {
                if (zle != null) { Powiedz(zle); return; } void Rob(GdyJest g) { zgoda?.Invoke(); kopieCzekaja.Enqueue(new Kopiowanie(l, dokad, przenies, g)); if (trwa != null) Powiedz(Tr("W kolejce: zacznę, gdy skończę poprzednie")); Nastepne(); }
                if (zaj.Count == 0) { Rob(GdyJest.Pomin); return; }
                Krag(Srodek(), zaj.Count == 1 ? Tr("To już tam jest: ") + zaj[0] : Tr("Tyle rzeczy już tam jest: ") + zaj.Count, new List<(string, Action)> { (Tr("Zostaw oba"), () => Rob(GdyJest.Oba)), (Tr("Pomiń"), () => Rob(GdyJest.Pomin)), (Tr("Zastąp"), () => Rob(GdyJest.Zastap)) });
            }));
        });
        void Nastepne()
        {
            if (trwa != null || kopieCzekaja.Count == 0) return; var k = trwa = kopieCzekaja.Dequeue(); tempoKopii = 0; bylo = 0; byloKiedy = Environment.TickCount; byloDo = null; Dzwiek.Graj("odlozenie"); new Thread(() => { try { k.Wykonaj(); } catch (Exception ex) { Dziennik.Blad(ex, "kopiowanie"); k.Blad = ex.Message; } Dispatcher.BeginInvoke(new Action(() => Skonczone(k))); }) { IsBackground = true, Name = "Velivo-kopiowanie" }.Start();
            if (kopiaZ == null) { kopiaZ = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(250) }; kopiaZ.Tick += Dziennik.Pewnie(PokazPostep); } kopiaZ.Start(); if (w.T == Typ.Zarzadca && nakladka.Visibility != Visibility.Visible) Rysuj(null, false); else PokazPostep();
        }
        internal double PostepKopii => trwa == null ? -1 : trwa.Razem > 0 ? Math.Min(1, (double)Interlocked.Read(ref trwa.Zrobione) / trwa.Razem) : trwa.Plikow > 0 ? (double)trwa.Gotowych / trwa.Plikow : 0;
        void PokazPostep()
        {
            double p = PostepKopii; dolny.Postep(p); listwa?.Postep(p); var k = trwa; if (k == null) return; int te = Environment.TickCount; long z = Interlocked.Read(ref k.Zrobione); double dt = unchecked(te - byloKiedy) / 1000.0; if (dt >= 0.9) { double v = Math.Max(0, z - bylo) / dt; tempoKopii = tempoKopii == 0 ? v : tempoKopii + (v - tempoKopii) * 0.3; bylo = z; byloKiedy = te; }
            if (w.T != Typ.Zarzadca || zProc == null) return; if (zPier != null) zPier.P = p; zProc.Text = k.Liczy ? "…" : (int)(p * 100) + "%"; zIle.Text = k.Liczy ? Tr("Liczę pliki") : KoszWindows.Rozmiar(z) + Tr(" z ") + KoszWindows.Rozmiar(k.Razem); zTempo.Text = k.Konczy ? Tr("kończę") : tempoKopii < 1 ? "" : KoszWindows.Rozmiar((long)tempoKopii) + "/s";
            var cel = new[] { zP, zL }.FirstOrDefault(s => string.Equals(s.Folder, k.Dokad, StringComparison.OrdinalIgnoreCase)); if (cel?.Dol != null) { double s = tempoKopii < 1 || k.Liczy ? 0 : (k.Razem - z) / tempoKopii; cel.Dol.Text = s <= 0 ? k.Teraz : s < 90 ? Tr("Zostało ok. ") + Math.Max(1, (int)Math.Ceiling(s / 5) * 5) + Tr(" sekund") : Tr("Zostało ok. ") + (int)Math.Ceiling(s / 60) + Tr(" minut"); }
            if (k.TerazDo != byloDo) { byloDo = k.TerazDo; if (cel != null) Czytaj(cel); }   // kolejna rzecz już jest w celu
        }
        void ZatrzymajKopie() { if (trwa == null) return; trwa.Stop = true; Powiedz(Tr("Zatrzymuję…")); }
        void Skonczone(Kopiowanie k)
        {
            trwa = null; if (kopieCzekaja.Count == 0) kopiaZ.Stop(); dolny.Postep(-1); listwa?.Postep(-1); foreach (var (z, d) in k.Przeniesione) U.Przemianuj(z, d); if (k.Przeniesione.Count > 0) Zapisz(); int ile = k.Gotowych - k.Pominietych;
            if (k.Stop) { while (kopieCzekaja.Count > 0) kopieCzekaja.Dequeue(); Melduj(Meldunki.Nowe, Tr(k.Przenies ? "Przenoszenie zatrzymane" : "Kopiowanie zatrzymane"), Tr(k.Przenies ? "To, co nie przeszło w całości, zostało na starym miejscu" : "Skopiowane pliki zostają, oryginały są nietknięte")); }
            else if (k.Blad != null) Melduj(Meldunki.Blad, Tr(k.Przenies ? "Przenoszenie nieudane" : "Kopiowanie nieudane"), k.Blad, Tr("Szczegóły"), () => Pytanie(Tr("Nie udało się: ") + k.Blad, Tr("Dobrze"), () => { }, true));
            else if (k.Nieudane.Count > 0) { var n = k.Nieudane; Melduj(Meldunki.Blad, Tr(k.Przenies ? "Nie wszystko przeniesione" : "Nie wszystko skopiowane"), Tr("Nieudane: ") + n.Count + " · " + Path.GetFileName(n[0]), Tr("Szczegóły"), () => Pytanie(Tr(k.Przenies ? "Tego nie udało się przenieść:" : "Tego nie udało się skopiować:") + "\n" + string.Join("\n", n.Take(6)) + (n.Count > 6 ? "\n" + Tr("i jeszcze: ") + (n.Count - 6) : ""), Tr("Dobrze"), () => { }, true, 520, 0.036)); }
            else Melduj(Meldunki.Gotowe, Tr(k.Przenies ? "Przenoszenie wykonane" : "Kopiowanie wykonane"), (k.Skad.Length == 1 ? Path.GetFileName(k.Skad[0]) : Tr("rzeczy: ") + k.Skad.Length) + " · " + IleICzas(k) + (k.Pominietych > 0 ? Tr(", pominięte pliki: ") + k.Pominietych : ""), Tr("Pokaż"), () => PokazWZarzadcy(k.Dokad, k.TerazDo ?? Path.Combine(k.Dokad, Path.GetFileName(k.Skad[0]))));
            PoPlikach(); Nastepne();
        }
        // pliki się zmieniły: odświeża to, co na ekranie, i listę pulpitu
        internal void PoPlikach() { if (w.T == Typ.Zarzadca) { CzytajDyski(); Czytaj(zL); Czytaj(zP); if (nakladka.Visibility != Visibility.Visible) Rysuj(null, false); } else if (w.T == Typ.Folder && w.Sciezka != null) { wFolderach.Clear(); CzytajFolder(w); } else if (WLadowni && LadSzuka) Rysuj(null, false); SprawdzKosz(); zmiana.Stop(); zmiana.Start(); }

        // ---------- nazwa, kosz, informacje ----------
        void ZmienNazwePliku(string p) => Wpisz(Tr("Nowa nazwa"), Path.GetFileName(p), n => ThreadPool.QueueUserWorkItem(_ =>
        {
            string zle, nowa = Path.Combine(Path.GetDirectoryName(p), n.Trim().TrimEnd('.', ' ')); try { zle = _zajeteNazwy.Contains(n.Split('.')[0].Trim().ToLowerInvariant()) ? Tr("Windows nie pozwala na taką nazwę. Wpisz inną.") : Kopiowanie.ZmienNazwe(p, n); } catch (Exception ex) { Dziennik.Blad(ex, "zmiana nazwy"); zle = Tr("Nie udało się: ") + ex.Message; }
            Dispatcher.BeginInvoke(new Action(() => { if (zle != null) { Powiedz(zle); return; } U.Przemianuj(p, nowa); foreach (var v in droga.Concat(new[] { w })) if (v.T == Typ.Folder && v.Sciezka != null && (v.Sciezka.Equals(p, StringComparison.OrdinalIgnoreCase) || v.Sciezka.StartsWith(p + "\\", StringComparison.OrdinalIgnoreCase))) { v.Sciezka = nowa + v.Sciezka.Substring(p.Length); v.Tytul = NazwaFolderu(v.Sciezka); } if (wybranyL == p.ToLowerInvariant()) wybranyL = nowa.ToLowerInvariant(); foreach (var r in Wszystko) if (r.Otworz.Equals(p, StringComparison.OrdinalIgnoreCase)) { r.Otworz = nowa; r.Id = nowa.ToLowerInvariant(); r.Nazwa = Path.GetFileName(nowa); } Zapisz(); Dzwiek.Graj("odlozenie"); Zrobione(Tr("Nowa nazwa: ") + Path.GetFileName(nowa)); if (w.T == Typ.Zarzadca) foreach (var s in new[] { zL, zP }) if (s.Zazn.Remove(p)) s.Zazn.Add(nowa); PoPlikach(); if (w.T != Typ.Zarzadca && w.T != Typ.Folder) Rysuj(null, false); }));
        }), 200, Directory.Exists(p) ? -1 : Path.GetFileNameWithoutExtension(p).Length);
        // po: true = usunięte, false = użytkownik się rozmyślił albo się nie udało
        void WyrzucPliki(List<string> l, Action<bool> po = null) => ThreadPool.QueueUserWorkItem(_ =>
        {
            // pendrive i dysk sieciowy nie mają kosza - tam Windows kasuje od razu, więc pytanie mówi to wprost
            bool kosz = MaKosz(l[0]);
            Dispatcher.BeginInvoke(new Action(() => { bool tak = false; Pytanie((kosz ? Tr("Przenieść do kosza: ") : Tr("Na tym dysku nie ma kosza. Usunąć na zawsze: ")) + CoTo(l) + "?", Tr(kosz ? "Do kosza" : "Usuń na zawsze"), () => { tak = true; Wyrzuc(l, kosz, po); }); if (po != null) poZamknieciu = () => Dispatcher.BeginInvoke(new Action(() => { if (!tak) po(false); })); }));
        });
        static bool MaKosz(string p) { try { var d = Path.GetPathRoot(p); return !d.StartsWith(@"\\", StringComparison.Ordinal) && new DriveInfo(d).DriveType == DriveType.Fixed; } catch (ArgumentException) { return false; } }
        void Wyrzuc(List<string> l, bool kosz, Action<bool> po = null)
        {
            var h = new System.Windows.Interop.WindowInteropHelper(this).Handle; var t = new Thread(() =>
            {
                string b; try { b = Win.Usun(string.Join("\0", l), kosz, h); } catch (Exception ex) { Dziennik.Blad(ex, "kosz"); b = ex.Message; } var nie = b == null ? null : l.Where(Kopiowanie.Jest).ToList();
                Dispatcher.BeginInvoke(new Action(() => { if (b != null) Melduj(Meldunki.Blad, Tr("Usuwanie nieudane"), b); else if (kosz) Melduj(Meldunki.Kosz, Tr("Czarna dziura wciągnęła"), CoTo(l), Tr("Cofnij"), () => CofnijKosz(l)); else Melduj(Meldunki.Kosz, Tr("Usunięte na zawsze"), CoTo(l)); SprawdzKosz(); var id = new HashSet<string>(l.Where(x => nie == null || !nie.Contains(x)).Select(x => x.ToLowerInvariant())); Wszystko.RemoveAll(x => id.Contains(x.Id)); if (w.T == Typ.Folder) w.Tresc?.RemoveAll(x => id.Contains(x.Id)); if (w.T != Typ.Zarzadca) Rysuj(null, false); PoPlikach(); po?.Invoke(b == null); }));
            }) { IsBackground = true, Name = "Velivo-kosz" }; t.SetApartmentState(ApartmentState.STA); t.Start();
        }
        void Informacje(List<string> l)
        {
            var pyn = Pytanie(CoTo(l) + "\n" + Tr("Sprawdzam…"), Tr("Dobrze"), () => { }, true, 520, 0.04); ThreadPool.QueueUserWorkItem(_ =>
            {
                long raz = 0; int pl = 0, fo = 0; bool nie = false; var t = new List<string> { CoTo(l) }; string Nap() => Tr("Rozmiar: ") + KoszWindows.Rozmiar(raz) + (pl + fo > 1 ? "\n" + Tr("Pliki: ") + pl + Tr(", foldery: ") + fo : ""); int ost = Environment.TickCount; bool Jeszcze() => PresentationSource.FromVisual(pyn) != null; bool jest = true;
                void Licz(string p) { if (!jest) return; try { var a = File.GetAttributes(p); if ((a & FileAttributes.Directory) == 0) { raz += new FileInfo(p).Length; pl++; } else if ((a & FileAttributes.ReparsePoint) == 0) { fo++; foreach (var x in Directory.EnumerateFileSystemEntries(p)) Licz(x); } } catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException) { nie = true; } if (unchecked(Environment.TickCount - ost) > 400) { ost = Environment.TickCount; var n = string.Join("\n", t) + "\n" + Nap(); Dispatcher.Invoke(new Action(() => { jest = Jeszcze(); if (jest) pyn.Text = n; })); } }
                try { foreach (var x in l) Licz(x); if (l.Count == 1) { bool f = Directory.Exists(l[0]); t.Add(Tr("Zmienione: ") + File.GetLastWriteTime(l[0]).ToString("g")); t.Add(Tr("Utworzone: ") + File.GetCreationTime(l[0]).ToString("g")); if (f && l[0].Length <= 3) { t.Clear(); t.Add(l[0]); t.Add(Tr("Wolne miejsce: ") + KoszWindows.Rozmiar(Kopiowanie.Wolne(l[0]))); } } t.Add(Nap()); if (nie) t.Add(Tr("Części nie dało się odczytać")); var g = Path.GetDirectoryName(l[0]); if (g != null) t.Add(Tr("Leży tutaj: ") + g); } catch (Exception ex) { Dziennik.Blad(ex, "informacje"); t.Add(ex.Message); }
                Dispatcher.BeginInvoke(new Action(() => { if (Jeszcze()) pyn.Text = string.Join("\n", t); }));
            });
        }

        // zamknięcie Orbita w trakcie kopiowania: pyta raz
        bool PozwolZamknac() { if (trwa == null && !archTrwa || zgodaZamkniecia) { if (trwa != null) trwa.Stop = true; if (archTrwa) { archStop = true; archWatek?.Join(3000); } return true; } Pytanie(Tr(trwa == null ? "Pakowanie jeszcze trwa. Zatrzymać je i zamknąć Orbita?" : "Kopiowanie jeszcze trwa. Zatrzymać je i zamknąć Orbita?"), Tr("Zatrzymaj i zamknij"), () => { zgodaZamkniecia = true; Close(); }); return false; }
    }
}
