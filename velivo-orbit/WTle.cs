using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;
using System.Windows;
using Microsoft.Win32;
using static Velivo.Jezyk;

namespace VelivoOrbit
{
    // 🌙 programy, które działają schowane przy zegarze. Spis bierzemy z tego, co Windows sam zapamiętał o ich ikonach.
    // Żeby otworzyć ich własne menu bez paska Windows, trzeba wiedzieć, dokąd wysłać kliknięcie. Tę wiadomość program podaje paskowi, gdy stawia ikonę,
    // więc na półtorej sekundy stajemy przed paskiem, prosimy tylko te programy o ponowne przedstawienie się i wszystko przekazujemy dalej do prawdziwego paska. Potem znikamy
    static class WTle
    {
        internal sealed class Program { internal string Plik, Nazwa; internal List<int> Pidy = new List<int>(); internal Ikona I; internal bool Windows; }
        internal sealed class Ikona { internal IntPtr H; internal uint Id, Wiad, Wersja; internal int Pid; }

        delegate bool Okna(IntPtr h, IntPtr l); delegate IntPtr Proc(IntPtr h, uint m, IntPtr w, IntPtr l);
        [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)] struct Klasa { internal int Size, Styl; internal Proc P; internal int A, B; internal IntPtr Inst, Ik, Kur, Tlo; internal string Menu, Nazwa; internal IntPtr Mala; }
        [StructLayout(LayoutKind.Sequential)] struct Dane { internal IntPtr Co; internal int Ile; internal IntPtr P; }
        [StructLayout(LayoutKind.Sequential)] struct Wiadomosc { internal IntPtr H; internal uint M; internal IntPtr W, L; internal uint T; internal int X, Y; }
        [StructLayout(LayoutKind.Sequential)] struct Punkt { internal int X, Y; }
        [DllImport("user32.dll", CharSet = CharSet.Unicode, SetLastError = true)] static extern ushort RegisterClassEx(ref Klasa k);
        [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern bool UnregisterClass(string n, IntPtr i);
        [DllImport("user32.dll", CharSet = CharSet.Unicode, SetLastError = true)] static extern IntPtr CreateWindowEx(int ex, string kl, string t, uint st, int x, int y, int w, int h, IntPtr r, IntPtr m, IntPtr i, IntPtr p);
        [DllImport("user32.dll")] static extern bool DestroyWindow(IntPtr h);
        [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern IntPtr DefWindowProc(IntPtr h, uint m, IntPtr w, IntPtr l);
        [DllImport("user32.dll")] static extern bool PeekMessage(out Wiadomosc m, IntPtr h, uint a, uint b, uint co);
        [DllImport("user32.dll")] static extern IntPtr DispatchMessage(ref Wiadomosc m);
        [DllImport("user32.dll")] static extern uint MsgWaitForMultipleObjects(uint n, IntPtr p, bool w, uint ms, uint maska);
        [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern uint RegisterWindowMessage(string s);
        [DllImport("user32.dll")] static extern bool EnumWindows(Okna f, IntPtr l);
        [DllImport("user32.dll")] static extern bool IsWindow(IntPtr h);
        [DllImport("user32.dll")] static extern bool IsWindowVisible(IntPtr h);
        [DllImport("user32.dll")] static extern uint GetWindowThreadProcessId(IntPtr h, out uint pid);
        [DllImport("user32.dll", SetLastError = true)] static extern bool PostMessage(IntPtr h, uint m, IntPtr w, IntPtr l);
        [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern IntPtr SendMessageTimeout(IntPtr h, uint m, IntPtr w, IntPtr l, uint fl, uint ms, out IntPtr wynik);
        [DllImport("user32.dll")] static extern bool SetWindowPos(IntPtr h, IntPtr po, int x, int y, int w, int g, uint fl);
        [DllImport("user32.dll")] static extern bool GetCursorPos(out Punkt p);
        [DllImport("user32.dll")] static extern bool AllowSetForegroundWindow(int pid);
        [DllImport("kernel32.dll", CharSet = CharSet.Unicode)] static extern IntPtr GetModuleHandle(string n);
        [DllImport("shell32.dll")] static extern int SHGetKnownFolderPath([MarshalAs(UnmanagedType.LPStruct)] Guid id, uint fl, IntPtr tok, out IntPtr s);

        internal static string Spis = @"Control Panel\NotifyIconSettings";
        static readonly string _windows = Environment.GetFolderPath(Environment.SpecialFolder.Windows).TrimEnd('\\') + "\\";
        static readonly Dictionary<int, Ikona> _znane = new Dictionary<int, Ikona>();   // proces -> dokąd wysyłać kliknięcia; proces zamknięty = nieważne
        static readonly Dictionary<int, int> _proszone = new Dictionary<int, int>();

        // ---------- co działa ----------
        // {folder Windows}\reszta -> prawdziwa ścieżka
        internal static string Sciezka(string s)
        {
            if (s.Length < 39 || s[0] != '{') return s; if (!Guid.TryParse(s.Substring(0, 38), out var g) || SHGetKnownFolderPath(g, 0, IntPtr.Zero, out var p) != 0) return s;
            try { return Marshal.PtrToStringUni(p) + s.Substring(38); } finally { Marshal.FreeCoTaskMem(p); }
        }
        // wątek w tle: przegląd procesów trwa kilkadziesiąt milisekund
        // najpierw sama lista (od razu na ekran), potem poznawanie ikon - uzupełnia te same wpisy
        internal static List<Program> Czytaj(Action<List<Program>> odRazu)
        {
            HashSet<string> zapisane = null;
            using (var k = Registry.CurrentUser.OpenSubKey(Spis)) if (k != null)
                {
                    zapisane = new HashSet<string>(StringComparer.OrdinalIgnoreCase); foreach (var n in k.GetSubKeyNames()) using (var p = k.OpenSubKey(n)) if (p?.GetValue("ExecutablePath") is string s && s != "") zapisane.Add(Sciezka(s));
                }
            var l = new Dictionary<string, Program>(StringComparer.OrdinalIgnoreCase); int ja, sesja; using (var m = Process.GetCurrentProcess()) { ja = m.Id; sesja = m.SessionId; }
            foreach (var p in Process.GetProcesses()) using (p)
                {
                    string plik; try { if (p.Id == ja || p.Id < 8 || p.SessionId != sesja) continue; plik = Win.PlikProcesu((uint)p.Id); } catch (InvalidOperationException) { continue; }
                    if (plik == "" || Win.Plik(plik).Equals("explorer.exe", StringComparison.OrdinalIgnoreCase)) continue; bool win = plik.StartsWith(_windows, StringComparison.OrdinalIgnoreCase);
                    if (zapisane != null ? !zapisane.Contains(plik) : win) continue;   // starszy Windows nie ma spisu - kandydatem jest każdy zwykły program, zostaną te, które się przedstawią
                    if (!l.TryGetValue(plik, out var w)) l[plik] = w = new Program { Plik = plik, Nazwa = Nazwa(plik), Windows = win }; w.Pidy.Add(p.Id);
                }
            lock (_znane) { foreach (var x in _znane.Where(x => !IsWindow(x.Value.H)).Select(x => x.Key).ToList()) _znane.Remove(x); }
            var nowe = new HashSet<int>(); foreach (var w in l.Values) { Dopisz(w); if (w.I == null) nowe.UnionWith(w.Pidy); }
            List<Program> Ulozone() => l.Values.Where(w => zapisane != null || w.I != null).OrderBy(w => w.Nazwa, StringComparer.CurrentCultureIgnoreCase).ToList();
            if (zapisane != null) odRazu(Ulozone()); lock (_znane) nowe.RemoveWhere(p => { _proszone.TryGetValue(p, out var ile); _proszone[p] = ile + 1; return ile >= 2; });   // kto dwa razy nie odpowiedział, tego więcej nie pytamy
            if (nowe.Count > 0) { Poznaj(nowe); foreach (var w in l.Values) Dopisz(w); }
            return Ulozone();
        }
        static void Dopisz(Program w) { lock (_znane) w.I = w.Pidy.Select(p => _znane.TryGetValue(p, out var i) ? i : null).FirstOrDefault(i => i != null); }
        static string Nazwa(string plik)
        {
            string n = null; try { n = FileVersionInfo.GetVersionInfo(plik).FileDescription?.Trim(); } catch (FileNotFoundException) { }
            if (string.IsNullOrEmpty(n) || n.Length > 60) { n = Win.Plik(plik); if (n.EndsWith(".exe", StringComparison.OrdinalIgnoreCase)) n = n.Substring(0, n.Length - 4); } return n;
        }

        // ---------- kto dokąd ----------
        // okno paska Windows, nigdy nasze zastępcze
        internal static IntPtr Pasek() { IntPtr h = IntPtr.Zero; while ((h = Win.Nastepne(h, "Shell_TrayWnd")) != IntPtr.Zero) { GetWindowThreadProcessId(h, out var p); if (p != _ja) return h; } return IntPtr.Zero; }
        static readonly uint _ja = (uint)Process.GetCurrentProcess().Id; static readonly object _jeden = new object();
        static void Poznaj(HashSet<int> pidy)
        {
            lock (_jeden)
            {
                var t = new Thread(() => { try { Przedstawcie(pidy); } catch (Exception ex) { Dziennik.Blad(ex, "programy w tle"); } }) { IsBackground = true, Name = "Velivo-w-tle" }; t.Start(); t.Join(4000);
            }
        }
        static void Przedstawcie(HashSet<int> pidy)
        {
            const string kl = "Shell_TrayWnd"; var pasek = Pasek(); var inst = GetModuleHandle(null); var czekamy = new HashSet<int>(pidy); Proc proc = null;
            proc = (h, m, w, l) =>
            {
                if (m != 0x4A) return DefWindowProc(h, m, w, l); int kto = 0; bool nowa = false; try { nowa = Zapamietaj(l, pidy, out kto); } catch (Exception ex) { Dziennik.Blad(ex, "ikona w tle"); }
                if (kto != 0) czekamy.Remove(kto); IntPtr r = IntPtr.Zero; if (pasek != IntPtr.Zero) SendMessageTimeout(pasek, m, w, l, 0x2, 1000, out r); return nowa ? new IntPtr(1) : r;   // pasek tę ikonę już ma, więc drugi raz jej nie przyjmie - programowi mówimy, że jest dobrze
            };
            var k = new Klasa { P = proc, Inst = inst, Nazwa = kl }; k.Size = Marshal.SizeOf(k); if (RegisterClassEx(ref k) == 0) { Dziennik.Uwaga("w tle: klasa " + Marshal.GetLastWin32Error()); return; }
            var nasze = CreateWindowEx(0x08000088, kl, "", 0x80000000, 0, 0, 0, 0, IntPtr.Zero, IntPtr.Zero, inst, IntPtr.Zero);
            try
            {
                if (nasze == IntPtr.Zero) { Dziennik.Uwaga("w tle: okno " + Marshal.GetLastWin32Error()); return; } void Przed() => SetWindowPos(nasze, new IntPtr(-1), 0, 0, 0, 0, 0x413); Przed();
                var przedstaw = RegisterWindowMessage("TaskbarCreated"); var cele = new List<IntPtr>(); EnumWindows((h, l) => { GetWindowThreadProcessId(h, out var p); if (pidy.Contains((int)p)) cele.Add(h); return true; }, IntPtr.Zero); foreach (var h in cele) PostMessage(h, przedstaw, IntPtr.Zero, IntPtr.Zero);
                var z = Stopwatch.StartNew(); long koniec = 1500; while (z.ElapsedMilliseconds < koniec)
                {
                    MsgWaitForMultipleObjects(0, IntPtr.Zero, false, 60, 0x4FF); while (PeekMessage(out var m, IntPtr.Zero, 0, 0, 1)) DispatchMessage(ref m);
                    Przed(); if (czekamy.Count == 0) koniec = Math.Min(koniec, z.ElapsedMilliseconds + 250);   // chwila na wersję ikony, którą program podaje zaraz po niej
                }
            }
            finally { if (nasze != IntPtr.Zero) DestroyWindow(nasze); UnregisterClass(kl, inst); GC.KeepAlive(proc); }
        }
        // układ danych, którymi programy rozmawiają z paskiem: znak, polecenie, a dalej opis ikony zawsze w zapisie 32-bitowym
        static bool Zapamietaj(IntPtr l, HashSet<int> pidy, out int kto)
        {
            kto = 0; var d = (Dane)Marshal.PtrToStructure(l, typeof(Dane)); if (d.Co.ToInt64() != 1 || d.Ile < 32 || d.P == IntPtr.Zero || Marshal.ReadInt32(d.P) != 0x34753423) return false;
            int co = Marshal.ReadInt32(d.P, 4); var h = new IntPtr(Marshal.ReadInt32(d.P, 12)); uint id = (uint)Marshal.ReadInt32(d.P, 16), fl = (uint)Marshal.ReadInt32(d.P, 20), wiad = (uint)Marshal.ReadInt32(d.P, 24); GetWindowThreadProcessId(h, out var p); if (!pidy.Contains((int)p)) return false;
            lock (_znane)
            {
                _znane.TryGetValue((int)p, out var i);
                if (co == 2) { if (i != null && i.H == h && i.Id == id) _znane.Remove((int)p); return false; }
                if (co == 4) { if (i != null && i.H == h && i.Id == id && d.Ile >= 812) i.Wersja = (uint)Marshal.ReadInt32(d.P, 808); return i != null; }
                if (co > 1) return false; if ((fl & 1) != 0 && wiad != 0) { if (i == null || i.H != h || i.Id != id) i = new Ikona { H = h, Id = id, Pid = (int)p }; i.Wiad = wiad; _znane[(int)p] = i; kto = (int)p; }
                return co == 0;
            }
        }

        // ---------- kliknięcia ----------
        // false = Windows nie przepuścił (program działa z większymi prawami) albo program już zniknął
        internal static bool Klik(Ikona i, params uint[] co)
        {
            AllowSetForegroundWindow(i.Pid); GetCursorPos(out var c); bool ok = true;
            foreach (var m in co) { if (m == 0) continue; ok &= i.Wersja >= 4 ? PostMessage(i.H, i.Wiad, Para(c.X, c.Y), Para((int)m, (int)i.Id)) : PostMessage(i.H, i.Wiad, new IntPtr((int)i.Id), new IntPtr((int)m)); }
            return ok;
        }
        static IntPtr Para(int a, int b) => new IntPtr(unchecked((b << 16) | (a & 0xFFFF)));
        internal static bool Menu(Ikona i) => Klik(i, 0x204, 0x205, i.Wersja >= 3 ? 0x7Bu : 0);
        static List<IntPtr> Widoczne(ICollection<int> pidy) { var l = new List<IntPtr>(); EnumWindows((h, x) => { if (IsWindowVisible(h)) { GetWindowThreadProcessId(h, out var p); if (pidy.Contains((int)p)) l.Add(h); } return true; }, IntPtr.Zero); return l; }
        // raz, a gdy nic się nie pokazało - dwa razy: jedne programy otwierają się jednym kliknięciem, inne dwoma. false = nadal nic
        internal static bool Pokaz(Program w)
        {
            if (w.I == null) return false; var byly = Widoczne(w.Pidy); bool Jest() { for (int n = 0; n < 9; n++) { Thread.Sleep(100); if (Widoczne(w.Pidy).Except(byly).Any() || Win.InnyNaWierzchu()) return true; } return false; }
            uint wybor = w.I.Wersja >= 3 ? 0x400u : 0; if (!Klik(w.I, 0x201, 0x202, wybor)) return false; if (Jest()) return true; return Klik(w.I, 0x201, 0x202, 0x203, 0x202) && Jest();
        }

        // ---------- wyłączanie ----------
        // tak jak Windows przy wyłączaniu komputera: program ma zapisać swoje rzeczy i się skończyć; dopiero gdy tego nie zrobi, kończymy go sami. null = zrobione
        internal static string Wylacz(Program w)
        {
            var okna = new List<IntPtr>(); var pidy = new HashSet<int>(); EnumWindows((h, x) => { GetWindowThreadProcessId(h, out var p); if (w.Pidy.Contains((int)p)) { okna.Add(h); pidy.Add((int)p); } return true; }, IntPtr.Zero); if (pidy.Count == 0) pidy.UnionWith(w.Pidy);
            var l = new List<Process>(); foreach (var p in pidy) try { l.Add(Process.GetProcessById(p)); } catch (ArgumentException) { }
            try
            {
                var zamykany = new IntPtr(1); foreach (var h in okna) if (SendMessageTimeout(h, 0x11, IntPtr.Zero, zamykany, 0x2, 3000, out var r) != IntPtr.Zero && r == IntPtr.Zero) return Tr("Ten program prosi, żeby go teraz nie wyłączać");
                foreach (var h in okna) SendMessageTimeout(h, 0x16, new IntPtr(1), zamykany, 0x2, 3000, out _); if (Koniec(l, 2500)) return null;
                foreach (var h in okna) PostMessage(h, 0x10, IntPtr.Zero, IntPtr.Zero); if (Koniec(l, 2000)) return null;
                foreach (var p in l) if (!p.HasExited) p.Kill(); return Koniec(l, 3000) ? null : Tr("Windows nie pozwolił wyłączyć tego programu");
            }
            catch (Exception ex) when (ex is System.ComponentModel.Win32Exception || ex is InvalidOperationException) { return l.All(Skonczony) ? null : Tr("Windows nie pozwolił wyłączyć tego programu"); }
            finally { foreach (var p in l) p.Dispose(); }
        }
        static bool Skonczony(Process p) { try { return p.HasExited; } catch (System.ComponentModel.Win32Exception) { return false; } }
        static bool Koniec(List<Process> l, int ms) { var z = Stopwatch.StartNew(); while (z.ElapsedMilliseconds < ms) { if (l.All(Skonczony)) return true; Thread.Sleep(100); } return l.All(Skonczony); }
    }

    sealed partial class Okno
    {
        internal const string TloZnak = "M5,15.5 L12,8.5 L19,15.5"; const string TloId = "sys:tlo:";
        List<WTle.Program> wTle; bool tloCzyta;
        internal void ProgramyWTle() { Ukladaj(false); if (w.T == Typ.WTle) { CzytajTlo(); return; } Wejdz(new Widok { T = Typ.WTle, Tytul = Tr("Daleka galaktyka") }, null); CzytajTlo(); }
        void CzytajTlo()
        {
            if (tloCzyta) return; tloCzyta = true;
            void Daj(List<WTle.Program> l) => Dispatcher.BeginInvoke(new Action(() => { bool inne = wTle == null || !wTle.Select(x => x.Plik).SequenceEqual(l.Select(x => x.Plik)); wTle = l; if (inne && w.T == Typ.WTle) Rysuj(null, false); }));
            ThreadPool.QueueUserWorkItem(_ => { List<WTle.Program> l = null; try { l = WTle.Czytaj(Daj); } catch (Exception ex) { Dziennik.Blad(ex, "programy w tle"); } Daj(l ?? new List<WTle.Program>()); Dispatcher.BeginInvoke(new Action(() => tloCzyta = false)); });
        }
        readonly Dictionary<string, System.Windows.Media.ImageSource> ikonyTla = new Dictionary<string, System.Windows.Media.ImageSource>(StringComparer.OrdinalIgnoreCase);   // raz wczytane, żeby przy każdym wejściu nie było najpierw liter
        List<Punkt> PunktyWTle()
        {
            var l = (wTle ?? new List<WTle.Program>()).Select(x => { var zna = Wszystko.FirstOrDefault(r => r.Cel.Equals(x.Plik, StringComparison.OrdinalIgnoreCase)); return new Punkt { R = new Rzecz { Id = TloId + x.Plik.ToLowerInvariant(), Nazwa = x.Nazwa, Otworz = x.Plik, Cel = x.Plik, Program = true, Ile = zna?.Ile ?? 0, Ostatnio = zna?.Ostatnio ?? default, Ikona = ikonyTla.TryGetValue(x.Plik, out var ik) ? ik : zna?.Ikona }, A = p => MenuTla(x, p) }; }).ToList();
            Sortowanie(l.Count); return duzyTeraz || w.Lit != null ? Alfabetycznie(l, NazwaPunktu).Select(x => x.x).ToList() : l;
        }
        void MenuTla(WTle.Program x, Point p)
        {
            var l = new List<(string, Action)> { (Tr("Pokaż"), () => PokazZTla(x)) };
            if (x.I != null) l.Add((Tr("Menu programu"), () => { if (!WTle.Menu(x.I)) Powiedz(Tr("Windows nie pozwala otworzyć menu tego programu stąd. Kliknij „Pokaż” i zrób to w jego oknie")); }));
            else l.Add((Tr("Ikona przy zegarze"), () => { if (!Przestrzen.PasekNaWierzch()) Powiedz(Tr("Nie udało się pokazać paska Windows. Zobaczysz go po „Wróć do zwykłego Windows”")); }));
            if (!x.Windows) l.Add((Tr("Wyłącz program"), () => Pytanie(Tr("Wyłączyć: ") + Krotka(x.Nazwa) + Tr("? Przestanie działać także w tle."), Tr("Wyłącz program"), () =>
            {
                Powiedz(Tr("Wyłączam: ") + Krotka(x.Nazwa)); ThreadPool.QueueUserWorkItem(_ => { string b; try { b = WTle.Wylacz(x); } catch (Exception ex) { Dziennik.Blad(ex, "wyłączanie z tła"); b = ex.Message; } Dispatcher.BeginInvoke(new Action(() => { Powiedz(b ?? Tr("Wyłączony: ") + Krotka(x.Nazwa)); if (w.T == Typ.WTle) CzytajTlo(); })); });
            })));
            Krag(p, Krotka(x.Nazwa), l, ikonyTla.TryGetValue(x.Plik, out var ik) ? ik : Wszystko.FirstOrDefault(r => r.Cel.Equals(x.Plik, StringComparison.OrdinalIgnoreCase))?.Ikona, null);
        }
        void PokazZTla(WTle.Program x)
        {
            SprawdzDziala(); if (dziala.TryGetValue(x.Plik, out var h)) { IdzDo(h[0]); return; } if (x.I == null) { Puszczaj(x.Plik, x.Nazwa, false); return; }
            Dzwiek.Graj("program"); Powiedz(Tr("Otwieram: ") + Krotka(x.Nazwa)); Dopilnuj(x.Nazwa); ThreadPool.QueueUserWorkItem(_ => { bool ok = false; try { ok = WTle.Pokaz(x); } catch (Exception ex) { Dziennik.Blad(ex, "program z tła"); } if (!ok) Dispatcher.BeginInvoke(new Action(() => { if (x.Windows) Powiedz(Tr("Ten program ma tylko menu")); else Puszczaj(x.Plik, x.Nazwa, false); })); });
        }
    }
}
