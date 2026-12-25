using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace VelivoOrbit
{
    // 🧊 drugi pełny zestaw obrazków (właściciel 2026-12-25: „zestaw rysunkowy to jeden pełny zestaw, a realistyczny to drugi”): nieruchome modele 3D z dokumentacja/zestaw-orbit.html i obrazki-orbit.html. Wszystkie rysunki programu przechodzą przez Daj i Znak, więc zestawy się nie mieszają
    static class Zestaw
    {
        internal static volatile bool Realne; internal static readonly ConcurrentDictionary<string, byte> Brak = new ConcurrentDictionary<string, byte>();   // czego w zestawie nie ma: zostaje rysunkowe
        static readonly ConcurrentDictionary<string, ImageSource> _gotowe = new ConcurrentDictionary<string, ImageSource>();

        // null = działa zestaw rysunkowy albo tego obrazka tu nie ma
        internal static ImageSource Daj(string n) => Realne ? Plik(n) : null;
        internal static ImageSource Plik(string n)
        {
            n = n == "+" ? "plus" : n == "-" ? "minus" : n; if (_gotowe.TryGetValue(n, out var o)) return o; if (Brak.ContainsKey(n)) return null;
            // znaczek w rogu („programy+”) to dwa obrazki, jeden na drugim
            char k = n.Length > 1 ? n[n.Length - 1] : ' '; if ((k == '+' || k == '-') && Rysunki.Dane.ContainsKey(n.Substring(0, n.Length - 1))) { var a = Plik(n.Substring(0, n.Length - 1)); if (a == null) return null; var g = new DrawingGroup(); g.Children.Add(new ImageDrawing(a, new Rect(0, 0, 100, 100))); g.Children.Add(new ImageDrawing(Plik(k.ToString()), new Rect(60, 60, 40, 40))); var d = new DrawingImage(g); d.Freeze(); return _gotowe[n] = d; }
            try { return _gotowe[n] = Wczytaj(n); } catch (IOException) { Brak[n] = 0; return null; }
        }
        static BitmapImage Wczytaj(string n) { var b = new BitmapImage(); b.BeginInit(); b.UriSource = new Uri("pack://application:,,,/VelivoOrbit;component/obrazki/" + n + ".png"); b.CacheOption = BitmapCacheOption.OnLoad; b.EndInit(); b.Freeze(); if (b.PixelWidth > b.PixelHeight) WygladFolderow.Szeroko(b); return b; }

        // symbol z paneli: plik ma samą jasność i krycie, barwę dostaje tutaj; najjaśniejsze miejsca zostają białym odblaskiem
        internal static ImageSource Znak(string znak, Color c)
        {
            if (!Realne) return null; uint h = 2166136261; foreach (var x in znak) h = unchecked((h ^ x) * 16777619); string n = "s-" + h.ToString("x8"), kl = n + c; if (_gotowe.TryGetValue(kl, out var o)) return o; if (Brak.ContainsKey(n)) return null; BitmapSource s; try { s = Wczytaj(n); } catch (IOException) { Brak[n] = 0; return null; }
            int w = s.PixelWidth, wy = s.PixelHeight; var p = new byte[w * wy * 4]; new FormatConvertedBitmap(s, PixelFormats.Bgra32, null, 0).CopyPixels(p, w * 4, 0);
            for (int i = 0; i < p.Length; i += 4) { double l = p[i] / 255.0; byte B(byte b) => (byte)(l < 0.75 ? b * (0.35 + 0.65 * l / 0.75) : b + (255 - b) * (l - 0.75) / 0.25 * 0.75); p[i] = B(c.B); p[i + 1] = B(c.G); p[i + 2] = B(c.R); }
            var r = BitmapSource.Create(w, wy, 96, 96, PixelFormats.Bgra32, null, p, w * 4); r.Freeze(); return _gotowe[kl] = r;
        }

        // rzeczy, które w zestawie rysunkowym mają ikonę Windows: dyski, Ten komputer i ustawienia. null = zostaje własna ikona
        internal static ImageSource Rzeczy(Rzecz r)
        {
            if (!Realne) return null; if (r.Id == "sys:komputer") return Plik("komputer"); if (r.Id == "sys:ustawienia") return Plik("u-panel"); var s = Dysk(r); if (s == null) return null; var d = new DriveInfo(s);
            switch (d.DriveType)
            {
                case DriveType.Network: case DriveType.NoRootDirectory: return Plik("dysk-siec"); case DriveType.CDRom: return Plik("dysk-plyta"); case DriveType.Removable: return Plik("dysk-usb"); case DriveType.Ram: return Plik("dysk-ram");
                default: string e = ""; try { e = d.VolumeLabel; } catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException) { } return Plik(e.Replace("-", "").Replace(" ", "").IndexOf("ramdis", StringComparison.OrdinalIgnoreCase) >= 0 ? "dysk-ram" : Environment.SystemDirectory.StartsWith(s, StringComparison.OrdinalIgnoreCase) ? "dysk-system" : "dysk");
            }
        }
        static string Dysk(Rzecz r) { var s = r.Cel != "" ? r.Cel : r.Otworz; return r.Folder && s.Length >= 2 && s.Length <= 3 && s[1] == ':' && char.IsLetter(s[0]) ? s.Substring(0, 2) + "\\" : null; }
        // odłączony dysk sieciowy potrafi odpowiadać kilka sekund, więc pytany jest osobno
        internal static bool Odlaczony(Rzecz r) { var s = Dysk(r); if (s == null) return false; var d = new DriveInfo(s); return (d.DriveType == DriveType.Network || d.DriveType == DriveType.NoRootDirectory) && !d.IsReady; }
    }
}
