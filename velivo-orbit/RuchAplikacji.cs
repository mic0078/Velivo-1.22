using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;
using System.Web.Script.Serialization;

namespace VelivoOrbit
{
    // 📈 ile danych przeszło przez każdą aplikację (makieta właściciela 2026-12-28). Windows ogłasza każde wysłanie i odebranie z numerem procesu i liczbą bajtów (Microsoft-Windows-Kernel-Network), ale słuchać tego może tylko administrator, więc liczy śluza.
    // Zapisuje wyłącznie program i liczbę bajtów na dzień: bez adresów, stron i treści. Rozmowy programów w obrębie tego komputera się nie liczą
    static class RuchAplikacji
    {
        public sealed class Aplikacja { public string Sciezka { get; set; } public Dictionary<string, long[]> Dni { get; set; } = new Dictionary<string, long[]>(); public Dictionary<string, long[]> Miesiace { get; set; } = new Dictionary<string, long[]>(); }
        public sealed class Spis { public string Od { get; set; } public string Blad { get; set; } public Dictionary<string, Aplikacja> Aplikacje { get; set; } = new Dictionary<string, Aplikacja>(); }
        internal const string System1 = "system", Windows1 = "windows"; static JavaScriptSerializer Js => new JavaScriptSerializer { MaxJsonLength = int.MaxValue };

        // ---------- w śluzie ----------
        [StructLayout(LayoutKind.Sequential)] struct Wlasciwosci { public uint Rozmiar, Dostawca; public ulong Historia; public long Czas; public Guid Klucz; public uint Zegar, Flagi, Bufor, Min, Maks, Plik, Tryb, Oprozniaj, Wlacz; public int Wiek; public uint Ile, Wolne, Zgubione, Zapisane, ZgubioneB, ZgubioneR; public IntPtr Watek; public uint NazwaPliku, Nazwa; [MarshalAs(UnmanagedType.ByValArray, SizeConst = 512)] public byte[] Miejsce; }
        [UnmanagedFunctionPointer(CallingConvention.Winapi)] delegate void Zdarzenie(IntPtr z);
        [DllImport("advapi32.dll", CharSet = CharSet.Unicode)] static extern uint StartTraceW(out ulong h, string nazwa, ref Wlasciwosci w);
        [DllImport("advapi32.dll", CharSet = CharSet.Unicode)] static extern uint ControlTraceW(ulong h, string nazwa, ref Wlasciwosci w, uint co);
        [DllImport("advapi32.dll")] static extern uint EnableTraceEx2(ulong h, ref Guid kto, uint co, byte poziom, ulong ktoreS, ulong wszystkie, uint czekaj, IntPtr p);
        [DllImport("advapi32.dll", SetLastError = true)] static extern ulong OpenTraceW(IntPtr log);
        [DllImport("advapi32.dll")] static extern uint ProcessTrace(ulong[] h, uint ile, IntPtr od, IntPtr do_);
        [DllImport("advapi32.dll")] static extern uint CloseTrace(ulong h);
        const string Sesja = "Velivo-Orbit-ruch"; static readonly object _kl = new object(); static Zdarzenie sluchacz; static IntPtr nazwaS; static Timer zegar; static bool dziala; static string plik, blad;
        static readonly Dictionary<uint, (string klucz, string sciezka, string surowa)> procesy = new Dictionary<uint, (string, string, string)>(); static Dictionary<uint, long[]> licz = new Dictionary<uint, long[]>(); static readonly Dictionary<string, long[]> odStartu = new Dictionary<string, long[]>(); static Spis spis; static int zapisane, sprzatane;
        internal static Func<DateTime> Teraz = () => DateTime.Now; internal static Func<uint, string> PlikProcesu = Win.PlikProcesu; internal static Func<Dictionary<uint, uint>> Rodzice = GlosProgramu.Rodzice;

        internal static void Start(string gdzie)
        {
            if (dziala) return; dziala = true; plik = gdzie; Wczytaj(); var w = Nowe(); ControlTraceW(0, Sesja, ref w, 1); w = Nowe(); uint k = StartTraceW(out var h, Sesja, ref w); if (k == 0) { var d = new Guid("7dd42a49-5329-4832-8dfd-43d979153a88"); k = EnableTraceEx2(h, ref d, 1, 4, 0x30, 0, 0, IntPtr.Zero); }   // sesja po śluzie przerwanej nagle najpierw zamykana
            if (k != 0) { blad = "0x" + k.ToString("X"); return; } blad = null; sluchacz = Przyszlo; if (nazwaS == IntPtr.Zero) nazwaS = Marshal.StringToHGlobalUni(Sesja);
            new Thread(() =>
            {
                var log = Marshal.AllocHGlobal(448); try { for (int i = 0; i < 448; i += 8) Marshal.WriteInt64(log, i, 0); Marshal.WriteIntPtr(log, 8, nazwaS); Marshal.WriteInt32(log, 28, 0x10000100); Marshal.WriteIntPtr(log, 424, Marshal.GetFunctionPointerForDelegate(sluchacz)); ulong t = OpenTraceW(log); if (t == ulong.MaxValue) { blad = "0x" + Marshal.GetLastWin32Error().ToString("X"); return; } ProcessTrace(new[] { t }, 1, IntPtr.Zero, IntPtr.Zero); CloseTrace(t); } finally { Marshal.FreeHGlobal(log); }   // 0x10000100 = na żywo, zdarzenia w nowym układzie
            }) { IsBackground = true, Name = "ruch aplikacji" }.Start();
            zegar = new Timer(_ => { try { Rozlicz(); } catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException) { } }, null, 5000, 5000);
        }
        static Wlasciwosci Nowe() => new Wlasciwosci { Rozmiar = (uint)Marshal.SizeOf(typeof(Wlasciwosci)), Klucz = new Guid("5b8f2f0e-0c5b-4d0f-9f0a-7a2b1c9d6e31"), Zegar = 1, Flagi = 0x20000, Bufor = 64, Min = 4, Maks = 32, Tryb = 0x100, Oprozniaj = 1, Nazwa = 120, Miejsce = new byte[512] };
        internal static int[] Rozmiary => new[] { Marshal.SizeOf(typeof(Wlasciwosci)) - 512, (int)Marshal.OffsetOf(typeof(Wlasciwosci), "Nazwa") };
        internal static void Koniec() { if (!dziala) return; dziala = false; zegar?.Dispose(); var w = Nowe(); ControlTraceW(0, Sesja, ref w, 1); Rozlicz(); lock (_kl) Zapisz(); }

        // układ EVENT_RECORD: 40 numer zdarzenia, 86 długość danych, 96 wskaźnik danych; dane: proces, bajty, adres docelowy, adres źródłowy
        static void Przyszlo(IntPtr z)
        {
            try { int nr = Marshal.ReadInt16(z, 40); bool v6 = nr == 26 || nr == 27 || nr == 58 || nr == 59, wysl = nr == 10 || nr == 26 || nr == 42 || nr == 58; if (!v6 && nr != 10 && nr != 11 && nr != 42 && nr != 43) return; int dl = v6 ? 16 : 4; if ((ushort)Marshal.ReadInt16(z, 86) < 8 + 2 * dl) return; var d = Marshal.ReadIntPtr(z, 96); bool tuTaj = true; if (v6) { for (int i = 0; i < 16 && tuTaj; i += 8) tuTaj = Marshal.ReadInt64(d, 8 + i) == Marshal.ReadInt64(d, 24 + i); } else tuTaj = Marshal.ReadInt32(d, 8) == Marshal.ReadInt32(d, 12) || Marshal.ReadByte(d, 8) == 127; if (!tuTaj) Dolicz((uint)Marshal.ReadInt32(d), (uint)Marshal.ReadInt32(d, 4), wysl); } catch (Exception) { }   // wyjątek w wywołaniu z Windows zamknąłby śluzę
        }
        internal static void Dolicz(uint pid, long ile, bool wyslane)
        {
            lock (_kl) { if (!procesy.ContainsKey(pid)) procesy[pid] = Rozpoznaj(pid); if (!licz.TryGetValue(pid, out var l)) licz[pid] = l = new long[2]; l[wyslane ? 1 : 0] += ile; }
        }
        // silnik stron liczy się programowi, który go uruchomił; części Windows razem; aplikacja ze sklepu ma w ścieżce numer wersji, więc po aktualizacji byłaby kimś innym
        static (string, string, string) Rozpoznaj(uint pid)
        {
            var s = pid <= 4 ? "" : PlikProcesu(pid); var surowa = s; if (s == "") return (System1, "", s);
            if (Path.GetFileName(s).Equals(SilnikStron.Silnik, StringComparison.OrdinalIgnoreCase)) { var r = Rodzice(); for (int i = 0; i < 8 && r.TryGetValue(pid, out var p) && p > 4; i++) { pid = p; var t = PlikProcesu(p); if (t == "") break; if (!Path.GetFileName(t).Equals(SilnikStron.Silnik, StringComparison.OrdinalIgnoreCase)) { s = t; break; } } }
            return (KluczPliku(s), s, surowa);
        }
        internal static string KluczPliku(string s) { if (FolderyTarczy.Windows(s)) return Windows1; var k = s.ToLowerInvariant(); int i = k.IndexOf(@"\windowsapps\", StringComparison.Ordinal); if (i < 0) return k; var c = k.Substring(i + 13).Split('\\'); return "sklep:" + Rodzina(c[0]) + "\\" + c[c.Length - 1]; }
        // Nazwa_1.2.3.0_x64__hash → nazwa_hash
        internal static string Rodzina(string folder) { var c = folder.Split('_'); return c.Length < 3 ? folder : c[0] + "_" + c[c.Length - 1]; }
        internal static void Rozlicz()
        {
            lock (_kl)
            {
                var l = licz; licz = new Dictionary<uint, long[]>(); var d = Teraz(); string dz = d.ToString("yyyy-MM-dd"), mi = d.ToString("yyyy-MM"); void Dodaj(Dictionary<string, long[]> s, string k, long[] ile) { if (!s.TryGetValue(k, out var x)) s[k] = x = new long[2]; x[0] += ile[0]; x[1] += ile[1]; }
                foreach (var x in l) { var (k, s, _) = procesy[x.Key]; if (!spis.Aplikacje.TryGetValue(k, out var a)) spis.Aplikacje[k] = a = new Aplikacja(); a.Sciezka = s; Dodaj(a.Dni, dz, x.Value); Dodaj(a.Miesiace, mi, x.Value); Dodaj(odStartu, k, x.Value); foreach (var stary in a.Dni.Keys.OrderByDescending(q => q, StringComparer.Ordinal).Skip(62).ToList()) a.Dni.Remove(stary); }
                int t = Environment.TickCount; if (unchecked(t - sprzatane) > 60000) { sprzatane = t; foreach (var x in procesy.Where(p => p.Key > 4 && PlikProcesu(p.Key) != p.Value.surowa).Select(p => p.Key).ToList()) procesy.Remove(x); }   // numer zakończonego procesu Windows daje następnemu
                if (unchecked(t - zapisane) > 300000) Zapisz();
            }
        }
        static void Wczytaj() { try { if (File.Exists(plik)) spis = Js.Deserialize<Spis>(File.ReadAllText(plik, Encoding.UTF8)); } catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException || ex is ArgumentException || ex is InvalidOperationException) { } if (spis?.Aplikacje == null) spis = new Spis(); if (spis.Od == null) spis.Od = Teraz().ToString("yyyy-MM-dd"); zapisane = Environment.TickCount; }
        static void Zapisz() { zapisane = Environment.TickCount; try { Directory.CreateDirectory(Path.GetDirectoryName(plik)); var t = plik + ".tmp"; File.WriteAllText(t, Js.Serialize(spis), new UTF8Encoding(false)); if (File.Exists(plik)) File.Replace(t, plik, null); else File.Move(t, plik); } catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException) { blad = blad ?? ex.Message; } }
        internal static string Wszystko() { if (spis == null) return "{}"; Rozlicz(); lock (_kl) { spis.Blad = blad; return Js.Serialize(spis); } }
        internal static string Chwila() { if (spis == null) return "{}"; Rozlicz(); lock (_kl) return Js.Serialize(odStartu); }
        internal static void Zapomnij() { lock (_kl) { spis = null; licz.Clear(); procesy.Clear(); odStartu.Clear(); } }

        // ---------- w Orbicie ----------
        internal static Spis Odczytaj(string s) { try { var x = Js.Deserialize<Spis>(s); return x?.Aplikacje == null || x.Od == null ? null : x; } catch (Exception ex) when (ex is ArgumentException || ex is InvalidOperationException) { return null; } }
        internal static Dictionary<string, long[]> OdczytajChwile(string s) { try { return Js.Deserialize<Dictionary<string, long[]>>(s) ?? new Dictionary<string, long[]>(); } catch (Exception ex) when (ex is ArgumentException || ex is InvalidOperationException) { return new Dictionary<string, long[]>(); } }
    }
}
