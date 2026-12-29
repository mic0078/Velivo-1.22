using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Security.Principal;
using System.Threading;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using static Velivo.Jezyk;

namespace VelivoOrbit
{
    // 🗑 kosz Windows: co w nim jest, przywracanie i opróżnianie. Windows trzyma na każdym dysku parę plików: $I… (skąd, kiedy, ile) i $R… (sama rzecz)
    static class KoszWindows
    {
        internal sealed class Wpis { internal string Opis, Plik, Skad; internal long Ile; internal DateTime Kiedy; internal bool Folder; internal Rzecz R; }
        [StructLayout(LayoutKind.Sequential)] struct Stan { internal int Rozmiar; internal long Bajty, Ile; }
        [DllImport("shell32.dll", CharSet = CharSet.Unicode, EntryPoint = "SHQueryRecycleBinW")] static extern int SHQueryRecycleBin(string dysk, ref Stan s);
        [DllImport("shell32.dll", CharSet = CharSet.Unicode, EntryPoint = "SHEmptyRecycleBinW")] static extern int SHEmptyRecycleBin(IntPtr h, string dysk, int fl);
        [DllImport("shell32.dll")] static extern int SHUpdateRecycleBinIcon();

        internal static long Ile() { var s = new Stan { Rozmiar = Marshal.SizeOf(typeof(Stan)) }; return SHQueryRecycleBin(null, ref s) == 0 ? s.Ile : 0; }
        internal static List<string> Miejsca()
        {
            var l = new List<string>(); string sid = WindowsIdentity.GetCurrent().User?.Value; if (sid == null) return l; foreach (var d in DriveInfo.GetDrives()) try { if ((d.DriveType == DriveType.Fixed || d.DriveType == DriveType.Removable) && d.IsReady) { var p = Path.Combine(d.Name, "$Recycle.Bin", sid); if (Directory.Exists(p)) l.Add(p); } } catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException) { } return l;
        }
        internal static List<Wpis> Czytaj(IEnumerable<string> miejsca)
        {
            var l = new List<Wpis>(); foreach (var m in miejsca) try { foreach (var i in Directory.EnumerateFiles(m, "$I*")) { var w = Odczytaj(i); if (w != null) l.Add(w); } } catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException) { Dziennik.Blad(ex, "kosz"); } return l;
        }
        static Wpis Odczytaj(string i)
        {
            try
            {
                var b = File.ReadAllBytes(i); if (b.Length < 28) return null; long wersja = BitConverter.ToInt64(b, 0); string s = wersja == 2 ? System.Text.Encoding.Unicode.GetString(b, 28, Math.Max(0, Math.Min(b.Length - 28, BitConverter.ToInt32(b, 24) * 2))) : wersja == 1 ? System.Text.Encoding.Unicode.GetString(b, 24, b.Length - 24) : null; if (s == null) return null;
                int z = s.IndexOf('\0'); if (z >= 0) s = s.Substring(0, z); if (s.Length < 4) return null; var r = Path.Combine(Path.GetDirectoryName(i), "$R" + Path.GetFileName(i).Substring(2)); bool f = Directory.Exists(r); if (!f && !File.Exists(r)) return null;   // sam opis bez rzeczy - Windows też tego nie pokazuje
                DateTime k; try { k = DateTime.FromFileTime(BitConverter.ToInt64(b, 16)); } catch (ArgumentOutOfRangeException) { k = File.GetLastWriteTime(i); } return new Wpis { Opis = i, Plik = r, Skad = s, Ile = Math.Max(0, BitConverter.ToInt64(b, 8)), Kiedy = k, Folder = f };
            }
            catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException || ex is ArgumentException || ex is NotSupportedException) { return null; }
        }
        // wraca tam, skąd został wyrzucony; gdy jest tam już coś o tej nazwie, dostaje „(2)” - nic nie zostaje nadpisane. Zwraca nową ścieżkę
        internal static string Przywroc(Wpis w)
        {
            string f = Path.GetDirectoryName(w.Skad), n = w.Folder ? Path.GetFileName(w.Skad) : Path.GetFileNameWithoutExtension(w.Skad), e = w.Folder ? "" : Path.GetExtension(w.Skad), cel = w.Skad; Directory.CreateDirectory(f);
            for (int i = 2; File.Exists(cel) || Directory.Exists(cel); i++) cel = Path.Combine(f, n + " (" + i + ")" + e);
            if (w.Folder) Directory.Move(w.Plik, cel); else File.Move(w.Plik, cel); File.Delete(w.Opis); SHUpdateRecycleBinIcon(); return cel;
        }
        internal static string UsunNaZawsze(Wpis w) { var b = Win.Usun(w.Plik, false); if (b == null) { File.Delete(w.Opis); SHUpdateRecycleBinIcon(); } return b; }
        internal static bool Oproznij(IntPtr h) { int k = SHEmptyRecycleBin(h, null, 7); return k == 0 || Ile() == 0; }   // bez pytania i okien Windows (pyta Orbit); pusty kosz zwraca błąd, a to nie błąd
        internal static string Rozmiar(long b) { double m = b / 1048576.0; return b < 1024 ? b + " B" : m < 1 ? (b / 1024.0).ToString("0") + " KB" : m < 1024 ? m.ToString(m < 10 ? "0.#" : "0") + " MB" : m < 1024 * 1024 ? (m / 1024).ToString("0.#") + " GB" : (m / 1048576).ToString("0.#") + " TB"; }
    }

    sealed partial class Okno
    {
        const string KoszId = "sys:kosz:"; List<KoszWindows.Wpis> kosz; bool koszPelny, koszSprawdza; internal static Func<List<string>> MiejscaKosza = KoszWindows.Miejsca;
        string RysunekKosza => "kosz:" + U.Kosz + ":" + (koszPelny ? "1" : "0");
        internal void OtworzKosz() => OtworzKosz(null);
        void OtworzKosz(Point? p) { Wejdz(new Widok { T = Typ.Kosz, Tytul = Tr("Kosz") }, p); CzytajKosz(); }
        void CzytajKosz() => ThreadPool.QueueUserWorkItem(_ =>
        {
            var l = new List<KoszWindows.Wpis>(); try { l = KoszWindows.Czytaj(MiejscaKosza()); } catch (Exception ex) { Dziennik.Blad(ex, "kosz"); }
            Dispatcher.BeginInvoke(new Action(() => { bool inne = kosz == null || !kosz.Select(x => x.Opis).SequenceEqual(l.Select(x => x.Opis)); kosz = l; StanKosza(l.Count); if (inne && w.T == Typ.Kosz) Rysuj(null, false); }));
        });
        // ikona kosza: pusty albo pełny; sprawdzane po powrocie do Kosmosu i po każdej czynności
        void SprawdzKosz() { if (koszSprawdza) return; koszSprawdza = true; ThreadPool.QueueUserWorkItem(_ => { long p = 0; try { p = KoszWindows.Ile(); } catch (Exception ex) { Dziennik.Blad(ex, "kosz"); } Dispatcher.BeginInvoke(new Action(() => { koszSprawdza = false; StanKosza(p); })); }); }
        void StanKosza(long ile) { koszIle = ile; if (!Rusza("kosz") && blyskD == null) DziuraStoi(); bool pelny = ile > 0; if (koszPelny == pelny) return; koszPelny = pelny; var r = Wszystko.FirstOrDefault(x => x.Id == "sys:kosz"); if (r != null) DajWszedzie(r, Kolo.Rysunek(RysunekKosza)); }
        // po zmianie wyboru w Ustawieniach
        void NoweIkony(Func<Rzecz, bool> ktore) { foreach (var r in Wszystko.Concat(droga.Concat(new[] { w }).Where(x => x.Tresc != null).SelectMany(x => x.Tresc)).Where(ktore)) r.Ikona = null; Zapisz(); Rysuj(null, false); }

        List<Punkt> PunktyKosza()
        {
            var l = (IEnumerable<KoszWindows.Wpis>)kosz ?? new KoszWindows.Wpis[0]; l = Sortowanie(kosz?.Count ?? 0) == 2 ? l.OrderBy(x => Path.GetFileName(x.Skad), StringComparer.CurrentCultureIgnoreCase) : l.OrderByDescending(x => x.Kiedy); var dzis = DateTime.Today;
            return l.Select(x => { var n = Path.GetFileName(x.Skad); return new Punkt { T = n + "\n" + Dawno(x.Kiedy, dzis), R = x.R = x.R ?? new Rzecz { Id = KoszId + x.Plik.ToLowerInvariant(), Nazwa = n, Otworz = x.Plik, Folder = x.Folder, Ostatnio = x.Kiedy }, A = p => MenuKosza(x, p) }; }).ToList();
        }
        internal static string Dawno(DateTime k, DateTime dzis) { int d = (dzis - k.Date).Days; return d <= 0 ? Tr("dzisiaj") : d == 1 ? Tr("wczoraj") : d < 30 ? d + Tr(" dni temu") : k.ToString("d.MM.yyyy"); }
        void MenuKosza(KoszWindows.Wpis x, Point p)
        {
            var n = Path.GetFileName(x.Skad); Krag(p, n, new List<(string, Action)>
            {
                (Tr("Przywróć"), () => ZKosza(new List<KoszWindows.Wpis> { x })),
                (Tr("Skąd to jest"), () => Pytanie(Tr("Było tutaj: ") + Path.GetDirectoryName(x.Skad) + "\n" + KoszWindows.Rozmiar(x.Ile), Tr("Rozumiem"), () => { }, true)),
                (Tr("Usuń na zawsze"), () => Pytanie(Tr("Usunąć na zawsze: ") + n + Tr("? Tego nie da się cofnąć."), Tr("Usuń na zawsze"), () => NaKoszu(() => KoszWindows.UsunNaZawsze(x) ?? Tr("Usunięte na zawsze: ") + n))),
            }, x.R?.Ikona, x.Folder ? null : x.Plik);
        }
        void ZKosza(List<KoszWindows.Wpis> l) => NaKoszu(() =>
        {
            int ok = 0; string gdzie = "", zle = null; foreach (var x in l) try { gdzie = KoszWindows.Przywroc(x); ok++; } catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException || ex is ArgumentException || ex is NotSupportedException) { Dziennik.Blad(ex, "przywracanie z kosza"); zle = Path.GetFileName(x.Skad); }
            return zle != null ? Tr("Nie udało się przywrócić: ") + zle + (ok > 0 ? Tr(". Przywrócone: ") + ok : "") : ok == 1 ? Tr("Wróciło na miejsce: ") + gdzie : Tr("Przywrócone: ") + ok;
        });
        void PrzywrocKosz() => Pytanie(Tr("Przywrócić wszystko z kosza? Każda rzecz wróci tam, gdzie była."), Tr("Przywróć wszystko"), () => ZKosza(kosz.ToList()));
        void OproznijKosz() => Pytanie(Tr("Opróżnić kosz? Wszystko, co w nim jest, zniknie na zawsze."), Tr("Opróżnij"), () => { var h = new System.Windows.Interop.WindowInteropHelper(this).Handle; NaKoszu(() => Tr(KoszWindows.Oproznij(h) ? "Kosz jest pusty" : "Windows nie opróżnił kosza do końca. Coś z niego może być teraz używane.")); });
        // czynność na plikach poza wątkiem okna; słowa na dole dopiero z jej wyniku
        void NaKoszu(Func<string> co)
        {
            Powiedz(Tr("Chwileczkę…")); var t = new Thread(() => { string s; try { s = co(); } catch (Exception ex) { Dziennik.Blad(ex, "kosz"); s = Tr("Nie udało się: ") + ex.Message; } Dispatcher.BeginInvoke(new Action(() => { Melduj(Meldunki.Kosz, Tr("Kosz"), s); CzytajKosz(); })); }) { IsBackground = true, Name = "Velivo-kosz" }; t.SetApartmentState(ApartmentState.STA); t.Start();
        }
    }
}
