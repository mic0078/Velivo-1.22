using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Runtime.InteropServices;
using System.Threading;
using System.Windows;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;

namespace VelivoOrbit
{
    // 🔊 dźwięk jednego programu: czy gra i wyciszanie. Po pliku programu, nie po numerze procesu - przeglądarki grają z osobnego procesu
    static class GlosProgramu
    {
        [ComImport, Guid("77AA99A0-1BD6-484F-8BC7-2C654C9A9B6F"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        interface ISesje { void A(); void B(); [PreserveSig] int GetSessionEnumerator(out ISpis s); }
        [ComImport, Guid("E2F5BB11-0570-40CA-ACDD-3AA01277DEE8"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        interface ISpis { [PreserveSig] int GetCount(out int n); [PreserveSig] int GetSession(int i, [MarshalAs(UnmanagedType.IUnknown)] out object s); }
        [ComImport, Guid("bfb7ff88-7239-4fc9-8fa2-07c950be9c6d"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        interface ISesja { [PreserveSig] int GetState(out int s); void A1(); void A2(); void A3(); void A4(); void A5(); void A6(); void A7(); void A8(); void B1(); void B2(); [PreserveSig] int GetProcessId(out uint pid); }
        [ComImport, Guid("87CE5498-68D6-44E5-9215-6DA47EF883D8"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        interface IGlos { [PreserveSig] int SetMasterVolume(float v, ref Guid kto); [PreserveSig] int GetMasterVolume(out float v); [PreserveSig] int SetMute([MarshalAs(UnmanagedType.Bool)] bool t, ref Guid kto); [PreserveSig] int GetMute([MarshalAs(UnmanagedType.Bool)] out bool t); }

        [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)] struct Proces { internal uint Rozmiar, U, Id; internal IntPtr Sterta; internal uint Modul, Watki, Rodzic; internal int Waga; internal uint Flagi; [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 260)] internal string Plik; }
        [DllImport("kernel32.dll")] static extern IntPtr CreateToolhelp32Snapshot(uint co, uint pid);
        [DllImport("kernel32.dll", CharSet = CharSet.Unicode)] static extern bool Process32FirstW(IntPtr h, ref Proces p);
        [DllImport("kernel32.dll", CharSet = CharSet.Unicode)] static extern bool Process32NextW(IntPtr h, ref Proces p);
        [DllImport("kernel32.dll")] static extern bool CloseHandle(IntPtr h);
        internal static Dictionary<uint, uint> Rodzice() { var l = new Dictionary<uint, uint>(); var h = CreateToolhelp32Snapshot(2, 0); if (h == new IntPtr(-1)) return l; try { var p = new Proces { Rozmiar = (uint)Marshal.SizeOf(typeof(Proces)) }; for (bool jest = Process32FirstW(h, ref p); jest; jest = Process32NextW(h, ref p)) l[p.Id] = p.Rodzic; } finally { CloseHandle(h); } return l; }
        // ten sam plik programu albo silnik stron (msedgewebview2) uruchomiony przez niego - tak gra Velivo Przeglądarka
        internal static bool Nalezy(uint pid, string prog, ref Dictionary<uint, uint> rodzice)
        {
            for (int i = 0; i < 5 && pid != 0; i++) { var p = Win.PlikProcesu(pid); if (p.Equals(prog, StringComparison.OrdinalIgnoreCase)) return true; if (p.IndexOf("msedgewebview2", StringComparison.OrdinalIgnoreCase) < 0) return false; if (!(rodzice = rodzice ?? Rodzice()).TryGetValue(pid, out pid)) return false; } return false;
        }
        static List<(bool gra, IGlos g)> Sesje(string prog)
        {
            var l = new List<(bool, IGlos)>(); Dictionary<uint, uint> rodzice = null; foreach (var o in Sterowanie.NaWyjsciach(typeof(ISesje).GUID))
            {
                if (!(o is ISesje s) || s.GetSessionEnumerator(out var e) != 0 || e == null || e.GetCount(out int n) != 0) continue;
                for (int i = 0; i < n; i++) if (e.GetSession(i, out var x) == 0 && x is ISesja z && x is IGlos g && z.GetProcessId(out var pid) >= 0 && pid != 0 && Nalezy(pid, prog, ref rodzice)) l.Add((z.GetState(out int st) == 0 && st == 1, g));
            }
            return l;
        }
        [ComImport, Guid("C02216F6-8C67-4B5B-9D00-D008E73E0064"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        interface IMiernik { [PreserveSig] int GetPeakValue(out float p); }
        // czy naprawdę słychać inny program; narzędzia, które tylko przepuszczają dźwięk całego komputera, pomijane - inaczej podkład uciszałby sam siebie
        static readonly string[] _przepuszczaja = { "audiobalance", "audio balance", "velivosonic", "velivo sonic", "voicemeeter", "audiodg" }; static readonly uint ja = (uint)System.Diagnostics.Process.GetCurrentProcess().Id;
        // nagrywanie ekranu słucha całego komputera, więc jego miernik pokazuje naszą własną muzykę (właściciel 2026-12-24: nagranie wychodziło nieme). Te same programy odtwarzają też nagrane filmy, więc liczą się dopiero, gdy są wyraźnie głośniejsze od nas
        static readonly string[] _nagrywaja = { "snippingtool", "screenclippinghost", "screensketch", "gamebar", "bcastdvr", "obs64", "obs32", "sharex", "nvcontainer", "nvidia share", "nvidia overlay", "amdrsserv", "radeonsoftware", "bandicam", "camtasia", "camrecorder", "snagit", "xsplit", "streamlabs", "ffmpeg" };
        internal static bool SlychacInnych()
        {
            var l = new List<(uint pid, string plik, double p)>(); double nasz = 0; foreach (var o in Sterowanie.NaWyjsciach(typeof(ISesje).GUID))
            {
                if (!(o is ISesje s) || s.GetSessionEnumerator(out var e) != 0 || e == null || e.GetCount(out int n) != 0) continue;
                for (int i = 0; i < n; i++) if (e.GetSession(i, out var x) == 0 && x is ISesja z && x is IMiernik m && z.GetState(out int st) == 0 && st == 1 && m.GetPeakValue(out float p) == 0 && z.GetProcessId(out var pid) >= 0 && pid != 0) { if (pid == ja) nasz = Math.Max(nasz, p); else l.Add((pid, Win.PlikProcesu(pid).ToLowerInvariant(), p)); }
            }
            return sluch.Slychac(l, nasz, Environment.TickCount);
        }
        static readonly Sluch sluch = new Sluch();
        // miernik pokazuje jedną chwilę, więc cicha scena filmu wygląda jak koniec (właściciel 2026-12-24: „jak film się odtwarza, wraca podkład”). Program, który już było słychać i dalej odtwarza, trzyma ciszę do trzech minut; gdy skończy albo stanie, muzyka wraca jak zwykle
        internal sealed class Sluch
        {
            readonly Dictionary<uint, int> grali = new Dictionary<uint, int>();
            internal bool Slychac(List<(uint pid, string plik, double p)> aktywne, double nasz, int teraz)
            {
                bool jest = false; foreach (var pid in grali.Keys.Where(k => !aktywne.Any(x => x.pid == k)).ToList()) grali.Remove(pid);
                foreach (var (pid, plik, p) in aktywne)
                {
                    if (_przepuszczaja.Any(plik.Contains)) continue; bool nagrywa = _nagrywaja.Any(plik.Contains); if (p > 0.004 && (!nagrywa || p > nasz * 2.5)) { grali[pid] = teraz; jest = true; }
                    else if (grali.TryGetValue(pid, out int kiedy) && unchecked(teraz - kiedy) < (nagrywa ? 60000 : 180000)) jest = true;
                }
                return jest;
            }
        }
        // 0-100; -1 = program teraz nic nie gra, więc Windows nie ma czego ściszyć
        internal static int Glosnosc(string prog) { int n = -1; foreach (var (_, g) in Sesje(prog)) if (g.GetMasterVolume(out var v) == 0) n = Math.Max(n, (int)Math.Round(v * 100)); return n; }
        // wyciszony = cały; poziom zostaje zapamiętany w Windows, więc drugie kliknięcie przywraca dokładnie to, co było
        internal static bool Wyciszony(string prog) { var l = Sesje(prog); return l.Count > 0 && l.All(x => x.g.GetMute(out var m) == 0 && m); }
        internal static void Ustaw(string prog, int v) { var nikt = Guid.Empty; foreach (var (_, g) in Sesje(prog)) { g.SetMasterVolume(v / 100f, ref nikt); if (v > 0) g.SetMute(false, ref nikt); } }
        internal static bool Gra(string prog) => Sesje(prog).Any(x => x.gra);
        internal static bool Wycisz(string prog, bool tak) { var l = Sesje(prog); var nikt = Guid.Empty; bool ok = l.Count > 0; foreach (var (_, g) in l) ok &= g.SetMute(tak, ref nikt) == 0; return ok; }
    }

    // 🎬 satelita z filmem na żywo (właściciel 2026-12-23). Windows nie rysuje zminimalizowanych okien, więc program, w którym leci film, chowa się pod Kosmosem zamiast się minimalizować:
    // gra dalej, a jego obraz trafia do kuli. To samo wszędzie, gdzie ten program ma swoją kulę: ulubione, planety, „Otwarte” - także gdy użytkownik tylko wrócił do Kosmosu. Obrazy tylko, gdy Kosmos jest na wierzchu: tyle klatek, ile ma film, i tyle punktów, ile ma kula (właściciel 2026-12-27); nieruchomy obraz odświeża się raz na sekundę
    sealed partial class Okno
    {
        const int BokZ = 280, NajBokZ = 640; static readonly string[] _odtwarzacze = { "odtwarzacz", "vlc", "mpc-", "mpv", "potplayer", "kodi", "jellyfin", "plex", "media.player", "wmplayer" };
        [DllImport("user32.dll")] static extern int SetWindowRgn(IntPtr h, IntPtr r, bool rysuj);
        [DllImport("gdi32.dll")] static extern IntPtr CreateRectRgn(int a, int b, int c, int d);
        [DllImport("gdi32.dll")] static extern int CombineRgn(IntPtr w, IntPtr a, IntPtr b, int jak);
        [DllImport("gdi32.dll")] static extern bool DeleteObject(IntPtr h);
        [DllImport("user32.dll")] static extern bool GetWindowRect(IntPtr h, out Przestrzen.Prostokat r);
        [DllImport("dwmapi.dll")] static extern int DwmFlush();
        readonly HashSet<IntPtr> naZywo = new HashSet<IntPtr>(), odlozone = new HashSet<IntPtr>(); bool szukaFilmu;   // odłożone przyciskiem zostają satelitą także po zatrzymaniu filmu
         readonly Dictionary<IntPtr, WriteableBitmap> zyweObrazy = new Dictionary<IntPtr, WriteableBitmap>();
        volatile (IntPtr h, int bok)[] zyweTeraz = new (IntPtr, int)[0]; Thread zywe; readonly AutoResetEvent zyweStart = new AutoResetEvent(false); bool odsloniete; 

        // część punktów, które się zmieniły między dwoma obrazami
        internal static double Zmiana(int[] a, int[] b) { if (a == null || b == null || a.Length != b.Length) return 0; int n = 0, z = 0; for (int i = 0; i < a.Length; i += 5) { n++; int x = a[i], y = b[i]; if (Math.Abs((x & 255) - (y & 255)) + Math.Abs((x >> 8 & 255) - (y >> 8 & 255)) + Math.Abs((x >> 16 & 255) - (y >> 16 & 255)) > 24) z++; } return n == 0 ? 0 : (double)z / n; }
        static bool Nadaje(string prog) { var n = Win.Plik(prog).ToLowerInvariant(); if (_odtwarzacze.Any(n.Contains)) return true; try { return GlosProgramu.Gra(prog); } catch (Exception ex) when (ex is COMException || ex is InvalidCastException) { return false; } }   // bez karty dźwiękowej Windows nie ma czego podać
        // film = obraz stale się rusza, a program gra dźwięk albo jest odtwarzaczem; przewijany tekst albo migający kursor to nie film
        static bool Film(IntPtr h, string prog, out int[] obraz)
        {
            var a = Podglad.Zlap(h, BokZ); obraz = a; if (a == null || !Nadaje(prog)) return false; for (int i = 0; i < 3; i++) { Thread.Sleep(150); var b = Podglad.Zlap(h, BokZ); if (Zmiana(a, b) < 0.03) return false; obraz = a = b; }
            return true;
        }

        // programy schowane pod Kosmosem, w których coś leci: co 3 sekundy, tylko te z dźwiękiem albo odtwarzacze
        void SzukajFilmow()
        {
            klatkaFilmu = U.Filmy == 0 ? 33 : 66; if (BezFilmow) { if (naZywo.Count > 0) FilmyStoja(); return; } if (szukaFilmu || !IsActive || zamyka || FilmStoi) return; var b = przestrzen?.Biezacy ?? IntPtr.Zero; var l = OtwarteTutaj().Where(x => x.h != b && !naZywo.Contains(x.h) && !WRogu(x.h) && !Przypiety(x.h) && Win.Widoczne(x.h)).ToList(); if (l.Count == 0) { if (naZywo.Count == 0) Odslon(false); return; } szukaFilmu = true;
            ThreadPool.QueueUserWorkItem(_ =>
            {
                var mam = new List<(IntPtr h, int[] p)>(); bool nadaje = false; try { foreach (var g in l.GroupBy(x => x.prog)) { if (!Nadaje(g.Key)) continue; if (!nadaje) { nadaje = true; Dispatcher.Invoke(() => Odslon(true)); } foreach (var x in g) if (Film(x.h, x.prog, out var p)) mam.Add((x.h, p)); } } catch (Exception ex) { Dziennik.Blad(ex, "film na żywo"); }
                Dispatcher.BeginInvoke(new Action(() => { szukaFilmu = false; if (!nadaje) Odslon(naZywo.Count > 0); if (mam.Count == 0 || zamyka || BezFilmow) return; foreach (var (h, p) in mam) { naZywo.Add(h); Namaluj(h, p); } OdswiezZywe(); if (ciagniete == null && nakladka.Visibility != Visibility.Visible) PokazZwiniete(false); }));
            });
        }

        internal static readonly string[] JakieFilmy = { "płynne", "15 klatek na sekundę", "bez ruchu" }; bool BezFilmow => !Rusza("filmy"); static volatile int klatkaFilmu = 33;
        void UstawFilmy(int i) { U.Filmy = i; klatkaFilmu = i == 0 ? 33 : 66; WybranyRuch("filmy"); }
        // ruchoma zawartość wyłączona: kule wracają do ikon, a programy odłożone na orbitę zwijają się naprawdę, więc grają dalej bez żadnej naszej pracy
        void FilmyStoja()
        {
            if (naZywo.Count == 0) return; foreach (var h in naZywo.ToList()) { bool orbita1 = odlozone.Contains(h); Koniec(h); if (orbita1) Win.Zwin(h); } Odslon(false); OdswiezZywe(); if (ciagniete == null && nakladka.Visibility != Visibility.Visible) PokazZwiniete(true);
        }

        int klikZwin;   // kiedy kliknięto „Zwiń”: do dziennika, gdy lot się spóźnia
        // przycisk w oprawie: od razu Kosmos, potem decyzja, czy program ma grać dalej pod spodem, czy się zminimalizować; z pary zostaje drugi program
        internal void NaOrbite(IntPtr h)
        {
            int klik = Environment.TickCount; Dzwiek.Graj("powrot"); if (EkranOkna(h) != null) { Win.Zwin(h); return; } bool pin = Przypiety(h); Odslon(true); var r = przestrzen.Pole(h); var drugi = pin ? IntPtr.Zero : przestrzen.ZwinZPary(h); if (!MozeLeciec) { if (drugi != IntPtr.Zero) IdzDo(drugi); else if (!pin) DoKregowBezTunelu(); ZwinTeraz(h); return; }
            // najpierw obraz okna, potem Kosmos z tym obrazem w tym samym miejscu - i dopiero wtedy lot
            ThreadPool.QueueUserWorkItem(_ => { ImageSource o = null; try { o = DoLotu(Zlap(h, r)); } catch (Exception ex) { Dziennik.Blad(ex, "obraz okna"); } Dispatcher.BeginInvoke(new Action(() => { if (zamyka || przestrzen == null) return; ZapamietajLot(h, o); klikZwin = klik; bool nad = drugi != IntPtr.Zero || pin && !WidacKosmos; if (ObaTeraz && !nad && !pin) { zwijany = h; DoKregowBezTunelu(); UpdateLayout(); Wystartuj(h, NaPlotnie(r), false, false); PokazZwiniete(false); ZwinTeraz(h); return; } zwijany = nad ? IntPtr.Zero : h; Wystartuj(h, NaPlotnie(r), false, nad); if (drugi != IntPtr.Zero) IdzDo(drugi); else if (!pin) { DoKregowBezTunelu(); PokazZwiniete(false); } ZwinTeraz(h); })); });
        }
        void DoKregowBezTunelu() { bezTunelu = true; try { DoKregow(true); } finally { bezTunelu = false; } }
        void ZwinTeraz(IntPtr h)
        {
            var prog = Win.Program(h); bool rusza = !BezFilmow;
            ThreadPool.QueueUserWorkItem(_ =>
            {
                bool film = false; int[] p = null; try { if (rusza) film = Film(h, prog, out p); else p = Podglad.Zlap(h, BokZ); } catch (Exception ex) { Dziennik.Blad(ex, "obraz okna"); }
                Dispatcher.BeginInvoke(new Action(() =>
                {
                    if ((przestrzen?.Biezacy ?? IntPtr.Zero) == h) { if (zwijany == h) zwijany = IntPtr.Zero; return; }   // w tej chwili ktoś już do niego wrócił
                    if (p != null) pamiecOkien[h] = Podglad.Obraz(p, BokZ); if (film) { zwijany = zwijany == h ? IntPtr.Zero : zwijany; odlozone.Add(h); naZywo.Add(h); Namaluj(h, p); PokazZwiniete(false); OdswiezZywe(); return; }
                    Odslon(naZywo.Count > 0); Win.Zwin(h); var t = new DispatcherTimer(DispatcherPriority.Normal) { Interval = TimeSpan.FromMilliseconds(50) }; int ile = 0; t.Tick += (s, e) => { if (Win.Zwiniete(h) || ++ile > 35) { t.Stop(); if (zwijany == h) zwijany = IntPtr.Zero; } PokazZwiniete(false); }; t.Start();
                }));
            });
        }
        // false = karta jeszcze rysuje poprzednią klatkę, więc ta przepada. WritePixels czekałoby na nią bez końca, a z nim całe okno (właściciel 2026-12-27: film w kuli, otwierany program i „Velivo Orbit nie odpowiada”)
        bool Namaluj(IntPtr h, int[] p)
        {
            int bok = (int)Math.Sqrt(p.Length); bool inny = zyweObrazy.TryGetValue(h, out var b) && b.PixelWidth != bok; if (b == null || inny) zyweObrazy[h] = b = new WriteableBitmap(bok, bok, 96, 96, PixelFormats.Bgr32, null);
            if (!b.TryLock(new Duration(TimeSpan.Zero))) return false; try { for (int y = 0; y < bok; y++) Marshal.Copy(p, y * bok, IntPtr.Add(b.BackBuffer, y * b.BackBufferStride), bok); b.AddDirtyRect(new Int32Rect(0, 0, bok, bok)); } finally { b.Unlock(); } if (inny) OdswiezZywe(); return true;   // przy innej wielkości kule biorą nowy obraz
        }

        // przeglądarki przestają rysować okno zasłonięte w całości; okno z wyciętym jednym punktem w rogu niczego dla nich nie zasłania
        void Odslon(bool tak)
        {
            if (!tak && (!odsloniete || rogi.Count > 0 && !zamyka)) return; var h = new WindowInteropHelper(this).Handle; if (h == IntPtr.Zero) return; odsloniete = tak; UstawObszar();
        }
        // kształt okna Orbita: bez jednego punktu w rogu, gdy widać żywe okna, i z otworami na programy z drugiego pulpitu, gdy Kosmos zajmuje tylko połowę ekranu
        List<Przestrzen.Prostokat> otwory = new List<Przestrzen.Prostokat>(), jeszcze = new List<Przestrzen.Prostokat>(); List<IntPtr> okna = new List<IntPtr>(); string obszar = ""; int jeszczeKlatek;
        // Otwór po programie, który dalej stoi pod spodem, zasklepia się dopiero, gdy Kosmos jest w tym miejscu narysowany; inaczej na mgnienie widać było jego dawny obraz (nagrania właściciela 2026-12-29)
        void PrzytrzymajOtwory(List<IntPtr> przedtem)
        {
            if (przestrzen == null) { jeszcze.Clear(); return; } var l = przedtem.Zip(otwory, (h, q) => (h, q)).Where(x => !okna.Contains(x.h) && Win.Widoczne(x.h) && !Win.Zwiniete(x.h) && przestrzen.Odslonieta(x.h)).Select(x => x.q).ToList(); if (l.Count == 0) return;
            jeszcze = l; jeszczeKlatek = 0; CompositionTarget.Rendering -= Zasklep; CompositionTarget.Rendering += Zasklep;
        }
        void Zasklep(object s, EventArgs e) { if (++jeszczeKlatek < 4 && jeszcze.Count > 0) return; CompositionTarget.Rendering -= Zasklep; jeszcze.Clear(); UstawObszar(); }
        void UstawObszar()
        {
            var h = new WindowInteropHelper(this).Handle; if (h == IntPtr.Zero || !GetWindowRect(h, out var r) || r.W < 2 || r.H < 2) return; var dziury = otwory.Concat(jeszcze).ToList(); var nowy = !odsloniete && dziury.Count == 0 ? "" : odsloniete + "," + r.L + "," + r.T + "," + r.W + "," + r.H + string.Concat(dziury.Select(q => ";" + q.L + "," + q.T + "," + q.R + "," + q.B)); if (nowy == obszar) return; obszar = nowy; if (nowy == "") { SetWindowRgn(h, IntPtr.Zero, true); Odmaluj(h); return; }
            var a = CreateRectRgn(0, 0, r.W, r.H); void Bez(IntPtr b) { CombineRgn(a, a, b, 4); DeleteObject(b); } if (odsloniete) Bez(CreateRectRgn(0, r.H - 1, 1, r.H)); foreach (var q in dziury) Bez(CreateRoundRectRgn(q.L - r.L, q.T - r.T, q.R - r.L + 1, q.B - r.T + 1, 18, 18)); if (SetWindowRgn(h, a, true) == 0) DeleteObject(a); Odmaluj(h);   // po udanym ustawieniu wycinek należy do Windows
        }
        // miejsce po otworze trzeba narysować od nowa, inaczej zostaje w nim to, co było pod spodem
        static void Odmaluj(IntPtr h) => RedrawWindow(h, IntPtr.Zero, IntPtr.Zero, 0x1 | 0x4); [DllImport("user32.dll")] static extern bool RedrawWindow(IntPtr h, IntPtr r, IntPtr obszar, uint co);
        // program wrócił na wierzch, zamknął się albo naprawdę się zminimalizował - to już nie satelita na żywo
        void UaktualnijZywe()
        {
            if (naZywo.Count == 0) return; var b = przestrzen?.Biezacy ?? IntPtr.Zero; foreach (var h in naZywo.Where(h => h == b || !Win.Widoczne(h)).ToList()) { if (Win.Zwiniete(h) && zyweObrazy.TryGetValue(h, out var o)) { var k = new WriteableBitmap(o); k.Freeze(); pamiecOkien[h] = k; } Koniec(h); }
            if (naZywo.Count == 0) Odslon(false);
        }
        void Koniec(IntPtr h) { naZywo.Remove(h); odlozone.Remove(h); zyweObrazy.Remove(h); }
        // kule, które w tej chwili pokazują film; reszta czasu wątek śpi
        void OdswiezZywe()
        {
            UaktualnijZywe(); PasekBezOrbity(); var l = new Dictionary<IntPtr, int>(); double sk = PresentationSource.FromVisual(this)?.CompositionTarget?.TransformToDevice.M11 ?? 1; foreach (var k in pole.Children.OfType<Kolo>())
            {
                if (k.H == IntPtr.Zero && k.R == null) continue; var h = naZywo.Count == 0 ? IntPtr.Zero : k.H != IntPtr.Zero ? naZywo.Contains(k.H) ? k.H : IntPtr.Zero : Dziala(k.R) ? OknaRzeczy(k.R).FirstOrDefault(naZywo.Contains) : IntPtr.Zero;
                WriteableBitmap o = null; if (h != IntPtr.Zero && !zyweObrazy.TryGetValue(h, out o)) continue; if (k.R != null) k.Film(o); if (o == null || k.H != IntPtr.Zero && k.Podglad == null && w.T != Typ.Otwarte) continue; if (k.H != IntPtr.Zero && !((k.Podglad.Fill as ImageBrush)?.ImageSource == o && k.Podglad.Visibility == Visibility.Visible)) Naloz(k, o);
                l.TryGetValue(h, out int bok); l[h] = Math.Max(bok, Math.Max(BokZ, Math.Min(NajBokZ, (int)Math.Ceiling(k.D * sk / 40) * 40)));
            }
            zyweTeraz = !IsActive || WindowState == WindowState.Minimized ? new (IntPtr, int)[0] : l.Select(x => (x.Key, x.Value)).ToArray(); if (zyweTeraz.Length == 0) return;
            if (zywe == null) { zywe = new Thread(Klatki) { IsBackground = true, Name = "Velivo-na-zywo", Priority = ThreadPriority.BelowNormal }; zywe.Start(); } zyweStart.Set();
        }
        // film stoi od dłuższej chwili: kula wraca do ikony; odłożony na orbitę zostaje satelitą
        void Stanal(IntPtr h) { if (odlozone.Contains(h) || !naZywo.Contains(h)) return; Koniec(h); OdswiezZywe(); if (ciagniete == null && nakladka.Visibility != Visibility.Visible) PokazZwiniete(false); }
        // kliknięty program ma pierwszeństwo: na czas otwierania i lotu przez tunel film w kuli stoi, żeby karta, procesor i program z filmem nie miały wtedy naszej pracy
        static int ustepuje; internal static void FilmUstap() => Volatile.Write(ref ustepuje, Environment.TickCount + 2500 | 1);
        static bool FilmStoi { get { int u = Volatile.Read(ref ustepuje); if (u != 0 && unchecked(Environment.TickCount - u) >= 0) { Volatile.Write(ref ustepuje, 0); u = 0; } return u != 0 || Laduje || Tunel.Leci; } }
        void Klatki()
        {
            var ost = new Dictionary<IntPtr, (int[] p, long nowy, long kiedy, bool stoi)>(); var pamiec = new Dictionary<IntPtr, (Podglad.Stale s, int[] wolna)>(); void Oddaj(Func<IntPtr, bool> czyje) { foreach (var h in pamiec.Keys.Where(czyje).ToList()) { pamiec[h].s.Dispose(); pamiec.Remove(h); ost.Remove(h); } } var z = Stopwatch.StartNew(); DispatcherOperation<bool> op = null; int zwloka = 0, ciezko = 0;
            while (!Dispatcher.HasShutdownStarted)
            {
                var l = zyweTeraz; if (pamiec.Count > 0) Oddaj(h => !l.Any(x => x.h == h)); if (l.Length == 0) { zyweStart.WaitOne(2000); continue; } if (FilmStoi) { Thread.Sleep(100); continue; } long t0 = z.ElapsedMilliseconds, praca = 0; bool rusza = false;
                foreach (var (h, bok) in l)
                {
                    long t = z.ElapsedMilliseconds; bool byl = ost.TryGetValue(h, out var o); if (byl && t - o.nowy > 3000 && t - o.kiedy < 1000) continue; if (!pamiec.TryGetValue(h, out var m)) m.s = new Podglad.Stale(); int[] p = null; try { p = m.s.Zlap(h, bok, m.wolna); } catch (Exception ex) { Dziennik.Blad(ex, "film na żywo"); }
                    bool zgubiona = op?.Status == DispatcherOperationStatus.Completed && !op.Result; bool nowy = p != null && (zgubiona || o.p == null || o.p.Length != p.Length || Zmiana(o.p, p) > 0.0005); long teraz = z.ElapsedMilliseconds; praca += teraz - t; pamiec[h] = (m.s, nowy ? o.p : p ?? m.wolna);   // dwie tablice na zmianę: w jednej ostatnia klatka, do drugiej idzie następna
                    long kiedyNowy = nowy || !byl ? teraz : o.nowy; if (teraz - kiedyNowy < 500) rusza = true; bool stoi = teraz - kiedyNowy > 20000; ost[h] = (nowy ? p : o.p, kiedyNowy, teraz, stoi); if (stoi && !o.stoi) Dispatcher.BeginInvoke(new Action(() => Stanal(h))); if (!nowy) continue;
                    if (op != null && op.Status != DispatcherOperationStatus.Completed) { op.Wait(TimeSpan.FromMilliseconds(300)); if (op.Status != DispatcherOperationStatus.Completed) { zwloka = 1000; continue; } } long wys = z.ElapsedMilliseconds; op = Dispatcher.InvokeAsync(() => { Volatile.Write(ref zwloka, (int)(z.ElapsedMilliseconds - wys)); return !naZywo.Contains(h) || Namaluj(h, p); }, DispatcherPriority.Input);   // okno rysuje klatkę, a wątek w tym czasie łapie następną; najwyżej jedna czeka i nigdy przed kliknięciem
                }
                // zaglądamy 30 razy na sekundę (albo 15, wybór w Ustawieniach), w takt ekranu: film ma zwykle 24-25 klatek, więc żadna nie ginie, a rysuje się tylko nowa. Częściej nie: każde zajrzenie to praca także dla programu z filmem. Najwyżej połowa jednego rdzenia, słabszy komputer albo zajęte okno = rzadziej
                if (!rusza) { Thread.Sleep(100); continue; } long czekaj = Math.Max(klatkaFilmu, Math.Min(500, Math.Max(praca * 2, Volatile.Read(ref zwloka) > 60 ? zwloka * 3 : 0))); ciezko = czekaj > 90 ? ciezko + 1 : Math.Max(0, ciezko - 2); if (ciezko > 40) { ciezko = 0; Dispatcher.BeginInvoke(new Action(() => CiezkiRuch(Tr("Filmy w kulach zwalniają")))); }   // przez kilka sekund nie nadąża nawet z 11 klatkami
                do { long s = z.ElapsedMilliseconds; if (DwmFlush() != 0 || z.ElapsedMilliseconds == s) Thread.Sleep(5); } while (z.ElapsedMilliseconds - t0 < czekaj - 8);
            }
        }
        void Dzwiek1(IntPtr h, bool wycisz) { var prog = Win.Program(h); var t = Win.Tytul(h); ThreadPool.QueueUserWorkItem(_ => { bool ok = false; try { ok = GlosProgramu.Wycisz(prog, wycisz); } catch (Exception ex) { Dziennik.Blad(ex, "dźwięk programu"); } Dispatcher.BeginInvoke(new Action(() => Powiedz(ok ? Velivo.Jezyk.Tr(wycisz ? "Wyciszone: " : "Znowu słychać: ") + t : Velivo.Jezyk.Tr("Ten program teraz nic nie gra")))); }); }
    }
}
