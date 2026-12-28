using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Runtime.InteropServices;
using System.Threading;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media.Imaging;
using static Velivo.Jezyk;

namespace VelivoOrbit
{
    // 💬 najechanie mówi, co to jest (właściciel 2026-12-28: dysk – „wielkość i wolne”, a folder albo plik – „jego informacje”). Dysk: wielkość, zajęte i wolne; plik: rodzaj, rozmiar, daty i zależnie od rodzaju wymiary, długość albo wersja; folder: co ma w środku i ile zajmuje.
    // Czytane w tle dopiero, gdy dymek się otworzy, i przerywane, gdy znika; duży folder liczy się najwyżej kilka sekund, żeby nie mielić dysku
    static class DymekPliku
    {
        const int Najdluzej = 4000; [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)] static extern bool GetDiskFreeSpaceEx(string p, out ulong moje, out ulong cale, out ulong wolne);
        internal static bool Dysk(string p) => p != null && p.Length <= 3 && p.Length >= 2 && p[1] == ':'; internal static bool NaDysku(string p) => p != null && p.Length >= 2 && (p[1] == ':' || p.StartsWith(@"\\", StringComparison.Ordinal));

        // stopka: co zrobi kliknięcie
        internal static ToolTip Daj(FrameworkElement przy, string nazwa, string sciezka, string stopka)
        {
            string Calosc(string t) => nazwa + (string.IsNullOrEmpty(t) ? "" : "\n" + t) + (stopka == null ? "" : "\n" + stopka); var d = Listwa.Dymek(Calosc(Tr("Sprawdzam…"))); ToolTipService.SetShowDuration(przy, 60000); bool otwarty = false, gotowe = false;
            d.Opened += (s, e) =>
            {
                if (otwarty || gotowe) return; otwarty = true; void Pokaz(string t, bool koniec) => d.Dispatcher.BeginInvoke(new Action(() => { gotowe |= koniec; ((TextBlock)d.Content).Text = Calosc(t); }));
                ThreadPool.QueueUserWorkItem(_ => { try { Opisz(sciezka, () => Volatile.Read(ref otwarty), Pokaz); } catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException || ex is ArgumentException || ex is NotSupportedException) { Pokaz(Tr("Nie da się odczytać"), true); } catch (Exception ex) { Dziennik.Blad(ex, "dymek pliku"); Pokaz("", true); } });
            };
            d.Closed += (s, e) => otwarty = false; return d;
        }
        internal static void Opisz(string p, Func<bool> jeszcze, Action<string, bool> pokaz)
        {
            if (Dysk(p)) { var (host, udzial) = Maszyna(Polaczenie(p)); bool ip = host != null && System.Net.IPAddress.TryParse(host, out _); var kto = host == null ? "" : Tr("Komputer: ") + host + "\n" + (udzial == "" ? "" : Tr("Udostępniony folder: ") + udzial + "\n"); if (host != null) pokaz(kto + Tr("liczę…"), false); var o = OpisDysku(p); pokaz(kto + o, !ip); if (!ip || !jeszcze()) return; var nazwa = NazwaKomputera(host); pokaz(nazwa == null ? kto + o : kto.Replace(Tr("Komputer: ") + host, Tr("Komputer: ") + nazwa + " (" + host + ")") + o, true); return; } var a = File.GetAttributes(p); var zm = Tr("Zmienione: ") + File.GetLastWriteTime(p).ToString("g") + ((a & FileAttributes.Hidden) != 0 ? "\n" + Tr("Ukryte") : "");
            if ((a & FileAttributes.Directory) == 0) { var r = Path.GetExtension(p).TrimStart('.').ToUpperInvariant(); var opis = Tr("Rodzaj: ") + (r == "" ? Tr("plik") : Tr("plik ") + r) + "\n" + Tr("Rozmiar: ") + KoszWindows.Rozmiar(new FileInfo(p).Length); var rest = "\n" + zm + "\n" + Tr("Utworzone: ") + File.GetCreationTime(p).ToString("g"); pokaz(opis + rest, false); var wiecej = Szczegoly(p); if (jeszcze()) pokaz(opis + wiecej + rest, true); return; }
            int pl = 0, fo = 0; long raz = 0; bool nie = false; int start = Environment.TickCount, ost = start; var stos = new Stack<string>(); bool Czas() => unchecked(Environment.TickCount - start) < Najdluzej;
            void Wejdz(string f, bool pierwszy)
            {
                try { foreach (var x in new DirectoryInfo(f).EnumerateFileSystemInfos()) { if (!jeszcze() || !Czas()) return; if ((x.Attributes & FileAttributes.Directory) == 0) { raz += ((FileInfo)x).Length; if (pierwszy) pl++; } else { if (pierwszy) fo++; if ((x.Attributes & FileAttributes.ReparsePoint) == 0) stos.Push(x.FullName); } } }
                catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException) { nie = true; if (pierwszy) throw; }
            }
            Wejdz(p, true); var srodek = pl + fo == 0 && Czas() ? Tr("Pusty folder") : Tr("W środku: pliki: ") + pl + Tr(", foldery: ") + fo; if (stos.Count > 0) pokaz(srodek + "\n" + Tr("Rozmiar: ") + Tr("liczę…") + "\n" + zm, false);
            while (stos.Count > 0 && jeszcze() && Czas()) { Wejdz(stos.Pop(), false); if (unchecked(Environment.TickCount - ost) > 500) { ost = Environment.TickCount; pokaz(srodek + "\n" + Tr("Rozmiar: ") + KoszWindows.Rozmiar(raz) + "…\n" + zm, false); } }
            if (!jeszcze()) return; pokaz(srodek + (pl + fo == 0 ? "" : "\n" + Tr("Rozmiar: ") + (stos.Count > 0 || !Czas() || nie ? Tr("ponad ") : "") + KoszWindows.Rozmiar(raz)) + "\n" + zm, true);
        }
        // to, co zależy od rodzaju pliku: wymiary zdjęcia i filmu, długość nagrania, wersja programu. Czego Windows nie wie, tego nie ma w dymku
        static string Szczegoly(string p)
        {
            var t = new List<string>(); try
            {
                switch (Path.GetExtension(p).ToLowerInvariant())
                {
                    case ".jpg": case ".jpeg": case ".png": case ".bmp": case ".gif": case ".tif": case ".tiff": case ".heic": case ".webp":
                        using (var f = new FileStream(p, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete)) { var k = BitmapFrame.Create(f, BitmapCreateOptions.DelayCreation | BitmapCreateOptions.IgnoreColorProfile, BitmapCacheOption.None); t.Add(Tr("Wymiary: ") + k.PixelWidth + " × " + k.PixelHeight); } break;
                    case ".exe": case ".dll": var v = FileVersionInfo.GetVersionInfo(p); if (!string.IsNullOrWhiteSpace(v.FileDescription)) t.Add(Tr("Opis: ") + v.FileDescription.Trim()); if (!string.IsNullOrWhiteSpace(v.ProductVersion)) t.Add(Tr("Wersja: ") + v.ProductVersion.Trim()); if (!string.IsNullOrWhiteSpace(v.CompanyName)) t.Add(Tr("Autor: ") + v.CompanyName.Trim()); break;
                    case ".mp4": case ".mkv": case ".avi": case ".mov": case ".wmv": case ".webm": case ".m4v": case ".mpg": case ".mpeg": case ".mp3": case ".wav": case ".flac": case ".m4a": case ".wma": case ".aac": case ".ogg": t.AddRange(Nagranie(p)); break;
                }
            }
            catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException || ex is NotSupportedException || ex is InvalidOperationException || ex is ArgumentException || ex is COMException || ex is OverflowException) { }   // uszkodzony plik albo brak kodeka: zostają zwykłe dane
            return t.Count == 0 ? "" : "\n" + string.Join("\n", t);
        }
        // Windows zna długość i wymiary nagrań; jego spis wymaga osobnego wątku
        static List<string> Nagranie(string p)
        {
            var l = new List<string>(); var w = new Thread(() =>
            {
                try
                {
                    var x = Spis(p); object d = Dana(x, "ExtendedProperty", "System.Media.Duration"), sz = Dana(x, "ExtendedProperty", "System.Video.FrameWidth"), wy = Dana(x, "ExtendedProperty", "System.Video.FrameHeight");
                    if (d != null) { var c = TimeSpan.FromTicks(Convert.ToInt64(d)); l.Add(Tr("Długość: ") + (c.TotalHours >= 1 ? c.ToString(@"h\:mm\:ss") : c.ToString(@"m\:ss"))); } if (sz != null && wy != null) l.Add(Tr("Wymiary: ") + sz + " × " + wy);
                }
                catch (Exception) { }   // tylko dodatek do dymka
            }) { IsBackground = true, Name = "Velivo-dymek" }; w.SetApartmentState(ApartmentState.STA); w.Start(); return w.Join(3000) ? l : new List<string>();
        }
        static object Dana(object o, string co, string a) => o?.GetType().InvokeMember(co, System.Reflection.BindingFlags.InvokeMethod, null, o, new object[] { a });
        static object Spis(string p) => Dana(Dana(Activator.CreateInstance(Type.GetTypeFromProgID("Shell.Application")), "NameSpace", Path.GetDirectoryName(p)), "ParseName", Path.GetFileName(p));
        // sekundy, 0 = Windows nie wie; wątek musi być jednowątkowy (STA)
        internal static double Dlugosc(string p) { try { var d = Dana(Spis(p), "ExtendedProperty", "System.Media.Duration"); return d == null ? 0 : TimeSpan.FromTicks(Convert.ToInt64(d)).TotalSeconds; } catch (Exception) { return 0; } }   // tylko dodatek do nazwy
        internal static bool WSieci(string p) => Maszyna(Polaczenie(p)).host != null;
        // na jakim komputerze leży dysk sieciowy (właściciel 2026-12-27: „brakuje na jakiej maszynie, może być ich więcej w sieci”). Windows ma to zapisane u siebie, więc widać też przy wyłączonym komputerze
        [DllImport("mpr.dll", CharSet = CharSet.Unicode)] static extern int WNetGetConnection(string litera, System.Text.StringBuilder s, ref int ile);
        internal static string Polaczenie(string p) { if (p.StartsWith(@"\\", StringComparison.Ordinal)) return p; var s = new System.Text.StringBuilder(1024); int n = s.Capacity; int w = WNetGetConnection(p.Substring(0, 2), s, ref n); return w == 0 || w == 1201 ? s.ToString() : null; }   // 1201 = zapamiętany, teraz niepołączony
        internal static (string host, string udzial) Maszyna(string sciezka)
        {
            if (sciezka == null || !sciezka.StartsWith(@"\\", StringComparison.Ordinal)) return (null, ""); var c = sciezka.Substring(2).Split(new[] { '\\' }, StringSplitOptions.RemoveEmptyEntries); if (c.Length == 0 || c[0] == "?" || c[0] == ".") return (null, ""); int m = c[0].IndexOf('@'); return (m > 0 ? c[0].Substring(0, m) : c[0], string.Join("\\", c, 1, c.Length - 1));
        }
        // połączony po adresie: nazwa, jeśli sieć ją zna
        static string NazwaKomputera(string adres) { try { var n = System.Net.Dns.GetHostEntry(adres).HostName; return string.IsNullOrEmpty(n) || n == adres ? null : n.Split('.')[0]; } catch (Exception ex) when (ex is System.Net.Sockets.SocketException || ex is ArgumentException) { return null; } }
        static string OpisDysku(string p)
        {
            var g = p.Substring(0, 2) + "\\"; if (!GetDiskFreeSpaceEx(g, out var moje, out var cale, out _) || cale == 0) return Tr("Ten dysk teraz nie działa"); string n = ""; try { n = new DriveInfo(g).VolumeLabel; } catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException) { }
            long c = (long)cale, w = (long)moje, z = Math.Max(0, c - w); return (string.IsNullOrEmpty(n) ? "" : Tr("Nazwa: ") + n + "\n") + Tr("Wielkość: ") + KoszWindows.Rozmiar(c) + "\n" + Tr("Wolne miejsce: ") + KoszWindows.Rozmiar(w) + "\n" + Tr("Zajęte: ") + KoszWindows.Rozmiar(z) + " (" + Math.Round(100.0 * z / c) + "%)";
        }
    }
}
