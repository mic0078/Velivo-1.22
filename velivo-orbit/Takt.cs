using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows.Media;
using System.Windows.Threading;

namespace VelivoOrbit
{
    // 🎞 równy rytm ruchu (właściciel 2026-12-25: „animacje teraz tną strasznie, takie zacinanie nie może być”). Zwykły zegar okna budzi się co 15,6 ms, a ekran odświeża co 16,7 - klatki wypadały raz po jednym, raz po trzech odświeżeniach i ruch szarpał.
    // Tu klatka przypada zawsze co tyle samo odświeżeń ekranu (co drugie albo co trzecie), a wszystko, co się rusza - Kosmos, kokpit, lampki, napisy - trafia w to samo odświeżenie, więc ekran rysuje się raz. Rzadkie takty (od 100 ms) idą zwykłym zegarem i nie budzą niczego po drodze
    sealed class Takt
    {
        static readonly List<Takt> czynne = new List<Takt>(); static TimeSpan byla; static double odswiezanie = 1000 / 60.0; static long nr; static bool slucha;
        readonly DispatcherTimer wolny = new DispatcherTimer(DispatcherPriority.Render); readonly Action krok; double co;
        internal Takt(double co, Action a) { krok = Dziennik.Pewnie(a) is EventHandler e ? () => e(null, null) : a; this.co = co; wolny.Tick += (s, z) => krok(); }
        internal bool IsEnabled { get; private set; }
        internal double Co { get => co; set { if (co == value) return; co = value; if (IsEnabled) Uloz(); } }
        internal void Start() { if (IsEnabled) return; IsEnabled = true; Uloz(); }
        internal void Stop() { if (!IsEnabled) return; IsEnabled = false; Uloz(); }
        void Uloz()
        {
            bool szybki = IsEnabled && co < 100; if (!szybki) czynne.Remove(this); else if (!czynne.Contains(this)) czynne.Add(this); if (IsEnabled && !szybki) { wolny.Interval = TimeSpan.FromMilliseconds(co); wolny.Start(); } else wolny.Stop();
            if (slucha == czynne.Count > 0) return; slucha = !slucha; if (slucha) { byla = TimeSpan.Zero; CompositionTarget.Rendering += Odswiezenie; } else CompositionTarget.Rendering -= Odswiezenie;
        }
        // co ile odświeżeń wypada klatka: przy 60 Hz i 33 ms co drugie, przy 144 Hz co piąte
        internal static int CoIle(double co, double odsw) => Math.Max(1, (int)Math.Round(co / odsw));
        static void Odswiezenie(object s, EventArgs e)
        {
            var t = ((RenderingEventArgs)e).RenderingTime; if (t == byla) return; double d = (t - byla).TotalMilliseconds; if (byla != TimeSpan.Zero && d > 3 && d < 40) odswiezanie += (d - odswiezanie) * 0.05; byla = t; nr++;
            foreach (var x in czynne.ToArray()) if (nr % CoIle(x.co, odswiezanie) == 0 && x.IsEnabled) x.krok();
        }
    }
}
