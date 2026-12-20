using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.IO.Pipes;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace Velivo
{
    // 🗣 polecenia Velivo Asystenta na tym komputerze (potok nazwany, tylko to konto): „szukaj” kanału albo filmu po tym, co powiedział użytkownik,
    // i „graj” wybranego - ta sama lista kanałów i biblioteka co Pilot i Kanapa; „pilot” = przycisk odtwarzacza, „stan” = co gra. Wiersz: pola oddzielone \u001f, wyniki \u001e.
    public partial class MainWindow
    {
        internal const string AsystentPotok = "Velivo.Odtwarzacz.Asystent";

        void StartAsystentPotok()
        {
            if (!VlcInstalled) return;   // program bez odtwarzacza filmów - Asystent zapyta inny program Velivo (ta sama nazwa potoku)
            Task.Run(async () =>
            {
                while (true)
                {
                    try
                    {
                        using (var p = new NamedPipeServerStream(AsystentPotok, PipeDirection.InOut, NamedPipeServerStream.MaxAllowedServerInstances, PipeTransmissionMode.Byte, PipeOptions.Asynchronous))
                        {
                            await p.WaitForConnectionAsync();
                            var r = new StreamReader(p, new UTF8Encoding(false)); var w = new StreamWriter(p, new UTF8Encoding(false)) { AutoFlush = true };
                            var linia = await r.ReadLineAsync();
                            var odp = await Dispatcher.InvokeAsync(() => AsystentWykonaj(linia ?? ""));
                            await w.WriteLineAsync(odp);
                        }
                    }
                    catch (Exception ex) { App.LogError(ex); await Task.Delay(2000); }
                }
            });
        }

        string AsystentWykonaj(string linia)
        {
            var a = linia.Split('\u001f');
            if (a[0] == "szukaj" && a.Length > 1)
            {
                var q = Norm(a[1]); if (q.Length == 0) return "";
                var wyn = new List<(string t, string n, double s)>();
                foreach (var c in KnownPlaylist()?.Channels ?? new List<IptvChannel>()) { var s = Podobne(q, Norm(c.Name)); if (s >= 0.45) wyn.Add(("tv", c.Name, s)); }
                foreach (var v in PilotBiblioteka()) { var n = ShownTitle(v, MetaFor(v.Path)); var s = Podobne(q, Norm(n)); if (s >= 0.45) wyn.Add(("film", n, s)); }   // od 0,45 - Asystent pyta „czy chodziło o…”, gdy nic pewnego
                return string.Join("\u001e", wyn.OrderByDescending(x => x.s).GroupBy(x => x.t + x.n).Select(g => g.First()).Take(6)
                    .Select(x => x.t + "\u001f" + x.n + "\u001f" + x.s.ToString("0.00", CultureInfo.InvariantCulture)));
            }
            if (a[0] == "graj" && a.Length > 2)
            {
                if (a[1] == "tv")
                {
                    var all = KnownPlaylist()?.Channels ?? new List<IptvChannel>(); int i = all.FindIndex(c => c.Name == a[2]); if (i < 0) return "brak";
                    foreach (var x in all) _iptvPlaying[x.Url] = x;
                    if (_kanapa != null) _kanapa.Close();
                    PlayVideos(all.Select(x => x.Url).ToArray(), i);   // poprzedni / następny = kanały tej samej listy (jak z Pilota)
                    return "ok";
                }
                var v = PilotBiblioteka().FirstOrDefault(x => ShownTitle(x, MetaFor(x.Path)) == a[2]); if (v == null) return "brak";
                if (_kanapa != null) _kanapa.Close();
                _pilotResume = "wznow";   // głosem - bez pytania o wznowienie, od miejsca, gdzie skończyłeś
                PlayVideos(new[] { v.Path }, 0);
                return "ok";
            }
            if (a[0] == "pilot" && a.Length > 2)   // ⏯ te same czynności co przyciski odtwarzacza i Pilot (pauza, następny, głośność…); pusta odpowiedź = nic nie gra
            {
                if (_vlcPilotCmd == null) return "";
                _vlcPilotCmd(a[1], a[2], a.Length > 3 && double.TryParse(a[3], NumberStyles.Float, CultureInfo.InvariantCulture, out var n) ? n : 0);
                return "ok";
            }
            if (a[0] == "stan")   // co gra: rodzaj, nazwa, stan, głośność, co teraz leci na kanale
            {
                if (!(_vlcPilotState?.Invoke() is Dictionary<string, object> d)) return "";
                string S(string k) => d.TryGetValue(k, out var x) ? Convert.ToString(x, CultureInfo.InvariantCulture) ?? "" : "";
                return string.Join("\u001f", S("kind"), S("name"), S("st"), S("vol"), S("now"));
            }
            return "";
        }

        // porównanie mowy z nazwą: małe litery, bez ogonków i znaków, liczebniki jako cyfry („tvp jeden” = „TVP 1 HD”, „tvn dwadzieścia cztery” = „TVN 24”);
        // dokładna nazwa (bez „hd”, „pl”…) = 1, nazwa zawierająca powiedziane słowa = 0,9–1 (krótsza wyżej), inaczej średnia podobieństwa słów (odległość edycyjna)
        static readonly Dictionary<string, int> Liczebniki = new Dictionary<string, int>
        {
            ["zero"] = 0, ["jeden"] = 1, ["jedynka"] = 1, ["dwa"] = 2, ["dwojka"] = 2, ["trzy"] = 3, ["trojka"] = 3, ["cztery"] = 4, ["czworka"] = 4, ["piec"] = 5, ["piatka"] = 5, ["szesc"] = 6, ["siedem"] = 7, ["osiem"] = 8, ["dziewiec"] = 9, ["dziesiec"] = 10,
            ["jedenascie"] = 11, ["dwanascie"] = 12, ["trzynascie"] = 13, ["czternascie"] = 14, ["pietnascie"] = 15, ["szesnascie"] = 16, ["siedemnascie"] = 17, ["osiemnascie"] = 18, ["dziewietnascie"] = 19,
            ["dwadziescia"] = 20, ["trzydziesci"] = 30, ["czterdziesci"] = 40, ["piecdziesiat"] = 50, ["szescdziesiat"] = 60, ["siedemdziesiat"] = 70, ["osiemdziesiat"] = 80, ["dziewiecdziesiat"] = 90,
            ["one"] = 1, ["two"] = 2, ["three"] = 3, ["four"] = 4, ["five"] = 5, ["six"] = 6, ["seven"] = 7, ["eight"] = 8, ["nine"] = 9, ["ten"] = 10, ["twenty"] = 20
        };
        static readonly HashSet<string> Dodatki = new HashSet<string> { "hd", "fhd", "uhd", "sd", "4k", "pl", "hevc", "tv" };
        static string Norm(string s)
        {
            var d = (s ?? "").ToLowerInvariant().Replace('ł', 'l').Normalize(NormalizationForm.FormD); var b = new StringBuilder();
            foreach (var ch in d) { if (CharUnicodeInfo.GetUnicodeCategory(ch) == UnicodeCategory.NonSpacingMark) continue; b.Append(char.IsLetterOrDigit(ch) ? ch : ' '); }
            var w = new List<string>();
            foreach (var x in b.ToString().Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries))
            {
                if (!Liczebniki.TryGetValue(x, out var n)) { w.Add(x); continue; }
                if (w.Count > 0 && n < 10 && int.TryParse(w[w.Count - 1], out var p) && p >= 20 && p % 10 == 0) w[w.Count - 1] = (p + n).ToString();   // „dwadzieścia cztery” = 24
                else w.Add(n.ToString());
            }
            return string.Join(" ", w);
        }
        // brzmienie zamiast pisowni: model mowy zapisuje tytuł tak, jak go słyszy („matriks” = „Matrix”, „szerlok” = „Sherlock”, „dżoker” = „Joker”)
        static string Fon(string w)
        {
            var b = new StringBuilder(w.Replace("dz", "j").Replace("sch", "s").Replace("sh", "s").Replace("sz", "s").Replace("cz", "c").Replace("ch", "h").Replace("ph", "f").Replace("th", "t")
                .Replace("ck", "k").Replace("qu", "kw").Replace("x", "ks").Replace("w", "v").Replace("y", "i").Replace("j", "i").Replace("rz", "z").Replace("q", "k"));
            for (int i = b.Length - 1; i > 0; i--) if (b[i] == b[i - 1]) b.Remove(i, 1);   // podwójne litery jak pojedyncze
            return b.ToString();
        }

        static double Podobne(string q, string n)
        {
            if (n.Length == 0) return 0;
            var bez = string.Join(" ", n.Split(' ').Where(x => !Dodatki.Contains(x))); if (bez.Length == 0) bez = n;
            if (q == bez || q == n) return 1;
            if ((" " + n + " ").Contains(" " + q + " ")) return 0.9 + 0.1 * q.Length / n.Length;
            var nw = n.Split(' '); var qw = q.Split(' ').Where(x => x.Length > 1 || char.IsDigit(x[0])).ToArray(); if (qw.Length == 0) qw = q.Split(' ');   // „o”, „w” - wtrącenia modelu mowy
            double suma = 0;
            foreach (var w in qw) { var fw = Fon(w); suma += nw.Max(x => { var fx = Fon(x); return 1 - Lev(fw, fx) / (double)Math.Max(1, Math.Max(fw.Length, fx.Length)); }); }
            // model mowy dzieli i skleja słowa inaczej („amator” → „o matur”): całość bez odstępów porównana z 1–3 kolejnymi słowami nazwy
            var fq = Fon(q.Replace(" ", "")); double razem = 0;
            for (int i = 0; i < nw.Length; i++) for (int k = 1; k <= 3 && i + k <= nw.Length; k++)
            { var fx = Fon(string.Concat(nw.Skip(i).Take(k))); razem = Math.Max(razem, 1 - Lev(fq, fx) / (double)Math.Max(1, Math.Max(fq.Length, fx.Length))); }
            suma = Math.Max(suma, razem * qw.Length);
            return suma / qw.Length * 0.9;   // podobne, ale nie dokładne - zawsze niżej niż trafienie słowo w słowo
        }
    }
}
