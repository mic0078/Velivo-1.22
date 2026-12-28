using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;
using System.Text.RegularExpressions;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace VelivoOrbit
{
    // 🎮 ikona gry, której sklep nie zostawił pliku z ikoną: z jej własnego programu, a gdy ten żadnej nie ma, z okładki zapisanej na dysku przez Steam. Szukane raz, w wątku ikon; potem ikona jest w pamięci Orbita
    static class IkonaGry
    {
        [DllImport("shell32.dll", CharSet = CharSet.Unicode)] static extern uint ExtractIconEx(string plik, int nr, IntPtr duze, IntPtr male, uint ile);
        internal static Func<string, bool> MaIkone = p => { uint n = ExtractIconEx(p, -1, IntPtr.Zero, IntPtr.Zero, 0); return n > 0 && n != uint.MaxValue; };   // w próbach podstawiane
        const int Foldery = 600, Glebokosc = 6;
        static readonly Regex _pomocniczy = new Regex(@"unins|setup|install|redist|vcredist|vc_|dxweb|dotnet|crash|report|helper|cefprocess|cef|webview|touchup|cleanup|easyanticheat|^eac|battleye|^be(service|client)|physx|ffmpeg|7z|unrar|python|config|settings|editor|server|benchmark|tool", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);

        // null = gra nie ma programu z ikoną
        internal static string Program(string folder, string nazwa)
        {
            var l = new List<(string p, double ile)>(); var kolej = new Queue<(string f, int g)>(); kolej.Enqueue((folder, 0)); string n = Czytnik.Klucz(nazwa), fo = Czytnik.Klucz(Path.GetFileName(folder.TrimEnd('\\')));
            for (int i = 0; i < Foldery && kolej.Count > 0; i++)
            {
                var (f, g) = kolej.Dequeue(); try
                {
                    var d = new DirectoryInfo(f); foreach (var p in d.EnumerateFiles("*.exe")) { var e = Path.GetFileNameWithoutExtension(p.Name); double pod = Math.Max(Podobne(Czytnik.Klucz(e), n), Podobne(Czytnik.Klucz(e), fo)); if (pod < 0.6 && _pomocniczy.IsMatch(e)) continue; double w = pod * 100 + Math.Log(1 + p.Length / 1024.0, 2) * 3 - g * 4; if (e.IndexOf("launcher", StringComparison.OrdinalIgnoreCase) >= 0) w -= 30; l.Add((p.FullName, w)); }
                    if (g < Glebokosc) foreach (var x in d.EnumerateDirectories()) if ((x.Attributes & FileAttributes.ReparsePoint) == 0 && !x.Name.StartsWith("_CommonRedist", StringComparison.OrdinalIgnoreCase)) kolej.Enqueue((x.FullName, g + 1));
                }
                catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException) { }
            }
            return l.OrderByDescending(x => x.ile).Take(12).Select(x => x.p).FirstOrDefault(MaIkone);
        }
        // jaka część dłuższej nazwy zgadza się od początku: „Bioshock2” i „BioShock 2” - cała
        static double Podobne(string a, string b) { int i = 0; while (i < a.Length && i < b.Length && a[i] == b[i]) i++; return i < 3 ? 0 : (double)i / Math.Max(a.Length, b.Length); }

        // okładka gry, środek w kwadracie; Steam zmieniał układ folderów, więc szukana po nazwie
        internal static ImageSource Okladka(string adres)
        {
            var m = Regex.Match(adres, @"rungameid/(\d+)", RegexOptions.IgnoreCase); var st = GryZeSklepow.SteamGdzie(); if (!m.Success || st.Length < 3) return null; var baza = Path.Combine(st, @"appcache\librarycache"); var id = m.Groups[1].Value; try
            {
                var p = Path.Combine(baza, id + "_library_600x900.jpg"); if (!File.Exists(p)) { var f = Path.Combine(baza, id); p = Directory.Exists(f) ? Directory.EnumerateFiles(f, "library_*.jpg", SearchOption.AllDirectories).Where(x => Regex.IsMatch(Path.GetFileName(x), "^library_(600x900|capsule)", RegexOptions.IgnoreCase)).OrderByDescending(x => x.IndexOf("600x900", StringComparison.Ordinal) >= 0).FirstOrDefault() : null; } if (p == null) return null;
                var b = new BitmapImage(); b.BeginInit(); b.CacheOption = BitmapCacheOption.OnLoad; b.DecodePixelWidth = 192; b.StreamSource = new MemoryStream(File.ReadAllBytes(p)); b.EndInit(); int k = Math.Min(b.PixelWidth, b.PixelHeight); var c = new CroppedBitmap(b, new Int32Rect((b.PixelWidth - k) / 2, (b.PixelHeight - k) / 3, k, k)); var dane = new byte[k * k * 4]; var z = new FormatConvertedBitmap(c, PixelFormats.Bgr32, null, 0); z.CopyPixels(dane, k * 4, 0); var w = BitmapSource.Create(k, k, 96, 96, PixelFormats.Bgr32, null, dane, k * 4); w.Freeze(); return w;
            }
            catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException || ex is NotSupportedException || ex is ArgumentException || ex is InvalidOperationException) { return null; }
        }
        // skrót .url do gry, którego plik z ikoną zniknął albo jest pusty: Windows dałby białą kartkę. Zwykłe strony mają ikonę przeglądarki i zostają
        internal static bool Biala(string p)
        {
            if (!p.EndsWith(".url", StringComparison.OrdinalIgnoreCase)) return false; try
            {
                string ikona = "", adres = ""; foreach (var w in File.ReadAllLines(p, Encoding.Default)) if (w.StartsWith("IconFile=", StringComparison.OrdinalIgnoreCase)) ikona = Environment.ExpandEnvironmentVariables(w.Substring(9).Trim().Trim('"')); else if (w.StartsWith("URL=", StringComparison.OrdinalIgnoreCase)) adres = w.Substring(4);
                if (adres.StartsWith("http", StringComparison.OrdinalIgnoreCase)) return false; var i = ikona == "" ? null : new FileInfo(ikona); return i == null || !i.Exists || i.Length == 0;
            }
            catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException || ex is ArgumentException || ex is NotSupportedException) { return false; }
        }
    }
}
