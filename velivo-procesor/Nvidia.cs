using System;
using System.Runtime.InteropServices;
using System.Text;

namespace VelivoProcesor
{
    // 🎮 karta NVIDIA przez oficjalną bibliotekę sterownika (nvml.dll, instaluje ją każdy sterownik NVIDIA): odczyt i limit mocy.
    // Limit mocy: tylko z uprawnieniami administratora i tylko, gdy karta pozwala (laptopy zwykle nie) - wynik słowami.
    // Sterownik kasuje limit po ponownym uruchomieniu - Pilnuj ustawia go od nowa.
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

        public sealed class Stan { public double Temp = -1, Uzycie = -1, PamUz = -1, PamMax = -1, Moc = -1, Zegar = -1, ZegarPam = -1, Limit = -1, LimitDom = -1, LimitMin = -1, LimitMax = -1; }

        public static Stan Odczyt()
        {
            var s = new Stan(); if (!Otworz()) return s;
            try
            {
                if (nvmlDeviceGetTemperature(h, 0, out var t) == 0) s.Temp = t;
                if (nvmlDeviceGetUtilizationRates(h, out var u) == 0) s.Uzycie = u.Gpu;
                if (nvmlDeviceGetMemoryInfo(h, out var m) == 0) { s.PamUz = m.Used / 1048576.0; s.PamMax = m.Total / 1048576.0; }
                if (nvmlDeviceGetPowerUsage(h, out var p) == 0) s.Moc = p / 1000.0;
                if (nvmlDeviceGetClockInfo(h, 0, out var c) == 0) s.Zegar = c;
                if (nvmlDeviceGetClockInfo(h, 2, out var cm) == 0) s.ZegarPam = cm;
                if (nvmlDeviceGetPowerManagementLimit(h, out var l) == 0) s.Limit = l / 1000.0;
                if (nvmlDeviceGetPowerManagementDefaultLimit(h, out var ld) == 0) s.LimitDom = ld / 1000.0;
                if (nvmlDeviceGetPowerManagementLimitConstraints(h, out var mn, out var mx) == 0 && mx > mn) { s.LimitMin = mn / 1000.0; s.LimitMax = mx / 1000.0; }
            }
            catch (Exception) { }
            return s;
        }

        // "" = ustawione; inaczej powód słowami
        public static string UstawLimit(double w)
        {
            if (!Otworz()) return Brak;
            int e; try { e = nvmlDeviceSetPowerManagementLimit(h, (uint)Math.Round(w * 1000)); } catch (Exception ex) { return ex.Message; }
            return e == 0 ? "" : e == 3 ? "ta karta nie pozwala zmieniać limitu mocy (laptopy zwykle mają go zablokowanego przez producenta)" : e == 4 ? "potrzebna zgoda administratora" : e == 2 ? "wartość poza zakresem karty" : "sterownik odmówił (kod " + e + ")";
        }

        // co 30 s z pętli pomiarów: sterownik kasuje limit po ponownym uruchomieniu / uśpieniu - ustaw od nowa (raz zgłoszony błąd = koniec prób)
        static int tick; static bool odmowa;
        public static void Pilnuj(Silnik s)
        {
            if (odmowa || ++tick % 30 != 1 || !double.TryParse(s.Get("gpu-limit-w"), System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out var w) || w <= 0 || !Silnik.Admin()) return;
            var st = Odczyt(); if (st.Limit < 0 || Math.Abs(st.Limit - w) < 0.5) return;
            if (UstawLimit(w).Length > 0) odmowa = true;
        }
    }
}
