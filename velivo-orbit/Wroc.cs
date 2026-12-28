using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.InteropServices;
using System.Threading;
using System.Windows;
using System.Windows.Input;
using System.Windows.Media;
using static Velivo.Jezyk;

namespace VelivoOrbit
{
    // ↩ „Wróć” i „Dalej” (właściciel 2026-12-27: „nie można się w prosty sposób cofnąć do okna poprzedniego”): jedna droga dla programów i miejsc Orbita, krok po kroku, jak w przeglądarce stron.
    // Sam Kosmos krokiem nie jest - ma swój przycisk, a droga program - Kosmos - program ma prowadzić prosto do poprzedniego okna
    sealed partial class Okno
    {
        sealed class Krok { internal IntPtr H; internal string Prog = ""; internal Widok W; internal Widok[] Droga; internal string Klucz; }
        const int KrokowNaj = 40; readonly List<Krok> kroki = new List<Krok>(); int krok = -1, cofamDo; string cofamKlucz;   // krok = ostatni, na którym byliśmy; cofamKlucz - w drodze do niego, inne okna po drodze się nie liczą
        static string KluczKroku(Widok v) => v.T == Typ.Srodek || v.T == Typ.Dodaj || v.T == Typ.Reka || v.T == Typ.Problem || v.Wybor != null || v.Kazdy || v.Lit != null ? null : v.T + ":" + v.Id + "|" + v.Sciezka;
        Krok TerazKrok()
        {
            var b = przestrzen?.Biezacy ?? IntPtr.Zero; if (b != IntPtr.Zero) return new Krok { H = b, Prog = Win.Program(b), Klucz = "h:" + b }; if (!WidacKosmos) return null; var k = KluczKroku(w); return k == null ? null : new Krok { W = w, Droga = droga.Reverse().ToArray(), Klucz = k };
        }
        // wołane po każdej zmianie programu i widoku
        void ZanotujKrok()
        {
            if (rysujeDrugi) return; var t = TerazKrok(); if (cofamKlucz != null) { if (t?.Klucz != cofamKlucz && unchecked(Environment.TickCount - cofamDo) < 0) return; bool doszlo = t?.Klucz == cofamKlucz; cofamKlucz = null; if (doszlo) { OdswiezKroki(); return; } }
            if (t != null && (krok < 0 || kroki[krok].Klucz != t.Klucz)) { kroki.RemoveRange(krok + 1, kroki.Count - krok - 1); kroki.Add(t); if (kroki.Count > KrokowNaj) kroki.RemoveAt(0); krok = kroki.Count - 1; } else if (t?.W != null) { kroki[krok].W = t.W; kroki[krok].Droga = t.Droga; } OdswiezKroki();
        }
        void OdswiezKroki() { dolny?.Kroki(); listwa?.Kroki(); StrzalkiWidoku(); }
        bool Jest(Krok k) { if (k.H != IntPtr.Zero) return Win.Istnieje(k.H) && Win.Program(k.H) == k.Prog; if (k.W.T == Typ.Biblioteka) return Biblioteki.Znajdz(k.W.Id) != null; if (k.W.T != Typ.Miejsce) return true; var m = k.W.Id; return m == "programy" || U.Kregi(Wszystko).Contains(m) || U.KolejKolek.Contains(m) || U.Ukryte.Contains(m); }
        // -1 = nie ma dokąd; zamknięte programy i usunięte miejsca przeskakujemy, tak samo sąsiednie kroki do tego, co już widać
        int NrKroku(int o)
        {
            var t = TerazKrok(); int i = krok; if (o < 0 && t == null && i >= 0) i++; for (i += o; i >= 0 && i < kroki.Count; i += o) if (kroki[i].Klucz != t?.Klucz && Jest(kroki[i])) return i; return -1;
        }
        internal void Kroczek(int o)
        {
            int i = NrKroku(o); if (i < 0) { Powiedz(Tr(o < 0 ? "Nie ma dokąd wrócić" : "Dalej nic już nie ma")); return; } var k = kroki[i]; krok = i; cofamKlucz = k.Klucz; cofamDo = unchecked(Environment.TickCount + 2500);
            if (k.H != IntPtr.Zero)
            {
                // Windows czasem nie odda okna za pierwszym razem - jedno ponowienie, gdy nie wyszło ani razu
                IdzDo(k.H); ZanotujKrok(); int nr = krok; var z = new System.Windows.Threading.DispatcherTimer { Interval = TimeSpan.FromMilliseconds(900) }; z.Tick += Dziennik.Pewnie(() => { z.Stop(); if (krok == nr && kroki.Count > nr && kroki[nr] == k && cofamKlucz == k.Klucz && TerazKrok() == null && Jest(k) && !Win.Zwiniete(k.H)) { cofamDo = unchecked(Environment.TickCount + 1500); Win.Pokaz(k.H); przestrzen?.Pokaz(k.H); } }); z.Start(); return;
            } if (!WidacKosmos) DoKregow(); ZamknijNakladke(); szukaj.Text = ""; Dzwiek.Graj("powrot"); droga.Clear(); w = new Widok();
            if (k.W.T == Typ.Kosz) OtworzKosz(null); else if (k.W.T == Typ.WTle) ProgramyWTle(); else if (k.W.T == Typ.Zarzadca) OtworzZarzadce(); else { foreach (var v in k.Droga) droga.Push(v); w = k.W; if (w.T == Typ.Folder && w.Sciezka != null) CzytajFolder(w); Rysuj(null, true); } ZanotujKrok();
        }
        // te same słowa przy strzałkach w Sterach i w oprawie programu
        internal string OpisKroku(int o) { var c = CelKroku(o); return c == null ? Tr(o < 0 ? "Nie ma dokąd wrócić" : "Dalej nic już nie ma") : Tr(o < 0 ? "Wróć do: " : "Dalej do: ") + c.Value.nazwa; }
        // nazwa i ikona tego, dokąd prowadzi przycisk; null = nie ma dokąd
        internal (string nazwa, ImageSource ikona)? CelKroku(int o)
        {
            int i = NrKroku(o); if (i < 0) return null; var k = kroki[i]; if (k.H != IntPtr.Zero) return (Win.Tytul(k.H), IkonaProgramu(k.Prog, z => OdswiezKroki())); return NazwaWidoku(k.W);
        }
        (string nazwa, ImageSource ikona) NazwaWidoku(Widok v)
        {
            var r = v.T == Typ.Miejsce ? RysunekDla(v.Id) : v.T == Typ.Folder ? (v.Sciezka ?? "").Length <= 3 ? "dyski" : "folder:" + U.Foldery + ":" + WygladFolderow.Rodzaj(v.Tytul, null) : v.T == Typ.Zarzadca ? "zarzadca" : v.T == Typ.Kosz ? RysunekKosza : v.T == Typ.WTle ? "o-wiecej" : v.T == Typ.Otwarte ? "u-okna" : v.T == Typ.Biblioteki || v.T == Typ.Biblioteka ? "ksiazki" : v.T == Typ.Ogladane ? "u-ostatnio" : v.T == Typ.Reka ? "joystick" : v.T == Typ.Dodaj ? "o-dodaj" : "u-panel";
            return (v.T == Typ.Zarzadca ? Tr("Zarządca plików") : v.T == Typ.Kosz ? Tr("Kosz") : v.T == Typ.WTle ? Tr("Daleka galaktyka") : v.Tytul == "" ? Tr("Ustawienia") : v.Tytul, Kolo.Rysunek(r == "" ? "o-planeta" : r));
        }

        // ---------- boczne przyciski myszy ----------
        // w przeglądarkach i Eksploratorze należą do nich (cofają stronę albo folder); w grze nasłuchu nie ma wcale
        static readonly HashSet<string> _samiCofaja = new HashSet<string>(StringComparer.OrdinalIgnoreCase) { "chrome.exe", "msedge.exe", "firefox.exe", "opera.exe", "brave.exe", "vivaldi.exe", "iexplore.exe", "explorer.exe" };
        internal static bool SamCofa(string prog) { var n = System.IO.Path.GetFileName(prog); return _samiCofaja.Contains(n) || n.IndexOf("przegladarka", StringComparison.OrdinalIgnoreCase) >= 0 || n.IndexOf("browser", StringComparison.OrdinalIgnoreCase) >= 0; }
        void SluchajMyszy() { var b = przestrzen?.Biezacy ?? IntPtr.Zero; BoczneMyszy.Ustaw(b != IntPtr.Zero && !przestrzen.FilmNaCalymEkranie && !SamCofa(Win.Program(b)) ? o => Dispatcher.BeginInvoke(new Action(() => Kroczek(o))) : (Action<int>)null); }
        internal void Boczny(MouseButtonEventArgs e) { if (e.ChangedButton != MouseButton.XButton1 && e.ChangedButton != MouseButton.XButton2) return; e.Handled = true; Kroczek(e.ChangedButton == MouseButton.XButton1 ? -1 : 1); }
    }

    // nasłuch myszy nad cudzym programem: własny wątek, tylko gdy program jest na wierzchu i sam nie używa bocznych przycisków. Ruch i zwykłe kliknięcia przechodzą od razu, bez żadnej pracy
    static class BoczneMyszy
    {
        delegate IntPtr Hak(int kod, IntPtr w, IntPtr l);
        [DllImport("user32.dll", SetLastError = true)] static extern IntPtr SetWindowsHookEx(int rodzaj, Hak f, IntPtr mod, uint watek);
        [DllImport("user32.dll")] static extern bool UnhookWindowsHookEx(IntPtr h);
        [DllImport("user32.dll")] static extern IntPtr CallNextHookEx(IntPtr h, int kod, IntPtr w, IntPtr l);
        [DllImport("user32.dll")] static extern int GetMessage(out Wiadomosc m, IntPtr h, uint od, uint do_);
        [DllImport("user32.dll")] static extern bool PostThreadMessage(uint watek, uint m, IntPtr w, IntPtr l);
        [DllImport("kernel32.dll")] static extern uint GetCurrentThreadId();
        [DllImport("kernel32.dll", CharSet = CharSet.Unicode)] static extern IntPtr GetModuleHandle(string n);
        [StructLayout(LayoutKind.Sequential)] struct Wiadomosc { internal IntPtr H; internal uint M; internal IntPtr W, L; internal uint Czas; internal int X, Y; }

        internal static volatile int Klikniete; static volatile Action<int> naKrok; static uint watek; static readonly Hak hak = Mysz; internal static bool Slucha => watek != 0;
        // null = przestań słuchać
        internal static void Ustaw(Action<int> f)
        {
            naKrok = f; if (f == null) { if (watek != 0) { PostThreadMessage(watek, 0x12, IntPtr.Zero, IntPtr.Zero); watek = 0; } return; } if (watek != 0) return;
            var gotowy = new ManualResetEventSlim(); uint id = 0; new Thread(() =>
            {
                id = GetCurrentThreadId(); var h = SetWindowsHookEx(14, hak, GetModuleHandle(null), 0); if (h == IntPtr.Zero) Dziennik.Blad(new System.ComponentModel.Win32Exception(Marshal.GetLastWin32Error()), "boczne przyciski myszy"); PostThreadMessage(id, 0, IntPtr.Zero, IntPtr.Zero); gotowy.Set();
                while (GetMessage(out _, IntPtr.Zero, 0, 0) > 0) { } if (h != IntPtr.Zero) UnhookWindowsHookEx(h);
            }) { IsBackground = true, Name = "Velivo-mysz", Priority = ThreadPriority.Highest }.Start(); gotowy.Wait(1000); watek = id;
        }
        static IntPtr Mysz(int kod, IntPtr w, IntPtr l)
        {
            if (kod >= 0) { int m = w.ToInt32(); if (m == 0x202) Klikniete = Environment.TickCount; if (m == 0x20B || m == 0x20C) { var f = naKrok; if (f != null) { if (m == 0x20B) f(Marshal.ReadInt32(l, 8) >> 16 == 1 ? -1 : 1); return (IntPtr)1; } } }   // 0x20B, 0x20C - boczny wciśnięty i puszczony
            return CallNextHookEx(IntPtr.Zero, kod, w, l);
        }
    }
}
