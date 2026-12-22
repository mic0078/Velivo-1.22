using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Media.Imaging;

namespace VelivoSchowek
{
    // 📋 historia schowka i wspólny schowek moich urządzeń (makieta-schowek.html): Ctrl+C na jednym komputerze - wpis w historii wszystkich, od razu w schowku Windows
    // (ustawienie). Tekst i obrazy. Hasła pomijane: menedżery haseł oznaczają schowek („ExcludeClipboardContentFromMonitorProcessing”, „CanIncludeInClipboardHistory” = 0).
    sealed class Wpis_ { public string Id, Typ, Tekst, Plik, Zrodlo, Sciezka; public long Czas; public bool Pin; }   // Typ: t / png / plik (Sciezka - plik albo folder w Pobranych)

    static class Schowek
    {
        static string PlikHist => Path.Combine(Log.Dir, "historia.json");
        internal static string ObrazyDir => Path.Combine(Log.Dir, "historia");
        internal static List<Wpis_> Historia = new List<Wpis_>();
        static readonly object zamek = new object();
        internal static Action Zmiana; internal static Action<string, string> Dymek;
        static string ostatni;   // skrót ostatniej treści - bez echa (własny wpis wrócił od drugiego komputera / ustawiony przez nas)

        internal static void Wczytaj()
        {
            try { if (File.Exists(PlikHist)) Historia = Siec.Json.Deserialize<List<Wpis_>>(File.ReadAllText(PlikHist)) ?? new List<Wpis_>(); } catch (Exception ex) { Log.Pisz("historia: " + ex.Message); }
            Porzadki();
        }
        static void Zapisz() { string t; lock (zamek) t = Siec.Json.Serialize(Historia); try { Directory.CreateDirectory(Log.Dir); File.WriteAllText(PlikHist + ".tmp", t); if (File.Exists(PlikHist)) File.Replace(PlikHist + ".tmp", PlikHist, null); else File.Move(PlikHist + ".tmp", PlikHist); } catch (Exception) { } }
        // 30 dni (przypięte zawsze), najwyżej 500 wpisów
        static void Porzadki()
        {
            lock (zamek)
            {
                var stare = Historia.Where(w => !w.Pin && (DateTime.UtcNow.Ticks - w.Czas) > TimeSpan.FromDays(30).Ticks).ToList();
                foreach (var w in Historia.Where(x => !x.Pin).Skip(500)) if (!stare.Contains(w)) stare.Add(w);
                foreach (var w in stare) { Historia.Remove(w); if (w.Plik != null) try { File.Delete(Path.Combine(ObrazyDir, w.Plik)); } catch (Exception) { } }
            }
        }
        static string Skrot(byte[] b) { using (var h = System.Security.Cryptography.SHA256.Create()) return Convert.ToBase64String(h.ComputeHash(b)); }

        // Ctrl+C na tym komputerze (wołane z wątku okna)
        internal static void Nowy() => Ponow(NowyRaz, "schowek: ");
        static void NowyRaz()
        {
            {
                var d = Clipboard.GetDataObject(); if (d == null) return;
                if (d.GetDataPresent("ExcludeClipboardContentFromMonitorProcessing") || d.GetDataPresent("Clipboard Viewer Ignore")) return;   // hasło / prośba programu
                if (d.GetDataPresent("CanIncludeInClipboardHistory") && d.GetData("CanIncludeInClipboardHistory") is MemoryStream ms && ms.Length >= 4 && BitConverter.ToInt32(ms.ToArray(), 0) == 0) return;
                if (Clipboard.ContainsText())
                {
                    var t = Clipboard.GetText(); if (string.IsNullOrWhiteSpace(t)) return;
                    var k = Skrot(System.Text.Encoding.UTF8.GetBytes(t)); if (k == ostatni) return; ostatni = k;
                    Dodaj(new Wpis_ { Typ = "t", Tekst = t, Zrodlo = Siec.MojaNazwa }, null, true);
                }
                else if (Clipboard.ContainsImage() && Ustawienia.Obrazy)
                {
                    var img = Clipboard.GetImage(); if (img == null) return;
                    byte[] png; using (var o = new MemoryStream()) { var e = new PngBitmapEncoder(); e.Frames.Add(BitmapFrame.Create(img)); e.Save(o); png = o.ToArray(); }
                    var k = Skrot(png); if (k == ostatni) return; ostatni = k;
                    Dodaj(new Wpis_ { Typ = "png", Tekst = Tr("Obraz ") + img.PixelWidth + "×" + img.PixelHeight, Zrodlo = Siec.MojaNazwa }, png, true);
                }
            }
        }

        static void Dodaj(Wpis_ w, byte[] png, bool wyslij)
        {
            w.Id = Guid.NewGuid().ToString("N"); w.Czas = DateTime.UtcNow.Ticks;
            if (png != null) { Directory.CreateDirectory(ObrazyDir); w.Plik = w.Id + ".png"; File.WriteAllBytes(Path.Combine(ObrazyDir, w.Plik), png); }
            lock (zamek) Historia.Insert(0, w);
            Porzadki(); Zapisz(); Zmiana?.Invoke();
            if (wyslij && Ustawienia.Wspolny) { var dane = png; System.Threading.Tasks.Task.Run(() => Wyslij(w, dane)); }
        }
        static void Wyslij(Wpis_ w, byte[] png)
        {
            foreach (var u in Siec.WSieci.ToList())
                try
                {
                    using (var c = Siec.Polacz(u))
                    {
                        var s = c.GetStream();
                        Siec.WyslijJson(s, Siec.Zapytanie("schowek", new Dictionary<string, object> { ["k"] = w.Typ, ["x"] = w.Tekst, ["d"] = png != null ? Convert.ToBase64String(png) : null }));
                        Siec.OdbierzJson(s);
                    }
                }
                catch (Exception ex) { Log.Pisz("schowek do " + u.Nazwa + ": " + ex.Message); }
        }

        // przyszło od mojego komputera (wątek sieci)
        internal static void Przyszlo(Dictionary<string, object> m)
        {
            if (!Ustawienia.Wspolny) return;
            var typ = m["k"] as string; var tekst = m["x"] as string; var kto = m["n"] as string ?? "?";
            byte[] png = m.TryGetValue("d", out var d) && d is string s ? Convert.FromBase64String(s) : null;
            if (typ == "t" && string.IsNullOrEmpty(tekst) || typ == "png" && png == null) return;
            Application.Current.Dispatcher.BeginInvoke(new Action(() =>
            {
                ostatni = Skrot(png ?? System.Text.Encoding.UTF8.GetBytes(tekst));   // nasz wpis do schowka Windows nie wraca jako „nowy”
                Dodaj(new Wpis_ { Typ = typ, Tekst = tekst, Zrodlo = kto }, png, false);
                if (Ustawienia.OdRazu) DoSchowka(Historia[0]);
                if (Ustawienia.Dymki) Dymek?.Invoke(Tr("📋 Z ") + kto + ": " + (typ == "png" ? tekst.ToLowerInvariant() : Krotko(tekst, 60)), Ustawienia.OdRazu ? Tr("Już w schowku – Ctrl+V") : Tr("W historii – kliknij, aby wkleić"));
            }));
        }
        // 📋 plik od mojego komputera (kopiuj na moje urządzenia) - wpis w historii, w schowku jako plik, dymek
        internal static void PrzyszedlPlik(string sciezka, string kto, long size)
        {
            var w = new Wpis_ { Typ = "plik", Tekst = Path.GetFileName(sciezka.TrimEnd('\\')) + " · " + Foldery.Wielkosc(size), Sciezka = sciezka, Zrodlo = kto };
            ostatni = Skrot(System.Text.Encoding.UTF8.GetBytes(sciezka));
            Dodaj(w, null, false);
            if (Ustawienia.OdRazu) DoSchowka(w);
            Dymek?.Invoke(Tr("📄 Z ") + kto + ": " + Path.GetFileName(sciezka.TrimEnd('\\')), (Ustawienia.OdRazu ? Tr("Już w schowku – Ctrl+V wkleja plik · ") : "") + Tr("zapisany w Pobrane\\Velivo Schowek"));
        }
        internal static string Krotko(string t, int n) { t = (t ?? "").Replace("\r", " ").Replace("\n", " ").Trim(); return t.Length > n ? t.Substring(0, n) + "…" : t; }

        // schowek Windows bywa chwilowo zajęty przez inny program (CLIPBRD_E_CANT_OPEN) – ponowienie w tle, do 8 razy co 150 ms, okno nie czeka
        static bool Zajety(Exception ex) => ex is System.Runtime.InteropServices.COMException c && c.HResult == unchecked((int)0x800401D0);
        static async void Ponow(Action a, string co)
        {
            for (int i = 0; ; i++)
                try { a(); return; }
                catch (Exception ex) when (Zajety(ex) && i < 7) { await System.Threading.Tasks.Task.Delay(150); }
                catch (Exception ex) { Log.Pisz(co + ex.Message); return; }
        }
        internal static void DoSchowka(Wpis_ w) => Ponow(() => DoSchowkaRaz(w), "do schowka: ");
        static void DoSchowkaRaz(Wpis_ w)
        {
            {
                if (w.Typ == "png") { var p = Path.Combine(ObrazyDir, w.Plik); if (!File.Exists(p)) return; var bi = new BitmapImage(); bi.BeginInit(); bi.CacheOption = BitmapCacheOption.OnLoad; bi.UriSource = new Uri(p); bi.EndInit(); ostatni = Skrot(File.ReadAllBytes(p)); Clipboard.SetImage(bi); }
                else if (w.Typ == "plik") { if (!File.Exists(w.Sciezka) && !Directory.Exists(w.Sciezka)) return; var l = new System.Collections.Specialized.StringCollection { w.Sciezka }; ostatni = Skrot(System.Text.Encoding.UTF8.GetBytes(w.Sciezka)); Clipboard.SetFileDropList(l); }   // Ctrl+V wkleja plik
                else { ostatni = Skrot(System.Text.Encoding.UTF8.GetBytes(w.Tekst)); Clipboard.SetText(w.Tekst); }
            }
        }
        internal static void Usun(Wpis_ w) { lock (zamek) Historia.Remove(w); if (w.Plik != null) try { File.Delete(Path.Combine(ObrazyDir, w.Plik)); } catch (Exception) { } Zapisz(); Zmiana?.Invoke(); }
        internal static void Przypnij(Wpis_ w) { w.Pin = !w.Pin; Zapisz(); Zmiana?.Invoke(); }
        internal static void Wyczysc() { lock (zamek) foreach (var w in Historia.Where(x => !x.Pin).ToList()) { Historia.Remove(w); if (w.Plik != null) try { File.Delete(Path.Combine(ObrazyDir, w.Plik)); } catch (Exception) { } } Zapisz(); Zmiana?.Invoke(); }
    }

    // ⚙ ustawienia (rejestr: HKCU\Software\Velivo\Schowek)
    static class Ustawienia
    {
        static string Get(string k, string d) { try { using (var r = Microsoft.Win32.Registry.CurrentUser.OpenSubKey(@"Software\Velivo\Schowek")) return r?.GetValue(k) as string ?? d; } catch (Exception) { return d; } }
        internal static string Get_(string k) => Get(k, null);
        internal static void Put(string k, string v) { try { using (var r = Microsoft.Win32.Registry.CurrentUser.CreateSubKey(@"Software\Velivo\Schowek")) r.SetValue(k, v); } catch (Exception) { } }
        internal static bool Wspolny { get => Get("wspolny", "1") == "1"; set => Put("wspolny", value ? "1" : "0"); }
        internal static bool OdRazu { get => Get("odrazu", "1") == "1"; set => Put("odrazu", value ? "1" : "0"); }
        internal static bool Obrazy { get => Get("obrazy", "1") == "1"; set => Put("obrazy", value ? "1" : "0"); }
        internal static bool Zminimalizowany { get => Get("zminimalizowany", "1") == "1"; set => Put("zminimalizowany", value ? "1" : "0"); }
        internal static bool Dymki { get => Get("dymki", "1") == "1"; set => Put("dymki", value ? "1" : "0"); }
        internal static string Id { get { var i = Get("id", null); if (i == null) { i = Guid.NewGuid().ToString("N"); Put("id", i); } return i; } }
    }

    // nasłuch schowka Windows i skrót Ctrl+Shift+V (ukryte okno)
    sealed class Nasluch : System.Windows.Forms.NativeWindow
    {
        [DllImport("user32.dll")] static extern bool AddClipboardFormatListener(IntPtr h);
        [DllImport("user32.dll")] static extern bool RegisterHotKey(IntPtr h, int id, uint mod, uint vk);
        readonly Action onClip, onHot;
        internal readonly bool SkrotOk;
        internal Nasluch(Action clip, Action hot)
        {
            onClip = clip; onHot = hot; CreateHandle(new System.Windows.Forms.CreateParams { Parent = (IntPtr)(-3) });   // okno tylko do komunikatów
            AddClipboardFormatListener(Handle);
            SkrotOk = RegisterHotKey(Handle, 1, 0x0002 | 0x0004 | 0x4000, 0x56);   // Ctrl+Shift+V (bez powtarzania)
        }
        protected override void WndProc(ref System.Windows.Forms.Message m)
        {
            if (m.Msg == 0x031D) onClip?.Invoke(); else if (m.Msg == 0x0312) onHot?.Invoke();
            base.WndProc(ref m);
        }
    }
}
