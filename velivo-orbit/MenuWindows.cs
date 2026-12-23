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
        public sealed class Pozycja { public int Id { get; set; } public string T { get; set; } public List<Pozycja> P { get; set; } }

        // ---------- strona Orbita ----------
        internal static Process Pytaj(string plik, out List<Pozycja> l)
        {
            l = null; var p = Process.Start(new ProcessStartInfo(typeof(MenuWindows).Assembly.Location, "--menu \"" + plik.TrimEnd('\\') + (plik.Length <= 3 ? "\\\\" : "") + "\"") { UseShellExecute = false, CreateNoWindow = true, RedirectStandardInput = true, RedirectStandardOutput = true, StandardOutputEncoding = Encoding.UTF8 });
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
        static readonly HashSet<string> _pomin = new HashSet<string>(StringComparer.OrdinalIgnoreCase) { "open", "delete", "rename", "paste", "cut", "link", "explore", "opennewwindow", "opennewtab", "pintohome", "pintostartscreen", "taskbarpin" };
        internal static int Proces(string plik)
        {
            var wyj = new StreamWriter(Console.OpenStandardOutput(), new UTF8Encoding(false)) { AutoFlush = true }; if (SHParseDisplayName(plik, IntPtr.Zero, out var pidl, 0, out _) != 0) return 1;
            if (SHBindToParent(pidl, typeof(IFolder).GUID, out var f, out var ost) != 0) return 1; var okno = CreateWindowEx(0x80, "Static", "Velivo Orbit", 0x80000000, 0, 0, 0, 0, IntPtr.Zero, IntPtr.Zero, IntPtr.Zero, IntPtr.Zero);
            if (((IFolder)f).GetUIObjectOf(okno, 1, new[] { ost }, typeof(IMenu).GUID, IntPtr.Zero, out var o) != 0) return 1; var menu = (IMenu)o; var m = CreatePopupMenu(); if (menu.QueryContextMenu(m, 0, 1, 0x7FFF, 0) < 0) return 1;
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
                    Marshal.WriteInt16(buf, 0); var w = new Wpis { Maska = 0x1 | 0x2 | 0x4 | 0x40 | 0x100, T = buf, Ile = 512 }; w.Dl = Marshal.SizeOf(w); if (!GetMenuItemInfo(m, (uint)i, true, ref w) || (w.Typ & 0x800) != 0 || (w.Stan & 0x3) != 0) continue;
                    var t = Marshal.PtrToStringUni(buf) ?? ""; int tab = t.IndexOf('\t'); if (tab >= 0) t = t.Substring(0, tab); t = t.Replace("&&", "\u0001").Replace("&", "").Replace('\u0001', '&').Trim(); if (t == "") continue;
                    if (w.Pod != IntPtr.Zero) { if (glebia > 2) continue; try { dwa?.HandleMenuMsg(0x117, w.Pod, new IntPtr(i)); } catch (COMException) { } var pod = Spis(menu, dwa, w.Pod, glebia + 1); if (pod.Count > 0) l.Add(new Pozycja { T = t, P = pod }); continue; }
                    if (w.Id < 1 || w.Id > 0x7FFF || _pomin.Contains(Czasownik(menu, w.Id - 1))) continue; l.Add(new Pozycja { Id = (int)w.Id, T = t });
                }
            }
            finally { Marshal.FreeHGlobal(buf); }
            return l;
        }
        static string Czasownik(IMenu m, uint id) { var b = Marshal.AllocHGlobal(520); try { Marshal.WriteInt16(b, 0); return m.GetCommandString(new IntPtr(id), 4, IntPtr.Zero, b, 256) == 0 ? Marshal.PtrToStringUni(b) ?? "" : ""; } catch (Exception ex) when (ex is COMException || ex is NotImplementedException || ex is ArgumentException) { return ""; } finally { Marshal.FreeHGlobal(b); } }
    }
}
