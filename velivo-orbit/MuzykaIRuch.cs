using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Animation;
using static Velivo.Jezyk;

namespace VelivoOrbit
{
    // zatrzymanie muzyki i animacji osobno (właściciel 2026-12-24) i rady, gdy ruch jest dla komputera za ciężki. Błyskawicę z rzędem szybkich przycisków właściciel usunął 2026-12-29
    sealed partial class Okno
    {
        static string NazwaDzwieku(int i, string plik) => Podklad.Moj(i) ? NazwaPliku(i == Podklad.Wlasny ? plik : Podklad.Sciezka(i) ?? "") : Tr(Podklad.Nazwy[i]);

        // dwa osobne zatrzymania (właściciel 2026-12-24); wybrany dźwięk i efekty zostają zapamiętane
        void ZatrzymajMuzyke(bool stoj) { U.PodkladStoi = U.TonStoi = stoj; if (U.Podklad == Podklad.Bez) U.Podklad = Podklad.NaStart; Zapisz(); WlaczPodklad(); Rysuj(null, false); Powiedz(stoj ? Tr("Muzyka zatrzymana") : Tr("Muzyka w tle: ") + NazwaDzwieku(U.Podklad, U.PodkladPlik)); }
        // meldunki o ruchu u góry, jak przy plikach (właściciel 2026-12-27); na słabszym komputerze od razu uczciwie, że może być ciężko
        void RuchWlaczony()
        {
            if (!SystemParameters.ClientAreaAnimation) { MeldujZmiane(Meldunki.Blad, Tr("Ruch jest wyłączony w Windows"), Tr("Włączysz go w Ułatwieniach dostępu"), Tr("Otwórz"), () => Strona("easeofaccess-visualeffects")); return; }
            ThreadPool.QueueUserWorkItem(_ => { bool slaby = false; try { slaby = Komputer.Rozpoznaj().Moc == Komputer.Slaby; } catch (Exception ex) { Dziennik.Blad(ex, "komputer"); } Dispatcher.BeginInvoke(new Action(() => { if (RuchuNieMa) return; if (slaby) MeldujZmiane(Meldunki.Nowe, Tr("Ruch włączony"), Tr("Komputer może mieć z tym problem"), Tr("Wyłącz"), () => { if (!RuchuNieMa) WszystkieAnimacje(false); }); else MeldujZmiane(Meldunki.Gotowe, Tr("Ruch włączony"), Tr("Kosmos znowu żyje")); })); });
        }
        // najpierw lżejsza rada: mniej klatek filmu; dopiero gdy to nie pomoże, wyłączenie ruchu. Najwyżej dwa razy na uruchomienie i nie częściej niż co dwie minuty
        int ciezkoIle; DateTime ciezkoPo;
        void CiezkiRuch(string tytul)
        {
            if (RuchuNieMa || ciezkoIle >= 2 || DateTime.Now < ciezkoPo) return; ciezkoIle++; ciezkoPo = DateTime.Now.AddMinutes(2);
            if (naZywo.Count > 0 && U.Filmy == 0) Melduj(Meldunki.Nowe, tytul, Tr("Może pomóc mniej klatek filmu"), Tr("15 klatek"), () => { UstawFilmy(1); Melduj(Meldunki.Gotowe, Tr("Filmy w kulach: ") + Tr(JakieFilmy[1]), Tr("Zmienisz to w Ustawieniach")); });
            else Melduj(Meldunki.Nowe, tytul, Tr("Komputer może mieć z tym problem"), Tr("Wyłącz"), () => { if (!RuchuNieMa) WszystkieAnimacje(false); });
        }
    }
}
