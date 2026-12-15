using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Windows;
using System.Windows.Threading;
using Microsoft.Web.WebView2.Core;

namespace Velivo
{
    // Wskaznik procesora na pasku (Ustawienia -> Karty, domyslnie wylaczony): ile procesora i pamieci zuzywa Velivo
    // RAZEM z silnikiem stron (osobne procesy WebView2: przegladarka, karty, GPU...) i na ilu rdzeniach. Pomiar co 2 s,
    // tylko gdy wlaczony; nic nie wysyla - liczy z czasu procesora procesow na tym komputerze.
    public partial class MainWindow
    {
        DispatcherTimer _cpuTimer;
        readonly Dictionary<int, TimeSpan> _cpuLast = new Dictionary<int, TimeSpan>();
        DateTime _cpuLastAt;

        // % calego procesora (wszystkie rdzenie = 100%) z przyrostu czasu procesora w danym odstepie
        internal static double CpuPercent(TimeSpan cpuDelta, TimeSpan wall, int cores)
        {
            if (wall.TotalMilliseconds <= 0 || cores <= 0 || cpuDelta < TimeSpan.Zero) return 0;
            return Math.Min(100, cpuDelta.TotalMilliseconds / (wall.TotalMilliseconds * cores) * 100);
        }

        void UpdateCpuMeter()
        {
            bool on = _settings.ShowCpuMeter;
            CpuBtn.Visibility = on ? Visibility.Visible : Visibility.Collapsed;
            if (!on) { if (_cpuTimer != null) _cpuTimer.Stop(); _cpuLast.Clear(); return; }
            if (_cpuTimer == null)
            {
                _cpuTimer = new DispatcherTimer(DispatcherPriority.Background) { Interval = TimeSpan.FromSeconds(2) };
                _cpuTimer.Tick += (s, e) => MeasureCpu();
            }
            _cpuLastAt = DateTime.UtcNow;
            _cpuTimer.Start();
            MeasureCpu();
        }

        void MeasureCpu()
        {
            var procs = new List<KeyValuePair<int, string>> { new KeyValuePair<int, string>(Environment.ProcessId, L.T("Velivo (okno)")) };
            try
            {
                if (_env != null)
                    foreach (var p in _env.GetProcessInfos())
                        procs.Add(new KeyValuePair<int, string>(p.ProcessId, KindName(p.Kind)));
            }
            catch (Exception) { }
            var now = DateTime.UtcNow; var wall = now - _cpuLastAt; _cpuLastAt = now;
            int cores = Environment.ProcessorCount;
            var byKind = new Dictionary<string, double[]>();   // nazwa -> [procent, MB, liczba]
            var seen = new HashSet<int>();
            var prio = new Dictionary<string, string>();
            double total = 0, mem = 0;
            foreach (var kv in procs)
            {
                if (!seen.Add(kv.Key)) continue;
                try
                {
                    using (var p = Process.GetProcessById(kv.Key))
                    {
                        var cpu = p.TotalProcessorTime; TimeSpan prev;
                        double pct = _cpuLast.TryGetValue(kv.Key, out prev) ? CpuPercent(cpu - prev, wall, cores) : 0;
                        _cpuLast[kv.Key] = cpu;
                        double mb = p.WorkingSet64 / 1048576.0;
                        double[] a; if (!byKind.TryGetValue(kv.Value, out a)) byKind[kv.Value] = a = new double[3];
                        a[0] += pct; a[1] += mb; a[2]++;
                        total += pct; mem += mb;
                        if (!prio.ContainsKey(kv.Value))   // ustawienia menedzera procesora (np. skrypt PowerShell): priorytet i dozwolone rdzenie
                            try { prio[kv.Value] = p.PriorityClass + " · " + BitCount((long)p.ProcessorAffinity) + "/" + cores; } catch (Exception) { }
                    }
                }
                catch (Exception) { }   // proces wlasnie sie zamknal
            }
            foreach (var id in _cpuLast.Keys.Where(k => !seen.Contains(k)).ToList()) _cpuLast.Remove(id);
            CpuBtn.Content = "⚙ " + Math.Round(total) + "%";
            var tip = (L.En ? "Processor used by Velivo and its page engine" : "Procesor zużywany przez Velivo i jego silnik stron")
                + "\n" + (L.En ? "Total: " : "Razem: ") + total.ToString("0.0") + "% · " + Math.Round(mem) + " MB · "
                + procs.Select(p => p.Key).Distinct().Count() + (L.En ? " processes" : " procesów")
                + "\n" + (L.En ? "Your processor: " : "Twój procesor: ") + cores + (L.En ? " logical cores (100% = all)" : " rdzeni logicznych (100% = wszystkie)");
            foreach (var kv in byKind.OrderByDescending(k => k.Value[0]))
                tip += "\n  " + kv.Key + (kv.Value[2] > 1 ? " ×" + kv.Value[2] : "") + ": " + kv.Value[0].ToString("0.0") + "% · " + Math.Round(kv.Value[1]) + " MB"
                    + (prio.ContainsKey(kv.Key) ? (L.En ? " · priority " : " · priorytet ") + prio[kv.Key] + (L.En ? " cores" : " rdzeni") : "");
            tip += "\n" + (L.En ? "Click: open Windows Task Manager" : "Kliknij: otwórz Menedżer zadań Windows");
            CpuBtn.ToolTip = tip;
        }

        internal static int BitCount(long mask) { int n = 0; while (mask != 0) { n += (int)(mask & 1); mask = (long)((ulong)mask >> 1); } return n; }

        static string KindName(CoreWebView2ProcessKind k)
        {
            switch (k)
            {
                case CoreWebView2ProcessKind.Browser: return L.T("Silnik – główny");
                case CoreWebView2ProcessKind.Renderer: return L.T("Silnik – strony (karty)");
                case CoreWebView2ProcessKind.Gpu: return L.T("Silnik – grafika (GPU)");
                case CoreWebView2ProcessKind.Utility: return L.T("Silnik – dźwięk, sieć, inne");
                default: return L.T("Silnik – dodatki i inne");
            }
        }

        void CpuBtn_Click(object sender, RoutedEventArgs e)
        {
            try { Process.Start(new ProcessStartInfo("taskmgr.exe") { UseShellExecute = true }); } catch (Exception) { }
        }
    }
}
