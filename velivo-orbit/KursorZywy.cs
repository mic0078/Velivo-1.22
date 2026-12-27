using System;
using System.Collections.Generic;
using System.IO;
using System.Runtime.InteropServices;
using System.Threading;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;

namespace VelivoOrbit
{
    // ✨ kursory w spokojnym ruchu (właściciel 2026-12-24: „kursory zrób animowane… subtelne”): księżyc na pierścieniu, iskry w ogonie komety, płomień rakiety. Czubek strzałki nigdy się nie rusza.
    // Klatki składamy raz w formacie .ani i oddajemy Windows, który odtwarza je sam - Orbit nic wtedy nie liczy. Zanim będą gotowe (rysuje je osobny wątek), widać kursor nieruchomy
    static partial class KursorOrbita
    {
        internal const int Klatek = 64; const int NajwiekszyZywy = 160; static bool zywe; static int wersja; static readonly object _kl = new object();
        internal static bool Zywe { get => zywe; set { if (zywe == value) return; zywe = value; Czysc(); Podmien(); } }

        // jeden wątek na zmianę; późniejsza zmiana unieważnia wcześniejszą
        static void Ozyw()
        {
            int nr = Interlocked.Increment(ref wersja), z = zestaw, zw = wWindows, px = rozmiar, pxw = rozmiarWindows; var d = Application.Current?.Dispatcher; if (!zywe || d == null || z == 0 && zw == 0) return;
            var t = new Thread(() =>
            {
                try
                {
                    Thread.Sleep(350);
                    for (int i = 0; i < 5; i++)
                    {
                        byte[] nasze = null; if (nr != Volatile.Read(ref wersja)) return;
                        if (z > 0 && px > 0 && px <= NajwiekszyZywy) { nasze = Ani(z, i, px); int nri = i; var h = ZAni(nasze, px); if (h != IntPtr.Zero) d.BeginInvoke(new Action(() => { if (nr != wersja) { DestroyIcon(h); return; } _gotowe[nri]?.Dispose(); _gotowe[nri] = System.Windows.Interop.CursorInteropHelper.Create(new Uchwyt1(h)); System.Windows.Input.Mouse.UpdateCursor(); })); }
                        if (zw == 0 || pxw == 0 || pxw > NajwiekszyZywy) continue; var a = zw == z && pxw == px ? nasze : Ani(zw, i, pxw);
                        foreach (var (id, nasz) in _systemowe) { if (nasz != i) continue; var h = ZAni(a, pxw); if (h == IntPtr.Zero) continue; lock (_kl) if (nr != wersja || !SetSystemCursor(h, id)) DestroyIcon(h); }
                    }
                }
                catch (Exception ex) { Dziennik.Blad(ex, "kursor w ruchu"); }
                finally { if (nr == Volatile.Read(ref wersja)) Zwolnij(); Dispatcher.CurrentDispatcher.InvokeShutdown(); }
            }) { IsBackground = true, Name = "Velivo-kursory", Priority = ThreadPriority.BelowNormal }; t.SetApartmentState(ApartmentState.STA); t.Start();
        }

        // ---------- ruch ----------
        // f = chwila pętli 0…1; f = 0 to kursor nieruchomy. Zwraca przesunięcie kształtu nr n i jego krycie
        static (Matrix przed, Matrix po, double krycie) Ruch(int z, int i, int n, double f)
        {
            var przed = Matrix.Identity; var po = Matrix.Identity; double k = 1, fala = 0.5 + 0.5 * Math.Cos(2 * Math.PI * f), fala2 = 0.5 + 0.5 * Math.Cos(4 * Math.PI * f), przeciw = 1 - fala; if (f < 0) return (przed, po, k);
            void Gwiazdka(double x, double y, double w) { double s = 0.74 + 0.26 * w; po.ScaleAt(s, s, x, y); k = 0.7 + 0.3 * w; }
            if (i == Pisze) { if (n == 1) k = 0.66 + 0.34 * fala; return (przed, po, k); }
            if (i == Przesuwa) { int s = n - (z == 2 ? 1 : 2); if (s >= 0) { double o = 2.6 * (1 - fala2); po.Translate(s == 1 ? -o : s == 3 ? o : 0, s == 0 ? o : s == 2 ? -o : 0); } return (przed, po, k); }
            if (z == 1) { if (i == Klik && n == 1) Gwiazdka(46, 14, fala); else if (i == Klik && n == 2) Gwiazdka(56, 30, przeciw); else if (i == Czeka && n == 4) Gwiazdka(48, 12, fala2); }
            else if (z == 2) { if (i == Czeka) { if (n > 0) po.RotateAt(360 * f, 30, 30); } else if (n == 0) k = 0.72 + 0.28 * fala; else if (n == 1) k = 0.6 + 0.4 * przeciw; else if (n == 4) Gwiazdka(46, 12, fala); }
            else
            {
                if (n == (i == Czeka ? 4 : 0) || n == (i == Czeka ? 5 : 1)) { double s = 0.82 + 0.18 * (0.5 + 0.35 * Math.Cos(6 * Math.PI * f) + 0.15 * Math.Cos(10 * Math.PI * f)); przed.ScaleAt(1, s, 0, 40); }
                if (i == Czeka) { if (n > 3) po.RotateAt(360 * f, 30, 30); } else if (n == 6) Gwiazdka(48, 12, fala);
            }
            return (przed, po, k);
        }
        // to, czego nie ma na nieruchomym rysunku: księżyc krążący po pierścieniu (za planetą i przed nią) i iskry w ogonie komety. „przed” = przed kształtem nr n
        static void Dodatki(DrawingContext c, int z, int i, int n, double f)
        {
            if (f < 0) return;
            if (z == 1 && (i == Zwykly || i == Czeka))
            {
                bool maly = i == Zwykly; double a = 2 * Math.PI * f, x = (maly ? 14 : 25) * Math.Cos(a), y = (maly ? 5 : 8) * Math.Sin(a), g = -25 * Math.PI / 180; bool zTylu = y < 0; if (n != (maly ? zTylu ? 3 : 5 : zTylu ? 2 : 4)) return;
                var p = new Point((maly ? 45 : 30) + x * Math.Cos(g) - y * Math.Sin(g), (maly ? 47 : 30) + x * Math.Sin(g) + y * Math.Cos(g)); c.DrawEllipse(Jeden("#fff6d8"), new Pen(Jeden("#14122b"), 1.2), p, maly ? 2.6 : 3.6, maly ? 2.6 : 3.6);
            }
            else if (z == 2 && n == 2 && (i == Zwykly || i == Klik)) for (int s = 0; s < 3; s++) { double u = (f + s / 3.0) % 1, x = 27 + 27 * u, bok = (s - 1) * 4.5 * (0.6 + u); c.PushOpacity(Math.Sin(Math.PI * u)); c.DrawEllipse(Jeden("#fff6d8"), null, new Point(x + bok * 0.7, x - bok * 0.7), 1.9 - 0.9 * u, 1.9 - 0.9 * u); c.Pop(); }
        }

        // ---------- plik .ani w pamięci ----------
        internal static byte[] Ani(int z, int i, int px)
        {
            int punkt = Punkt(z, i, px), co = px > 80 ? 2 : 1, ile = Klatek / co, tempo = (i == Czeka ? 2 : 4) * co;   // 1/60 s na klatkę: czekanie obiega w 2 s, reszta w nieco ponad 4 s. Duży kursor (gęsty ekran) ma co drugą klatkę, żeby nie zajmował pamięci Windows
            var ramki = new List<byte[]>(); for (int k = 0; k < ile; k++) { ramki.Add(Cur(Obraz(z, i, px, k / (double)ile), punkt)); Dispatcher.CurrentDispatcher.Invoke(() => { }, DispatcherPriority.Background); }   // rysowanie zakłada w tym wątku ukryte okno; tu odpowiada ono Windows, inaczej start innych programów czekałby na koniec rysowania
            var m = new MemoryStream(); var w = new BinaryWriter(m); void Z(string s) { foreach (var x in s) w.Write((byte)x); }
            int lista = 4; foreach (var r in ramki) lista += 8 + r.Length; Z("RIFF"); w.Write(4 + 8 + 36 + 8 + lista); Z("ACON"); Z("anih"); w.Write(36); foreach (var v in new[] { 36, ile, ile, 0, 0, 0, 0, tempo, 1 }) w.Write(v);
            Z("LIST"); w.Write(lista); Z("fram"); foreach (var r in ramki) { Z("icon"); w.Write(r.Length); w.Write(r); } w.Flush(); return m.ToArray();
        }
        // jedna klatka jako .cur: 32 bity z przezroczystością, wiersze od dołu, potem maska
        static byte[] Cur(BitmapSource s, int punkt)
        {
            int n = s.PixelWidth, wm = (n + 31) / 32 * 4; var p = new byte[n * n * 4]; s.CopyPixels(p, n * 4, 0); var m = new MemoryStream(); var w = new BinaryWriter(m); int dl = 40 + p.Length + wm * n;
            w.Write((short)0); w.Write((short)2); w.Write((short)1); w.Write((byte)(n > 255 ? 0 : n)); w.Write((byte)(n > 255 ? 0 : n)); w.Write((short)0); w.Write((short)punkt); w.Write((short)punkt); w.Write(dl); w.Write(22);
            w.Write(40); w.Write(n); w.Write(2 * n); w.Write((short)1); w.Write((short)32); for (int i = 0; i < 6; i++) w.Write(0); for (int y = n - 1; y >= 0; y--) w.Write(p, y * n * 4, n * 4); w.Write(new byte[wm * n]); w.Flush(); return m.ToArray();
        }
        [DllImport("user32.dll", SetLastError = true)] static extern IntPtr CreateIconFromResourceEx(byte[] b, int ile, bool ikona, int wersja, int w, int h, uint co);
        // Windows nie przyjął = zostaje kursor nieruchomy
        static IntPtr ZAni(byte[] a, int px) { var h = CreateIconFromResourceEx(a, a.Length, false, 0x30000, px, px, 0); if (h == IntPtr.Zero) Dziennik.Blad(new ExternalException("ani " + Marshal.GetLastWin32Error()), "kursor w ruchu"); return h; }
    }
}
