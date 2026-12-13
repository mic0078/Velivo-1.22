using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;

namespace VelivoPrivacy
{
    // 🧱 Windows Filtering Platform (fwpuclnt.dll): filtry w jednej transakcji (atomowo), w sesji DYNAMICZNEJ usługi ochrony -
    // Windows sam je zdejmuje, gdy sesja się kończy (usługa zatrzymana, awaria, restart komputera, odinstalowanie). Nic nie zostaje w systemie bez programu.
    // Własność: podwarstwa SublayerKey i nazwa filtra „Velivo Privacy: …” - sprzątanie (także po starszej wersji z filtrami trwałymi) usuwa tylko to.
    internal static class Wfp
    {
        const string Dll = "fwpuclnt.dll";
        internal static readonly Guid SublayerKey = new Guid("7e3f6a10-5b2c-4d98-a1f4-56e1d0c9b3a7");
        static readonly Guid LConn4 = new Guid("c38d57d1-05a7-4c33-904f-7fbceee60e82"), LConn6 = new Guid("4a72393b-319f-44bc-84c3-ba54dcb3b6b4");
        static readonly Guid FAddr = new Guid("b235ae9a-1d64-49b8-a44c-5ff3d9095045"), FPort = new Guid("c35a604d-d22b-4e1a-91b4-68f674ee674b"),
            FIface = new Guid("4cd62a49-59c3-4969-b7f3-bda5d32890a4"), FProto = new Guid("3971ef2b-623e-4f9a-8cb1-6e79b806b9a7");
        internal const string Prefiks = "Velivo Privacy: ";

        [StructLayout(LayoutKind.Sequential)] struct Display { public IntPtr Name, Desc; }
        [StructLayout(LayoutKind.Sequential)] struct Blob { public uint Size; public IntPtr Data; }
        [StructLayout(LayoutKind.Sequential)] struct Value { public uint Type; public ulong V; }
        [StructLayout(LayoutKind.Sequential)] struct Cond { public Guid Field; public uint Match; public Value Val; }
        [StructLayout(LayoutKind.Sequential)] struct Act { public uint Type; public Guid Key; }
        [StructLayout(LayoutKind.Sequential)]
        struct Filter
        {
            public Guid Key; public Display Disp; public uint Flags; public IntPtr ProviderKey; public Blob ProviderData; public Guid Layer, Sub; public Value Weight;
            public uint NumCond; public IntPtr Conds; public Act Action; public ulong RawA, RawB; public IntPtr Reserved; public ulong Id; public Value EffWeight;
        }
        [StructLayout(LayoutKind.Sequential)] struct Sublayer { public Guid Key; public Display Disp; public ushort Flags; public IntPtr ProviderKey; public Blob ProviderData; public ushort Weight; }
        [StructLayout(LayoutKind.Sequential)] struct Session { public Guid Key; public Display Disp; public uint Flags, TxnWait, ProcessId; public IntPtr Sid, User; public int KernelMode; }

        internal static int RozmiarFiltra => Marshal.SizeOf<Filter>();
        internal static int RozmiarWarunku => Marshal.SizeOf<Cond>();
        internal static int RozmiarPodwarstwy => Marshal.SizeOf<Sublayer>();
        internal static int RozmiarSesji => Marshal.SizeOf<Session>();

        [DllImport(Dll, CharSet = CharSet.Unicode)] static extern uint FwpmEngineOpen0(string server, uint authn, IntPtr id, IntPtr session, out IntPtr engine);
        [DllImport(Dll)] static extern uint FwpmEngineClose0(IntPtr engine);
        [DllImport(Dll)] static extern uint FwpmTransactionBegin0(IntPtr engine, uint flags);
        [DllImport(Dll)] static extern uint FwpmTransactionCommit0(IntPtr engine);
        [DllImport(Dll)] static extern uint FwpmTransactionAbort0(IntPtr engine);
        [DllImport(Dll)] static extern uint FwpmSubLayerAdd0(IntPtr engine, ref Sublayer s, IntPtr sd);
        [DllImport(Dll)] static extern uint FwpmSubLayerDeleteByKey0(IntPtr engine, ref Guid key);
        [DllImport(Dll)] static extern uint FwpmSubLayerGetByKey0(IntPtr engine, ref Guid key, out IntPtr s);
        [DllImport(Dll)] static extern uint FwpmFilterAdd0(IntPtr engine, ref Filter f, IntPtr sd, out ulong id);
        [DllImport(Dll)] static extern uint FwpmFilterDeleteByKey0(IntPtr engine, ref Guid key);
        [DllImport(Dll)] static extern uint FwpmFilterCreateEnumHandle0(IntPtr engine, IntPtr tmpl, out IntPtr h);
        [DllImport(Dll)] static extern uint FwpmFilterEnum0(IntPtr engine, IntPtr h, uint n, out IntPtr entries, out uint returned);
        [DllImport(Dll)] static extern uint FwpmFilterDestroyEnumHandle0(IntPtr engine, IntPtr h);
        [DllImport(Dll)] static extern void FwpmFreeMemory0(ref IntPtr p);

        static void Ok(uint rc, string co) { if (rc != 0) throw new InvalidOperationException(Tr(co) + Tr(": błąd WFP 0x") + rc.ToString("X8")); }

        sealed class Pamiec : IDisposable
        {
            readonly List<IntPtr> _l = new List<IntPtr>();
            public IntPtr Alloc(int n) { var p = Marshal.AllocHGlobal(n); _l.Add(p); return p; }
            public IntPtr Str(string s) { var p = Marshal.StringToHGlobalUni(s); _l.Add(p); return p; }
            public IntPtr U64(ulong v) { var p = Alloc(8); Marshal.WriteInt64(p, (long)v); return p; }
            public void Dispose() { foreach (var p in _l) Marshal.FreeHGlobal(p); }
        }


        static IntPtr Warunki(Pamiec m, Regula r, out uint ile)
        {
            var c = new List<Cond>();
            if (r.Adres != null)
            {
                if (r.Adres.Length == 4)
                {
                    var p = m.Alloc(8); uint a = (uint)(r.Adres[0] << 24 | r.Adres[1] << 16 | r.Adres[2] << 8 | r.Adres[3]); uint mask = r.Prefiks == 0 ? 0 : uint.MaxValue << (32 - r.Prefiks);
                    Marshal.WriteInt32(p, 0, (int)a); Marshal.WriteInt32(p, 4, (int)mask);
                    c.Add(new Cond { Field = FAddr, Match = 0, Val = new Value { Type = 0x100, V = (ulong)(long)p } });
                }
                else
                {
                    var p = m.Alloc(17); Marshal.Copy(r.Adres, 0, p, 16); Marshal.WriteByte(p, 16, (byte)r.Prefiks);
                    c.Add(new Cond { Field = FAddr, Match = 0, Val = new Value { Type = 0x101, V = (ulong)(long)p } });
                }
            }
            if (r.Port != 0) c.Add(new Cond { Field = FPort, Match = 0, Val = new Value { Type = 2, V = r.Port } });
            if (r.Protokol != 0) c.Add(new Cond { Field = FProto, Match = 0, Val = new Value { Type = 1, V = r.Protokol } });
            if (r.Luid != 0) c.Add(new Cond { Field = FIface, Match = 0, Val = new Value { Type = 4, V = (ulong)(long)m.U64(r.Luid) } });
            ile = (uint)c.Count; if (c.Count == 0) return IntPtr.Zero;
            var arr = m.Alloc(c.Count * Marshal.SizeOf<Cond>());
            for (int i = 0; i < c.Count; i++) Marshal.StructureToPtr(c[i], arr + i * Marshal.SizeOf<Cond>(), false);
            return arr;
        }

        static void Dodaj(IntPtr e, Regula r, int nr)
        {
            using var m = new Pamiec();
            var f = new Filter
            {
                Key = Guid.NewGuid(), Disp = new Display { Name = m.Str(Prefiks + r.Nazwa), Desc = m.Str("Kill Switch Velivo Privacy") },
                Flags = 0, Layer = r.V6 ? LConn6 : LConn4, Sub = SublayerKey,   // bez PERSISTENT i BOOTTIME - filtr żyje tylko z sesją usługi
                Weight = new Value { Type = 4, V = (ulong)(long)m.U64(r.Waga) }, Action = new Act { Type = r.Akcja == Akcja.Blokuj ? 0x1001u : 0x1002u }
            };
            f.Conds = Warunki(m, r, out f.NumCond);
            Ok(FwpmFilterAdd0(e, ref f, IntPtr.Zero, out _), Tr("filtr „") + r.Nazwa + "” (" + nr + ")");
        }

        // wszystkie filtry Velivo (także trwałe i startowe ze starszej wersji) - po nazwie
        static List<Guid> Moje(IntPtr e)
        {
            var wynik = new List<Guid>();
            Ok(FwpmFilterCreateEnumHandle0(e, IntPtr.Zero, out var h), "lista filtrów");
            try
            {
                while (true)
                {
                    Ok(FwpmFilterEnum0(e, h, 512, out var arr, out var n), "odczyt filtrów");
                    for (int i = 0; i < n; i++)
                    {
                        var f = Marshal.PtrToStructure<Filter>(Marshal.ReadIntPtr(arr, i * IntPtr.Size));
                        var nazwa = f.Disp.Name == IntPtr.Zero ? null : Marshal.PtrToStringUni(f.Disp.Name);
                        if (nazwa != null && nazwa.StartsWith(Prefiks, StringComparison.Ordinal)) wynik.Add(f.Key);
                    }
                    FwpmFreeMemory0(ref arr);
                    if (n < 512) break;
                }
            }
            finally { FwpmFilterDestroyEnumHandle0(e, h); }
            return wynik;
        }

        static void Podwarstwa(IntPtr e)
        {
            var k = SublayerKey;
            if (FwpmSubLayerGetByKey0(e, ref k, out var p) == 0) { FwpmFreeMemory0(ref p); return; }
            using var m = new Pamiec();
            var s = new Sublayer { Key = SublayerKey, Disp = new Display { Name = m.Str("Velivo Privacy"), Desc = m.Str("Kill Switch") }, Flags = 0, Weight = 0xFFFF };   // bez PERSISTENT - znika z sesją
            Ok(FwpmSubLayerAdd0(e, ref s, IntPtr.Zero), "podwarstwa");
        }

        static IntPtr Otworz() { Ok(FwpmEngineOpen0(null, 0xFFFFFFFF, IntPtr.Zero, IntPtr.Zero, out var e), "silnik filtrów (BFE)"); return e; }

        // 🔒 sesja dynamiczna usługi: dopóki jest otwarta, filtry działają; zamknięcie (albo koniec procesu) = Windows usuwa je sam
        static IntPtr _sesja;
        static IntPtr Sesja()
        {
            if (_sesja != IntPtr.Zero) return _sesja;
            using var m = new Pamiec();
            var s = new Session { Key = Guid.NewGuid(), Disp = new Display { Name = m.Str("Velivo Privacy"), Desc = m.Str("Kill Switch (sesja dynamiczna)") }, Flags = 1, TxnWait = 15000 };   // FWPM_SESSION_FLAG_DYNAMIC
            var ps = m.Alloc(Marshal.SizeOf<Session>()); Marshal.StructureToPtr(s, ps, false);
            Ok(FwpmEngineOpen0(null, 0xFFFFFFFF, IntPtr.Zero, ps, out _sesja), "silnik filtrów (BFE)");
            return _sesja;
        }
        // koniec sesji = wszystkie filtry Kill Switcha znikają (świadome wyłączenie, zatrzymanie usługi, odinstalowanie)
        internal static void Zamknij() { if (_sesja != IntPtr.Zero) { FwpmEngineClose0(_sesja); _sesja = IntPtr.Zero; } }

        // ATOMOWO: stare filtry Velivo znikają i nowe pojawiają się w jednej transakcji - bez chwili bez ochrony
        internal static int Zastosuj(IEnumerable<Regula> pelne)
        {
            try { return Zastosuj(Sesja(), pelne); }
            catch (Exception) { Zamknij(); return Zastosuj(Sesja(), pelne); }   // sesja zerwana (np. ponowny start usługi filtrów BFE) - jedna próba w nowej
        }
        static int Zastosuj(IntPtr e, IEnumerable<Regula> pelne)
        {
            Ok(FwpmTransactionBegin0(e, 0), "początek transakcji");
            try
            {
                Podwarstwa(e);
                foreach (var k0 in Moje(e)) { var k = k0; Ok(FwpmFilterDeleteByKey0(e, ref k), "usunięcie starego filtra"); }
                int n = 0;
                foreach (var r in pelne) Dodaj(e, r, ++n);
                Ok(FwpmTransactionCommit0(e), "zatwierdzenie transakcji");
                return n;
            }
            catch { FwpmTransactionAbort0(e); throw; }   // przerwana transakcja = poprzedni stan ochrony zostaje
        }

        // sprzątanie (odblokowanie, odinstalowanie, start usługi): usuwa wyłącznie filtry i podwarstwę Velivo - także trwałe ze starszej wersji (w jednej transakcji)
        internal static int Usun()
        {
            var e = Otworz();
            try
            {
                Ok(FwpmTransactionBegin0(e, 0), "początek transakcji");
                try
                {
                    int n = 0;
                    foreach (var k0 in Moje(e)) { var k = k0; Ok(FwpmFilterDeleteByKey0(e, ref k), "usunięcie filtra"); n++; }
                    var sk = SublayerKey; if (FwpmSubLayerGetByKey0(e, ref sk, out var p) == 0) { FwpmFreeMemory0(ref p); Ok(FwpmSubLayerDeleteByKey0(e, ref sk), "usunięcie podwarstwy"); }
                    Ok(FwpmTransactionCommit0(e), "zatwierdzenie transakcji");
                    return n;
                }
                catch { FwpmTransactionAbort0(e); throw; }
            }
            finally { FwpmEngineClose0(e); }
        }

        internal static int Policz() { var e = Otworz(); try { return Moje(e).Count; } finally { FwpmEngineClose0(e); } }
    }
}
