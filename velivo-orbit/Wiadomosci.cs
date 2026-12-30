using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using static Velivo.Jezyk;

namespace VelivoOrbit
{
    // 💬 nowe wiadomości na planecie z rozmowami i na samym komunikatorze (właściciel 2026-12-28). Orbit wie o nich z trzech miejsc: z powiadomień Windows, z migania ikony programu (tak zgłasza się większość komunikatorów)
    // i z okienka w rogu, które pokazuje Velivo Komunikator. Treści nie czyta; znak gaśnie, gdy użytkownik otworzy ten program
    sealed partial class Okno
    {
        readonly Dictionary<string, (int ile, bool miga)> sygnaly = new Dictionary<string, (int, bool)>();   // program -> ile okienek i czy miga
        static readonly Dictionary<string, bool> doRozmow = new Dictionary<string, bool>(); static bool DoRozmow(string nazwa) { if (!doRozmow.TryGetValue(nazwa, out var b)) { if (doRozmow.Count > 3000) doRozmow.Clear(); doRozmow[nazwa] = b = Rozpoznanie.Slowa(nazwa) == "rozmowy"; } return b; }
        bool Komunikator(Rzecz r) => r.Program && (U.Miejsce(r) == "rozmowy" || DoRozmow(Krotka(r.Nazwa)));
        // ten sam program bywa na liście kilka razy (skrót z pulpitu, menu Start, wpis dodany ręcznie), więc wiadomości liczą się programowi, a nie wpisowi (właściciel 2026-12-28: znak był na planecie, a w środku nie)
        static string KluczK(Rzecz r) => r.Cel != "" ? Win.Plik(r.Cel).ToLowerInvariant() : r.Id;
        // okno zamigało na pasku Windows
        IntPtr migaH; int migaO; void Miga(IntPtr h) { if (h == migaH && unchecked(Environment.TickCount - migaO) < 1000) return; migaH = h; migaO = Environment.TickCount; if (h == Win.NaWierzchu()) return; var r = Wszystko.FirstOrDefault(x => Komunikator(x) && OknaRzeczy(x)?.Contains(h) == true); if (r == null) return; sygnaly.TryGetValue(KluczK(r), out var s); if (s.miga) return; sygnaly[KluczK(r)] = (s.ile, true); OznaczWiadomosci(); if (s.ile == 0) Potem(2500, () => MigaZapowiedz(r)); }
        // sam błysk ikony łatwo przeoczyć, a w pełnym ekranie nie widać go wcale: Orbit mówi o nim, jeśli program nie powiedział nic więcej
        void MigaZapowiedz(Rzecz r)
        {
            if (zamyka || !sygnaly.TryGetValue(KluczK(r), out var s) || !s.miga || s.ile > 0 || Skrzynka.Any(p => p.Nowe && p.R != null && KluczK(p.R) == KluczK(r))) return; var q = new Powiadomienie { R = r, Program = Krotka(r.Nazwa).Split('\n')[0], Tytul = Tr("nowe wiadomości"), Tresc = Tr("Otwórz program, żeby je przeczytać"), Klucz = "miga", Znak = ZnakDzwonka, Barwa = 0xFF8FB4FF, Czas = DateTime.Now, Nowe = true, Guzik = "Otwórz", A = () => Otworz(r, Srodek()) }; DoSkrzynki(q); SkrzynkaZmieniona(); if (!Cisza) Zapowiedz(q);
        }
        // okienko Velivo Komunikatora: jedno na każdą wiadomość, nazywa się zawsze „Velivo”
        void Okienko1(IntPtr h)
        {
            if (Win.Tytul(h) != "Velivo") return; var p = Win.Program(h); var r = Wszystko.FirstOrDefault(x => x.Program && Win.Plik(x.Cel).Equals(Win.Plik(p), StringComparison.OrdinalIgnoreCase) && x.Nazwa.IndexOf("komunikator", StringComparison.OrdinalIgnoreCase) >= 0); if (r == null) return; sygnaly.TryGetValue(KluczK(r), out var s); sygnaly[KluczK(r)] = (s.ile + 1, s.miga); OznaczWiadomosci();
        }
        // otwarty komunikator = wiadomości obejrzane: gaśnie i to, co przyszło z okienka albo migania, i to z powiadomień Windows (właściciel 2026-12-28: WhatsApp przeczytany, a cyferka została)
        IntPtr czytaneH; int czytaneN; void PrzeczytaneWProgramie()
        {
            if (sygnaly.Count == 0 && !Skrzynka.Any(p => p.Nowe && p.R != null)) return; var h = Win.NaWierzchu(); if (h == IntPtr.Zero || h == czytaneH && ++czytaneN % 8 != 0) return; if (h != czytaneH) { czytaneH = h; SprawdzDziala(); }   // spis okien odświeża się sam tylko na kręgach
            var p1 = Win.Program(h); var r = Wszystko.FirstOrDefault(x => DoLiczenia(x) && (sygnaly.ContainsKey(KluczK(x)) || Skrzynka.Any(p => p.Nowe && p.R != null && KluczK(p.R) == KluczK(x))) && (OknaRzeczy(x)?.Contains(h) == true || p1 != "" && Win.Plik(x.Cel).Equals(Win.Plik(p1), StringComparison.OrdinalIgnoreCase))); if (r != null) PrzeczytaneW(r);
        }
        void PrzeczytaneW(Rzecz r) { if (!DoLiczenia(r)) return; bool bylo = sygnaly.Remove(KluczK(r)); foreach (var q in Skrzynka) if (q.Nowe && q.R != null && KluczK(q.R) == KluczK(r)) { q.Nowe = false; bylo = true; } if (bylo) SkrzynkaZmieniona(); }
        // ile nowych; -1 = coś jest, ale program nie mówi ile
        int NoweW(Rzecz r) { int n = Skrzynka.Count(p => p.Nowe && p.Klucz != "miga" && p.R != null && KluczK(p.R) == KluczK(r)); sygnaly.TryGetValue(KluczK(r), out var s); n = Math.Max(n, s.ile); return n == 0 && s.miga ? -1 : n; }
        int NoweNa(string planeta)
        {
            int n = 0; bool miga = false; foreach (var id in sygnaly.Keys.Concat(Skrzynka.Where(p => p.Nowe && p.R != null).Select(p => KluczK(p.R))).Distinct().ToList()) { var r = Wszystko.FirstOrDefault(x => KluczK(x) == id && Komunikator(x) && !U.Usuniete.Contains(x.Id) && U.Miejsce(x) == planeta); if (r == null) continue; int k = NoweW(r); if (k < 0) miga = true; else n += k; }
            if (planeta == "rozmowy") n += Skrzynka.Count(p => p.Nowe && p.R == null && p.App != "" && DoRozmow(p.Program)); return n == 0 && miga ? -1 : n;
        }
        // bez rysowania całych kręgów: znak dochodzi do kul, które już są na ekranie
        internal void OznaczWiadomosci()
        {
            foreach (var k in pole.Children.OfType<Kolo>()) OznaczKule(k); RysujKsiezyce();
        }
        // wołane też dla każdej kuli przy rysowaniu, w każdym układzie: inaczej znak czekałby na następną wiadomość (właściciel 2026-12-28: „strasznie długo trwało”)
        void OznaczKule(Kolo k)
        {
            if (k.Klucz == null || k.Miejsce == null && k.R == null) return; int n = k.Miejsce != null ? NoweNa(k.Miejsce) : Komunikator(k.R) ? NoweW(k.R) : 0; bool byl = k.Licznik != null; k.Znaczek(n == 0 ? null : n < 0 ? "•" : n > 99 ? "99+" : n.ToString(), n < 0 ? Tr("nowe wiadomości") : Tr("nowe wiadomości: ") + n); if (k.Srodkowe && byl != (k.Licznik != null) && !lukCzeka) { lukCzeka = true; Dispatcher.BeginInvoke(new Action(() => { lukCzeka = false; lukSrodka?.Invoke(); }), System.Windows.Threading.DispatcherPriority.Loaded); }
        }
    }
}
