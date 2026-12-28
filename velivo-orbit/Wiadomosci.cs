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
        static bool DoRozmow(string nazwa) => Rozpoznanie.Slowa(nazwa) == "rozmowy";
        bool Komunikator(Rzecz r) => r.Program && (U.Miejsce(r) == "rozmowy" || DoRozmow(Krotka(r.Nazwa)));
        // okno zamigało na pasku Windows
        void Miga(IntPtr h) { if (h == Win.NaWierzchu()) return; var r = Wszystko.FirstOrDefault(x => Komunikator(x) && OknaRzeczy(x)?.Contains(h) == true); if (r == null) return; sygnaly.TryGetValue(r.Id, out var s); if (s.miga) return; sygnaly[r.Id] = (s.ile, true); OznaczWiadomosci(); if (s.ile == 0) Potem(2500, () => MigaZapowiedz(r)); }
        // sam błysk ikony łatwo przeoczyć, a w pełnym ekranie nie widać go wcale: Orbit mówi o nim, jeśli program nie powiedział nic więcej
        void MigaZapowiedz(Rzecz r)
        {
            if (zamyka || !sygnaly.TryGetValue(r.Id, out var s) || !s.miga || s.ile > 0 || Skrzynka.Any(p => p.Nowe && p.R?.Id == r.Id)) return; var q = new Powiadomienie { R = r, Program = Krotka(r.Nazwa).Split('\n')[0], Tytul = Tr("nowe wiadomości"), Tresc = Tr("Otwórz program, żeby je przeczytać"), Klucz = "miga", Znak = ZnakDzwonka, Barwa = 0xFF8FB4FF, Czas = DateTime.Now, Nowe = true, Guzik = "Otwórz", A = () => Otworz(r, Srodek()) }; DoSkrzynki(q); SkrzynkaZmieniona(); if (!U.NiePrzeszkadzaj) Zapowiedz(q);
        }
        // okienko Velivo Komunikatora: jedno na każdą wiadomość, nazywa się zawsze „Velivo”
        void Okienko1(IntPtr h)
        {
            if (Win.Tytul(h) != "Velivo") return; var p = Win.Program(h); var r = Wszystko.FirstOrDefault(x => x.Program && Win.Plik(x.Cel).Equals(Win.Plik(p), StringComparison.OrdinalIgnoreCase) && x.Nazwa.IndexOf("komunikator", StringComparison.OrdinalIgnoreCase) >= 0); if (r == null) return; sygnaly.TryGetValue(r.Id, out var s); sygnaly[r.Id] = (s.ile + 1, s.miga); OznaczWiadomosci();
        }
        void PrzeczytaneWProgramie()
        {
            if (sygnaly.Count == 0) return; var h = Win.NaWierzchu(); if (h == IntPtr.Zero) return; var p = Win.Program(h); var r = Wszystko.FirstOrDefault(x => sygnaly.ContainsKey(x.Id) && (OknaRzeczy(x)?.Contains(h) == true || p != "" && Win.Plik(x.Cel).Equals(Win.Plik(p), StringComparison.OrdinalIgnoreCase))); if (r == null) return; sygnaly.Remove(r.Id); foreach (var q in Skrzynka) if (q.Klucz == "miga" && q.R?.Id == r.Id) q.Nowe = false; SkrzynkaZmieniona();
        }
        // ile nowych; -1 = coś jest, ale program nie mówi ile
        int NoweW(Rzecz r) { int n = Skrzynka.Count(p => p.Nowe && p.Klucz != "miga" && p.R?.Id == r.Id); sygnaly.TryGetValue(r.Id, out var s); n = Math.Max(n, s.ile); return n == 0 && s.miga ? -1 : n; }
        int NoweNa(string planeta)
        {
            int n = 0; bool miga = false; foreach (var id in sygnaly.Keys.Concat(Skrzynka.Where(p => p.Nowe && p.R != null).Select(p => p.R.Id)).Distinct().ToList()) { var r = Wszystko.FirstOrDefault(x => x.Id == id); if (r == null || !Komunikator(r) || U.Miejsce(r) != planeta) continue; int k = NoweW(r); if (k < 0) miga = true; else n += k; }
            if (planeta == "rozmowy") n += Skrzynka.Count(p => p.Nowe && p.R == null && p.App != "" && DoRozmow(p.Program)); return n == 0 && miga ? -1 : n;
        }
        // bez rysowania całych kręgów: znak dochodzi do kul, które już są na ekranie
        internal void OznaczWiadomosci()
        {
            foreach (var k in pole.Children.OfType<Kolo>()) { if (k.Klucz == null || k.Miejsce == null && k.R == null) continue; int n = k.Miejsce != null ? NoweNa(k.Miejsce) : Komunikator(k.R) ? NoweW(k.R) : 0; k.Znaczek(n == 0 ? null : n < 0 ? "•" : n > 99 ? "99+" : n.ToString(), n < 0 ? Tr("nowe wiadomości") : Tr("nowe wiadomości: ") + n); }
        }
    }
}
