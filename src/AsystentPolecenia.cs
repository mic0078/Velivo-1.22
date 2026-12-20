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
                var q = Dopasowanie.Norm(a[1]); if (q.Length == 0) return "";
                var wyn = new List<(string t, string n, double s)>();
                foreach (var c in KnownPlaylist()?.Channels ?? new List<IptvChannel>()) { var s = Dopasowanie.Podobne(q, Dopasowanie.Norm(c.Name)); if (s >= 0.45) wyn.Add(("tv", c.Name, s)); }
                foreach (var v in PilotBiblioteka()) { var n = ShownTitle(v, MetaFor(v.Path)); var s = Dopasowanie.Podobne(q, Dopasowanie.Norm(n)); if (s >= 0.45) wyn.Add(("film", n, s)); }   // od 0,45 - Asystent pyta „czy chodziło o…”, gdy nic pewnego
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
    }
}
