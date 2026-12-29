using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading;
using System.Web.Script.Serialization;

namespace VelivoOrbit
{
    // 🕘 kiedy ostatnio używany był program - własny zapis Orbita (właściciel 2026-12-27: „nie pokazuje programów dzisiaj, nawet claude uruchamiałem i nie ma na liście”).
    // Licznik Windows zna głównie to, co ruszyło z menu Start i paska zadań; tu liczy się każde wyjście programu na wierzch i każde otwarcie z Orbita. Lista bierze późniejszą z obu dat
    static class Uzywane
    {
        internal static string Plik = Path.Combine(Dziennik.Folder, "uzywane.json"); const int Najwiecej = 400; static readonly object _kl = new object(); static Dictionary<string, long> kiedy; static int zapisane; static bool nowe;
        static Dictionary<string, long> Kiedy()
        {
            if (kiedy != null) return kiedy; try { if (File.Exists(Plik)) kiedy = new JavaScriptSerializer { MaxJsonLength = int.MaxValue }.Deserialize<Dictionary<string, long>>(File.ReadAllText(Plik, Encoding.UTF8)); } catch (Exception ex) { Dziennik.Blad(ex, "uzywane.json"); } return kiedy ?? (kiedy = new Dictionary<string, long>());
        }
        internal static void Teraz(Rzecz r, DateTime t)
        {
            if (r == null || string.IsNullOrEmpty(r.Id)) return; if (r.Program && t > r.Ostatnio) r.Ostatnio = t; bool zapisz;
            lock (_kl) { var k = Kiedy(); zapisz = !k.TryGetValue(r.Id, out var byl) || new DateTime(byl).Date != t.Date || unchecked(Environment.TickCount - zapisane) > 60000; k[r.Id] = t.Ticks; nowe = true; }
            if (zapisz) ThreadPool.QueueUserWorkItem(_ => Zapisz());   // pierwszy raz tego dnia od razu, potem najwyżej raz na minutę
        }
        // także plik i folder: ich Ostatnio to data zmiany, a nie otwarcia
        internal static DateTime Kiedy(Rzecz r) { lock (_kl) if (Kiedy().TryGetValue(r.Id, out var t)) return new DateTime(Math.Max(t, r.Program ? r.Ostatnio.Ticks : 0)); return r.Program ? r.Ostatnio : DateTime.MinValue; }
        internal static void Dopisz(IEnumerable<Rzecz> l) { lock (_kl) { var k = Kiedy(); long teraz = DateTime.Now.Ticks; foreach (var r in l) if (r.Program && k.TryGetValue(r.Id, out var t) && t <= teraz && t > r.Ostatnio.Ticks) r.Ostatnio = new DateTime(t); } }
        internal static void Zapisz()
        {
            lock (_kl)
            {
                if (!nowe) return; zapisane = Environment.TickCount; if (kiedy.Count > Najwiecej) foreach (var x in kiedy.OrderBy(x => x.Value).Take(kiedy.Count - Najwiecej).Select(x => x.Key).ToList()) kiedy.Remove(x);
                try { Directory.CreateDirectory(Path.GetDirectoryName(Plik)); var t = Plik + ".tmp"; File.WriteAllText(t, new JavaScriptSerializer { MaxJsonLength = int.MaxValue }.Serialize(kiedy), new UTF8Encoding(false)); if (File.Exists(Plik)) File.Replace(t, Plik, null); else File.Move(t, Plik); nowe = false; }
                catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException) { Dziennik.Blad(ex, "uzywane.json"); }
            }
        }
        internal static void Wyczysc() { lock (_kl) { kiedy = new Dictionary<string, long>(); nowe = true; } Zapisz(); }
    }
}
