using System;
using System.Collections.Generic;
using System.Linq;
using System.Net;
using System.Net.NetworkInformation;
using System.Threading;
using System.Windows;
using System.Windows.Controls;
using static Velivo.Jezyk;

namespace VelivoOrbit
{
    // stałe kółka w rogu: programy w tle, internet i bateria. Bateria tylko w komputerze, który ją ma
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

        readonly double d; readonly Action<string> otworz; string stan = ""; readonly Action zmiana; internal readonly List<(string klucz, Kolo k)> Kola = new List<(string, Kolo)>();   // Stery układają je same, każde osobno
        internal Kacik(double d, Action<string> otworz, Action narysuj)
        {
            this.d = d; this.otworz = otworz; var w = System.Windows.Threading.Dispatcher.CurrentDispatcher; zmiana = () => w.BeginInvoke(new Action(() => { Odswiez(); narysuj(); })); Zmieniona += zmiana; Odswiez();
        }
        internal void Koniec() => Zmieniona -= zmiana;
        // wołane z zegara okna; rysuje tylko przy zmianie
        internal void Odswiez() { var (p, l) = Win.Prad(); Rysuj(Internet, p, l, Sluza.Stan); } internal static void Zglos() => Zmieniona?.Invoke();
        internal int Nr { get; private set; }
        internal void Rysuj(Siec s, int procent, bool prad, int odciete = 0)
        {
            if (odciete > 0) s = Siec.Brak; var n = odciete + "|" + s + "|" + procent + prad + Kolo.Jasny + Zestaw.Realne; if (n == stan) return; stan = n; Nr++; Kola.Clear();
            Dodaj(Okno.TloZnak, 0xFF8FB4FF, "", Tr("Daleka galaktyka: programy, które działają schowane"), "W tle"); var fala = PanelWindows.T("Internet i sieć").Znak; var opis = Tr(odciete == 1 ? "Internet wyłączony, sieć domowa działa" : odciete == 2 ? "Internet i sieć domowa odcięte" : s == Siec.WiFi ? "Internet: Wi-Fi" : s == Siec.Kabel ? "Internet: kabel" : s == Siec.Brak ? "Nie ma internetu" : "Internet i sieć");
            Dodaj(s == Siec.Kabel ? Kabel : s == Siec.Brak ? fala + Brak : fala, s == Siec.Brak ? Czer : Ziel, "", opis, "Internet i sieć");
            if (procent >= 0) Dodaj(Znak(procent, prad), prad || procent > 50 ? Ziel : procent > 20 ? Zol : Czer, procent.ToString(), Tr("Bateria: ") + procent + "%" + (prad ? ", " + Tr("podłączony prąd") : ""), "Zasilanie");
        }
        // pod prądem błyskawica, inaczej tyle wypełnienia, ile zostało
        static string Znak(int p, bool prad)
        {
            if (prad) return Obrys + " M11.6,9 L8.4,12.4 H12.6 L9.4,15.4"; var x = (5.2 + 10.6 * Math.Max(0, Math.Min(10, (p + 5) / 10)) / 10).ToString("0.##", System.Globalization.CultureInfo.InvariantCulture); return Obrys + " M5.2,10.9 H" + x + " M5.2,13.1 H" + x;
        }
        internal Kolo Siec1 => Kola.FirstOrDefault(x => x.klucz == "Internet i sieć").k;
        void Dodaj(string znak, uint barwa, string liczba, string opis, string temat)
        {
            var k = new Kolo(d, Kolo.TloProgram, Kolo.Linia) { Margin = new Thickness(4, 0, 4, 0), VerticalAlignment = VerticalAlignment.Center, ToolTip = Listwa.Dymek(opis) }; var i = PanelWindows.Obraz(znak, barwa);
            if (liczba == "") k.Sama(i, opis, d * 0.52); else { var s = new StackPanel(); s.Children.Add(new Image { Source = i, Width = d * 0.46, Height = d * 0.38, Stretch = System.Windows.Media.Stretch.UniformToFill }); s.Children.Add(Kolo.T(liczba, d * 0.27)); k.Content = s; System.Windows.Automation.AutomationProperties.SetName(k, opis); }
            k.Click += (q, e) => otworz(temat); Kola.Add((temat, k));
        }
    }
}
