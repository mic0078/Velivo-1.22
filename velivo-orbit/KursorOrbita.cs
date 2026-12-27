using System;
using System.Runtime.InteropServices;
using System.Threading;
using System.Windows;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using Microsoft.Win32;
using Microsoft.Win32.SafeHandles;

namespace VelivoOrbit
{
    // 🖱️ własne kursory Orbita (właściciel 2026-12-23): 1-3 rysunkowe, dalej z modeli 3D (KursorRealny.cs). Nad oknami Orbita zawsze, a w całym Windows na życzenie (2026-12-24): tylko na czas działania Orbita i bez zapisu w ustawieniach Windows.
    // Jedno miejsce: okna i przyciski ustawiają zwykłe Cursors.*, a tu są podmieniane na rysunek z wybranego zestawu
    static partial class KursorOrbita
    {
        internal static readonly string[] Nazwy = { "Jak w Windows", "Strzałka z planetą", "Kometa", "Rakieta", "Myśliwiec", "Grot z meteorytu", "Lodowa kometa", "Prom kosmiczny", "Sonda", "Rękawica astronauty" };
        internal const int Zwykly = 0, Klik = 1, Czeka = 2, Przesuwa = 3, Pisze = 4;
        static int zestaw; static bool czeka, przesuwa; static readonly Cursor[] _gotowe = new Cursor[5]; static int rozmiar;

        internal static void Wlacz(int z) { zestaw = z; Czysc(); }

        // ---------- w całym Windows ----------
        static int wWindows, rozmiarWindows; internal static void WlaczWWindows(int z) { wWindows = z; if (z > 0) Podmien(); else Przywroc(); }
        internal static string Znacznik = System.IO.Path.Combine(Dziennik.Folder, "kursor-podmieniony");   // po awarii następny start albo odinstalowanie oddaje kursor Windows
        static readonly (uint id, int nasz)[] _systemowe = { (32512, Zwykly), (32649, Klik), (32513, Pisze), (32646, Przesuwa), (32514, Czeka), (32650, Czeka) };
        [DllImport("user32.dll", SetLastError = true)] static extern bool SetSystemCursor(IntPtr h, uint id);
        [DllImport("user32.dll", SetLastError = true)] static extern bool SystemParametersInfo(uint co, uint a, IntPtr b, uint zapis);
        internal static void Podmien()
        {
            if (wWindows == 0) return;
            try
            {
                System.IO.Directory.CreateDirectory(Dziennik.Folder); System.IO.File.WriteAllText(Znacznik, ""); int px = rozmiarWindows = Rozmiar(new DrawingVisual()); Interlocked.Increment(ref wersja);
                foreach (var (id, nasz) in _systemowe) { var h = Surowy(Obraz(wWindows, nasz, px), Punkt(wWindows, nasz, px)); if (!SetSystemCursor(h, id)) { DestroyIcon(h); throw new ExternalException("kursor w Windows " + Marshal.GetLastWin32Error()); } }   // Windows przejmuje uchwyt
                Ozyw();
            }
            catch (Exception ex) when (ex is ExternalException || ex is OutOfMemoryException || ex is InvalidOperationException || ex is System.IO.IOException || ex is UnauthorizedAccessException) { Dziennik.Blad(ex, "kursor w Windows"); Przywroc(); }
        }
        // Windows wczytuje od nowa kursory wybrane przez użytkownika
        internal static void Przywroc()
        {
            if (!System.IO.File.Exists(Znacznik)) return; lock (_kl) { wersja++; if (!SystemParametersInfo(0x57, 0, IntPtr.Zero, 0)) Dziennik.Blad(new ExternalException("SPI_SETCURSORS " + Marshal.GetLastWin32Error()), "kursor w Windows"); }
            try { System.IO.File.Delete(Znacznik); } catch (Exception ex) when (ex is System.IO.IOException || ex is UnauthorizedAccessException) { Dziennik.Blad(ex, "kursor w Windows"); }
        }
        internal static void Podepnij() => EventManager.RegisterClassHandler(typeof(Window), Mouse.QueryCursorEvent, new QueryCursorEventHandler(Pytanie), true);
        internal static void Przesuwaj(bool tak) { if (przesuwa == tak) return; przesuwa = tak; Mouse.UpdateCursor(); }
        internal static void Czekaj(bool tak) { if (czeka == tak) return; czeka = tak; Mouse.UpdateCursor(); }
        static void Czysc() { for (int i = 0; i < _gotowe.Length; i++) { _gotowe[i]?.Dispose(); _gotowe[i] = null; } Mouse.UpdateCursor(); Ozyw(); }

        static void Pytanie(object o, QueryCursorEventArgs e)
        {
            if (zestaw == 0) return; var c = e.Cursor; int i = przesuwa ? Przesuwa : c == Cursors.Hand ? Klik : c == Cursors.IBeam ? Pisze : c == Cursors.Wait || c == Cursors.AppStarting ? Czeka : c == Cursors.SizeAll ? Przesuwa : c == null || c == Cursors.Arrow ? czeka ? Czeka : Zwykly : -1;
            if (i < 0) return; var k = Daj(i, (Visual)o); if (k == null) return; e.Cursor = k; e.Handled = true;
        }
        static Cursor Daj(int i, Visual okno)
        {
            int px = Rozmiar(okno); if (px != rozmiar) { rozmiar = px; for (int j = 0; j < _gotowe.Length; j++) { _gotowe[j]?.Dispose(); _gotowe[j] = null; } Ozyw(); } if (_gotowe[i] != null) return _gotowe[i];
            try { return _gotowe[i] = System.Windows.Interop.CursorInteropHelper.Create(new Uchwyt1(Surowy(Obraz(zestaw, i, px), Punkt(zestaw, i, px)))); }
            catch (Exception ex) when (ex is ExternalException || ex is OutOfMemoryException || ex is InvalidOperationException) { Dziennik.Blad(ex, "kursor"); zestaw = 0; return null; }
        }
        // czubek strzałki albo środek rysunku
        static int Punkt(int z, int i, int px) => (int)((i == Zwykly || i == Klik ? z > Rysunkowe ? _czubek[z - Rysunkowe - 1] : z == 1 ? 4 : 3.2 : 30) * px / 60);
        // tyle, ile użytkownik wybrał w Windows (ułatwienia dostępu), odrobinę więcej na gwiazdkę i planetę, razy wielkość z Ustawień: mały, średni, duży (właściciel 2026-12-27)
        internal static int Wielkosc = 1; internal static void UstawWielkosc(int w) { if (Wielkosc == w) return; Wielkosc = w; Czysc(); Podmien(); }
        static int Rozmiar(Visual okno)
        {
            int b = 32; using (var k = Registry.CurrentUser.OpenSubKey(@"Control Panel\Cursors")) if (k?.GetValue("CursorBaseSize") is int x) b = Math.Max(32, Math.Min(256, x)); return (int)Math.Round(Math.Min(256, b * new[] { 0.75, 1, 1.5 }[Wielkosc]) * 1.2 * VisualTreeHelper.GetDpi(okno).DpiScaleX);
        }
        // do Ustawień; 0 = zwykła biała strzałka
        internal static ImageSource Ikona(int z) { if (z > Rysunkowe) return Plik(z - Rysunkowe + "m.png"); var o = Obraz(z, Zwykly, 192); o.Freeze(); return o; }
        internal static BitmapSource Obraz(int zestaw, int i, int px, double f = -1)
        {
            if (zestaw > Rysunkowe) return Obraz3D(zestaw - Rysunkowe, i, px, f); var g = new DrawingVisual(); using (var c = g.RenderOpen())
            {
                c.PushTransform(new ScaleTransform(px / 60.0, px / 60.0));
                var lk = zestaw == 0 ? _windows : _dane[zestaw - 1][i]; if (f >= 0 && zestaw == 3 && i == Czeka) c.PushTransform(new ScaleTransform(0.86, 0.86, 30, 30));   // rakieta okrąża planetę i cała mieści się w polu
                for (int n = 0; n <= lk.Length; n++) { Dodatki(c, zestaw, i, n, f); if (n == lk.Length) break; var w = lk[n]; var (przed, po, krycie) = Ruch(zestaw, i, n, f); var p = w.Split('|'); var k = Geometry.Parse(p[4]).Clone(); k.Transform = new MatrixTransform(przed * (p[3] == "" ? Matrix.Identity : Matrix.Parse(p[3])) * po); c.PushOpacity(krycie); c.DrawGeometry(Farba(p[0]), p[1] == "" ? null : new Pen(Farba(p[1]), double.Parse(p[2], System.Globalization.CultureInfo.InvariantCulture)) { StartLineCap = PenLineCap.Round, EndLineCap = PenLineCap.Round, LineJoin = PenLineJoin.Round }, k); c.Pop(); }
            }
            var r = new RenderTargetBitmap(px, px, 96, 96, PixelFormats.Pbgra32); r.Render(g); return new FormatConvertedBitmap(r, PixelFormats.Bgra32, null, 0);
        }
        // „l:” przejście kolorów po skosie, „r:” kula
        static Brush Farba(string s)
        {
            if (s == "") return null; if (s[1] != ':') return Jeden(s); var k = s.Substring(2).Split(','); Color a = ((SolidColorBrush)Jeden(k[0])).Color, b = ((SolidColorBrush)Jeden(k[1])).Color;
            return s[0] == 'l' ? (Brush)new LinearGradientBrush(a, b, new Point(0, 0), new Point(1, 1)) : new RadialGradientBrush(a, b) { GradientOrigin = new Point(0.35, 0.3), Center = new Point(0.35, 0.3), RadiusX = 0.8, RadiusY = 0.8 };
        }
        static Brush Jeden(string s) => (Brush)new BrushConverter().ConvertFromInvariantString(s);

        static IntPtr Surowy(BitmapSource s, int punkt)
        {
            int n = s.PixelWidth; var p = new byte[n * n * 4]; s.CopyPixels(p, n * 4, 0);
            var bi = new BITMAPINFO { biSize = 40, biWidth = n, biHeight = -n, biPlanes = 1, biBitCount = 32 }; IntPtr kolor = CreateDIBSection(IntPtr.Zero, ref bi, 0, out var bity, IntPtr.Zero, 0), maska = CreateBitmap(n, n, 1, 1, new byte[(n + 15) / 16 * 2 * n]);
            try
            {
                if (kolor == IntPtr.Zero || maska == IntPtr.Zero) throw new ExternalException("bitmapa kursora"); Marshal.Copy(p, 0, bity, p.Length);
                var ii = new ICONINFO { fIcon = false, xHotspot = punkt, yHotspot = punkt, hbmMask = maska, hbmColor = kolor }; var h = CreateIconIndirect(ref ii); if (h == IntPtr.Zero) throw new ExternalException("kursor"); return h;
            }
            finally { if (kolor != IntPtr.Zero) DeleteObject(kolor); if (maska != IntPtr.Zero) DeleteObject(maska); }
        }
        sealed class Uchwyt1 : SafeHandleZeroOrMinusOneIsInvalid { internal Uchwyt1(IntPtr h) : base(true) => SetHandle(h); protected override bool ReleaseHandle() => DestroyIcon(handle); }

        [StructLayout(LayoutKind.Sequential)] struct ICONINFO { internal bool fIcon; internal int xHotspot, yHotspot; internal IntPtr hbmMask, hbmColor; }
        [StructLayout(LayoutKind.Sequential)] struct BITMAPINFO { internal int biSize, biWidth, biHeight; internal short biPlanes, biBitCount; internal int biCompression, biSizeImage, biXPelsPerMeter, biYPelsPerMeter, biClrUsed, biClrImportant, kolory; }
        [DllImport("user32.dll", SetLastError = true)] static extern IntPtr CreateIconIndirect(ref ICONINFO i);
        [DllImport("user32.dll")] static extern bool DestroyIcon(IntPtr h);
        [DllImport("gdi32.dll")] static extern IntPtr CreateDIBSection(IntPtr dc, ref BITMAPINFO b, int u, out IntPtr bity, IntPtr s, int o);
        [DllImport("gdi32.dll")] static extern IntPtr CreateBitmap(int w, int h, int p, int b, byte[] bity);
        [DllImport("gdi32.dll")] static extern bool DeleteObject(IntPtr h);

        static readonly string[] _windows = { "#ffffff|#14122b|3.4||M12,4L12,47L22,37.5L29.5,54L37,50.5L29.5,34.5L43,33.5z" };
        // pole 60 x 60: wypełnienie | obrys | grubość | obrót | kształt
        static readonly string[][][] _dane =
        {
            // Strzałka z planetą: zwykły, nad czymś do kliknięcia, czeka, przesuwa, pisanie
            new[]
            {
                new[] { "l:#ffffff,#b5a6ff|#14122b|3.4||M4,4L4,49L16,38.5L24.5,56L33,52L24.5,35L40,33.5z", "|#14122b|6|0.9063,-0.4226,0.4226,0.9063,-15.65,23.42|M31,47a14,5 0 1 0 28,0a14,5 0 1 0 -28,0z", "|#ffd36b|3|0.9063,-0.4226,0.4226,0.9063,-15.65,23.42|M31,47a14,5 0 1 0 28,0a14,5 0 1 0 -28,0z", "r:#9cc8ff,#2f66b4|#14122b|2.4||M37,47a8,8 0 1 0 16,0a8,8 0 1 0 -16,0z", "#7fe0b0||||M40.2,46.2q3.2,-5.6 7.2,-2.4q0.8,5.6 -3.2,4.8q-3.2,0.8 -4,-2.4z" },
                new[] { "l:#b8fff0,#2fbfa3|#14122b|3.4||M4,4L4,49L16,38.5L24.5,56L33,52L24.5,35L40,33.5z", "#ffd36b|#14122b|1.6||M46,2L49,11L58,14L49,17L46,26L43,17L34,14L43,11z", "#ffffff|#14122b|1.6||M56,26.2L56.95,29.05L59.8,30L56.95,30.95L56,33.8L55.05,30.95L52.2,30L55.05,29.05z" },
                new[] { "|#14122b|6|0.9063,-0.4226,0.4226,0.9063,-9.868,15.49|M5,30a25,25 0 1 0 50,0a25,25 0 1 0 -50,0z", "|#b5a6ff|3|0.9063,-0.4226,0.4226,0.9063,-9.868,15.49|M5,30a25,25 0 1 0 50,0a25,25 0 1 0 -50,0z", "r:#9cc8ff,#2f66b4|#14122b|2.4||M16,30a14,14 0 1 0 28,0a14,14 0 1 0 -28,0z", "#7fe0b0||||M21.6,28.6q5.6,-9.8 12.6,-4.2q1.4,9.8 -5.6,8.4q-5.6,1.4 -7,-4.2z", "#ffd36b|#14122b|1.6||M48,3L50.25,9.75L57,12L50.25,14.25L48,21L45.75,14.25L39,12L45.75,9.75z" },
                new[] { "r:#9cc8ff,#2f66b4|#14122b|2.4||M21,30a9,9 0 1 0 18,0a9,9 0 1 0 -18,0z", "#7fe0b0||||M24.6,29.1q3.6,-6.3 8.1,-2.7q0.9,6.3 -3.6,5.4q-3.6,0.9 -4.5,-2.7z", "#d9d2ff|#14122b|2.4||M30,2L39,13H33V25H27V13H21z", "#d9d2ff|#14122b|2.4|6.123e-17,1,-1,6.123e-17,60,-1.837e-15|M30,2L39,13H33V25H27V13H21z", "#d9d2ff|#14122b|2.4|-1,1.225e-16,-1.225e-16,-1,60,60|M30,2L39,13H33V25H27V13H21z", "#d9d2ff|#14122b|2.4|-1.837e-16,-1,1,-1.837e-16,7.105e-15,60|M30,2L39,13H33V25H27V13H21z" },
                new[] { "|#14122b|9||M20,6q10,0 10,8q0,-8 10,-8M30,14V46M20,54q10,0 10,-8q0,8 10,8", "|#5fe3c0|4.4||M20,6q10,0 10,8q0,-8 10,-8M30,14V46M20,54q10,0 10,-8q0,8 10,8" },
            },
            // Kometa: zwykły, nad czymś do kliknięcia, czeka, przesuwa, pisanie
            new[]
            {
                new[] { "l:#ffd36b,#00ff8f6b||||M14,14L58,46Q50,40 59,58Q42,50 46,58z", "|#c0ff8f6b|3||M20,28L46,52M28,20L54,42", "#ffd36b|#14122b|3.4||M3,3L31,10.5Q34,25 25,29Q14,35 10.5,31z", "#fff6d8||||M14.6,19a5.4,5.4 0 1 0 10.8,0a5.4,5.4 0 1 0 -10.8,0z" },
                new[] { "l:#ffd36b,#00ff8f6b||||M14,14L58,46Q50,40 59,58Q42,50 46,58z", "|#c0ff8f6b|3||M20,28L46,52M28,20L54,42", "#5fe3c0|#14122b|3.4||M3,3L31,10.5Q34,25 25,29Q14,35 10.5,31z", "#eafffa||||M14.6,19a5.4,5.4 0 1 0 10.8,0a5.4,5.4 0 1 0 -10.8,0z", "#ffd36b|#14122b|1.6||M46,1L48.75,9.25L57,12L48.75,14.75L46,23L43.25,14.75L35,12L43.25,9.25z" },
                new[] { "|#14122b|9||M7,30a23,23 0 1 0 46,0a23,23 0 1 0 -46,0z", "|#ff8f6b|5||M30,7A23,23 0 1 1 7,30", "#ffd36b|#14122b|2.4||M23.5,8a6.5,6.5 0 1 0 13,0a6.5,6.5 0 1 0 -13,0z" },
                new[] { "#ffd36b|#14122b|2.4||M22,30a8,8 0 1 0 16,0a8,8 0 1 0 -16,0z", "#ffb38a|#14122b|2.4||M30,2L39,13H33V25H27V13H21z", "#ffb38a|#14122b|2.4|6.123e-17,1,-1,6.123e-17,60,-1.837e-15|M30,2L39,13H33V25H27V13H21z", "#ffb38a|#14122b|2.4|-1,1.225e-16,-1.225e-16,-1,60,60|M30,2L39,13H33V25H27V13H21z", "#ffb38a|#14122b|2.4|-1.837e-16,-1,1,-1.837e-16,7.105e-15,60|M30,2L39,13H33V25H27V13H21z" },
                new[] { "|#14122b|9||M20,6q10,0 10,8q0,-8 10,-8M30,14V46M20,54q10,0 10,-8q0,8 10,8", "|#ffd36b|4.4||M20,6q10,0 10,8q0,-8 10,-8M30,14V46M20,54q10,0 10,-8q0,8 10,8" },
            },
            // Rakieta: zwykły, nad czymś do kliknięcia, czeka, przesuwa, pisanie
            new[]
            {
                new[] { "#ff8f6b|#14122b|2.4|0.7071,-0.7071,0.7071,0.7071,3.293,3.293|M-6,40Q0,64 6,40z", "#ffd36b|||0.7071,-0.7071,0.7071,0.7071,3.293,3.293|M-3,40Q0,54 3,40z", "#e85d75|#14122b|2.8|0.7071,-0.7071,0.7071,0.7071,3.293,3.293|M-9,24L-18,41L-8,37zM9,24L18,41L8,37z", "#f4f2ff|#14122b|3.4|0.7071,-0.7071,0.7071,0.7071,3.293,3.293|M0,0Q14,17 9,40H-9Q-14,17 0,0z", "#e85d75|||0.7071,-0.7071,0.7071,0.7071,3.293,3.293|M0,0Q6,7 8.6,15H-8.6Q-6,7 0,0z", "#4d8fe0|#14122b|2|0.7071,-0.7071,0.7071,0.7071,3.293,3.293|M-4.6,24a4.6,4.6 0 1 0 9.2,0a4.6,4.6 0 1 0 -9.2,0z" },
                new[] { "#ff8f6b|#14122b|2.4|0.7071,-0.7071,0.7071,0.7071,3.293,3.293|M-6,40Q0,64 6,40z", "#ffd36b|||0.7071,-0.7071,0.7071,0.7071,3.293,3.293|M-3,40Q0,54 3,40z", "#2fbfa3|#14122b|2.8|0.7071,-0.7071,0.7071,0.7071,3.293,3.293|M-9,24L-18,41L-8,37zM9,24L18,41L8,37z", "#f4f2ff|#14122b|3.4|0.7071,-0.7071,0.7071,0.7071,3.293,3.293|M0,0Q14,17 9,40H-9Q-14,17 0,0z", "#2fbfa3|||0.7071,-0.7071,0.7071,0.7071,3.293,3.293|M0,0Q6,7 8.6,15H-8.6Q-6,7 0,0z", "#4d8fe0|#14122b|2|0.7071,-0.7071,0.7071,0.7071,3.293,3.293|M-4.6,24a4.6,4.6 0 1 0 9.2,0a4.6,4.6 0 1 0 -9.2,0z", "#ffd36b|#14122b|1.6||M48,1L50.75,9.25L59,12L50.75,14.75L48,23L45.25,14.75L37,12L45.25,9.25z" },
                new[] { "|#14122b|6|0.9063,-0.4226,0.4226,0.9063,-9.868,15.49|M7,30a23,23 0 1 0 46,0a23,23 0 1 0 -46,0z", "|#5fe3c0|3|0.9063,-0.4226,0.4226,0.9063,-9.868,15.49|M7,30a23,23 0 1 0 46,0a23,23 0 1 0 -46,0z", "r:#9cc8ff,#2f66b4|#14122b|2.4||M19,30a11,11 0 1 0 22,0a11,11 0 1 0 -22,0z", "#7fe0b0||||M23.4,28.9q4.4,-7.7 9.9,-3.3q1.1,7.7 -4.4,6.6q-4.4,1.1 -5.5,-3.3z", "#ff8f6b|#14122b|2.4|-0.07293,0.4136,-0.4136,-0.07293,56,16|M-6,40Q0,64 6,40z", "#ffd36b|||-0.07293,0.4136,-0.4136,-0.07293,56,16|M-3,40Q0,54 3,40z", "#e85d75|#14122b|2.8|-0.07293,0.4136,-0.4136,-0.07293,56,16|M-9,24L-18,41L-8,37zM9,24L18,41L8,37z", "#f4f2ff|#14122b|3.4|-0.07293,0.4136,-0.4136,-0.07293,56,16|M0,0Q14,17 9,40H-9Q-14,17 0,0z", "#e85d75|||-0.07293,0.4136,-0.4136,-0.07293,56,16|M0,0Q6,7 8.6,15H-8.6Q-6,7 0,0z", "#4d8fe0|#14122b|2|-0.07293,0.4136,-0.4136,-0.07293,56,16|M-4.6,24a4.6,4.6 0 1 0 9.2,0a4.6,4.6 0 1 0 -9.2,0z" },
                new[] { "r:#9cc8ff,#2f66b4|#14122b|2.4||M21,30a9,9 0 1 0 18,0a9,9 0 1 0 -18,0z", "#7fe0b0||||M24.6,29.1q3.6,-6.3 8.1,-2.7q0.9,6.3 -3.6,5.4q-3.6,0.9 -4.5,-2.7z", "#ff9d7a|#14122b|2.4||M30,2L39,13H33V25H27V13H21z", "#ff9d7a|#14122b|2.4|6.123e-17,1,-1,6.123e-17,60,-1.837e-15|M30,2L39,13H33V25H27V13H21z", "#ff9d7a|#14122b|2.4|-1,1.225e-16,-1.225e-16,-1,60,60|M30,2L39,13H33V25H27V13H21z", "#ff9d7a|#14122b|2.4|-1.837e-16,-1,1,-1.837e-16,7.105e-15,60|M30,2L39,13H33V25H27V13H21z" },
                new[] { "|#14122b|9||M20,6q10,0 10,8q0,-8 10,-8M30,14V46M20,54q10,0 10,-8q0,8 10,8", "|#8fb4ff|4.4||M20,6q10,0 10,8q0,-8 10,-8M30,14V46M20,54q10,0 10,-8q0,8 10,8" },
            },
        };
    }
}
