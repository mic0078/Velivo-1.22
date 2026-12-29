using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading;
using System.Windows;
using System.Windows.Threading;

namespace VelivoOrbit
{
    // 👁 otwarty folder pilnuje się sam (właściciel 2026-12-29: „niech pilnuje jak velivo echo sync”): nowy plik ze Schowka albo z budowy pokazuje się bez wychodzenia i bez F5. Dotyczy Ładowni, folderów jako planet i Zarządcy plików.
    // Na zwykłym dysku zmianę zgłasza Windows. Na dysku z innego komputera zgłoszenia bywają gubione, więc tam dodatkowo co kilka sekund porównujemy w tle spis plików; wolny dysk pytany jest rzadziej. Gdy folderu nie widać, nic nie pracuje
    sealed partial class Okno
    {
        internal static int CoSiec = 5000; internal static Func<string, bool> FolderWSieci = Rozpoznanie.WSieci; string pilnowane = ""; int pilnujeNr; readonly List<FileSystemWatcher> nasluchF = new List<FileSystemWatcher>(); DispatcherTimer pilnujeZ, pilnujeS; bool spisTrwa; readonly Dictionary<string, string> spisy = new Dictionary<string, string>(); HashSet<string> spisywane = new HashSet<string>();

        // wołane po każdym narysowaniu miejsca: zmienia coś tylko wtedy, gdy na ekranie jest inny folder
        void PilnujFolderu()
        {
            var l = (w.T == Typ.Folder && w.Wybor == null ? new[] { w.Sciezka } : w.T == Typ.Zarzadca ? new[] { zL?.Folder, zP?.Folder } : new string[0]).Where(x => !string.IsNullOrEmpty(x)).Distinct(StringComparer.OrdinalIgnoreCase).ToList(); var klucz = string.Join("|", l);
            if (klucz == pilnowane) return; pilnowane = klucz; int nr = ++pilnujeNr; foreach (var x in nasluchF) x.Dispose(); nasluchF.Clear(); pilnujeZ?.Stop(); pilnujeS?.Stop(); spisy.Clear(); spisywane = new HashSet<string>(); if (l.Count == 0) return;
            if (pilnujeZ == null)
            {
                pilnujeZ = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(900) }; pilnujeZ.Tick += Dziennik.Pewnie(() => { if (!WidacKosmos || nakladka.Visibility == Visibility.Visible || ciagniete != null || trwa != null) return; pilnujeZ.Stop(); OdswiezPilnowane(); });   // otwarte menu, przeciąganie i kopiowanie Orbita mają pierwszeństwo
                pilnujeS = new DispatcherTimer(); pilnujeS.Tick += Dziennik.Pewnie(PorownajSpisy);
            }
            // wyłączony komputer potrafi zatrzymać samo założenie nasłuchu, dlatego nie w wątku okna
            foreach (var f in l) ThreadPool.QueueUserWorkItem(_ =>
            {
                FileSystemWatcher n = null; bool siec = true; try { siec = FolderWSieci(f); n = new FileSystemWatcher(f) { InternalBufferSize = 32768, NotifyFilter = NotifyFilters.FileName | NotifyFilters.DirectoryName | NotifyFilters.LastWrite | NotifyFilters.Size }; void Z() => Dispatcher.BeginInvoke(new Action(() => { if (nr == pilnujeNr && !zamyka) Zmienil(); })); n.Created += (s, e) => Z(); n.Deleted += (s, e) => Z(); n.Changed += (s, e) => Z(); n.Renamed += (s, e) => Z(); n.Error += (s, e) => Dispatcher.BeginInvoke(new Action(() => { if (nr == pilnujeNr) { Spisuj(f); Zmienil(); } })); n.EnableRaisingEvents = true; }
                catch (Exception ex) when (ex is IOException || ex is ArgumentException || ex is UnauthorizedAccessException) { n?.Dispose(); n = null; }
                Dispatcher.BeginInvoke(new Action(() => { if (nr != pilnujeNr || zamyka) { n?.Dispose(); return; } if (n != null) nasluchF.Add(n); if (n == null || siec) Spisuj(f); }));
            });
        }
        void Zmienil() { if (!pilnujeZ.IsEnabled) pilnujeZ.Start(); }   // duży plik zgłasza się wiele razy: odświeżamy co chwilę, a nie za każdym razem
        void Spisuj(string f) { if (spisywane.Add(f) && !pilnujeS.IsEnabled) { pilnujeS.Interval = TimeSpan.FromMilliseconds(CoSiec); pilnujeS.Start(); } }
        void PorownajSpisy()
        {
            if (spisTrwa || !WidacKosmos || Skupiony) return; spisTrwa = true; int nr = pilnujeNr; var l = spisywane.ToList(); ThreadPool.QueueUserWorkItem(_ =>
            {
                var t = Environment.TickCount; var s = l.Select(f => (f, spis: Spis1(f))).ToList(); int ms = unchecked(Environment.TickCount - t);
                Dispatcher.BeginInvoke(new Action(() => { spisTrwa = false; if (nr != pilnujeNr || zamyka) return; pilnujeS.Interval = TimeSpan.FromMilliseconds(Math.Max(CoSiec, Math.Min(60000, ms * 20))); foreach (var (f, spis) in s) { if (spis == null) continue; bool byl = spisy.TryGetValue(f, out var stary); spisy[f] = spis; if (byl && stary != spis) Zmienil(); } }));
            });
        }
        // null = teraz nie da się przeczytać; nie znaczy to, że pliki zniknęły
        static string Spis1(string f) { try { ulong h = 14695981039346656037; int n = 0; foreach (var i in new DirectoryInfo(f).EnumerateFileSystemInfos().Take(5000)) { n++; foreach (char c in i.Name + "|" + i.LastWriteTimeUtc.Ticks + "|" + (i as FileInfo)?.Length) h = (h ^ c) * 1099511628211; } return n + ":" + h; } catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException || ex is ArgumentException || ex is System.Security.SecurityException) { return null; } }
        void OdswiezPilnowane() { if (w.T == Typ.Zarzadca) { Czytaj(zL); Czytaj(zP); } else if (w.T == Typ.Folder && w.Sciezka != null) { wFolderach.Clear(); CzytajFolder(w, true); } }
    }
}
