using System;
using System.Collections.Generic;
using System.Linq;
using System.Net;
using System.Net.Sockets;

namespace VelivoPrivacy
{
    // 🧱 Kill Switch: czysta logika (bez Windows) - jakie filtry WFP mają być założone. Waga: wyższa = oceniana pierwsza w jednej podwarstwie;
    // pierwszy filtr kończący (zezwól albo blokuj) wygrywa. Blokada główna ma najniższą wagę, wszystko, co przepuszczamy, jest przed nią.
    internal enum Akcja { Blokuj, Zezwol }

    internal sealed class Regula
    {
        public string Nazwa;
        public Akcja Akcja;
        public bool V6;
        public ulong Waga;
        public byte[] Adres; public int Prefiks;   // zdalny adres (4 albo 16 bajtów), null = każdy
        public ushort Port;                         // zdalny port, 0 = każdy
        public byte Protokol;                       // 6 TCP, 17 UDP, 0 = każdy
        public ulong Luid;                          // interfejs lokalny, 0 = każdy
        public string Aplikacja;                    // pełna ścieżka programu, null = każdy
    }

    internal sealed class Konfiguracja
    {
        public bool Wlaczona;
        public bool Lan;                                           // „Sieć domowa wprost” (świadoma opcja)
        public string Tunel = "velivo";
        public List<string> Endpointy = new List<string>();        // „ip:port” serwera WARP (zestawianie tunelu)
        public List<string> Iptv = new List<string>();             // adresy IPv4 serwerów dostawcy (jawna lista wyjątków)
        public List<string> Aplikacje = new List<string>();        // programy Velivo, które łączą się z dostawcą
    }

    internal static class Polityka
    {
        internal const ulong WLoop = 100, WTunel = 90, WZestaw = 80, WDns = 70, WIptv = 60, WLan = 50, WBlok = 10;
        internal static readonly ushort[] PortyDns = { 53, 853, 5353, 5355 };   // DNS, DoT, mDNS, LLMNR - poza tunelem nigdy

        static byte[] B(string ip) => IPAddress.Parse(ip).GetAddressBytes();
        static Regula R(string n, Akcja a, bool v6, ulong w) => new Regula { Nazwa = n, Akcja = a, V6 = v6, Waga = w };

        // zestaw trwały (PERSISTENT): pełna polityka
        internal static List<Regula> Zbuduj(Konfiguracja k, ulong luid)
        {
            var l = new List<Regula>();
            l.Add(new Regula { Nazwa = "pętla zwrotna v4", Akcja = Akcja.Zezwol, Waga = WLoop, Adres = B("127.0.0.0"), Prefiks = 8 });
            l.Add(new Regula { Nazwa = "pętla zwrotna v6", Akcja = Akcja.Zezwol, V6 = true, Waga = WLoop, Adres = B("::1"), Prefiks = 128 });
            if (luid != 0)
            {
                l.Add(new Regula { Nazwa = "tunel v4", Akcja = Akcja.Zezwol, Waga = WTunel, Luid = luid });
                l.Add(new Regula { Nazwa = "tunel v6", Akcja = Akcja.Zezwol, V6 = true, Waga = WTunel, Luid = luid });
            }
            foreach (var e in k.Endpointy)   // zestawienie tunelu: tylko UDP do serwera WARP (pakiety wysyła jądro - programu nie da się wskazać)
            {
                var i = e.LastIndexOf(':'); if (i <= 0 || !ushort.TryParse(e.Substring(i + 1), out var p) || !IPAddress.TryParse(e.Substring(0, i).Trim('[', ']'), out var ip)) continue;
                var a = ip.GetAddressBytes();
                l.Add(new Regula { Nazwa = "zestawienie tunelu " + e, Akcja = Akcja.Zezwol, V6 = a.Length == 16, Waga = WZestaw, Adres = a, Prefiks = a.Length * 8, Port = p, Protokol = 17 });
            }
            l.Add(new Regula { Nazwa = "DHCP v4", Akcja = Akcja.Zezwol, Waga = WZestaw, Port = 67, Protokol = 17 });          // utrzymanie łącza z routerem (nie internet)
            l.Add(new Regula { Nazwa = "DHCP v6", Akcja = Akcja.Zezwol, V6 = true, Waga = WZestaw, Port = 547, Protokol = 17 });
            foreach (var v6 in new[] { false, true })
                foreach (var p in PortyDns)
                    l.Add(new Regula { Nazwa = "DNS poza tunelem " + p + (v6 ? " v6" : " v4"), Akcja = Akcja.Blokuj, V6 = v6, Waga = WDns, Port = p });
            foreach (var ip in k.Iptv.Where(x => IPAddress.TryParse(x, out var a) && a.AddressFamily == AddressFamily.InterNetwork))
                foreach (var app in k.Aplikacje)
                    l.Add(new Regula { Nazwa = "IPTV " + ip, Akcja = Akcja.Zezwol, Waga = WIptv, Adres = B(ip), Prefiks = 32, Aplikacja = app });
            if (k.Lan)
            {
                foreach (var s in new[] { "10.0.0.0/8", "172.16.0.0/12", "192.168.0.0/16", "169.254.0.0/16", "224.0.0.0/4", "255.255.255.255/32" })
                { var p = s.Split('/'); l.Add(new Regula { Nazwa = "sieć lokalna " + s, Akcja = Akcja.Zezwol, Waga = WLan, Adres = B(p[0]), Prefiks = int.Parse(p[1]) }); }
                foreach (var s in new[] { "fe80::/10", "fc00::/7", "ff00::/8" })
                { var p = s.Split('/'); l.Add(new Regula { Nazwa = "sieć lokalna " + s, Akcja = Akcja.Zezwol, V6 = true, Waga = WLan, Adres = B(p[0]), Prefiks = int.Parse(p[1]) }); }
            }
            l.Add(new Regula { Nazwa = "blokada główna v4", Akcja = Akcja.Blokuj, Waga = WBlok });
            l.Add(new Regula { Nazwa = "blokada główna v6", Akcja = Akcja.Blokuj, V6 = true, Waga = WBlok });
            return l;
        }

        // zestaw startowy (BOOTTIME): tylko to, co potrzebne przed startem usługi - blokada, pętla zwrotna, DHCP i (opcja) sieć lokalna; bez interfejsów i programów
        internal static List<Regula> ZbudujStart(Konfiguracja k) =>
            Zbuduj(new Konfiguracja { Wlaczona = true, Lan = k.Lan }, 0).Where(r => r.Aplikacja == null && r.Luid == 0 && !r.Nazwa.StartsWith("zestawienie")).ToList();
    }
}
