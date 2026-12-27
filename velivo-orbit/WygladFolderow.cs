using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Runtime.CompilerServices;
using System.Windows;
using System.Windows.Media;

namespace VelivoOrbit
{
    // 📁 foldery i kosz w stylu Orbit (właściciel 2026-12-23: po trzy wersje do wyboru w Ustawieniach). Znak i barwa mówią, co jest w środku: z nazwy, a gdy nic nie mówi - z plików.
    // Folder z własną ikoną (gra, program) zachowuje swoją. Rysunki wektorowe, pole 200×200 jak kula; składane raz i zamrożone, więc wspólne dla wszystkich wątków
    static class WygladFolderow
    {
        internal static readonly string[] Wersje = { "Teczka na orbicie", "Planeta w teczce", "Kula-teczka" }, WersjeKosza = { "Czarna dziura", "Kosz na orbicie", "Kosz z czarną dziurą", "Czarna dziura z orbity" }; internal const int ZOrbity = 3;   // ten sam obraz co kosz na orbicie, w obu zestawach obrazków
        static readonly ConcurrentDictionary<string, ImageSource> _gotowe = new ConcurrentDictionary<string, ImageSource>(); static readonly ConditionalWeakTable<ImageSource, object> _uklad = new ConditionalWeakTable<ImageSource, object>();
        internal enum Uklad { Zwykly, Szeroki, Pelny }   // Szeroki - rysunek szerszy niż ikona; Pelny - cała kula jest rysunkiem
        internal static Uklad Jak(ImageSource i) => i != null && _uklad.TryGetValue(i, out var u) ? (Uklad)u : Uklad.Zwykly;

        internal static void Szeroko(ImageSource i) => _uklad.Add(i, Uklad.Szeroki);
        // „folder:wersja:rodzaj” albo „kosz:wersja:1” (pełny)
        internal static ImageSource Rysunek(string klucz) => Zestaw.Daj(klucz.Replace(':', '-')) ?? _gotowe.GetOrAdd(klucz, k =>
        {
            var c = k.Split(':'); int wer = c[1][0] - '0'; bool kosz = c[0] == "kosz"; if (kosz && wer == ZOrbity) return ObrazDziury.Ikona(c[2] == "1"); bool pelny = !kosz && wer == 2; var g = new DrawingGroup(); var pole = pelny ? new Rect(8, 8, 184, 184) : kosz ? new Rect(32, 22, 136, 102) : new Rect(30, 32, 140, 90);
            g.Children.Add(new GeometryDrawing(Brushes.Transparent, null, new RectangleGeometry(pole))); if (kosz) Kosz(g, wer, c[2] == "1"); else Teczka(g, wer, c[2]); g.ClipGeometry = pelny ? (Geometry)new EllipseGeometry(new Point(100, 100), 92, 92) : new RectangleGeometry(pole);
            var i = new DrawingImage(g); i.Freeze(); _uklad.Add(i, pelny ? Uklad.Pelny : Uklad.Szeroki); return i;
        });

        // ---------- co jest w folderze ----------
        static readonly (string rodzaj, string[] slowa)[] _nazwy =
        {
            ("gry", new[] { "gry=", "gra=", "game", "steam" }), ("foto", new[] { "zdj", "foto", "photo", "picture", "obraz", "image", "aparat", "camera" }), ("nuta", new[] { "muzy", "music", "audio", "piosen", "utwor", "sampl", "dzwiek", "sound" }),
            ("film", new[] { "film", "wideo", "video", "movie", "serial" }), ("dol", new[] { "pobran", "download" }), ("ekran", new[] { "pulpit", "desktop" }), ("kart", new[] { "dokument", "document", "faktur", "rachun", "umow", "praca=", "work=" }),
        };
        static readonly Dictionary<string, string> _pliki = new (string, string)[] { ("foto", ".jpg.jpeg.png.heic.webp.gif.bmp.tif.tiff.raw.dng"), ("nuta", ".mp3.wav.flac.ogg.m4a.aac.wma.mid.aif.aiff"), ("film", ".mp4.mkv.avi.mov.wmv.webm.m4v.ts"), ("kart", ".pdf.doc.docx.odt.txt.rtf.xls.xlsx.ods.ppt.pptx.csv.md") }.SelectMany(x => x.Item2.Split(new[] { '.' }, StringSplitOptions.RemoveEmptyEntries).Select(e => (e: "." + e, x.Item1))).ToDictionary(x => x.e, x => x.Item2);
        internal static string Rodzaj(string nazwa, string sciezka)
        {
            var sl = Szukanie.Prosto(nazwa).Split(' '); foreach (var (r, w) in _nazwy) if (sl.Any(s => w.Any(k => k[k.Length - 1] == '=' ? s == k.Substring(0, k.Length - 1) : s.StartsWith(k, StringComparison.Ordinal)))) return r;
            if (sciezka == null || sciezka.StartsWith(@"\\", StringComparison.Ordinal)) return ""; var ile = new Dictionary<string, int>(); int n = 0;
            try { foreach (var f in Directory.EnumerateFiles(sciezka).Take(40)) { n++; if (_pliki.TryGetValue(Path.GetExtension(f).ToLowerInvariant(), out var r)) { ile.TryGetValue(r, out int b); ile[r] = b + 1; } } } catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException || ex is ArgumentException || ex is NotSupportedException || ex is System.Security.SecurityException) { return ""; }
            var naj = ile.OrderByDescending(x => x.Value).FirstOrDefault(); return naj.Value * 2 > n ? naj.Key : "";
        }
        // null = to nie jest zwykły folder albo ma własną ikonę
        internal static ImageSource Ikona(Rzecz r, int wersja)
        {
            if (!r.Folder || r.Id.StartsWith("sys:", StringComparison.Ordinal) && !r.Id.StartsWith("sys:kosz:", StringComparison.Ordinal)) return null; var s = r.Cel != "" ? r.Cel : r.Otworz; if (s.Length < 4 || s[1] != ':' && !s.StartsWith(@"\\", StringComparison.Ordinal)) return null;
            if (s[1] == ':' && WlasnaIkona(s)) return null; return Rysunek("folder:" + wersja + ":" + Rodzaj(r.Nazwa, s));
        }
        static bool WlasnaIkona(string s)
        {
            try
            {
                if ((File.GetAttributes(s) & (FileAttributes.ReadOnly | FileAttributes.System)) == 0) return false; var p = Path.Combine(s, "desktop.ini"); if (!File.Exists(p)) return false;   // Windows czyta desktop.ini tylko w takich folderach
                foreach (var l in File.ReadLines(p).Take(60)) { var t = l.Trim(); if ((t.StartsWith("IconResource", StringComparison.OrdinalIgnoreCase) || t.StartsWith("IconFile", StringComparison.OrdinalIgnoreCase)) && t.IndexOf("imageres.dll", StringComparison.OrdinalIgnoreCase) < 0 && t.IndexOf("shell32.dll", StringComparison.OrdinalIgnoreCase) < 0) return true; }
            }
            catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException || ex is ArgumentException || ex is NotSupportedException) { }
            return false;
        }

        // ---------- rysowanie ----------
        static readonly Dictionary<string, (string a, string b)> _barwy = new Dictionary<string, (string, string)> { ["gry"] = ("#8f7bf0", "#5a45c4"), ["foto"] = ("#ff9d7a", "#dd5f57"), ["nuta"] = ("#6fe8c8", "#1f9d8a"), ["kart"] = ("#8fb4ff", "#4a6fd6"), ["film"] = ("#f79ac4", "#c04a8a"), ["dol"] = ("#7fd0f5", "#2f86c0"), ["ekran"] = ("#9fd98a", "#4a9a5a"), ["+"] = ("#8be8a8", "#2fa36a"), [""] = ("#b9a8f8", "#7a63d2") };
        static readonly Dictionary<string, (string pelne, string kreska)> _znaki = new Dictionary<string, (string, string)>
        {
            ["gry"] = ("M-9,-5h18a5,5 0 0 1 5,5l1,6a4,4 0 0 1 -7,2l-2,-3h-12l-2,3a4,4 0 0 1 -7,-2l1,-6a5,5 0 0 1 5,-5z", null), ["foto"] = ("M-12,9L-3,-4L3,4L7,-1L12,9Z M3,-7a3,3 0 1 0 6,0a3,3 0 1 0 -6,0z", null), ["nuta"] = ("M-11,8a4,4 0 1 0 8,0a4,4 0 1 0 -8,0z M2,5a4,4 0 1 0 8,0a4,4 0 1 0 -8,0z", "M-4,8V-9L9,-12V5"),
            ["kart"] = ("M-9,-6h18v3h-18z M-9,0h18v3h-18z M-9,6h11v3h-11z", null), ["film"] = ("M-6,-10L11,0L-6,10Z", null), ["dol"] = ("M-8,1h16L0,10z", "M0,-10V2"), ["ekran"] = ("M-12,-9h24v15h-24z M-6,8h12v3h-12z", null), ["+"] = (null, "M-9,0H9M0,-9V9"), [""] = (null, null),
        };
        static Color C(string s) => (Color)ColorConverter.ConvertFromString(s);
        static Brush Bar(string s, double k = 1) => new SolidColorBrush(C(s)) { Opacity = k };
        static Brush Liniowo(double x1, double y1, double x2, double y2, params string[] b) { var g = new LinearGradientBrush { StartPoint = new Point(x1, y1), EndPoint = new Point(x2, y2) }; for (int i = 0; i < b.Length; i++) g.GradientStops.Add(new GradientStop(C(b[i]), (double)i / (b.Length - 1))); return g; }
        static Brush Kolisto(double od, string a, string b, string c = null) { var g = new RadialGradientBrush { Center = new Point(0.35, 0.28), GradientOrigin = new Point(0.35, 0.28), RadiusX = 0.8, RadiusY = 0.8 }; g.GradientStops.Add(new GradientStop(C(a), 0)); g.GradientStops.Add(new GradientStop(C(b), od)); if (c != null) g.GradientStops.Add(new GradientStop(C(c), 1)); return g; }
        static void D(DrawingGroup g, string sciezka, Brush pedzel, Brush kreska = null, double grubosc = 0, Transform t = null)
        {
            var k = Geometry.Parse(sciezka).Clone(); if (t != null) k.Transform = t; g.Children.Add(new GeometryDrawing(pedzel, kreska == null ? null : new Pen(kreska, grubosc) { StartLineCap = PenLineCap.Round, EndLineCap = PenLineCap.Round }, k));
        }
        static string Kolo(double x, double y, double rx, double ry) => string.Format(CultureInfo.InvariantCulture, "M{0},{1}a{2},{3} 0 1 0 {4},0a{2},{3} 0 1 0 -{4},0z", x - rx, y, rx, ry, 2 * rx);
        static Transform T(double x, double y, double obrot, double skala = 1) => new TransformGroup { Children = { new ScaleTransform(skala, skala), new RotateTransform(obrot), new TranslateTransform(x, y) } };
        static void Znak(DrawingGroup g, string rodzaj, double x, double y, double s) { var (p, k) = _znaki[rodzaj]; if (p != null) D(g, p, Brushes.White, null, 0, T(x, y, 0, s)); if (k != null) D(g, k, null, Brushes.White, 3 * s, T(x, y, 0, s)); }
        const string Orbita = "#a594ea";
        static void Luk(DrawingGroup g, double x, double y, double rx, double ry, double obrot, bool tyl, Brush b, double grubosc) => D(g, string.Format(CultureInfo.InvariantCulture, "M-{0},0A{0},{1} 0 0 {2} {0},0", rx, ry, tyl ? 1 : 0), null, b, grubosc, T(x, y, obrot));
        static void Kartka(DrawingGroup g, double x, double y, double obrot, double s, string b) { D(g, "M-5.5,-12h11q3.5,0 3.5,3.5v17q0,3.5 -3.5,3.5h-11q-3.5,0 -3.5,-3.5v-17q0,-3.5 3.5,-3.5z", Bar("#f7f5ff"), Bar("#8f86c8"), 1, T(x, y, obrot, s)); D(g, "M-4,-9h8q2,0 2,2v5q0,2 -2,2h-8q-2,0 -2,-2v-5q0,-2 2,-2z", Bar(b), null, 0, T(x, y, obrot, s)); }

        static void Teczka(DrawingGroup g, int wersja, string rodzaj)
        {
            var (a, b) = _barwy[rodzaj];
            if (wersja == 0)
            {
                Luk(g, 100, 82, 66, 19, -14, true, Bar(Orbita), 3.2); D(g, "M58,58q0,-9 9,-9h18q5,0 8,4l5,6h36q9,0 9,9v36q0,9 -9,9H67q-9,0 -9,-9z", Bar(b)); D(g, "M58,72q0,-7 8,-7h69q8,0 8,7v33q0,9 -9,9H67q-9,0 -9,-9z", Liniowo(0, 0, 1, 1, a, b)); D(g, "M66,69.5h68", null, Bar("#ffffff", 0.55), 2.5);
                Znak(g, rodzaj, 104, 84, 0.8); Luk(g, 100, 82, 66, 19, -14, false, Bar(Orbita), 3.2); D(g, Kolo(156, 81, 7, 7), Bar("#ffd36b"));
            }
            else if (wersja == 1)
            {
                D(g, "M52,66q0,-9 9,-9h20q5,0 8,4l5,6h45q9,0 9,9v34H52z", Bar("#d98d2b")); D(g, Kolo(104, 67, 33, 33), Kolisto(0.3, "#ffffff", a, b)); Znak(g, rodzaj, 104, 59, 1);
                D(g, "M46,84q-1,-7 7,-7h94q8,0 7,7l-5,28q-1,8 -10,8H61q-9,0 -10,-8z", Liniowo(0, 0, 0, 1, "#ffe08a", "#f2ab3c")); D(g, "M56,83h88", null, Bar("#ffffff", 0.7), 2.6);
            }
            else
            {
                D(g, "M0,52h52q8,0 12,6l6,9h130v133H0z", Bar(b, 0.75)); Kartka(g, 68, 71, -10, 1.85, "#ffd36b"); Kartka(g, 132, 71, 10, 1.85, "#5fe3c0"); Kartka(g, 100, 65, 0, 1.85, "#ff8f6b");
                D(g, "M0,96q0,-8 8,-8h184q8,0 8,8v110H0z", Liniowo(0, 0, 0.5, 1, a, b)); D(g, "M14,93.5h172", null, Bar("#ffffff", 0.6), 3); Znak(g, rodzaj, 100, 114, 1.2);
            }
        }
        static void Kosz(DrawingGroup g, int wersja, bool pelny)
        {
            Brush dysk = Liniowo(0, 0, 1, 0, "#ffd36b", "#ff8f6b", "#b06bff"); Brush Blask() { var r = new RadialGradientBrush(); r.GradientStops.Add(new GradientStop(C("#99ff9d5c"), 0.45)); r.GradientStops.Add(new GradientStop(C("#00b06bff"), 1)); return r; }
            void Kubel() { D(g, "M64,64h72l-7,50q-1,8 -9,8H80q-8,0 -9,-8z", Liniowo(0, 0, 1, 1, "#a996ff", "#6f5ad6", "#4a39a8")); foreach (var (x, dx) in new[] { (83, 3), (100, 0), (117, -3) }) D(g, "M" + x + ",78l" + dx + ",32", null, Bar("#ffffff", 0.55), 4); }
            if (wersja == 0)
            {
                if (pelny) D(g, Kolo(100, 76, 44, 44), Blask()); Luk(g, 100, 76, 54, 17, -14, true, dysk, pelny ? 9 : 5); D(g, Kolo(100, 76, 27, 27), Bar("#04040c"), Bar("#ffb36b"), pelny ? 3 : 1.6); Luk(g, 100, 76, 54, 17, -14, false, dysk, pelny ? 9 : 5);
                if (pelny) { Kartka(g, 56, 46, -28, 0.95, "#5fe3c0"); Kartka(g, 143, 44, 24, 0.85, "#ff8f6b"); Kartka(g, 137, 103, 55, 0.65, "#8fb4ff"); }
            }
            else if (wersja == 1)
            {
                Luk(g, 100, 92, 62, 17, -12, true, Bar(Orbita), 3); if (pelny) { Kartka(g, 82, 57, -16, 1.05, "#5fe3c0"); Kartka(g, 102, 53, 4, 1.1, "#ffd36b"); Kartka(g, 121, 59, 18, 1, "#ff8f6b"); }
                Kubel(); var p = pelny ? T(98, 38, -14) : T(100, 58, 0); D(g, "M-13,-5q0,-9 13,-9t13,9", null, Bar("#b3a2f6"), 5, p); D(g, "M-37.5,-5h75a5.5,5.5 0 0 1 0,11h-75a5.5,5.5 0 0 1 0,-11z", Bar("#b3a2f6"), null, 0, p); Luk(g, 100, 92, 62, 17, -12, false, Bar(Orbita), 3); D(g, Kolo(153, 89, 6.5, 6.5), Bar("#ffd36b"));
            }
            else
            {
                if (pelny) { D(g, Kolo(100, 62, 52, 19), Blask()); Kartka(g, 74, 43, -24, 0.95, "#5fe3c0"); Kartka(g, 101, 38, 6, 1.05, "#ffd36b"); Kartka(g, 127, 44, 26, 0.9, "#ff8f6b"); }
                Kubel(); D(g, Kolo(100, 64, 40, 12), Bar("#04040c"), dysk, pelny ? 7 : 4.5);
            }
        }
    }
}
