using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;
using System.Web.Script.Serialization;

namespace VelivoOrbit
{
    // 🧩 to, co inne programy (WinRAR, 7-Zip, antywirus…) dodają w Windows pod prawym przyciskiem. Ich dodatki działają w osobnym małym procesie („--menu ścieżka”):
    // gdy któryś się zawiesi albo wywróci, Orbit działa dalej. Proces wypisuje spis, czeka na numer, wykonuje i sam się kończy
    static class MenuWindows
    {
        public sealed class Pozycja { public int Id { get; set; } public string T { get; set; } public string C { get; set; } public int B { get; set; } public string O { get; set; } public List<Pozycja> P { get; set; } }

        // C - czasownik Windows (nie zależy od języka), O - obrazek z menu, B punktów w boku
        // ---------- strona Orbita ----------
        // kilka plików idzie przez wejście: wiersz polecenia ma swoją granicę
        internal static Process Pytaj(List<string> pliki, out List<Pozycja> l)
        {
            var plik = pliki.Count == 1 ? pliki[0] : "*"; l = null; var p = Process.Start(new ProcessStartInfo(typeof(MenuWindows).Assembly.Location, "--menu \"" + plik.TrimEnd('\\') + (plik.Length <= 3 ? "\\\\" : "") + "\"") { UseShellExecute = false, CreateNoWindow = true, RedirectStandardInput = true, RedirectStandardOutput = true, StandardOutputEncoding = Encoding.UTF8 });
            if (pliki.Count > 1) { p.StandardInput.WriteLine(Convert.ToBase64String(Encoding.UTF8.GetBytes(string.Join("\n", pliki)))); p.StandardInput.Flush(); }
            var t = p.StandardOutput.ReadLineAsync(); if (!t.Wait(8000) || t.Result == null) { Koniec(p); return null; }
            l = new JavaScriptSerializer { MaxJsonLength = int.MaxValue }.Deserialize<List<Pozycja>>(t.Result); return p;
        }
        internal static void Wykonaj(Process p, int id) { try { AllowSetForegroundWindow(p.Id); p.StandardInput.WriteLine(id); p.StandardInput.Flush(); } catch (IOException ex) { Dziennik.Blad(ex, "menu Windows"); } finally { p.Dispose(); } }
        internal static void Koniec(Process p) { try { if (!p.HasExited) p.Kill(); } catch (Exception ex) when (ex is InvalidOperationException || ex is System.ComponentModel.Win32Exception) { } p.Dispose(); }

        // ---------- strona małego procesu ----------
        [ComImport, Guid("000214e6-0000-0000-c000-000000000046"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        interface IFolder { void ParseDisplayName(); void EnumObjects(); void BindToObject(); void BindToStorage(); void CompareIDs(); void CreateViewObject(); void GetAttributesOf(); [PreserveSig] int GetUIObjectOf(IntPtr okno, uint ile, [MarshalAs(UnmanagedType.LPArray)] IntPtr[] co, [MarshalAs(UnmanagedType.LPStruct)] Guid iid, IntPtr rez, [MarshalAs(UnmanagedType.IUnknown)] out object o); }
        [ComImport, Guid("000214e4-0000-0000-c000-000000000046"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        interface IMenu { [PreserveSig] int QueryContextMenu(IntPtr m, uint poz, uint od, uint doo, uint fl); [PreserveSig] int InvokeCommand(ref Polecenie p); [PreserveSig] int GetCommandString(IntPtr id, uint co, IntPtr rez, IntPtr s, uint dl); }
        [ComImport, Guid("000214f4-0000-0000-c000-000000000046"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        interface IMenu2 { [PreserveSig] int QueryContextMenu(IntPtr m, uint poz, uint od, uint doo, uint fl); [PreserveSig] int InvokeCommand(ref Polecenie p); [PreserveSig] int GetCommandString(IntPtr id, uint co, IntPtr rez, IntPtr s, uint dl); [PreserveSig] int HandleMenuMsg(uint m, IntPtr w, IntPtr l); }
        [StructLayout(LayoutKind.Sequential)] struct Polecenie { internal int Dl; internal uint Fl; internal IntPtr Okno, Co, Par, Folder; internal int Jak; internal uint Klaw; internal IntPtr Ik, Tyt, CoW, ParW, FolderW, TytW; internal int X, Y; }
        [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)] struct Wpis { internal int Dl; internal uint Maska, Typ, Stan, Id; internal IntPtr Pod, Zn, Bez, Dane, T; internal uint Ile; internal IntPtr Bmp; }
        [StructLayout(LayoutKind.Sequential)] struct Wiadomosc { internal IntPtr H; internal uint M; internal IntPtr W, L; internal uint T; internal int X, Y; }
        delegate bool Okna(IntPtr h, IntPtr l);
        [DllImport("shell32.dll", CharSet = CharSet.Unicode)] static extern int SHParseDisplayName(string s, IntPtr b, out IntPtr p, uint a, out uint w);
        [DllImport("shell32.dll")] static extern int SHBindToParent(IntPtr p, [MarshalAs(UnmanagedType.LPStruct)] Guid iid, [MarshalAs(UnmanagedType.IUnknown)] out object o, out IntPtr ostatni);
        [DllImport("user32.dll")] static extern IntPtr CreatePopupMenu();
        [DllImport("user32.dll")] static extern int GetMenuItemCount(IntPtr m);
        [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern bool GetMenuItemInfo(IntPtr m, uint poz, bool wgPozycji, ref Wpis w);
        [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern IntPtr CreateWindowEx(int ex, string kl, string t, uint st, int x, int y, int w, int h, IntPtr r, IntPtr m, IntPtr i, IntPtr p);
        [DllImport("user32.dll")] static extern bool PeekMessage(out Wiadomosc m, IntPtr h, uint a, uint b, uint co);
        [DllImport("user32.dll")] static extern bool TranslateMessage(ref Wiadomosc m);
        [DllImport("user32.dll")] static extern IntPtr DispatchMessage(ref Wiadomosc m);
        [DllImport("user32.dll")] static extern bool EnumThreadWindows(uint t, Okna f, IntPtr l);
        [DllImport("user32.dll")] static extern bool IsWindowVisible(IntPtr h);
        [DllImport("user32.dll")] static extern bool AllowSetForegroundWindow(int pid);
        [DllImport("kernel32.dll")] static extern uint GetCurrentThreadId();

        // to Orbit ma sam (otwieranie, kosz) albo bez okna folderu nie działa (zmiana nazwy, wklejanie)
        static readonly HashSet<string> _pomin = new HashSet<string>(StringComparer.OrdinalIgnoreCase) { "open", "delete", "copy", "rename", "paste", "cut", "link", "explore", "opennewwindow", "opennewtab", "pintohome", "pintostartscreen", "taskbarpin" };
        internal static int Proces(string plik)
        {
            var wyj = new StreamWriter(Console.OpenStandardOutput(), new UTF8Encoding(false)) { AutoFlush = true }; var pliki = plik == "*" ? Encoding.UTF8.GetString(Convert.FromBase64String(Console.In.ReadLine() ?? "")).Split('\n') : new[] { plik }; plik = pliki[0];
            var ost = new IntPtr[pliki.Length]; object f = null; for (int i = 0; i < pliki.Length; i++) { if (SHParseDisplayName(pliki[i], IntPtr.Zero, out var pidl, 0, out _) != 0 || SHBindToParent(pidl, typeof(IFolder).GUID, out var f1, out ost[i]) != 0) return 1; f = f ?? f1; } var okno = CreateWindowEx(0x80, "Static", "Velivo Orbit", 0x80000000, 0, 0, 0, 0, IntPtr.Zero, IntPtr.Zero, IntPtr.Zero, IntPtr.Zero);
            if (((IFolder)f).GetUIObjectOf(okno, (uint)ost.Length, ost, typeof(IMenu).GUID, IntPtr.Zero, out var o) != 0) return 1; var menu = (IMenu)o; var m = CreatePopupMenu(); if (menu.QueryContextMenu(m, 0, 1, 0x7FFF, 0) < 0) return 1;
            wyj.WriteLine(new JavaScriptSerializer { MaxJsonLength = int.MaxValue }.Serialize(Spis(menu, o as IMenu2, m, 0)));
            var wybor = System.Threading.Tasks.Task.Run(() => Console.In.ReadLine()); var z = Stopwatch.StartNew(); while (!wybor.IsCompleted && z.Elapsed.TotalMinutes < 5) { Pompuj(); Thread.Sleep(15); }
            if (!wybor.IsCompleted || !int.TryParse(wybor.Result, out int id) || id < 1) return 0;
            string folder = null; try { folder = Path.GetDirectoryName(plik); } catch (ArgumentException) { } var a = Marshal.StringToHGlobalAnsi(folder ?? ""); var w = Marshal.StringToHGlobalUni(folder ?? ""); var p = new Polecenie { Fl = 0x4000, Okno = okno, Co = new IntPtr(id - 1), CoW = new IntPtr(id - 1), Folder = a, FolderW = w, Jak = 1 }; p.Dl = Marshal.SizeOf(p);
            menu.InvokeCommand(ref p); z.Restart();
            // część dodatków pracuje dalej w naszym wątku (okno właściwości, postęp) - kończymy, gdy nie mają już żadnego okna
            uint watek = GetCurrentThreadId(); while (true) { Pompuj(); Thread.Sleep(20); bool jest = false; EnumThreadWindows(watek, (h, l) => { if (h != okno && IsWindowVisible(h)) jest = true; return !jest; }, IntPtr.Zero); if (!jest && z.Elapsed.TotalSeconds > 20) return 0; }
        }
        static void Pompuj() { while (PeekMessage(out var w, IntPtr.Zero, 0, 0, 1)) { TranslateMessage(ref w); DispatchMessage(ref w); } }
        static List<Pozycja> Spis(IMenu menu, IMenu2 dwa, IntPtr m, int glebia)
        {
            var l = new List<Pozycja>(); int n = GetMenuItemCount(m); var buf = Marshal.AllocHGlobal(1040);
            try
            {
                for (int i = 0; i < n && l.Count < 40; i++)
                {
                    Marshal.WriteInt16(buf, 0); var w = new Wpis { Maska = 0x1 | 0x2 | 0x4 | 0x40 | 0x80 | 0x100, T = buf, Ile = 512 }; w.Dl = Marshal.SizeOf(w); if (!GetMenuItemInfo(m, (uint)i, true, ref w) || (w.Typ & 0x800) != 0 || (w.Stan & 0x3) != 0) continue;
                    var t = Marshal.PtrToStringUni(buf) ?? ""; int tab = t.IndexOf('\t'); if (tab >= 0) t = t.Substring(0, tab); t = t.Replace("&&", "\u0001").Replace("&", "").Replace('\u0001', '&').Trim(); if (t == "") continue;
                    if (w.Pod != IntPtr.Zero) { if (glebia > 2) continue; try { dwa?.HandleMenuMsg(0x117, w.Pod, new IntPtr(i)); } catch (COMException) { } var pod = Spis(menu, dwa, w.Pod, glebia + 1); if (pod.Count > 0) l.Add(Z(new Pozycja { T = t, P = pod }, w.Bmp)); continue; }
                    if (w.Id < 1 || w.Id > 0x7FFF) continue; var cz = Czasownik(menu, w.Id - 1); if (_pomin.Contains(cz)) continue; l.Add(Z(new Pozycja { Id = (int)w.Id, T = t, C = cz }, w.Bmp));
                }
            }
            finally { Marshal.FreeHGlobal(buf); }
            return l;
        }
        [StructLayout(LayoutKind.Sequential)] struct Mapa { internal int Typ, W, H, Wiersz; internal ushort Warstwy, Bity; internal IntPtr Dane; }
        [StructLayout(LayoutKind.Sequential)] struct Naglowek { internal int Dl, W, H; internal short Warstwy, Bity; internal int Kom, Rozmiar, Xp, Yp, Uz, Waz; }
        [DllImport("gdi32.dll", EntryPoint = "GetObjectW")] static extern int GetObject(IntPtr h, int n, out Mapa m); [DllImport("gdi32.dll")] static extern int GetDIBits(IntPtr dc, IntPtr b, uint od, uint ile, byte[] d, ref Naglowek n, uint uz); [DllImport("user32.dll")] static extern IntPtr GetDC(IntPtr h); [DllImport("user32.dll")] static extern int ReleaseDC(IntPtr h, IntPtr dc);
        // obrazek, który program dodał do swojej pozycji; małe numery to znaki specjalne Windows, a nie obrazki
        static Pozycja Z(Pozycja p, IntPtr b)
        {
            if (b.ToInt64() >= -1 && b.ToInt64() < 32 || GetObject(b, Marshal.SizeOf(typeof(Mapa)), out var m) == 0 || m.W < 8 || m.W > 64 || m.H != m.W) return p; var n = new Naglowek { Dl = Marshal.SizeOf(typeof(Naglowek)), W = m.W, H = -m.H, Warstwy = 1, Bity = 32 }; var d = new byte[m.W * m.W * 4]; var dc = GetDC(IntPtr.Zero); try { if (GetDIBits(dc, b, 0, (uint)m.H, d, ref n, 0) == 0) return p; } finally { ReleaseDC(IntPtr.Zero, dc); }
            bool kryje = false; for (int i = 3; i < d.Length; i += 4) if (d[i] != 0) { kryje = true; break; } byte t0 = d[0], t1 = d[1], t2 = d[2]; if (!kryje) for (int i = 0; i < d.Length; i += 4) if (d[i] != t0 || d[i + 1] != t1 || d[i + 2] != t2) d[i + 3] = 255; else d[i] = d[i + 1] = d[i + 2] = 0;   // starszy obrazek bez przezroczystości: tło z rogu
            p.B = m.W; p.O = Convert.ToBase64String(d); return p;
        }
        static string Czasownik(IMenu m, uint id) { var b = Marshal.AllocHGlobal(520); try { Marshal.WriteInt16(b, 0); return m.GetCommandString(new IntPtr(id), 4, IntPtr.Zero, b, 256) == 0 ? Marshal.PtrToStringUni(b) ?? "" : ""; } catch (Exception ex) when (ex is COMException || ex is NotImplementedException || ex is ArgumentException) { return ""; } finally { Marshal.FreeHGlobal(b); } }
    }
}
