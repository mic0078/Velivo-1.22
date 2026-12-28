using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.ComponentModel;
using System.Diagnostics;
using System.IO;
using System.IO.Pipes;
using System.Linq;
using System.Security.Principal;
using System.Text;
using System.Threading;
using static Velivo.Jezyk;

namespace VelivoOrbit
{
    // 🚪 śluza: mały proces z uprawnieniami administratora, który wykonuje tylko cztery polecenia Orbita (wyłącznik sieci, osłona programów, osłona stron w programach, koniec). Windows pyta o zgodę raz, przy pierwszym użyciu.
    // Trzyma filtry wyłącznika, więc żyje także bez Orbita; gdy sieć jest włączona i nikt nic nie chce przez 10 minut, sama się kończy. Działa z własnej kopii pliku, dlatego nie przeszkadza instalatorowi
    static class Sluza
    {
        const string Nazwa = "Velivo.Orbit.Sluza"; static string Rura => Nazwa + "." + Process.GetCurrentProcess().SessionId;
        static readonly object _kl = new object(); static NamedPipeServerStream rura; static StreamWriter pisz; static BlockingCollection<string> odpowiedzi;
        internal static int Stan { get; private set; } internal static DateTime Od { get; private set; } internal static event Action<bool> Zmiana;   // true = śluza znikła sama i sieć wróciła bez polecenia
        internal static Func<string[], string> Proba = null;   // zamiast śluzy, w testach

        // ---------- strona Orbita ----------
        internal static bool Dziala() { try { using (Mutex.OpenExisting(Nazwa)) return true; } catch (WaitHandleCannotBeOpenedException) { return false; } catch (UnauthorizedAccessException) { return true; } }
        // po starcie Orbita: wyłącznik mógł zostać włączony wcześniej
        internal static void Dolacz() { if (Dziala()) ThreadPool.QueueUserWorkItem(_ => { try { lock (_kl) Polacz(8000, null); } catch (Exception ex) { Dziennik.Blad(ex, "śluza"); } }); }

        // w tle, nigdy w wątku okna. null = zrobione, inaczej powód słowami
        internal static string Zrob(params string[] co)
        {
            if (Proba != null) { var x = Proba(co); if (x == null && co[0] == "SIEC") Nowy(int.Parse(co[1]), DateTime.Now, false); return x; }
            lock (_kl) try
            {
                if (rura?.IsConnected != true && !Polacz(8000, Dziala() ? (Action)null : Uruchom)) return Tr("Windows nie odpowiedział na czas. Spróbuj jeszcze raz");
                while (odpowiedzi.TryTake(out var _)) { } pisz.WriteLine(string.Join("\t", co)); if (!odpowiedzi.TryTake(out var o, 60000)) return Tr("Windows nie odpowiedział na czas. Spróbuj jeszcze raz"); return Przyjmij(o);
            }
            catch (Win32Exception ex) when (ex.NativeErrorCode == 1223) { return Tr("Bez zgody Windows nic się nie zmieniło"); }
            catch (Exception ex) when (ex is Win32Exception || ex is IOException || ex is UnauthorizedAccessException || ex is InvalidOperationException) { Dziennik.Blad(ex, "śluza"); return ex.Message; }
        }
        static void Uruchom()
        {
            var ja = typeof(Sluza).Assembly.Location; var kopia = Path.Combine(Dziennik.Folder, "VelivoOrbitSluza.exe"); Directory.CreateDirectory(Dziennik.Folder); File.Copy(ja, kopia, true);
            using (Process.Start(new ProcessStartInfo(kopia, "--sluza " + Rura) { UseShellExecute = true, Verb = "runas", WindowStyle = ProcessWindowStyle.Hidden })) { }
        }
        static bool Polacz(int ms, Action uruchom)
        {
            rura?.Dispose(); var r = rura = new NamedPipeServerStream(Rura, PipeDirection.InOut, 1, PipeTransmissionMode.Byte, PipeOptions.Asynchronous); var o = odpowiedzi = new BlockingCollection<string>(); IAsyncResult a = null;
            try { a = r.BeginWaitForConnection(null, null); uruchom?.Invoke(); if (!a.AsyncWaitHandle.WaitOne(uruchom == null ? ms : 20000)) { r.Dispose(); rura = null; return false; } r.EndWaitForConnection(a); } catch { r.Dispose(); rura = null; throw; }
            pisz = new StreamWriter(r, new UTF8Encoding(false)) { AutoFlush = true };
            new Thread(() => { try { using (var c = new StreamReader(r, Encoding.UTF8)) for (string l; (l = c.ReadLine()) != null;) o.Add(l); } catch (Exception ex) when (ex is IOException || ex is ObjectDisposedException || ex is InvalidOperationException) { } if (ReferenceEquals(rura, r)) { r.Dispose(); if (Stan != 0) Nowy(0, DateTime.Now, true); } }) { IsBackground = true, Name = "śluza" }.Start();
            if (!o.TryTake(out var pierwsza, 8000)) return false; Przyjmij(pierwsza); return true;
        }
        static string Przyjmij(string o)
        {
            var c = o.Split('\t'); if (c.Length >= 3 && int.TryParse(c[1], out int s) && long.TryParse(c[2], out long t)) Nowy(s, new DateTime(t, DateTimeKind.Utc).ToLocalTime(), false); return c[0] == "OK" ? null : c.Length > 3 ? c[3] : o;
        }
        static void Nowy(int s, DateTime od, bool sama) { bool inny = Stan != s; Stan = s; Od = od; if (inny) Zmiana?.Invoke(sama); }

        // instalator przed odinstalowaniem: sieć wraca, śluza się kończy
        internal static int Zakoncz() { if (!Dziala()) return 0; Zrob("KONIEC"); return 0; }

        // ---------- śluza ----------
        internal static int Praca(string nazwa)
        {
            using (var jeden = new Mutex(true, Nazwa, out bool pierwsza)) using (var kto = WindowsIdentity.GetCurrent())
            {
                if (!pierwsza || !new WindowsPrincipal(kto).IsInRole(WindowsBuiltInRole.Administrator)) return 1; long od = DateTime.UtcNow.Ticks; int bez = 0;
                while (true) using (var r = new NamedPipeClientStream(".", nazwa, PipeDirection.InOut, PipeOptions.Asynchronous))
                {
                    try { r.Connect(20); } catch (Exception ex) when (ex is TimeoutException || ex is IOException || ex is UnauthorizedAccessException) { if (OdcieciaSieci.Stan == 0 && ++bez > 10) return 0; Thread.Sleep(1500); continue; }
                    bez = 0; try
                    {
                        var c = new StreamReader(r, Encoding.UTF8); var p = new StreamWriter(r, new UTF8Encoding(false)) { AutoFlush = true }; string blad = null; try { OdcieciaSieci.Sprawdz(); } catch (InvalidOperationException ex) { blad = ex.Message; }
                        void Odp(string b) => p.WriteLine((b == null ? "OK" : "BLAD") + "\t" + OdcieciaSieci.Stan + "\t" + od + (b == null ? "" : "\t" + b.Replace('\t', ' ').Replace('\r', ' ').Replace('\n', ' '))); Odp(blad);
                        while (true)
                        {
                            var czeka = c.ReadLineAsync(); while (!czeka.Wait(600000)) if (OdcieciaSieci.Stan == 0) return 0; if (czeka.Result == null) break; var x = czeka.Result.Split('\t'); if (x[0] == "KONIEC") { OdcieciaSieci.Ustaw(0); Odp(null); return 0; }
                            try { if (x[0] == "SIEC") { int s = Math.Max(0, Math.Min(2, int.Parse(x[1]))); OdcieciaSieci.Ustaw(s); od = DateTime.UtcNow.Ticks; } else if (x[0] == "TARCZA") Zapora.Ustaw(Math.Max(0, Math.Min(2, int.Parse(x[1]))), x.Skip(2).Where(f => f.EndsWith(".exe", StringComparison.OrdinalIgnoreCase) && Path.IsPathRooted(f))); else if (x[0] == "STRONY") SilnikStron.Ustaw(x[1], Math.Max(0, Math.Min(2, int.Parse(x[2]))), x.Skip(3)); Odp(null); }
                            catch (Exception ex) { Odp(ex.GetBaseException().Message); }
                        }
                    }
                    catch (Exception ex) when (ex is IOException || ex is AggregateException || ex is ObjectDisposedException) { }   // Orbit zamknięty w trakcie: przy włączonym wyłączniku czekamy na jego powrót
                    if (OdcieciaSieci.Stan == 0) return 0;
                }
            }
        }
    }
}
