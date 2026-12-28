using System;
using System.Collections.Generic;
using System.Net;
using System.Runtime.InteropServices;

namespace VelivoOrbit
{
    // 🔌 wyłącznik internetu i sieci: filtry Windows (Windows Filtering Platform) w sesji dynamicznej, czyli tylko w pamięci. Windows zdejmuje je sam, gdy proces śluzy się kończy:
    // wylogowanie, ponowne uruchomienie, awaria (właściciel 2026-12-28: „internet wraca”). Reguł Zapory ani ustawień kart nie zmienia. Tylko dla administratora, wołane ze śluzy
    static class OdcieciaSieci
    {
        internal const int Wszystko = 0, TylkoDom = 1, Nic = 2; const string Dll = "fwpuclnt.dll";
        static readonly Guid[] _warstwy4 = { new Guid("c38d57d1-05a7-4c33-904f-7fbceee60e82"), new Guid("e1cd9fe7-f4b5-4273-96c0-592e487b8650") }, _warstwy6 = { new Guid("4a72393b-319f-44bc-84c3-ba54dcb3b6b4"), new Guid("a3b42c97-9f04-4672-b87e-cee9c483257f") };   // wychodzące, przychodzące
        static readonly Guid _adres = new Guid("b235ae9a-1d64-49b8-a44c-5ff3d9095045"), _flagi = new Guid("632ce23b-5167-435c-86d7-e903684aa80c");
        // sieć domowa: adresy, które nie wychodzą do internetu, razem z szukaniem urządzeń (rozgłoszenia, multicast)
        internal static readonly string[] Domowe = { "10.0.0.0/8", "172.16.0.0/12", "192.168.0.0/16", "169.254.0.0/16", "224.0.0.0/4", "255.255.255.255/32", "0.0.0.0/32", "fe80::/10", "fc00::/7", "ff00::/8", "::/128" };

        [StructLayout(LayoutKind.Sequential)] struct Opis { public IntPtr Nazwa, Tekst; }
        [StructLayout(LayoutKind.Sequential)] struct Blob { public uint Ile; public IntPtr Dane; }
        [StructLayout(LayoutKind.Sequential)] struct Wartosc { public uint Typ; public ulong V; }
        [StructLayout(LayoutKind.Sequential)] struct Warunek { public Guid Pole; public uint Jak; public Wartosc V; }
        [StructLayout(LayoutKind.Sequential)] struct Akcja { public uint Typ; public Guid Klucz; }
        [StructLayout(LayoutKind.Sequential)] struct Filtr { public Guid Klucz; public Opis O; public uint Flagi; public IntPtr Dostawca; public Blob Dane; public Guid Warstwa, Pod; public Wartosc Waga; public uint Ile; public IntPtr Warunki; public Akcja A; public ulong K1, K2; public IntPtr Zapas; public ulong Id; public Wartosc Wyszla; }
        [StructLayout(LayoutKind.Sequential)] struct Podwarstwa { public Guid Klucz; public Opis O; public ushort Flagi; public IntPtr Dostawca; public Blob Dane; public ushort Waga; }
        [StructLayout(LayoutKind.Sequential)] struct Sesja { public Guid Klucz; public Opis O; public uint Flagi, Czekaj, Proces; public IntPtr Sid, Kto; public int Jadro; }
        [DllImport(Dll, CharSet = CharSet.Unicode)] static extern uint FwpmEngineOpen0(string s, uint a, IntPtr id, ref Sesja sesja, out IntPtr e);
        [DllImport(Dll)] static extern uint FwpmEngineClose0(IntPtr e);
        [DllImport(Dll)] static extern uint FwpmTransactionBegin0(IntPtr e, uint f);
        [DllImport(Dll)] static extern uint FwpmTransactionCommit0(IntPtr e);
        [DllImport(Dll)] static extern uint FwpmSubLayerAdd0(IntPtr e, ref Podwarstwa p, IntPtr sd);
        [DllImport(Dll)] static extern uint FwpmFilterAdd0(IntPtr e, ref Filtr f, IntPtr sd, out ulong id);
        [DllImport(Dll)] static extern uint FwpmSubLayerGetByKey0(IntPtr e, ref Guid k, out IntPtr p);
        [DllImport(Dll)] static extern void FwpmFreeMemory0(ref IntPtr p);
        internal static int[] Rozmiary => new[] { Marshal.SizeOf(typeof(Filtr)), Marshal.SizeOf(typeof(Warunek)), Marshal.SizeOf(typeof(Podwarstwa)), Marshal.SizeOf(typeof(Sesja)) };

        static IntPtr sesja; static Guid pod; internal static int Stan { get; private set; }
        static void Ok(uint k, string co) { if (k != 0) throw new InvalidOperationException(co + " 0x" + k.ToString("X8")); }

        // nowe filtry działają, zanim znikną stare, więc przy zmianie nie ma chwili bez osłony; nieudana zmiana zostawia to, co było
        internal static void Ustaw(int stan)
        {
            IntPtr nowa = IntPtr.Zero; var k = Guid.NewGuid(); if (stan != Wszystko) nowa = Zaklada(stan, k);
            if (sesja != IntPtr.Zero) FwpmEngineClose0(sesja); sesja = nowa; pod = k; Stan = stan;
        }
        // usługa filtrów Windows mogła ruszyć od nowa i zgubić nasze filtry: wtedy zakładamy je jeszcze raz
        internal static void Sprawdz()
        {
            if (Stan == Wszystko || Sa()) return; try { Ustaw(Stan); } catch { Ustaw(Wszystko); throw; }
        }
        internal static Func<int, Guid, IntPtr> Zaklada = Zaloz; internal static Func<bool> Sa = SaWindows; static bool SaWindows() { var k = pod; if (FwpmSubLayerGetByKey0(sesja, ref k, out var p) != 0) return false; FwpmFreeMemory0(ref p); return true; }
        static IntPtr Zaloz(int stan, Guid k)
        {
            var pam = new List<IntPtr>(); IntPtr N(string s) { var p = Marshal.StringToHGlobalUni(s); pam.Add(p); return p; } IntPtr M(int ile) { var p = Marshal.AllocHGlobal(ile); pam.Add(p); return p; } var e = IntPtr.Zero;
            try
            {
                var o = new Opis { Nazwa = N("Velivo Orbit"), Tekst = N(stan == Nic ? "Internet i siec wylaczone" : "Internet wylaczony") }; var s = new Sesja { Klucz = Guid.NewGuid(), O = o, Flagi = 1, Czekaj = 15000 };   // 1 = sesja dynamiczna
                Ok(FwpmEngineOpen0(null, 0xFFFFFFFF, IntPtr.Zero, ref s, out e), "FwpmEngineOpen"); Ok(FwpmTransactionBegin0(e, 0), "FwpmTransactionBegin");
                var p = new Podwarstwa { Klucz = k, O = o, Waga = 0xFFFF }; Ok(FwpmSubLayerAdd0(e, ref p, IntPtr.Zero), "FwpmSubLayerAdd");
                void Dodaj(Guid warstwa, bool wolno, byte waga, Warunek? w)
                {
                    var f = new Filtr { Klucz = Guid.NewGuid(), O = o, Flagi = wolno ? 0u : 8u, Warstwa = warstwa, Pod = k, Waga = new Wartosc { Typ = 1, V = waga }, A = new Akcja { Typ = wolno ? 0x1002u : 0x1001u } };   // 8 = blokady nie podniesie żaden inny program
                    if (w != null) { f.Ile = 1; f.Warunki = M(Marshal.SizeOf(typeof(Warunek))); Marshal.StructureToPtr(w.Value, f.Warunki, false); } Ok(FwpmFilterAdd0(e, ref f, IntPtr.Zero, out _), "FwpmFilterAdd");
                }
                foreach (var v6 in new[] { false, true }) foreach (var w in v6 ? _warstwy6 : _warstwy4)
                {
                    Dodaj(w, false, 1, null); Dodaj(w, true, 12, new Warunek { Pole = _flagi, Jak = 6, V = new Wartosc { Typ = 3, V = 1 } });   // rozmowa programów w obrębie tego komputera działa zawsze
                    if (stan == TylkoDom) foreach (var d in Domowe)
                    {
                        var c = d.Split('/'); var a = IPAddress.Parse(c[0]).GetAddressBytes(); int maska = int.Parse(c[1]); if (a.Length == 16 != v6) continue; IntPtr b;
                        if (v6) { b = M(17); Marshal.Copy(a, 0, b, 16); Marshal.WriteByte(b, 16, (byte)maska); } else { b = M(8); Marshal.WriteInt32(b, a[0] << 24 | a[1] << 16 | a[2] << 8 | a[3]); Marshal.WriteInt32(b, 4, -1 << 32 - maska); }
                        Dodaj(w, true, 12, new Warunek { Pole = _adres, Jak = 0, V = new Wartosc { Typ = v6 ? 0x101u : 0x100u, V = (ulong)b.ToInt64() } });
                    }
                }
                Ok(FwpmTransactionCommit0(e), "FwpmTransactionCommit"); return e;
            }
            catch { if (e != IntPtr.Zero) FwpmEngineClose0(e); throw; }   // zamknięcie sesji cofa niedokończoną zmianę
            finally { foreach (var x in pam) Marshal.FreeHGlobal(x); }
        }
    }
}
