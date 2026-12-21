using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;

namespace VelivoProcesor
{
    // 🖥 układ ikon pulpitu (właściciel 2026-12-16: „bałagan na pulpicie po awarii”): zapis położenia każdej ikony i ich wielkości,
    // przywrócenie jednym kliknięciem. Oficjalny interfejs pulpitu Windows (IFolderView2 przez okno pulpitu w ShellWindows) - bez restartu Eksploratora.
    // Układy: automatycznie co 10 min, gdy się zmienił (ostatnie 10 różnych), ręczne zapisy osobno (📌, nie są usuwane automatycznie).
    static class Pulpit
    {
        internal sealed class Uklad { public string Plik; public DateTime Czas; public bool Reczny; public int Szer, Wys, Tryb, Rozmiar; public List<(string n, int x, int y)> Ikony = new List<(string, int, int)>(); }

        static string Folder => Path.Combine(Silnik.Dir, "Pulpit");
        const int Auto = 10;

        // --- COM: pulpit Windows ---
        [StructLayout(LayoutKind.Sequential)] struct POINT { public int X, Y; }

        [ComImport, Guid("6D5140C1-7436-11CE-8034-00AA006009FA"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        interface IServiceProvider { [PreserveSig] int QueryService(ref Guid guidService, ref Guid riid, [MarshalAs(UnmanagedType.IUnknown)] out object ppv); }

        [ComImport, Guid("000214E2-0000-0000-C000-000000000046"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        interface IShellBrowser
        {
            void GetWindow(out IntPtr h); void ContextSensitiveHelp(int f);
            void InsertMenusSB(IntPtr a, IntPtr b); void SetMenuSB(IntPtr a, IntPtr b, IntPtr c); void RemoveMenusSB(IntPtr a);
            void SetStatusTextSB(IntPtr s); void EnableModelessSB(int f); void TranslateAcceleratorSB(IntPtr m, ushort w);
            void BrowseObject(IntPtr p, uint f); void GetViewStateStream(uint m, out IntPtr s); void GetControlWindow(uint id, out IntPtr h);
            void SendControlMsg(uint id, uint msg, IntPtr w, IntPtr l, out IntPtr r);
            void QueryActiveShellView([MarshalAs(UnmanagedType.IUnknown)] out object ppshv);
        }

        [ComImport, Guid("85CB6900-4D95-11CF-960C-0080C7F4EE85"), InterfaceType(ComInterfaceType.InterfaceIsDual)]
        interface IShellWindows
        {
            int Count { get; }
            [return: MarshalAs(UnmanagedType.IDispatch)] object Item([In] object index);
            [return: MarshalAs(UnmanagedType.IUnknown)] object _NewEnum();
            void Register([MarshalAs(UnmanagedType.IDispatch)] object d, int h, int c, out int cookie);
            void RegisterPending(int t, [In] ref object loc, [In] ref object root, int c, out int cookie);
            void Revoke(int cookie); void OnNavigate(int cookie, [In] ref object loc); void OnActivated(int cookie, bool act);
            [return: MarshalAs(UnmanagedType.IDispatch)] object FindWindowSW([In] ref object loc, [In] ref object root, int swClass, out int hwnd, int options);
        }

        // IFolderView + IFolderView2 w kolejności z shobjidl_core.h (wołane: tylko oznaczone, reszta trzyma miejsce w tablicy metod)
        [ComImport, Guid("1AF3A467-214F-4298-908E-06B03E0B39F9"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        interface IFolderView2
        {
            void GetCurrentViewMode(out uint m); void SetCurrentViewMode(uint m);
            void GetFolder(ref Guid riid, [MarshalAs(UnmanagedType.IUnknown)] out object ppv);
            void Item(int i, out IntPtr pidl);                 // ✔
            void ItemCount(uint flags, out int n);             // ✔
            void Items(uint flags, ref Guid riid, [MarshalAs(UnmanagedType.IUnknown)] out object ppv);
            void GetSelectionMarkedItem(out int i); void GetFocusedItem(out int i);
            void GetItemPosition(IntPtr pidl, out POINT pt);   // ✔
            void GetSpacing(ref POINT pt); void GetDefaultSpacing(out POINT pt);
            [PreserveSig] int GetAutoArrange();                 // ✔ S_OK = autorozmieszczanie włączone
            void SelectItem(int i, uint flags);
            void SelectAndPositionItems(uint cidl, [MarshalAs(UnmanagedType.LPArray)] IntPtr[] apidl, [MarshalAs(UnmanagedType.LPArray)] POINT[] apt, uint flags);   // ✔
            void SetGroupBy(IntPtr k, int a); void GetGroupBy(IntPtr k, IntPtr a); void SetViewProperty(IntPtr p, IntPtr k, IntPtr v); void GetViewProperty(IntPtr p, IntPtr k, IntPtr v);
            void SetTileViewProperties(IntPtr p, IntPtr l); void SetExtendedTileViewProperties(IntPtr p, IntPtr l); void SetText(int t, IntPtr s);
            void SetCurrentFolderFlags(uint m, uint f); void GetCurrentFolderFlags(out uint f); void GetSortColumnCount(out int n);
            void SetSortColumns(IntPtr c, int n); void GetSortColumns(IntPtr c, int n); void GetItem(int i, ref Guid riid, IntPtr ppv);
            void GetVisibleItem(int i, int prev, out int f); void GetSelectedItem(int i, out int f); void GetSelection(int n, out IntPtr a);
            void GetSelectionState(IntPtr p, out uint f); void InvokeVerbOnSelection(IntPtr v);
            void SetViewModeAndIconSize(int mode, int size);      // ✔
            void GetViewModeAndIconSize(out int mode, out int size);   // ✔
        }

        [DllImport("shell32.dll", CharSet = CharSet.Unicode)] static extern int SHGetNameFromIDList(IntPtr pidl, uint sigdn, out IntPtr name);
        const uint SIGDN_DESKTOPABSOLUTEPARSING = 0x80028000, SVGIO_ALLVIEW = 2, SVSI_POSITIONITEM = 0x80;

        static IFolderView2 Widok()
        {
            var sw = (IShellWindows)Activator.CreateInstance(Type.GetTypeFromCLSID(new Guid("9BA05972-F6A8-11CF-A442-00A0C90A8F39")));
            object loc = 0, root = null;   // CSIDL_DESKTOP
            var disp = sw.FindWindowSW(ref loc, ref root, 8 /* SWC_DESKTOP */, out _, 1 /* SWFO_NEEDDISPATCH */);
            var sid = new Guid("4C96BE40-915C-11CF-99D3-00AA004AE837"); var iid = typeof(IShellBrowser).GUID;
            int hr = ((IServiceProvider)disp).QueryService(ref sid, ref iid, out var b); if (hr != 0) Marshal.ThrowExceptionForHR(hr);
            ((IShellBrowser)b).QueryActiveShellView(out var view);
            return (IFolderView2)view;
        }

        static string Nazwa(IntPtr pidl)
        {
            if (SHGetNameFromIDList(pidl, SIGDN_DESKTOPABSOLUTEPARSING, out var p) != 0) return null;
            try { return Marshal.PtrToStringUni(p); } finally { Marshal.FreeCoTaskMem(p); }
        }

        // bieżący układ pulpitu (ikony po nazwie: ścieżka pliku albo ::{CLSID} dla Kosza, Ten komputer)
        static Uklad Teraz(IFolderView2 v, out Dictionary<string, IntPtr> pidle)
        {
            var u = new Uklad { Czas = DateTime.Now, Szer = (int)System.Windows.SystemParameters.PrimaryScreenWidth, Wys = (int)System.Windows.SystemParameters.PrimaryScreenHeight };
            pidle = new Dictionary<string, IntPtr>(StringComparer.OrdinalIgnoreCase);
            try { v.GetViewModeAndIconSize(out u.Tryb, out u.Rozmiar); } catch (Exception) { }
            if (u.Tryb < 1 || u.Tryb > 8 || u.Rozmiar < 8 || u.Rozmiar > 512) u.Tryb = u.Rozmiar = 0;   // wartość niewiarygodna - wielkości nie zapisujemy ani nie ustawiamy
            v.ItemCount(SVGIO_ALLVIEW, out int n);
            for (int i = 0; i < n; i++)
            {
                v.Item(i, out var pidl); var nm = Nazwa(pidl);
                if (nm == null || pidle.ContainsKey(nm)) { Marshal.FreeCoTaskMem(pidl); continue; }
                v.GetItemPosition(pidl, out var pt); u.Ikony.Add((nm, pt.X, pt.Y)); pidle[nm] = pidl;
            }
            return u;
        }
        static void Zwolnij(Dictionary<string, IntPtr> p) { foreach (var x in p.Values) Marshal.FreeCoTaskMem(x); }

        // --- zapis i odczyt (pliki tekstowe w %LOCALAPPDATA%\Velivo\Procesor\Pulpit) ---
        static void Zapisz(Uklad u)
        {
            Directory.CreateDirectory(Folder);
            var sb = new StringBuilder(); var ci = CultureInfo.InvariantCulture;
            sb.AppendLine(string.Join("|", u.Czas.ToString("o", ci), u.Reczny ? "1" : "0", u.Szer, u.Wys, u.Tryb, u.Rozmiar));
            foreach (var (nm, x, y) in u.Ikony) sb.AppendLine(x + "\t" + y + "\t" + nm);
            u.Plik = Path.Combine(Folder, u.Czas.ToString("yyyyMMdd-HHmmss", ci) + (u.Reczny ? "-r" : "") + ".txt");
            File.WriteAllText(u.Plik, sb.ToString(), Encoding.UTF8);
        }
        internal static List<Uklad> Lista()
        {
            var l = new List<Uklad>();
            if (!Directory.Exists(Folder)) return l;
            foreach (var f in Directory.GetFiles(Folder, "*.txt"))
                try
                {
                    var w = File.ReadAllLines(f, Encoding.UTF8); var h = w[0].Split('|');
                    var u = new Uklad { Plik = f, Czas = DateTime.Parse(h[0], CultureInfo.InvariantCulture, DateTimeStyles.RoundtripKind), Reczny = h[1] == "1", Szer = int.Parse(h[2]), Wys = int.Parse(h[3]), Tryb = int.Parse(h[4]), Rozmiar = int.Parse(h[5]) };
                    foreach (var s in w.Skip(1)) { var p = s.Split(new[] { '\t' }, 3); if (p.Length == 3) u.Ikony.Add((p[2], int.Parse(p[0]), int.Parse(p[1]))); }
                    l.Add(u);
                }
                catch (Exception) { }   // uszkodzony plik - pomijany
            return l.OrderByDescending(x => x.Czas).ToList();
        }
        static bool Taki(Uklad a, Uklad b) => a.Tryb == b.Tryb && a.Rozmiar == b.Rozmiar && a.Ikony.Count == b.Ikony.Count && !a.Ikony.Except(b.Ikony).Any();

        // zapis: ręczny - zawsze; automatyczny - tylko gdy układ inny niż ostatni zapisany (ostatnie 10 automatycznych zostaje)
        internal static string Zapamietaj(bool reczny)
        {
            var v = Widok(); var u = Teraz(v, out var p); Zwolnij(p);
            if (u.Ikony.Count == 0) return null;
            var l = Lista();
            if (!reczny && l.Count > 0 && Taki(l[0], u)) return null;
            u.Reczny = reczny; Zapisz(u);
            foreach (var x in l.Where(x => !x.Reczny).Skip(reczny ? Auto : Auto - 1)) try { File.Delete(x.Plik); } catch (Exception) { }
            return u.Ikony.Count.ToString(CultureInfo.InvariantCulture);
        }

        // przywrócenie: wielkość ikon, potem położenie każdej ikony, która nadal jest na pulpicie; wynik słowami
        internal static string Przywroc(Uklad u)
        {
            var v = Widok();
            if (v.GetAutoArrange() == 0) return Velivo.Jezyk.Tr("Na pulpicie jest włączone „Autorozmieszczanie ikon” – Windows sam je układa. Wyłącz je: prawy przycisk na pulpicie → Widok → Autorozmieszczanie ikon, potem przywróć jeszcze raz.");
            Zapamietaj(false);   // obecny stan też zostaje (można wrócić)
            if (u.Tryb > 0 && u.Rozmiar > 0) try { v.SetViewModeAndIconSize(u.Tryb, u.Rozmiar); } catch (Exception) { }
            Teraz(v, out var p);
            try
            {
                var jest = u.Ikony.Where(i => p.ContainsKey(i.n)).ToList();
                if (jest.Count > 0) v.SelectAndPositionItems((uint)jest.Count, jest.Select(i => p[i.n]).ToArray(), jest.Select(i => new POINT { X = i.x, Y = i.y }).ToArray(), SVSI_POSITIONITEM);
                int brak = u.Ikony.Count - jest.Count;
                return Velivo.Jezyk.Tr("Przywrócono położenie ikon: ") + jest.Count + (brak > 0 ? Velivo.Jezyk.Tr(" (nie ma już na pulpicie: ") + brak + ")" : "") +
                    (u.Szer != (int)System.Windows.SystemParameters.PrimaryScreenWidth || u.Wys != (int)System.Windows.SystemParameters.PrimaryScreenHeight ? Velivo.Jezyk.Tr("\nUwaga: układ zapisano przy innej rozdzielczości ekranu (") + u.Szer + "×" + u.Wys + ")." : "");
            }
            finally { Zwolnij(p); }
        }
    }
}
