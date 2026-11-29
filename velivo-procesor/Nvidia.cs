using System;
using System.Runtime.InteropServices;
using System.Collections.Generic;
using System.Text;

namespace VelivoProcesor
{
    // 🎮 karta NVIDIA przez oficjalną bibliotekę sterownika (nvml.dll, instaluje ją każdy sterownik NVIDIA): odczyt i limit mocy.
    // Limit mocy: tylko z uprawnieniami administratora i tylko, gdy karta pozwala (laptopy zwykle nie) - wynik słowami.
    // Limit zegara (SetGpuLockedClocks) działa też tam, gdzie limit mocy jest zablokowany. Sterownik kasuje oba po ponownym uruchomieniu - Pilnuj ustawia je od nowa.
    static class Nv
    {
        const string D = "nvml.dll";
        [DllImport(D, CallingConvention = CallingConvention.Cdecl)] static extern int nvmlInit_v2();
        [DllImport(D, CallingConvention = CallingConvention.Cdecl)] static extern int nvmlDeviceGetHandleByIndex_v2(uint i, out IntPtr h);
        [DllImport(D, CallingConvention = CallingConvention.Cdecl)] static extern int nvmlDeviceGetName(IntPtr h, byte[] n, uint len);
        [DllImport(D, CallingConvention = CallingConvention.Cdecl)] static extern int nvmlDeviceGetTemperature(IntPtr h, int sensor, out uint t);
        [DllImport(D, CallingConvention = CallingConvention.Cdecl)] static extern int nvmlDeviceGetUtilizationRates(IntPtr h, out Uz u);
        [DllImport(D, CallingConvention = CallingConvention.Cdecl)] static extern int nvmlDeviceGetMemoryInfo(IntPtr h, out Pam m);
        [DllImport(D, CallingConvention = CallingConvention.Cdecl)] static extern int nvmlDeviceGetPowerUsage(IntPtr h, out uint mw);
        [DllImport(D, CallingConvention = CallingConvention.Cdecl)] static extern int nvmlDeviceGetClockInfo(IntPtr h, int typ, out uint mhz);
        [DllImport(D, CallingConvention = CallingConvention.Cdecl)] static extern int nvmlDeviceGetPowerManagementLimit(IntPtr h, out uint mw);
        [DllImport(D, CallingConvention = CallingConvention.Cdecl)] static extern int nvmlDeviceGetPowerManagementDefaultLimit(IntPtr h, out uint mw);
        [DllImport(D, CallingConvention = CallingConvention.Cdecl)] static extern int nvmlDeviceGetPowerManagementLimitConstraints(IntPtr h, out uint min, out uint max);
        [DllImport(D, CallingConvention = CallingConvention.Cdecl)] static extern int nvmlDeviceSetPowerManagementLimit(IntPtr h, uint mw);
        [DllImport(D, CallingConvention = CallingConvention.Cdecl)] static extern int nvmlDeviceGetMaxClockInfo(IntPtr h, int typ, out uint mhz);
        [DllImport(D, CallingConvention = CallingConvention.Cdecl)] static extern int nvmlDeviceSetGpuLockedClocks(IntPtr h, uint min, uint max);
        [DllImport(D, CallingConvention = CallingConvention.Cdecl)] static extern int nvmlDeviceResetGpuLockedClocks(IntPtr h);
        [DllImport(D, CallingConvention = CallingConvention.Cdecl)] static extern int nvmlDeviceGetDecoderUtilization(IntPtr h, out uint u, out uint okresUs);
        [DllImport(D, CallingConvention = CallingConvention.Cdecl)] static extern int nvmlDeviceGetEncoderUtilization(IntPtr h, out uint u, out uint okresUs);
        [StructLayout(LayoutKind.Sequential)] struct Uz { public uint Gpu, Mem; }
        [StructLayout(LayoutKind.Sequential)] struct Pam { public ulong Total, Free, Used; }

        static IntPtr h; static bool proba; public static string Nazwa = "", Brak = "";
        public static bool Jest => h != IntPtr.Zero;

        public static bool Otworz()
        {
            if (proba) return Jest; proba = true;
            try
            {
                int e = nvmlInit_v2(); if (e != 0) { Brak = "sterownik NVIDIA nie odpowiada (kod " + e + ")"; return false; }
                if (nvmlDeviceGetHandleByIndex_v2(0, out h) != 0) { h = IntPtr.Zero; Brak = "brak karty NVIDIA"; return false; }
                var b = new byte[96]; if (nvmlDeviceGetName(h, b, 96) == 0) Nazwa = Encoding.ASCII.GetString(b).TrimEnd('\0');
                return true;
            }
            catch (DllNotFoundException) { Brak = "brak karty NVIDIA albo jej sterownika"; }
            catch (Exception ex) { Brak = ex.Message; }
            h = IntPtr.Zero; return false;
        }

        public sealed class Stan { public double Temp = -1, Uzycie = -1, PamUz = -1, PamMax = -1, Moc = -1, Zegar = -1, ZegarPam = -1, Limit = -1, LimitDom = -1, LimitMin = -1, LimitMax = -1, ZegarMax = -1, Wideo = -1; }

        public static Stan Odczyt()
        {
            var s = new Stan(); if (!Otworz()) return s;
            try
            {
                if (nvmlDeviceGetTemperature(h, 0, out var t) == 0) s.Temp = t;
                if (nvmlDeviceGetUtilizationRates(h, out var u) == 0) s.Uzycie = u.Gpu;
                if (nvmlDeviceGetDecoderUtilization(h, out var dk, out _) == 0) s.Wideo = dk;
                if (nvmlDeviceGetEncoderUtilization(h, out var ek, out _) == 0) s.Wideo = Math.Max(s.Wideo, ek);
                if (nvmlDeviceGetMemoryInfo(h, out var m) == 0) { s.PamUz = m.Used / 1048576.0; s.PamMax = m.Total / 1048576.0; }
                if (nvmlDeviceGetPowerUsage(h, out var p) == 0) s.Moc = p / 1000.0;
                if (nvmlDeviceGetClockInfo(h, 0, out var c) == 0) s.Zegar = c;
                if (nvmlDeviceGetClockInfo(h, 2, out var cm) == 0) s.ZegarPam = cm;
                if (nvmlDeviceGetPowerManagementLimit(h, out var l) == 0) s.Limit = l / 1000.0;
                if (nvmlDeviceGetPowerManagementDefaultLimit(h, out var ld) == 0) s.LimitDom = ld / 1000.0;
                if (nvmlDeviceGetMaxClockInfo(h, 0, out var zm) == 0) s.ZegarMax = zm;
                if (s.Limit > 0 && nvmlDeviceGetPowerManagementLimitConstraints(h, out var mn, out var mx) == 0 && mx > mn) { s.LimitMin = mn / 1000.0; s.LimitMax = mx / 1000.0; }
            }
            catch (Exception) { }
            return s;
        }

        // "" = ustawione; inaczej powód słowami
        public static string UstawLimit(double w)
        {
            if (!Otworz()) return Brak;
            int e; try { e = nvmlDeviceSetPowerManagementLimit(h, (uint)Math.Round(w * 1000)); } catch (Exception ex) { return ex.Message; }
            return e == 3 ? "ta karta nie pozwala zmieniać limitu mocy (laptopy zwykle mają go zablokowanego przez producenta)" : Powod(e);
        }

        static string Powod(int e) => e == 0 ? "" : e == 3 ? "ta karta na to nie pozwala" : e == 4 ? "potrzebna zgoda administratora" : e == 2 ? "wartość poza zakresem karty" : "sterownik odmówił (kod " + e + ")";

        // 🌙 limit zegara rdzenia (jak „limit zegara GPU” w innych programach) - działa też na laptopach, gdzie limit mocy jest zablokowany; mhz <= 0 = bez limitu
        public static string UstawZegar(double mhz)
        {
            if (!Otworz()) return Brak;
            try
            {
                if (mhz <= 0) return Powod(nvmlDeviceResetGpuLockedClocks(h));
                int e = nvmlDeviceSetGpuLockedClocks(h, 0, (uint)mhz);
                if (e == 2) e = nvmlDeviceSetGpuLockedClocks(h, 210, (uint)mhz);   // część kart nie przyjmuje dolnej granicy 0
                return Powod(e);
            }
            catch (Exception ex) { return ex.Message; }
        }

        // 🎛 profile karty: limit zegara jako część zegara maksymalnego; „wlasny” = suwak; Auto - zapamiętany profil programu albo obciążenie karty
        public static readonly (string Key, string Nazwa, double Czesc)[] Profile = { ("cichy", "🌙 Cichy", 0.6), ("zrownowazony", "⚖ Zrównoważony", 0.8), ("wydajny", "🚀 Wydajny", 0), ("wlasny", "✋ Własny", -1), ("auto", "🧠 Auto", -1) };
        public static string Nazwa_(string k) { foreach (var p in Profile) if (p.Key == k) return p.Nazwa; return "Bez limitu"; }
        public static string Profil(Silnik s) => s.Get("gpu-profil") ?? (double.TryParse(s.Get("gpu-zegar-mhz"), System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out var z) && z > 0 ? "wlasny" : "wydajny");
        public static string Biezacy, Teraz = "", Powod_ = "", Blad = "", Prog = "";   // do okna: profil w użyciu, dlaczego (Auto), błąd ustawiania, ostatni program (bez Velivo Procesor)
        static readonly Queue<double> uz = new Queue<double>(); public static double AutoMhz; static int tick; static double ustawione = -2;

        // zapamiętane profile programów: „gpu-apps” = program=profil|program=profil
        public static Dictionary<string, string> Apps(Silnik s)
        {
            var d = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            foreach (var x in (s.Get("gpu-apps") ?? "").Split('|')) { int i = x.IndexOf('='); if (i > 0) d[x.Substring(0, i)] = x.Substring(i + 1); }
            return d;
        }
        public static string AppGet(Silnik s, string prog) => string.IsNullOrEmpty(prog) ? null : Apps(s).TryGetValue(prog, out var v) ? v : null;
        public static void AppSet(Silnik s, string prog, string k)
        {
            var d = Apps(s); if (k == null) d.Remove(prog); else d[prog] = k;
            var l = new List<string>(); foreach (var kv in d) l.Add(kv.Key + "=" + kv.Value); s.Put("gpu-apps", string.Join("|", l));
        }

        // okna Windows i samego programu - nie są „programem” do zapamiętania profilu
        static readonly string[] Systemowe = { "velivoprocesor", "searchhost", "explorer", "shellexperiencehost", "startmenuexperiencehost", "applicationframehost", "lockapp", "taskmgr", "textinputhost", "idle" };

        public static double Cel(Silnik s, string k, double max)
        {
            if (k == "wlasny") return double.TryParse(s.Get("gpu-zegar-mhz"), System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out var z) && z > 0 ? z : 0;
            foreach (var p in Profile) if (p.Key == k && p.Czesc > 0) return Math.Round(max * p.Czesc / 15) * 15;
            return 0;   // wydajny = bez limitu
        }

        // co sekundę z pętli pomiarów; zmiana limitu tylko przy zmianie celu, co 30 s ponownie, gdy sterownik go skasował
        public static void Pilnuj(Silnik s, string prog)
        {
            if (!string.IsNullOrEmpty(prog) && Array.IndexOf(Systemowe, prog.ToLowerInvariant()) < 0) Prog = prog;
            var k = Profil(s); if (k == "wydajny" && ustawione == -2 && string.IsNullOrEmpty(s.Get("gpu-limit-w")) || !Silnik.Admin() || !Otworz()) { Teraz = Nazwa_(k); return; }   // nic nie ustawiałem - nie ruszam (inny program może sterować)
            var st = Odczyt(); if (st.ZegarMax <= 0) return;
            double cel;
            if (k == "auto")
            {   // 🧠 regulacja na bieżąco (co sekundę): karta ma tyle zegara, ile program teraz potrzebuje - nic nie jest ustawiane na stałe
                uz.Enqueue(Math.Max(0, Math.Max(st.Uzycie, st.Wideo))); while (uz.Count > 2) uz.Dequeue(); double sr = 0; foreach (var v in uz) sr += v; sr /= uz.Count;   // dekodowanie filmu/TV też liczy się jako praca karty
                var zap = AppGet(s, Prog); double sufit = !string.IsNullOrEmpty(zap) && zap != "auto" ? Cel(s, zap, st.ZegarMax) : 0; if (sufit <= 0) sufit = st.ZegarMax;   // zapamiętany profil programu = najwyżej tyle
                double dol = Math.Min(sufit, Math.Round(st.ZegarMax * 0.4 / 15) * 15);
                if (AutoMhz <= 0) AutoMhz = sufit;
                if (st.Temp >= 85) { AutoMhz -= 60; Powod_ = "karta gorąca (" + st.Temp.ToString("0") + " °C) – zwalniam"; }
                else if (sr >= 95) { AutoMhz += st.ZegarMax * 0.15; Powod_ = "program potrzebuje mocy (" + sr.ToString("0") + " %) – przyspieszam"; }
                else if (sr >= 85) { AutoMhz += 60; Powod_ = "karta prawie pełna (" + sr.ToString("0") + " %) – dodaję"; }
                else if (sr < 65) { AutoMhz -= 30; Powod_ = "karta ma zapas (" + sr.ToString("0") + " %) – zwalniam, chłodniej"; }
                else Powod_ = "w sam raz (" + sr.ToString("0") + " %)";
                AutoMhz = Math.Max(dol, Math.Min(sufit, Math.Round(AutoMhz / 15) * 15));
                if (sufit < st.ZegarMax) Powod_ += ", najwyżej " + Nazwa_(zap) + " dla " + Prog;
                cel = AutoMhz >= st.ZegarMax ? 0 : AutoMhz; Biezacy = null; Teraz = "🧠 Auto – " + (cel > 0 ? AutoMhz.ToString("0") + " MHz" : "pełna moc");
            }
            else { Biezacy = k; Teraz = Nazwa_(k); Powod_ = ""; uz.Clear(); AutoMhz = 0; cel = Cel(s, k, st.ZegarMax); }
            tick++;
            if (cel != ustawione && (k != "auto" || ustawione < 0 || (cel == 0) != (ustawione == 0) || Math.Abs(cel - ustawione) >= 120) ||   // Auto: zmiana zegara karty co najmniej o 120 MHz - częste ustawianie może dawać mikroprzycięcia (niepotwierdzone), więc nie co sekundę
                cel > 0 && tick % 30 == 0 && st.Zegar > cel + 30)
            { Blad = UstawZegar(cel); ustawione = cel; }   // błąd - pokazany w oknie, ponowna próba przy zmianie profilu
            if (tick % 30 == 1 && double.TryParse(s.Get("gpu-limit-w"), System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out var w) && w > 0 && st.Limit > 0 && Math.Abs(st.Limit - w) >= 0.5) UstawLimit(w);   // limit mocy (gdy karta pozwala) - po restarcie od nowa
        }
    }
}
