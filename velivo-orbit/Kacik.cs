using System;
using System.Collections.Generic;
using System.Linq;
using System.Net;
using System.Net.NetworkInformation;
using System.Threading;
using System.Windows;
using System.Windows.Media;
using static Velivo.Jezyk;

namespace VelivoOrbit
{
    // stan komputera w Sterach: internet, bateria i programy w tle. Bateria tylko w komputerze, który ją ma
    sealed class Kacik
    {
        const string Brak = " M4,20.5 L20,3.5", Kabel = "M4,4 H20 V15.5 H16 V20 H8 V15.5 H4 Z M8.5,4 V8 M12,4 V8 M15.5,4 V8", Obrys = "M2.5,7.5 H18.5 V16.5 H2.5 Z M21.4,10.6 V13.4";
        const uint Ziel = 0xFF5FE3C0, Zol = 0xFFFFD36B, Czer = 0xFFFF6B81;

        // ---------- internet: wspólny odczyt, tylko gdy Windows zgłosi zmianę ----------
        internal enum Siec { Nieznana, Brak, WiFi, Kabel }
        internal static Siec Internet { get; private set; }
        static event Action Zmieniona; static readonly object _blokada = new object();
        static Kacik() { NetworkChange.NetworkAddressChanged += (s, e) => Sprawdz(); NetworkChange.NetworkAvailabilityChanged += (s, e) => Sprawdz(); Sprawdz(); }
        static void Sprawdz() => ThreadPool.QueueUserWorkItem(_ =>
        {
            lock (_blokada)
            {
                Siec n; try { n = Rozpoznaj(NetworkInterface.GetAllNetworkInterfaces().Where(k => k.OperationalStatus == OperationalStatus.Up && (Modem(k.NetworkInterfaceType) || k.GetIPProperties().GatewayAddresses.Any(g => !g.Address.Equals(IPAddress.Any) && !g.Address.Equals(IPAddress.IPv6Any)))).Select(k => k.NetworkInterfaceType).ToArray()); }
                catch (NetworkInformationException ex) { Dziennik.Blad(ex, "sieć"); return; }
                if (n == Internet) return; Internet = n;
            }
            Zmieniona?.Invoke();
        });
        static bool Modem(NetworkInterfaceType t) => t == NetworkInterfaceType.Ppp || t == NetworkInterfaceType.Wwanpp || t == NetworkInterfaceType.Wwanpp2;   // łączą się bez adresu bramy
        // karty, które mają wyjście na świat; kabel ma pierwszeństwo, tak jak w Windows
        internal static Siec Rozpoznaj(NetworkInterfaceType[] k)
        {
            k = k.Where(t => t != NetworkInterfaceType.Loopback && t != NetworkInterfaceType.Tunnel).ToArray(); if (k.Length == 0) return Siec.Brak;
            return k.All(t => t == NetworkInterfaceType.Wireless80211 || t == NetworkInterfaceType.Wwanpp || t == NetworkInterfaceType.Wwanpp2) ? Siec.WiFi : Siec.Kabel;
        }

        internal sealed class Stan { internal string Klucz, Nazwa, Opis, Liczba; internal ImageSource Obraz; }
        string stan = ""; readonly Action zmiana; internal readonly List<Stan> Stany = new List<Stan>();   // Stery pokazują je w kapsule „Stan”
        internal Kacik(Action narysuj) { var w = System.Windows.Threading.Dispatcher.CurrentDispatcher; zmiana = () => w.BeginInvoke(new Action(() => { Odswiez(); narysuj(); })); Zmieniona += zmiana; Odswiez(); }
        internal void Koniec() => Zmieniona -= zmiana;
        // wołane z zegara okna; rysuje tylko przy zmianie
        internal void Odswiez() { var (p, l) = Win.Prad(); Rysuj(Internet, p, l, Sluza.Stan); } internal static void Zglos() => Zmieniona?.Invoke();
        internal int Nr { get; private set; }
        internal void Rysuj(Siec s, int procent, bool prad, int odciete = 0)
        {
            if (odciete > 0) s = Siec.Brak; var n = odciete + "|" + s + "|" + procent + prad + Kolo.Jasny + Zestaw.Realne; if (n == stan) return; stan = n; Nr++; Stany.Clear();
            var fala = PanelWindows.T("Internet i sieć").Znak; var opis = Tr(odciete == 1 ? "Internet wyłączony, sieć domowa działa" : odciete == 2 ? "Internet i sieć domowa odcięte" : s == Siec.WiFi ? "Internet: Wi-Fi" : s == Siec.Kabel ? "Internet: kabel" : s == Siec.Brak ? "Nie ma internetu" : "Internet i sieć");
            void Dodaj(string znak, uint barwa, string liczba, string nazwa, string o, string temat) => Stany.Add(new Stan { Klucz = temat, Nazwa = nazwa, Opis = o, Liczba = liczba, Obraz = PanelWindows.Obraz(znak, barwa) });
            Dodaj(s == Siec.Kabel ? Kabel : s == Siec.Brak ? fala + Brak : fala, s == Siec.Brak ? Czer : Ziel, "", Tr("Internet"), opis, "Internet i sieć");
            if (procent >= 0) Dodaj(Znak(procent, prad), prad || procent > 50 ? Ziel : procent > 20 ? Zol : Czer, procent + "%", Tr("Bateria: ") + procent + "%", Tr("Bateria: ") + procent + "%" + (prad ? ", " + Tr("podłączony prąd") : ""), "Zasilanie");
            Dodaj(Okno.TloZnak, 0xFF8FB4FF, "", Tr("W tle"), Tr("Daleka galaktyka: programy, które działają schowane"), "W tle");
        }
        // pod prądem błyskawica, inaczej tyle wypełnienia, ile zostało
        static string Znak(int p, bool prad)
        {
            if (prad) return Obrys + " M11.6,9 L8.4,12.4 H12.6 L9.4,15.4"; var x = (5.2 + 10.6 * Math.Max(0, Math.Min(10, (p + 5) / 10)) / 10).ToString("0.##", System.Globalization.CultureInfo.InvariantCulture); return Obrys + " M5.2,10.9 H" + x + " M5.2,13.1 H" + x;
        }
    }
}
