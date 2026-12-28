using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Linq;
using System.Management;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;

namespace VelivoOrbit
{
    // 🎛 to, co da się zmienić w Windows od razu na kole, bez jego okien: głośność, wyjście dźwięku, jasność, Wi-Fi, Bluetooth, zasypianie.
    // Wszystko w jednym wątku w tle (jasność monitora potrafi trwać 100 ms); przy kręceniu liczy się tylko ostatnia wartość
    static class Sterowanie
    {
        // ---------- dźwięk ----------
        [ComImport, Guid("BCDE0395-E52F-467C-8E3D-C4579291692E")] class Lista { }
        [ComImport, Guid("A95664D2-9614-4F35-A746-DE8DB63617E6"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        interface ILista { [PreserveSig] int EnumAudioEndpoints(int kier, int stan, out IZbior z); [PreserveSig] int GetDefaultAudioEndpoint(int kier, int rola, out IUrz u); }
        [ComImport, Guid("0BD7A1BE-7A1A-44DB-8397-CC5392387B5E"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        interface IZbior { [PreserveSig] int GetCount(out uint n); [PreserveSig] int Item(uint i, out IUrz u); }
        [ComImport, Guid("D666063F-1587-4E43-81F1-B948E807363F"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        interface IUrz { [PreserveSig] int Activate(ref Guid iid, int ctx, IntPtr p, [MarshalAs(UnmanagedType.IUnknown)] out object o); [PreserveSig] int OpenPropertyStore(int d, out IWlasc w); [PreserveSig] int GetId([MarshalAs(UnmanagedType.LPWStr)] out string id); }
        [ComImport, Guid("886d8eeb-8cf2-4446-8d02-cdba1dbdcf99"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        interface IWlasc { [PreserveSig] int GetCount(out int n); [PreserveSig] int GetAt(int i, out Klucz k); [PreserveSig] int GetValue(ref Klucz k, out Wart w); }
        [StructLayout(LayoutKind.Sequential)] struct Klucz { internal Guid F; internal int P; }
        [StructLayout(LayoutKind.Sequential)] struct Wart { internal ushort Vt; readonly ushort a, b, c; internal IntPtr P; readonly IntPtr d; }
        [DllImport("ole32.dll")] static extern int PropVariantClear(ref Wart w);
        [ComImport, Guid("5CDF2C82-841E-4546-9722-0CF74078229A"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        interface IGlos
        {
            [PreserveSig] int RegisterControlChangeNotify(IntPtr p); [PreserveSig] int UnregisterControlChangeNotify(IntPtr p); [PreserveSig] int GetChannelCount(out uint n); [PreserveSig] int SetMasterVolumeLevel(float db, ref Guid c);
            [PreserveSig] int SetMasterVolumeLevelScalar(float v, ref Guid c); [PreserveSig] int GetMasterVolumeLevel(out float db); [PreserveSig] int GetMasterVolumeLevelScalar(out float v); [PreserveSig] int SetChannelVolumeLevel(uint k, float db, ref Guid c);
            [PreserveSig] int SetChannelVolumeLevelScalar(uint k, float v, ref Guid c); [PreserveSig] int GetChannelVolumeLevel(uint k, out float db); [PreserveSig] int GetChannelVolumeLevelScalar(uint k, out float v);
            [PreserveSig] int SetMute([MarshalAs(UnmanagedType.Bool)] bool m, ref Guid c); [PreserveSig] int GetMute([MarshalAs(UnmanagedType.Bool)] out bool m);
        }
        // domyślne wyjście dźwięku - ta sama droga, której używa panel „Dźwięk” (Windows nie ma dla niej oficjalnego opisu)
        [ComImport, Guid("870af99c-171d-4f9e-af0d-e63df40c2bc9")] class Polityka { }
        [ComImport, Guid("f8679f50-850a-41cf-9c72-430f290290c8"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        interface IPolityka { void A0(); void A1(); void A2(); void A3(); void A4(); void A5(); void A6(); void A7(); void A8(); void A9(); [PreserveSig] int SetDefaultEndpoint([MarshalAs(UnmanagedType.LPWStr)] string id, int rola); }

        // ten sam składnik dźwięku na każdym czynnym wyjściu (program może grać na słuchawkach, gdy reszta gra na głośnikach)
        internal static List<object> NaWyjsciach(Guid co) { var l = new List<object>(); if (((ILista)new Lista()).EnumAudioEndpoints(0, 1, out var z) != 0 || z == null || z.GetCount(out var n) != 0) return l; for (uint i = 0; i < n; i++) { var g = co; if (z.Item(i, out var u) == 0 && u.Activate(ref g, 23, IntPtr.Zero, out var o) == 0 && o != null) l.Add(o); } return l; }
        static IUrz Wyjscie() => ((ILista)new Lista()).GetDefaultAudioEndpoint(0, 1, out var u) == 0 ? u : null;
        [ComImport, Guid("C02216F6-8C67-4B5B-9D00-D008E73E0064"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)] interface IMiernik { [PreserveSig] int GetPeakValue(out float v); }
        // jak głośno gra teraz domyślne wyjście (0-1)
        internal static Func<float> Miernik() { var u = Wyjscie(); if (u == null) return null; var i = typeof(IMiernik).GUID; if (u.Activate(ref i, 23, IntPtr.Zero, out var o) != 0) return null; var m = (IMiernik)o; return () => m.GetPeakValue(out var v) == 0 ? v : 0; }
        internal static string IdWyjscia() { string id = null; Wyjscie()?.GetId(out id); return id; }
        internal static object Skladnik(Guid i) { var u = Wyjscie(); return u != null && u.Activate(ref i, 23, IntPtr.Zero, out var o) == 0 ? o : null; }   // składnik dźwięku domyślnego wyjścia
        // domyślny mikrofon; odmowa Windows (prywatność) i brak mikrofonu to dwa różne błędy
        internal static object SkladnikMikrofonu(Guid i, out string id) { id = null; int hr = ((ILista)new Lista()).GetDefaultAudioEndpoint(1, 1, out var u); if (hr >= 0 && u != null) { u.GetId(out id); hr = u.Activate(ref i, 23, IntPtr.Zero, out var o); if (hr >= 0) return o; } throw new COMException("mikrofon", hr < 0 ? hr : unchecked((int)0x80070490)); }
        internal static string IdMikrofonu() { string id = null; if (((ILista)new Lista()).GetDefaultAudioEndpoint(1, 1, out var u) == 0) u?.GetId(out id); return id; }
        static IGlos Glos() { var u = Wyjscie(); if (u == null) return null; var i = typeof(IGlos).GUID; return u.Activate(ref i, 23, IntPtr.Zero, out var o) == 0 ? (IGlos)o : null; }
        static string Nazwa(IUrz u) { if (u.OpenPropertyStore(0, out var w) != 0) return null; var k = new Klucz { F = new Guid("a45c254e-df1c-4efd-8020-67d146a850e0"), P = 14 }; if (w.GetValue(ref k, out var v) != 0) return null; try { return v.Vt == 31 ? Marshal.PtrToStringUni(v.P) : null; } finally { PropVariantClear(ref v); } }

        // ---------- jasność ----------
        [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode, Pack = 1)] struct Fizyczny { internal IntPtr H; [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 128)] internal string Opis; }
        delegate bool NaMonitor(IntPtr m, IntPtr dc, IntPtr r, IntPtr p);
        [DllImport("user32.dll")] static extern bool EnumDisplayMonitors(IntPtr dc, IntPtr r, NaMonitor f, IntPtr p);
        [DllImport("dxva2.dll", SetLastError = true)] static extern bool GetNumberOfPhysicalMonitorsFromHMONITOR(IntPtr m, out uint n);
        [DllImport("dxva2.dll", SetLastError = true)] static extern bool GetPhysicalMonitorsFromHMONITOR(IntPtr m, uint n, [Out] Fizyczny[] f);
        [DllImport("dxva2.dll")] static extern bool DestroyPhysicalMonitors(uint n, Fizyczny[] f);
        [DllImport("dxva2.dll")] static extern bool GetMonitorBrightness(IntPtr h, out uint min, out uint ile, out uint max);
        [DllImport("dxva2.dll")] static extern bool SetMonitorBrightness(IntPtr h, uint v);
        static void Monitory(Action<IntPtr> a)
        {
            var l = new List<IntPtr>(); EnumDisplayMonitors(IntPtr.Zero, IntPtr.Zero, (m, dc, r, p) => { l.Add(m); return true; }, IntPtr.Zero);
            foreach (var m in l) { if (!GetNumberOfPhysicalMonitorsFromHMONITOR(m, out var n) || n == 0) continue; var f = new Fizyczny[n]; if (!GetPhysicalMonitorsFromHMONITOR(m, n, f)) continue; try { foreach (var x in f) a(x.H); } finally { DestroyPhysicalMonitors(n, f); } }
        }
        // ekran laptopa przez WMI, monitory przez kabel (DDC/CI). -1 = tym ekranem steruje się tylko przyciskami
        static int CzytajJasnosc()
        {
            try { using (var s = new ManagementObjectSearcher(@"root\wmi", "SELECT CurrentBrightness FROM WmiMonitorBrightness WHERE Active=TRUE")) using (var w = s.Get()) foreach (ManagementObject o in w) using (o) return Convert.ToInt32(o["CurrentBrightness"]); } catch (Exception ex) when (ex is ManagementException || ex is COMException || ex is UnauthorizedAccessException) { }
            int j = -1; Monitory(h => { if (j < 0 && GetMonitorBrightness(h, out var a, out var b, out var c) && c > a) j = (int)Math.Round((b - (double)a) * 100 / (c - a)); }); return j;
        }
        static void PiszJasnosc(int v)
        {
            try { using (var s = new ManagementObjectSearcher(@"root\wmi", "SELECT * FROM WmiMonitorBrightnessMethods WHERE Active=TRUE")) using (var w = s.Get()) foreach (ManagementObject o in w) using (o) o.InvokeMethod("WmiSetBrightness", new object[] { 1u, (byte)v }); } catch (Exception ex) when (ex is ManagementException || ex is COMException || ex is UnauthorizedAccessException) { }
            Monitory(h => { if (GetMonitorBrightness(h, out var a, out _, out var c) && c > a) SetMonitorBrightness(h, (uint)Math.Round(a + (c - a) * v / 100.0)); });
        }

        // ---------- zasypianie (osobno na prąd i na baterię - zmieniane to, na czym komputer teraz działa) ----------
        [DllImport("powrprof.dll")] static extern int PowerGetActiveScheme(IntPtr k, out IntPtr plan);
        [DllImport("powrprof.dll")] static extern int PowerReadACValueIndex(IntPtr k, IntPtr plan, ref Guid grupa, ref Guid co, out uint v);
        [DllImport("powrprof.dll")] static extern int PowerReadDCValueIndex(IntPtr k, IntPtr plan, ref Guid grupa, ref Guid co, out uint v);
        [DllImport("powrprof.dll")] static extern int PowerWriteACValueIndex(IntPtr k, IntPtr plan, ref Guid grupa, ref Guid co, uint v);
        [DllImport("powrprof.dll")] static extern int PowerWriteDCValueIndex(IntPtr k, IntPtr plan, ref Guid grupa, ref Guid co, uint v);
        [DllImport("powrprof.dll")] static extern int PowerSetActiveScheme(IntPtr k, IntPtr plan);
        [DllImport("kernel32.dll")] static extern IntPtr LocalFree(IntPtr p);
        static bool Bateria => System.Windows.SystemParameters.PowerLineStatus == System.Windows.PowerLineStatus.Offline;
        static int Sen(int? minut)
        {
            var g = new Guid("238c9fa8-0aad-41ed-83f4-97be242c8f20"); var c = new Guid("29f6c1db-86da-48c5-9fdb-f2b67b1f44da"); if (PowerGetActiveScheme(IntPtr.Zero, out var p) != 0) return -1;
            try
            {
                if (minut != null) { uint s = (uint)minut.Value * 60; int k = Bateria ? PowerWriteDCValueIndex(IntPtr.Zero, p, ref g, ref c, s) : PowerWriteACValueIndex(IntPtr.Zero, p, ref g, ref c, s); if (k == 0) k = PowerSetActiveScheme(IntPtr.Zero, p); if (k != 0) throw new Win32Exception(k); }
                return (Bateria ? PowerReadDCValueIndex(IntPtr.Zero, p, ref g, ref c, out var v) : PowerReadACValueIndex(IntPtr.Zero, p, ref g, ref c, out v)) == 0 ? (int)(v / 60) : -1;
            }
            finally { LocalFree(p); }
        }

        // ---------- Wi-Fi i Bluetooth ----------
        static T Czekaj<T>(Windows.Foundation.IAsyncOperation<T> o) { for (int i = 0; i < 100 && o.Status == Windows.Foundation.AsyncStatus.Started; i++) Thread.Sleep(50); return o.Status == Windows.Foundation.AsyncStatus.Completed ? o.GetResults() : default(T); }
        static Windows.Devices.Radios.Radio Radio(bool bt) => Czekaj(Windows.Devices.Radios.Radio.GetRadiosAsync())?.FirstOrDefault(r => r.Kind == (bt ? Windows.Devices.Radios.RadioKind.Bluetooth : Windows.Devices.Radios.RadioKind.WiFi));
        static int CzytajRadio(bool bt) { var r = Radio(bt); return r == null ? -1 : r.State == Windows.Devices.Radios.RadioState.On ? 1 : 0; }
        static bool PiszRadio(bool bt, bool tak) { if (Czekaj(Windows.Devices.Radios.Radio.RequestAccessAsync()) != Windows.Devices.Radios.RadioAccessStatus.Allowed) return false; var r = Radio(bt); return r != null && Czekaj(r.SetStateAsync(tak ? Windows.Devices.Radios.RadioState.On : Windows.Devices.Radios.RadioState.Off)) == Windows.Devices.Radios.RadioAccessStatus.Allowed; }

        [DllImport("winspool.drv", CharSet = CharSet.Unicode, SetLastError = true)] static extern bool GetDefaultPrinter(StringBuilder s, ref int n);

        // ---------- stan i zmiany ----------
        internal sealed class Stan { internal int Glosnosc = -1, Jasnosc = -1, WiFi = -1, Bluetooth = -1, Sen = -1; internal bool Cisza, Gotowy; internal string Wyjscie = "", Drukarka = ""; internal List<(string id, string nazwa)> Wyjscia = new List<(string, string)>(); }

        static readonly Dictionary<string, Action> _praca = new Dictionary<string, Action>(); static readonly List<string> _kolej = new List<string>(); static readonly AutoResetEvent _budz = new AutoResetEvent(false); static Thread _w;
        internal static void Zadanie(string klucz, Action a)
        {
            lock (_kolej) { if (!_praca.ContainsKey(klucz)) _kolej.Add(klucz); _praca[klucz] = a; if (_w == null) { _w = new Thread(Petla) { IsBackground = true, Name = "Velivo-sterowanie" }; _w.SetApartmentState(ApartmentState.MTA); _w.Start(); } } _budz.Set();
        }
        static void Petla() { while (true) { Action a = null; lock (_kolej) if (_kolej.Count > 0) { a = _praca[_kolej[0]]; _praca.Remove(_kolej[0]); _kolej.RemoveAt(0); } if (a == null) { _budz.WaitOne(); continue; } try { a(); } catch (Exception ex) { Dziennik.Blad(ex, "sterowanie"); } } }
        static void Proba(string co, Action a) { try { a(); } catch (Exception ex) { if (_zgloszone.Add(co)) Dziennik.Blad(ex, co); } }
        static readonly HashSet<string> _zgloszone = new HashSet<string>();

        // każda rzecz osobno: brak jednej (np. komputer bez Wi-Fi) nie zabiera reszty
        internal static void Czytaj(Action<Stan> wynik) => Zadanie("czytaj", () =>
        {
            var s = new Stan(); Proba("głośność", () => { var g = Glos(); if (g != null && g.GetMasterVolumeLevelScalar(out var v) == 0) { s.Glosnosc = (int)Math.Round(v * 100); g.GetMute(out s.Cisza); } });
            Proba("wyjścia dźwięku", () => { var d = Wyjscie(); string id = null; d?.GetId(out id); if (((ILista)new Lista()).EnumAudioEndpoints(0, 1, out var z) != 0) return; z.GetCount(out var n); for (uint i = 0; i < n; i++) if (z.Item(i, out var u) == 0 && u.GetId(out var x) == 0) { var na = Nazwa(u) ?? x; s.Wyjscia.Add((x, na)); if (x == id) s.Wyjscie = na; } });
            Proba("zasypianie", () => s.Sen = Sen(null)); Proba("drukarka", () => { var b = new StringBuilder(512); int n = b.Capacity; if (GetDefaultPrinter(b, ref n)) s.Drukarka = b.ToString(); });
            wynik(s); Proba("jasność", () => s.Jasnosc = CzytajJasnosc()); Proba("Wi-Fi i Bluetooth", () => { s.WiFi = CzytajRadio(false); s.Bluetooth = CzytajRadio(true); }); s.Gotowy = true; wynik(s);
        });
        internal static void Glosnosc(int v) => Zadanie("glos", () => { var g = Glos(); if (g == null) return; var c = Guid.Empty; g.SetMasterVolumeLevelScalar(v / 100f, ref c); if (v > 0) g.SetMute(false, ref c); });
        // null = nie ma głośników; inaczej stan po zmianie
        internal static void PrzelaczCisze(Action<bool?> wynik) => Zadanie("cisza", () => { bool? s = null; var g = Glos(); var c = Guid.Empty; if (g != null && g.GetMute(out var byla) == 0 && g.SetMute(!byla, ref c) >= 0) s = !byla; wynik(s); });
        internal static void JakaGlosnosc(Action<int, bool> wynik) => Zadanie("jaka", () => { var g = Glos(); bool c = false; g?.GetMute(out c); wynik(g == null || g.GetMasterVolumeLevelScalar(out var v) != 0 ? -1 : (int)Math.Round(v * 100), c); });   // -1 = nie ma głośników
        internal static void GlosnoscO(int o, Action<int> wynik) => Zadanie("glosO" + ++_nr, () => { var g = Glos(); if (g == null || g.GetMasterVolumeLevelScalar(out var v) != 0) return; int n = Math.Max(0, Math.Min(100, (int)Math.Round(v * 100) + o)); var c = Guid.Empty; g.SetMasterVolumeLevelScalar(n / 100f, ref c); if (n > 0) g.SetMute(false, ref c); wynik(n); });
        static int _nr;
        internal static void Jasnosc(int v) => Zadanie("jasnosc", () => PiszJasnosc(v));
        // wynik true = Windows przyjął zmianę
        static void Zmien(string k, Func<bool> f, Action<bool> wynik) => Zadanie(k, () => { bool ok = false; try { ok = f(); } catch (Exception ex) { Dziennik.Blad(ex, k); } wynik(ok); });
        internal static void Zasypianie(int minut, Action<bool> w) => Zmien("sen", () => Sen(minut) == minut, w);
        internal static void WiFi(bool tak, Action<bool> w) => Zmien("wifi", () => PiszRadio(false, tak), w);
        internal static void Bluetooth(bool tak, Action<bool> w) => Zmien("bt", () => PiszRadio(true, tak), w);
        internal static void Wyjscie(string id, Action<bool> w) => Zmien("wyjscie", () => { var p = (IPolityka)new Polityka(); bool ok = true; for (int r = 0; r < 3; r++) ok &= p.SetDefaultEndpoint(id, r) == 0; return ok; }, w);
    }
}
