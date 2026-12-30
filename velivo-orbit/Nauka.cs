using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Web.Script.Serialization;

namespace VelivoOrbit
{
    // 🧠 własne uczenie się Orbita (właściciel 2026-12-23): o jakiej porze i razem z czym używasz swoich rzeczy. Same liczby w Orbit\nauka.json na tym komputerze - nic nie jest wysyłane.
    // Podpowiada dopiero po trzech różnych dniach; stare przyzwyczajenia bledną (połowa po 30 dniach). Układu użytkownika nigdy nie zmienia
    sealed class Nauka
    {
        public sealed class Slad { public double[] Robocze { get; set; } = new double[24]; public double[] Wolne { get; set; } = new double[24]; public double Dni { get; set; } public DateTime Ostatnio { get; set; } }
        public sealed class Para { public double Dni { get; set; } public DateTime Ostatnio { get; set; } }
        public bool Wylaczona { get; set; }
        public Dictionary<string, Slad> Rzeczy { get; set; } = new Dictionary<string, Slad>();
        public Dictionary<string, Dictionary<string, Para>> Razem { get; set; } = new Dictionary<string, Dictionary<string, Para>>();   // po tej rzeczy -> ta druga
        public Dictionary<string, double[]> Muzyka { get; set; } = new Dictionary<string, double[]>();   // numer podkładu -> ocena w sześciu porach dnia po cztery godziny, od -3 do 3
        public List<string> Nigdy { get; set; } = new List<string>();   // „nie podpowiadaj tego”

        public Dictionary<string, DateTime> Pytane { get; set; } = new Dictionary<string, DateTime>();   // o co Orbit już zapytał, czy dodać do ulubionych
        // często używana rzecz spoza ulubionych (właściciel 2026-12-30: „uczy się i pyta, czy dodać do ulubionych”): pięć różnych dni i co najmniej osiem razy. Najwyżej jedno pytanie dziennie, o to samo znowu najwcześniej po 60 dniach
        internal string DoUlubionych(DateTime t, Func<string, bool> mozna)
        {
            if (Wylaczona || Pytane.Values.Any(x => x.Date == t.Date)) return null; return Rzeczy.Where(x => !Nigdy.Contains(x.Key) && !(Pytane.TryGetValue(x.Key, out var p) && (t - p).TotalDays < 60)).Select(x => (x.Key, dni: x.Value.Dni * Blednie(x.Value.Ostatnio, t), razy: (x.Value.Robocze.Sum() + x.Value.Wolne.Sum()) * Blednie(x.Value.Ostatnio, t))).Where(x => x.dni >= 4.4 && x.razy >= 7).OrderByDescending(x => x.razy).ThenBy(x => x.Key, StringComparer.Ordinal).Select(x => x.Key).FirstOrDefault(mozna);
        }

        internal static string Plik = Path.Combine(Dziennik.Folder, "nauka.json");
        const int Najwiecej = 200; const double Pol = 30, DniMin = 2.4;   // 2,4 = trzy dni po lekkim wyblaknięciu
        readonly List<(string id, DateTime t)> swieze = new List<(string, DateTime)>();

        internal static Nauka Wczytaj()
        {
            try
            {
                if (File.Exists(Plik))
                {
                    var n = new JavaScriptSerializer { MaxJsonLength = int.MaxValue }.Deserialize<Nauka>(File.ReadAllText(Plik, Encoding.UTF8));
                    if (n != null) { n.Rzeczy = (n.Rzeczy ?? new Dictionary<string, Slad>()).Where(x => x.Value?.Robocze?.Length == 24 && x.Value.Wolne?.Length == 24).ToDictionary(x => x.Key, x => x.Value); n.Razem = (n.Razem ?? new Dictionary<string, Dictionary<string, Para>>()).Where(x => x.Value != null).ToDictionary(x => x.Key, x => x.Value); n.Nigdy = n.Nigdy ?? new List<string>(); n.Pytane = n.Pytane ?? new Dictionary<string, DateTime>(); n.Muzyka = (n.Muzyka ?? new Dictionary<string, double[]>()).Where(x => x.Value?.Length == 6).ToDictionary(x => x.Key, x => x.Value); foreach (var s in n.Rzeczy.Values) s.Ostatnio = s.Ostatnio.ToLocalTime(); foreach (var p in n.Razem.Values.SelectMany(x => x.Values)) p.Ostatnio = p.Ostatnio.ToLocalTime(); return n; }
                }
            }
            catch (Exception ex) { Dziennik.Blad(ex, "nauka.json"); }
            return new Nauka();
        }
        internal void Zapisz()
        {
            try { Directory.CreateDirectory(Path.GetDirectoryName(Plik)); var t = Plik + ".tmp"; File.WriteAllText(t, new JavaScriptSerializer { MaxJsonLength = int.MaxValue }.Serialize(this), new UTF8Encoding(false)); if (File.Exists(Plik)) File.Replace(t, Plik, null); else File.Move(t, Plik); }
            catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException) { Dziennik.Blad(ex, "nauka.json"); }
        }
        internal void Zapomnij() { Rzeczy.Clear(); Razem.Clear(); Muzyka.Clear(); Nigdy.Clear(); Pytane.Clear(); swieze.Clear(); Zapisz(); Uzywane.Wyczysc(); Statystyki.Wyczysc(); }

        // muzyka w tle (właściciel 2026-12-24: „rozszerz AI w Orbit”): wybrana ręcznie albo wysłuchana dostaje plus, szybko przeskoczona minus. Przy losowaniu ulubione tej pory grają częściej, a pozostałe nigdy nie znikają
        internal bool Ocen(int nr, double ile, DateTime t) { if (Wylaczona || Array.IndexOf(Podklad.Nasze, nr) < 0) return false; var k = nr.ToString(); if (!Muzyka.TryGetValue(k, out var o)) Muzyka[k] = o = new double[6]; int p = t.Hour / 4; o[p] = Math.Round(Math.Max(-3, Math.Min(3, o[p] * 0.97 + ile)), 3); return true; }
        internal double[] WagiMuzyki(DateTime t) { if (Wylaczona) return null; var w = new double[Podklad.Nazwy.Length]; for (int i = 0; i < w.Length; i++) w[i] = Math.Exp(0.5 * (Muzyka.TryGetValue(i.ToString(), out var o) ? o[t.Hour / 4] : 0)); return w; }

        static bool Weekend(DateTime t) => t.DayOfWeek == DayOfWeek.Saturday || t.DayOfWeek == DayOfWeek.Sunday;
        // ile zostało po czasie; zegar cofnięty (zmiana daty) niczego nie powiększa
        static double Blednie(DateTime od, DateTime t) => Math.Pow(0.5, Math.Max(0, (t - od).TotalDays) / Pol);

        // rzecz właśnie użyta; true = jest co zapisać
        internal bool Zanotuj(string id, DateTime t)
        {
            if (Wylaczona) return false; swieze.RemoveAll(x => (t - x.t).TotalMinutes > 30 || x.t > t); bool niedawno = swieze.Any(x => x.id == id); var przed = swieze.Where(x => x.id != id && (t - x.t).TotalMinutes <= 10).Select(x => x.id).ToList();
            if (!niedawno)
            {
                bool nowa = !Rzeczy.TryGetValue(id, out var s); if (nowa) Rzeczy[id] = s = new Slad(); double b = nowa ? 1 : Blednie(s.Ostatnio, t); bool nowyDzien = nowa || s.Ostatnio.Date != t.Date;
                for (int i = 0; i < 24; i++) { s.Robocze[i] = Math.Round(s.Robocze[i] * b, 3); s.Wolne[i] = Math.Round(s.Wolne[i] * b, 3); } s.Dni = Math.Round(s.Dni * b + (nowyDzien ? 1 : 0), 3); (Weekend(t) ? s.Wolne : s.Robocze)[t.Hour] += 1; s.Ostatnio = t;
                // razem: liczy się najwyżej raz dziennie, żeby jeden dzień skakania między oknami nie udawał przyzwyczajenia
                foreach (var p in przed) { if (!Razem.TryGetValue(p, out var d)) Razem[p] = d = new Dictionary<string, Para>(); if (!d.TryGetValue(id, out var r)) d[id] = r = new Para(); else if (r.Ostatnio.Date == t.Date) continue; r.Dni = Math.Round(r.Dni * (r.Ostatnio == default(DateTime) ? 0 : Blednie(r.Ostatnio, t)) + 1, 3); r.Ostatnio = t; }
                if (Rzeczy.Count > Najwiecej) foreach (var x in Rzeczy.OrderBy(x => x.Value.Dni * Blednie(x.Value.Ostatnio, t)).Take(Rzeczy.Count - Najwiecej).Select(x => x.Key).ToList()) { Rzeczy.Remove(x); Razem.Remove(x); foreach (var d in Razem.Values) d.Remove(x); }
            }
            swieze.RemoveAll(x => x.id == id); swieze.Add((id, t)); return !niedawno;
        }

        // najwyżej ile podpowiedzi, od najpewniejszej; powod = "" (ta pora dnia) albo identyfikator rzeczy, z którą zwykle idzie w parze
        internal List<(string id, string powod)> Podpowiedz(DateTime t, string ostatnia, Func<string, bool> mozna, int ile)
        {
            var w = new List<(string id, string powod, double o)>(); if (Wylaczona) return new List<(string, string)>();
            Dictionary<string, Para> pary = null; Slad so = null; if (ostatnia != null && Rzeczy.TryGetValue(ostatnia, out so) && swieze.Any(x => x.id == ostatnia && (t - x.t).TotalMinutes <= 30)) Razem.TryGetValue(ostatnia, out pary);
            foreach (var x in Rzeczy)
            {
                if (x.Key == ostatnia || Nigdy.Contains(x.Key) || swieze.Any(y => y.id == x.Key && (t - y.t).TotalMinutes <= 10) || !mozna(x.Key)) continue; var s = x.Value; double b = Blednie(s.Ostatnio, t), pora = 0, para = 0;
                if (s.Dni * b >= DniMin) { var g = Weekend(t) ? s.Wolne : s.Robocze; double teraz = b * (g[t.Hour] + 0.5 * (g[(t.Hour + 23) % 24] + g[(t.Hour + 1) % 24])), razem = b * g.Sum(); double udzial = teraz / (razem + 1); if (teraz >= 2.4 && udzial >= 0.3) pora = udzial * Math.Min(1, teraz / 3); }
                if (pary != null && pary.TryGetValue(x.Key, out var p)) { double n = p.Dni * Blednie(p.Ostatnio, t); if (n >= DniMin) para = Math.Min(1, n / (so.Dni * Blednie(so.Ostatnio, t) + 1)); }
                double o = 1 - (1 - Math.Min(1, pora)) * (1 - para); if (o >= 0.25) w.Add((x.Key, para > pora ? ostatnia : "", o));
            }
            return w.OrderByDescending(x => x.o).ThenBy(x => x.id, StringComparer.Ordinal).Take(ile).Select(x => (x.id, x.powod)).ToList();
        }
    }

    sealed partial class Okno
    {
        readonly Nauka nauka = Nauka.Wczytaj(); string ostatniaRzecz; IntPtr ostatnieOkno; System.Windows.Controls.StackPanel podsuwane; string podsuniete = "";
        void Uzyta(Rzecz r) { if (r == null || r.Id.StartsWith("sys:", StringComparison.Ordinal) || !Wszystko.Any(x => x.Id == r.Id)) return; ostatniaRzecz = r.Id; Uzywane.Teraz(r, DateTime.Now); if (r.Program && U.Statystyki) Statystyki.Uzyto(r.Id, DateTime.Now); if (nauka.Zanotuj(r.Id, DateTime.Now)) nauka.Zapisz(); }
        // program wyszedł na wierzch - także otwarty spoza Orbita
        void NaWierzchuTeraz(IntPtr h) { if (h == IntPtr.Zero || h == ostatnieOkno) { if (h == IntPtr.Zero) ostatnieOkno = h; return; } ostatnieOkno = h; Uzyta(RzeczOkna(h)); }
        internal Rzecz RzeczOkna(IntPtr h) { var p = Win.Program(h); if (p == "") return null; var r0 = otworzylo.TryGetValue(h, out var id) ? Wszystko.FirstOrDefault(r => r.Id == id) : null; return r0 ?? Wszystko.FirstOrDefault(r => r.Program && ToSamo(r, p)) ?? Wszystko.FirstOrDefault(r => r.Program && JegoOkno(r, h, p)); }   // na końcu programy ze sklepu i z własnym aktualizatorem

        // pod zegarem: do trzech rzeczy, które zwykle robisz o tej porze albo zaraz po tamtej; gdy Orbit jeszcze nie wie - zwykły napis
        void Podsun(bool rysuj) { if (NowePodpowiedzi(rysuj)) lukSrodka?.Invoke(); }
        bool NowePodpowiedzi(bool rysuj)
        {
            if (podsuwane == null) return false; double d = (double)podsuwane.Tag; var l = czyta ? new List<(string id, string powod)>() : nauka.Podpowiedz(DateTime.Now, ostatniaRzecz, id => Wszystko.Any(r => r.Id == id && !Dziala(r) && !U.Usuniete.Contains(id)), d < 340 ? 2 : 3);
            var nowe = string.Join("|", l); if (!rysuj && nowe == podsuniete) return false; podsuniete = nowe; podsuwane.Children.Clear();
            if (SaKsiezyce && l.Count > 0) return true;   // podpowiedzi stoją w prawym półksiężycu
            podsuwane.Children.Add(Kolo.T(czyta ? Tr("Chwileczkę…") : l.Count > 0 ? Tr("Może teraz") : U.Srodkowe(Wszystko).Any() ? Tr("Twoje rzeczy") : Tr("Połóż tu, co chcesz mieć pod ręką"), Math.Max(12, d * 0.034), System.Windows.FontWeights.Normal, Kolo.Szary)); if (l.Count == 0) return true;
            var rz = new System.Windows.Controls.StackPanel { Orientation = System.Windows.Controls.Orientation.Horizontal, HorizontalAlignment = System.Windows.HorizontalAlignment.Center, Margin = new System.Windows.Thickness(0, 3, 0, 2) }; podsuwane.Children.Add(rz); double s = Math.Max(34, Math.Min(50, d * 0.1));
            foreach (var (id, powod) in l)
            {
                var r = Wszystko.First(x => x.Id == id); var k = new Kolo(s, Kolo.TloProgram, Kolo.Mieta, 1.5) { Margin = new System.Windows.Thickness(4, 0, 4, 0), WSieci = r.Siec }; k.Sama(r.Ikona, Krotka(r.Nazwa), s * 0.6); if (r.Ikona == null) DajIkone(r, i => { r.Ikona = i; k.Obraz(i); });
                var z = powod == "" ? null : Wszystko.FirstOrDefault(x => x.Id == powod); k.ToolTip = Listwa.Dymek(Krotka(r.Nazwa).Split('\n')[0] + "\n" + (z == null ? Tr("Zwykle otwierasz o tej porze") : Tr("Zwykle otwierasz razem z: ") + Krotka(z.Nazwa).Split('\n')[0]));
                k.Click += (q, e) => { if (uklada) OpcjePodpowiedzi(r); else Otworz(r, k.TranslatePoint(new System.Windows.Point(s / 2, s / 2), pole)); }; k.MouseRightButtonUp += (q, e) => { e.Handled = true; OpcjePodpowiedzi(r); }; rz.Children.Add(k);
            }
            return true;
        }
        void OcenMuzyke(int nr, double ile) { if (nauka.Ocen(nr, ile, DateTime.Now)) nauka.Zapisz(); Podklad.Wagi = nauka.WagiMuzyki(DateTime.Now); }
        // tylko gdy Kosmos stoi spokojnie; bez odpowiedzi wiadomość sama zniknie i nic się nie zmieni
        internal void ZapytajOUlubione()
        {
            if (!IsActive || !WidacKosmos || w.T != Typ.Srodek || czyta || uklada || powitanie != null || ciagniete != null || nakladka.Visibility == System.Windows.Visibility.Visible || meldunek != null || rada != Rada.Brak) return; var id = nauka.DoUlubionych(DateTime.Now, i => Wszystko.Any(x => x.Id == i && !U.WSkrotach(x) && !U.Usuniete.Contains(i))); if (id == null) return;
            var r = Wszystko.First(x => x.Id == id); nauka.Pytane[id] = DateTime.Now; nauka.Zapisz(); Melduj(Meldunki.Nowe, Tr("Często używasz: ") + Krotka(r.Nazwa).Split('\n')[0], Tr("Dodać do ulubionych?"), Tr("Dodaj"), () => { if (U.KolejKolek.Count > 0) { DoSkrotow(r); return; } Przenies(r, "skroty"); }, r.Ikona);
        }
        void MenuNauki() => Krag(Srodek(), Tr("Uczenie się"), new List<(string, Action)>
        {
            (Tr(nauka.Wylaczona ? "Włącz" : "Wyłącz"), () => { nauka.Wylaczona = !nauka.Wylaczona; nauka.Zapisz(); Podklad.Wagi = nauka.WagiMuzyki(DateTime.Now); Rysuj(null, false); }),
            (Tr("Co wie Orbit?"), () => Pytanie(Tr("Orbit pamięta tylko, o jakiej porze i razem z czym otwierasz swoje rzeczy oraz jaką muzykę w tle wolisz o danej porze. Wszystko zostaje na tym komputerze. Podpowiada pod zegarem, gdy coś powtórzy się w trzech różnych dniach. O to, czego używasz często, zapyta, czy dodać do ulubionych.") + "\n\n" + Tr("Poznane rzeczy: ") + nauka.Rzeczy.Count, Tr("Rozumiem"), () => { }, true)),
            (Tr("Zapomnij wszystko"), () => Pytanie(Tr("Zapomnieć wszystko, czego Orbit się nauczył? Twój układ zostaje."), Tr("Zapomnij"), () => { nauka.Zapomnij(); Podklad.Wagi = nauka.WagiMuzyki(DateTime.Now); Zrobione(Tr("Zapomniane. Orbit uczy się od nowa.")); }))
        });
    }
}
