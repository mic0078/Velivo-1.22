using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using System.Runtime.InteropServices.ComTypes;
using System.Text;

namespace VelivoOrbit
{
    // 🔗 skróty i lista aplikacji prosto z Windows (bez skryptów, które administrator może wyłączyć)
    static class Powloka
    {
        [ComImport, Guid("00021401-0000-0000-C000-000000000046")] class Lnk { }
        [ComImport, Guid("000214F9-0000-0000-C000-000000000046"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        interface ISkrot
        {
            [PreserveSig] int GetPath([Out, MarshalAs(UnmanagedType.LPWStr)] StringBuilder s, int n, IntPtr dane, uint fl);
            void GetIDList(out IntPtr p); void SetIDList(IntPtr p); void GetDescription([Out, MarshalAs(UnmanagedType.LPWStr)] StringBuilder s, int n); void SetDescription([MarshalAs(UnmanagedType.LPWStr)] string s);
            void GetWorkingDirectory([Out, MarshalAs(UnmanagedType.LPWStr)] StringBuilder s, int n); void SetWorkingDirectory([MarshalAs(UnmanagedType.LPWStr)] string s);
            [PreserveSig] int GetArguments([Out, MarshalAs(UnmanagedType.LPWStr)] StringBuilder s, int n); void SetArguments([MarshalAs(UnmanagedType.LPWStr)] string s);
            void GetHotkey(out short k); void SetHotkey(short k); void GetShowCmd(out int c); void SetShowCmd(int c); void GetIconLocation([Out, MarshalAs(UnmanagedType.LPWStr)] StringBuilder s, int n, out int i); void SetIconLocation([MarshalAs(UnmanagedType.LPWStr)] string s, int i);
            void SetRelativePath([MarshalAs(UnmanagedType.LPWStr)] string s, uint r); void Resolve(IntPtr h, uint fl); void SetPath([MarshalAs(UnmanagedType.LPWStr)] string s);
        }
        [StructLayout(LayoutKind.Sequential)] struct Klucz { internal Guid F; internal uint P; }
        [ComImport, Guid("7E9FB0D3-919F-4307-AB2E-9B1860310C93"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        interface IRzecz   // IShellItem2
        {
            void BindToHandler(IntPtr bc, [MarshalAs(UnmanagedType.LPStruct)] Guid h, [MarshalAs(UnmanagedType.LPStruct)] Guid i, [MarshalAs(UnmanagedType.IUnknown)] out object o);
            void GetParent(out IntPtr p); [PreserveSig] int GetDisplayName(uint jak, out IntPtr s); void GetAttributes(uint m, out uint a); void Compare(IntPtr p, uint h, out int o);
            void GetPropertyStore(int f, [MarshalAs(UnmanagedType.LPStruct)] Guid i, out IntPtr p); void GetPropertyStoreWithCreateObject(int f, IntPtr u, [MarshalAs(UnmanagedType.LPStruct)] Guid i, out IntPtr p); void GetPropertyStoreForKeys(IntPtr k, uint n, int f, [MarshalAs(UnmanagedType.LPStruct)] Guid i, out IntPtr p); void GetPropertyDescriptionList(ref Klucz k, [MarshalAs(UnmanagedType.LPStruct)] Guid i, out IntPtr p);
            void Update(IntPtr bc); void GetProperty(ref Klucz k, IntPtr v); void GetCLSID(ref Klucz k, out Guid g); void GetFileTime(ref Klucz k, out System.Runtime.InteropServices.ComTypes.FILETIME f); void GetInt32(ref Klucz k, out int i); [PreserveSig] int GetString(ref Klucz k, out IntPtr s);
        }
        [ComImport, Guid("70629033-E363-4A28-A567-0DB78006E6D7"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        interface ILista { [PreserveSig] int Next(uint n, [MarshalAs(UnmanagedType.IUnknown)] out object o, out uint ile); }
        [DllImport("shell32.dll", CharSet = CharSet.Unicode, PreserveSig = false)] static extern void SHCreateItemFromParsingName(string s, IntPtr bc, [MarshalAs(UnmanagedType.LPStruct)] Guid iid, [MarshalAs(UnmanagedType.IUnknown)] out object o);

        internal static (string cel, string arg) Skrot(string plik)
        {
            var o = new Lnk(); try { ((IPersistFile)o).Load(plik, 0); var s = new StringBuilder(2048); var a = new StringBuilder(4096); ((ISkrot)o).GetPath(s, s.Capacity, IntPtr.Zero, 4); ((ISkrot)o).GetArguments(a, a.Capacity); return (Environment.ExpandEnvironmentVariables(s.ToString()), a.ToString()); } finally { Marshal.ReleaseComObject(o); }
        }

        // program przeniósł się na dysku: ta sama ścieżka od nowego miejsca we wszystkim, co skrót pamięta
        internal static void Przestaw(string plik, Func<string, string> n)
        {
            var o = new Lnk(); try
            {
                ((IPersistFile)o).Load(plik, 2); var i = (ISkrot)o; var s = new StringBuilder(2048); if (i.GetPath(s, s.Capacity, IntPtr.Zero, 4) == 0 && s.Length > 0) i.SetPath(n(Environment.ExpandEnvironmentVariables(s.ToString()))); s = new StringBuilder(2048); i.GetWorkingDirectory(s, s.Capacity); if (s.Length > 0) i.SetWorkingDirectory(n(s.ToString()));
                s = new StringBuilder(4096); i.GetArguments(s, s.Capacity); if (s.Length > 0) i.SetArguments(n(s.ToString())); s = new StringBuilder(2048); i.GetIconLocation(s, s.Capacity, out int nr); if (s.Length > 0) i.SetIconLocation(n(s.ToString()), nr); ((IPersistFile)o).Save(plik, true);
            }
            finally { Marshal.ReleaseComObject(o); }
        }

        static string Tekst(IntPtr p) { if (p == IntPtr.Zero) return ""; var s = Marshal.PtrToStringUni(p); Marshal.FreeCoTaskMem(p); return s ?? ""; }
        // (nazwa, identyfikator do uruchomienia, plik programu) - programy zwykłe i ze sklepu, dokładnie te, które to konto ma w menu Start
        internal static List<(string n, string id, string cel)> Aplikacje()
        {
            var l = new List<(string, string, string)>(); SHCreateItemFromParsingName("shell:AppsFolder", IntPtr.Zero, typeof(IRzecz).GUID, out var f);
            ((IRzecz)f).BindToHandler(IntPtr.Zero, new Guid("94F60519-2850-4924-AA5A-D15E84868039"), typeof(ILista).GUID, out var e);   // BHID_EnumItems
            var k = new Klucz { F = new Guid("B9B4B3FC-2B51-4A42-B5D8-324146AFCF25"), P = 2 };   // System.Link.TargetParsingPath
            try
            {
                while (((ILista)e).Next(1, out var o, out var ile) == 0 && ile == 1)
                    try { var r = (IRzecz)o; string n = r.GetDisplayName(0, out var a) == 0 ? Tekst(a) : "", id = r.GetDisplayName(0x80018001, out var b) == 0 ? Tekst(b) : "", c = r.GetString(ref k, out var d) == 0 ? Tekst(d) : ""; if (n != "" && id != "") l.Add((n, id, c)); } finally { Marshal.ReleaseComObject(o); }
            }
            finally { Marshal.ReleaseComObject(e); Marshal.ReleaseComObject(f); }
            return l;
        }
    }
}
