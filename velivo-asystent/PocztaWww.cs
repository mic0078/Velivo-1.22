using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using static VelivoAsystent.Jezyk;

namespace VelivoAsystent
{
    // 📧 poczta w przeglądarce, bez haseł: Asystent otwiera skrzynkę dostawcy (użytkownik jest tam zalogowany po swojemu - hasłem, SMS-em, kluczem),
    // czyta otwarty list z ekranu (Gmail, Outlook.com; inne poczty - tekst pod myszą) i przełącza listy. Konta z hasłem (Poczta.cs) - dodatek dla chętnych.
    partial class App
    {
        [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern int GetWindowText(IntPtr h, StringBuilder s, int n);

        static readonly (string nazwa, string url)[] Dostawcy =
        {
            ("Gmail", "https://mail.google.com/mail/u/0/#inbox"), ("Outlook.com / Hotmail", "https://outlook.live.com/mail/0/inbox"),
            ("Onet Poczta", "https://poczta.onet.pl"), ("WP Poczta", "https://poczta.wp.pl"), ("o2 Poczta", "https://poczta.o2.pl"),
            ("Interia Poczta", "https://poczta.interia.pl"), ("iCloud Mail", "https://www.icloud.com/mail"), ("Yahoo Mail", "https://mail.yahoo.com"),
        };

        // „otwórz pocztę”, kafelek 📧: zawsze jedna droga - skrzynka w przeglądarce, tak jak zawsze ją widzisz (właściciel 2026-12-22: prosto dla mamy);
        // konto z hasłem tylko podpowiada, która to poczta. Własne okno listu zostaje głosem: „pokaż ostatni list”
        void OtworzPoczte() => PocztaWPrzegladarce(KontaPoczty().Count > 0 ? KontaPoczty()[0].Adres : null);

        void PocztaWPrzegladarce(string adres)
        {
            var url = Ust("poczta-www") ?? PocztaWww(adres);
            if (url == null) { WybierzPoczte(); return; }
            Dymek(T("Otwieram pocztę. Gdy otworzysz list, powiedz: przeczytaj. Następny list: powiedz następny."), false, true);
            Otworz(url, T("Poczta"));
        }

        // 📧 która poczta jest Twoja: najpierw adresy znalezione na tym komputerze, potem znane poczty; konto z hasłem - dla zaawansowanych
        void WybierzPoczte()
        {
            var o = new Window { Title = T("📧 Która poczta jest Twoja?"), Owner = win, Width = 1120, Height = 630, ResizeMode = ResizeMode.NoResize, WindowStartupLocation = WindowStartupLocation.CenterOwner, Background = Velivo.VelivoTlo.Tlo(), Foreground = Brushes.White, FontFamily = new FontFamily("Segoe UI"), FontSize = 19 };
            var sp = new StackPanel { Margin = new Thickness(28, 20, 28, 20) };
            sp.Children.Add(new TextBlock { Text = T("📧 Która poczta jest Twoja?"), FontSize = 26, FontWeight = FontWeights.SemiBold });
            sp.Children.Add(new TextBlock { Text = T("Asystent otworzy ją w przeglądarce – logujesz się tak jak zawsze (hasłem, SMS-em albo kluczem). Żadnych haseł w Asystencie. Otwarty list przeczyta, gdy powiesz: przeczytaj."), TextWrapping = TextWrapping.Wrap, FontSize = 15, Margin = new Thickness(0, 6, 0, 12), Foreground = Velivo.VelivoTlo.K(0xFF, 0xA9, 0xA3, 0xCC) });
            var kol = new System.Windows.Controls.Primitives.UniformGrid { Columns = 2 };
            void Dodaj(string tekst, string url)
            {
                var b = Szeroki(tekst, () => { Ust("poczta-www", url); o.Close(); OtworzPoczte(); });
                b.Margin = new Thickness(0, 0, 12, 10); b.ToolTip = url; kol.Children.Add(b);
            }
            var obecna = Ust("poczta-www");
            foreach (var k in ZnalezioneKonta()) { var u = PocztaWww(k.Adres); if (u != null) Dodaj((u == obecna ? "✓ " : "📧 ") + k.Adres, u); }
            foreach (var d in Dostawcy) Dodaj((d.url == obecna ? "✓ " : "🌐 ") + d.nazwa, d.url);
            var zaaw = Szeroki("🔑 " + T("Konto z hasłem (dla zaawansowanych)…"), () => { o.Close(); UstawPoczte(); });
            zaaw.Margin = new Thickness(0, 0, 12, 10); zaaw.ToolTip = T("Asystent sam sprawdza nowe listy (IMAP) – potrzebne hasło albo hasło aplikacji"); kol.Children.Add(zaaw);
            sp.Children.Add(new ScrollViewer { Content = kol, MaxHeight = 430, VerticalScrollBarVisibility = ScrollBarVisibility.Auto });
            o.Content = sp; o.KeyDown += (s, e) => { if (e.Key == Key.Escape) o.Close(); };
            o.ShowDialog();
        }

        // poczta w oknie, w którym był użytkownik (po tytule strony): "gmail", "outlook" albo null
        string PocztaWOknie()
        {
            if (poprzednie == IntPtr.Zero) return null;
            var sb = new StringBuilder(512); GetWindowText(poprzednie, sb, 512); var t = sb.ToString();
            return t.Contains("Gmail") ? "gmail" : Regex.IsMatch(t, @"\bOutlook\b") ? "outlook" : null;
        }

        static bool Klasa(AutomationElement e, string k) => (e.Cached.ClassName ?? "").Split(' ').Contains(k);

        // otwarty list ze strony (UI Automation, najwyżej 6 s): Gmail - temat, nadawca, treść ostatniej rozwiniętej wiadomości; Outlook.com - treść
        static Task<string> ListZEkranu(IntPtr okno, string rodzaj, bool calosc)
        {
            var zad = Task.Run(() =>
            {
                try
                {
                    var cr = new CacheRequest(); cr.Add(AutomationElement.ClassNameProperty); cr.Add(AutomationElement.NameProperty);
                    using (cr.Activate())
                    {
                        var dok = AutomationElement.FromHandle(okno).FindFirst(TreeScope.Descendants, new PropertyCondition(AutomationElement.ControlTypeProperty, ControlType.Document));
                        if (dok == null) return null;
                        var wsz = dok.FindAll(TreeScope.Descendants, System.Windows.Automation.Condition.TrueCondition).Cast<AutomationElement>().ToList();
                        AutomationElement tresc; string od = null, temat = null;
                        if (rodzaj == "gmail")
                        {
                            tresc = wsz.LastOrDefault(e => Klasa(e, "a3s"));
                            temat = wsz.FirstOrDefault(e => Klasa(e, "hP"))?.Cached.Name;
                            od = wsz.LastOrDefault(e => Klasa(e, "gD"))?.Cached.Name;
                        }
                        else tresc = wsz.LastOrDefault(e => { var n = e.Cached.Name ?? ""; return n == "Treść wiadomości" || n == "Message body"; });
                        if (tresc == null) return null;
                        var sb = new StringBuilder();
                        if (!string.IsNullOrWhiteSpace(od)) sb.Append(T("Od: ") + od + ". ");
                        if (!string.IsNullOrWhiteSpace(temat)) sb.Append(T("Temat: ") + temat + ". ");
                        if (calosc || sb.Length == 0)
                            foreach (AutomationElement x in tresc.FindAll(TreeScope.Descendants, new PropertyCondition(AutomationElement.ControlTypeProperty, ControlType.Text)))
                            { var n = x.Cached.Name; if (!string.IsNullOrWhiteSpace(n)) sb.Append(n.Trim()).Append(Regex.IsMatch(n.Trim(), @"[.!?:]$") ? " " : ". "); if (sb.Length > 20000) break; }
                        return sb.ToString();
                    }
                }
                catch (Exception ex) { Mowa.Dziennik("list z ekranu: " + ex.Message); return null; }
            });
            return Task.WhenAny(zad, Task.Delay(6000)).ContinueWith(x => zad.IsCompleted ? zad.Result : null);
        }

        // „przeczytaj” przy otwartej poczcie w przeglądarce; false = to nie poczta albo listu nie widać (wtedy zwykłe czytanie)
        async Task<bool> CzytajPoczte(bool calosc)
        {
            var rodzaj = PocztaWOknie(); if (rodzaj == null) return false;
            var t = await ListZEkranu(poprzednie, rodzaj, calosc);
            if (string.IsNullOrWhiteSpace(t)) { if (calosc) return false; Dymek(T("Nie widzę otwartego listu – kliknij list, potem powiedz: przeczytaj."), false, true); return true; }
            Dymek("📧 " + (t.Length > 160 ? t.Substring(0, 160) + "…" : t), false, false);
            Powiedz(calosc ? t : t + " " + T("Powiedz: przeczytaj, żebym przeczytał treść."));
            return true;
        }

        // „następny” / „poprzedni” w poczcie w przeglądarce: Gmail - przyciski Starsza / Nowsza, Outlook.com - Ctrl + . / Ctrl + , ; potem nadawca i temat na głos
        async void ListWww(bool nastepny)
        {
          try
          {
            var rodzaj = PocztaWOknie(); var h = poprzednie;
            bool ok = false;
            if (rodzaj == "gmail")
                ok = await Task.Run(() =>
                {
                    try
                    {
                        var dok = AutomationElement.FromHandle(h).FindFirst(TreeScope.Descendants, new PropertyCondition(AutomationElement.ControlTypeProperty, ControlType.Document));
                        var b = dok?.FindAll(TreeScope.Descendants, new PropertyCondition(AutomationElement.ControlTypeProperty, ControlType.Button)).Cast<AutomationElement>()
                            .FirstOrDefault(x => { var n = x.Current.Name ?? ""; return nastepny ? n.StartsWith("Starsz") || n.StartsWith("Older") : n.StartsWith("Nowsz") || n.StartsWith("Newer"); });
                        if (b == null || !b.Current.IsEnabled || !b.TryGetCurrentPattern(InvokePattern.Pattern, out var ip)) return false;
                        ((InvokePattern)ip).Invoke(); return true;
                    }
                    catch (Exception ex) { Mowa.Dziennik("list www: " + ex.Message); return false; }
                });
            else
            {
                SetForegroundWindow(h); await Task.Delay(150);
                keybd_event(0x11, 0, 0, UIntPtr.Zero); byte k = nastepny ? (byte)0xBE : (byte)0xBC; keybd_event(k, 0, 0, UIntPtr.Zero); keybd_event(k, 0, 2, UIntPtr.Zero); keybd_event(0x11, 0, 2, UIntPtr.Zero);
                ok = true;
            }
            if (!ok) { Dymek(nastepny ? T("Nie ma starszego listu – albo otwórz list, a potem powiedz: następny.") : T("Nie ma nowszego listu – albo otwórz list, a potem powiedz: poprzedni."), false, true); return; }
            await Task.Delay(1500);
            await CzytajPoczte(false);
          }
          catch (Exception ex) { Mowa.Dziennik("list www: " + ex.Message); }
        }
    }
}
