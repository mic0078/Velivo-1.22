using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Runtime.CompilerServices;
using System.Text;
using System.Threading;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Threading;
using Microsoft.Win32;
using static Velivo.Jezyk;

namespace VelivoOrbit
{
    // 🔔 powiadomienia programów z Windows. Zwykły program może je czytać tylko przez odpytywanie, więc raz na dwie sekundy, w osobnym wątku. Treść jest wyłącznie w pamięci, nic nie idzie na dysk
    static class PowiadomieniaWindows
    {
        internal sealed class Surowe { internal uint Id; internal string App = "", Nazwa = "", Tytul = "", Tresc = ""; internal DateTime Czas; }
        // null = Windows nie pozwala albo nie umie; w próbach podstawiane
        internal static Func<List<Surowe>> Czytaj = CzytajWindows; internal static Action<uint> Usun = UsunWindows; internal static int Co = 2000;
        static Thread watek; static volatile bool koniec;
        internal static void Start(Action<List<Surowe>> wynik)
        {
            if (watek != null) return; koniec = false; watek = new Thread(() => { bool zgloszone = false; while (!koniec) { List<Surowe> l = null; try { l = Czytaj(); } catch (Exception ex) { if (!zgloszone) { zgloszone = true; Dziennik.Blad(ex, "powiadomienia"); } } if (koniec) return; wynik(l); Thread.Sleep(l == null ? Math.Max(Co, 15 * Co) : Co); } }) { IsBackground = true, Name = "Velivo-powiadomienia", Priority = ThreadPriority.BelowNormal }; watek.SetApartmentState(ApartmentState.MTA); watek.Start();
        }
        internal static void Koniec() { koniec = true; watek = null; }
        // pytanie Windows o zgodę musi wyjść z wątku okna; pada najwyżej raz, potem Windows pamięta odpowiedź
        [MethodImpl(MethodImplOptions.NoInlining)] static void ZapytajWindows() { var l = Windows.UI.Notifications.Management.UserNotificationListener.Current; if (l.GetAccessStatus() == Windows.UI.Notifications.Management.UserNotificationListenerAccessStatus.Unspecified) { var _ = l.RequestAccessAsync(); } }
        internal static void Zapytaj() { try { ZapytajWindows(); } catch (Exception ex) { Dziennik.Blad(ex, "zgoda na powiadomienia"); } }
        static T Czekaj<T>(Windows.Foundation.IAsyncOperation<T> o) { for (int i = 0; i < 100 && o.Status == Windows.Foundation.AsyncStatus.Started; i++) Thread.Sleep(20); return o.Status == Windows.Foundation.AsyncStatus.Completed ? o.GetResults() : default(T); }
        [MethodImpl(MethodImplOptions.NoInlining)]
        static List<Surowe> CzytajWindows()
        {
            var li = Windows.UI.Notifications.Management.UserNotificationListener.Current; if (li.GetAccessStatus() != Windows.UI.Notifications.Management.UserNotificationListenerAccessStatus.Allowed) return null;
            var w = Czekaj(li.GetNotificationsAsync(Windows.UI.Notifications.NotificationKinds.Toast)); if (w == null) return null; var l = new List<Surowe>();
            foreach (var n in w)
            {
                try
                {
                    var s = new Surowe { Id = n.Id, Czas = n.CreationTime.LocalDateTime }; try { s.App = n.AppInfo.AppUserModelId ?? ""; s.Nazwa = n.AppInfo.DisplayInfo.DisplayName ?? ""; } catch (Exception ex) when (ex is System.Runtime.InteropServices.COMException || ex is NullReferenceException || ex is NotImplementedException) { }   // program już odinstalowany
                    var b = n.Notification.Visual.GetBinding(Windows.UI.Notifications.KnownNotificationBindings.ToastGeneric) ?? n.Notification.Visual.Bindings.FirstOrDefault(); var t = b?.GetTextElements().Select(x => x.Text?.Trim()).Where(x => !string.IsNullOrEmpty(x)).ToList() ?? new List<string>(); if (t.Count == 0) { if (s.App == "") continue; t.Add(Tr("nowe powiadomienie")); }   // starszy wygląd albo sam obrazek też jest powiadomieniem
                    s.Tytul = t[0]; s.Tresc = string.Join(" · ", t.Skip(1)).Replace("\r", "").Replace('\n', ' '); l.Add(s);
                }
                catch (System.Runtime.InteropServices.COMException) { }   // zniknęło w trakcie czytania
            }
            return l;
        }
        static void UsunWindows(uint id) => ThreadPool.QueueUserWorkItem(_ => { try { UsunJedno(id); } catch (Exception ex) { Dziennik.Blad(ex, "usuwanie powiadomienia"); } });
        [MethodImpl(MethodImplOptions.NoInlining)] static void UsunJedno(uint id) => Windows.UI.Notifications.Management.UserNotificationListener.Current.RemoveNotification(id);
    }

    // dymki Windows wyłączane tylko tym programom, których powiadomienia Orbit już widział i sam pokazuje. Co było wcześniej, jest zapisane i wraca przy zamykaniu Orbita, przy odinstalowaniu i po awarii
    static class DymkiWindows
    {
        internal static string Klucz = @"Software\Microsoft\Windows\CurrentVersion\Notifications\Settings", Plik = Path.Combine(Dziennik.Folder, "dymki.txt"); static Dictionary<string, string> zmienione;
        static Dictionary<string, string> Zmienione { get { if (zmienione != null) return zmienione; zmienione = new Dictionary<string, string>(); try { if (File.Exists(Plik)) foreach (var w in File.ReadAllLines(Plik, Encoding.UTF8)) { int i = w.LastIndexOf('\t'); if (i > 0) zmienione[w.Substring(0, i)] = w.Substring(i + 1); } } catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException) { Dziennik.Blad(ex, "dymki"); } return zmienione; } }
        static bool Zapisz() { try { if (Zmienione.Count == 0) { File.Delete(Plik); return true; } Directory.CreateDirectory(Path.GetDirectoryName(Plik)); File.WriteAllLines(Plik, Zmienione.Select(x => x.Key + "\t" + x.Value), Encoding.UTF8); return true; } catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException) { Dziennik.Blad(ex, "dymki"); return false; } }
        // o zdrowiu ma mówić zawsze sam Windows, od razu i niezależnie od Orbita: tych dymków nie wyłączamy i nie ucisza ich „Nie przeszkadzaj” (właściciel 2026-12-27, Glucose Monitor)
        internal static bool Nietykalne(string app, string nazwa, string tytul) => new[] { app, nazwa, tytul }.Any(x => x.IndexOf("glucose", StringComparison.OrdinalIgnoreCase) >= 0 || x.IndexOf("glukoz", StringComparison.OrdinalIgnoreCase) >= 0);
        // paczka ze sklepu nie może wyłączyć dymka Windows, więc pokazuje Windows, a Orbit tylko zbiera; inaczej każde byłoby dwa razy
        internal static bool Mozna => Paczka.Rodzina() == null;
        internal static bool Nasz(string app) => Zmienione.ContainsKey(app);
        // false = użytkownik sam wyłączył dymki temu programowi, więc Orbit też ich nie pokazuje
        internal static bool Chciane(string app) { if (Nasz(app)) return true; try { using (var k = Registry.CurrentUser.OpenSubKey(Klucz + "\\" + app)) return !(k?.GetValue("ShowBanner") is int v && v == 0); } catch (Exception ex) when (ex is IOException || ex is System.Security.SecurityException || ex is UnauthorizedAccessException) { return true; } }
        internal static void Wylacz(string app)
        {
            if (app == "" || Nasz(app)) return;
            try { using (var k = Registry.CurrentUser.CreateSubKey(Klucz + "\\" + app)) { var b = k.GetValue("ShowBanner"); if (b is int v && v == 0) return; Zmienione[app] = b?.ToString() ?? "-"; if (!Zapisz()) { Zmienione.Remove(app); return; } k.SetValue("ShowBanner", 0, RegistryValueKind.DWord); } }   // najpierw zapis, potem zmiana: po awarii wiadomo, co przywrócić
            catch (Exception ex) when (ex is IOException || ex is System.Security.SecurityException || ex is UnauthorizedAccessException || ex is ArgumentException) { Dziennik.Blad(ex, "dymki"); }
        }
        internal static void Przywroc(string app = null)
        {
            if (Zmienione.Count == 0) return; foreach (var x in Zmienione.Where(x => app == null || x.Key == app).ToList())
                try { using (var k = Registry.CurrentUser.OpenSubKey(Klucz + "\\" + x.Key, true)) { if (k != null && k.GetValue("ShowBanner") is int v && v == 0) { if (int.TryParse(x.Value, out int bylo)) k.SetValue("ShowBanner", bylo, RegistryValueKind.DWord); else k.DeleteValue("ShowBanner", false); } } Zmienione.Remove(x.Key); }   // zmieniona w międzyczasie przez użytkownika zostaje jego
                catch (Exception ex) when (ex is IOException || ex is System.Security.SecurityException || ex is UnauthorizedAccessException) { Dziennik.Blad(ex, "dymki"); }
            Zapisz();
        }
    }

    sealed partial class Okno
    {
        internal const string ZnakDzwonka = "M6,17 V11 A6,6 0 0 1 18,11 V17 L20,19 H4 Z M10,21.5 H14 M12,5 V3"; const int NajPowiadomien = 100, NaStronie = 6;
        // Id z Windows albo 0, gdy to ostrzeżenie Orbita
        internal sealed class Powiadomienie { internal uint Id; internal Rzecz R; internal ImageSource Obraz; internal string Plik, App = "", Program, Tytul, Tresc, Znak, Guzik, Klucz; internal uint Barwa = Ziel; internal DateTime Czas; internal bool Nowe; internal Action A; }
        internal readonly List<Powiadomienie> Skrzynka = new List<Powiadomienie>(); HashSet<uint> widzianeP; int stronaP; bool listaP, azP, brakZgody;
        // pod zwykłym pulpitem i przy programach w zwykłych oknach meldunku nie byłoby widać, więc pokazuje Windows
        bool OrbitPokazuje => DymkiWindows.Mozna && U.Powiadomienia == 0 && przestrzen != null && !naPulpicieW;
        internal int Nieprzeczytane => Skrzynka.Count(x => x.Nowe);

        void StartPowiadomien()
        {
            if (U.Powiadomienia != 0) DymkiWindows.Przywroc(); PowiadomieniaWindows.Zapytaj(); PowiadomieniaWindows.Start(l => Dispatcher.BeginInvoke(DispatcherPriority.Background, new Action(() => { if (!zamyka) try { Przyszly(l); } catch (Exception ex) { Dziennik.Blad(ex, "powiadomienia"); } })));
        }
        internal void KoniecPowiadomien() { PowiadomieniaWindows.Koniec(); DymkiWindows.Przywroc(); }
        internal void Przyszly(List<PowiadomieniaWindows.Surowe> l)
        {
            // odmowa albo błąd: Orbit nie może niczego zabierać Windowsowi, bo powiadomienia by zginęły
            if (l == null) { if (!brakZgody) { brakZgody = true; DymkiWindows.Przywroc(); if (listaP) RysujPowiadomienia(); } return; } brakZgody = false; bool pierwszy = widzianeP == null, zmiana = false; if (pierwszy) widzianeP = new HashSet<uint>();
            foreach (var s in l.Where(x => !widzianeP.Contains(x.Id)).OrderBy(x => x.Czas))
            {
                var r = RzeczPowiadomienia(s.App, s.Nazwa); var p = new Powiadomienie { Id = s.Id, App = s.App, Program = s.Nazwa != "" ? s.Nazwa : r != null ? Krotka(r.Nazwa) : Tr("Program"), Tytul = s.Tytul, Tresc = s.Tresc, Czas = s.Czas, Nowe = !pierwszy, Znak = ZnakDzwonka, Barwa = 0xFF8FB4FF, R = r }; if (r != null) p.A = () => Otworz(r, Srodek()); else if (s.App.Contains("!")) p.A = () => Puszczaj(@"shell:AppsFolder\" + s.App, p.Program, false); if (p.A != null) p.Guzik = "Otwórz"; bool zrzut = Zrzuty.Jest(s.App); if (zrzut) { var ogolnie = p.A; p.A = () => PokazZrzut(p, ogolnie); }
                DoSkrzynki(p); zmiana = true;
                // film albo gra na całym ekranie: Windows wtedy milczy, więc bez skupienia mówi Orbit, także o programach, które zwykle zostawia Windowsowi; o zdrowiu mówi zawsze
                bool zdrowie = DymkiWindows.Nietykalne(s.App, s.Nazwa, s.Tytul); if (!pierwszy && !zrzut && (zdrowie || U.NadWszystkim && !Cisza) && NaPelnym()) { Zapowiedz(p, zdrowie); continue; }
                if (pierwszy || !OrbitPokazuje || s.App == "" || zdrowie) { if (zrzut) ZrzutZDysku(p, null); continue; }
                // zrzut programem Windows: zamiast jego dymka to samo okienko, co po zdjęciu zrobionym Orbitem (właściciel 2026-12-28)
                if (zrzut) { bool chce = DymkiWindows.Chciane(s.App); DymkiWindows.Wylacz(s.App); ZrzutZDysku(p, chce && !Cisza ? o => PodgladZrzutu(p, o) : (Action<ImageSource>)null); continue; }
                // pierwszy raz pokazał je jeszcze Windows, więc Orbit nie powtarza; od następnego pokazuje tylko Orbit
                bool nasz = DymkiWindows.Nasz(s.App), chciane = DymkiWindows.Chciane(s.App); if (chciane) DymkiWindows.Wylacz(s.App); if (nasz && chciane && !Cisza) Zapowiedz(p);
            }
            // znikło z Windows = przeczytane w samym programie
            var sa = new HashSet<uint>(l.Select(x => x.Id)); foreach (var p in Skrzynka) if (p.Id != 0 && p.Nowe && !sa.Contains(p.Id)) { p.Nowe = false; zmiana = true; } widzianeP = sa; if (pierwszy) DymekZrzutu(); if (zmiana) SkrzynkaZmieniona();
        }
        // zrzut z Win+Shift+S: samo „Otwórz” pokazywało puste Narzędzie Wycinanie, bo obraz zna tylko dymek Windows. Orbit znajduje go tam, gdzie Windows go zapisał (właściciel 2026-12-28)
        // dymek Wycinania milknie z góry, bo inaczej pierwszy zrzut pokazałyby oba programy
        void DymekZrzutu() { if (widzianeP != null && !brakZgody && OrbitPokazuje) DymkiWindows.Wylacz(Zrzuty.Wycinanie); }
        void ZrzutZDysku(Powiadomienie p, Action<ImageSource> pokaz)
        {
            ThreadPool.QueueUserWorkItem(_ =>
            {
                string f = null; ImageSource i = null, duzy = null; try { for (int n = 0; (f = Zrzuty.Znajdz(p.Czas)) == null && n < 8 && (DateTime.Now - p.Czas).TotalSeconds < 30; n++) Thread.Sleep(250); if (f != null && !FilmTla.ToFilm(Path.GetExtension(f).ToLowerInvariant())) { i = Zdjecie(f, 160); if (pokaz != null) duzy = Zdjecie(f, 900); } } catch (Exception ex) { Dziennik.Blad(ex, "zrzut ekranu"); }   // plik może się jeszcze zapisywać; bez miniatury i tak wiadomo, gdzie jest
                Dispatcher.BeginInvoke(new Action(() => { if (f != null) { p.Plik = f; p.Obraz = i; p.Tytul = Tr(FilmTla.ToFilm(Path.GetExtension(f).ToLowerInvariant()) ? "Nagranie ekranu gotowe" : "Zrzut ekranu gotowy"); p.Tresc = Path.GetFileName(f); p.Guzik = "Zobacz"; SkrzynkaZmieniona(); } pokaz?.Invoke(duzy); }));
            });
        }
        internal static Func<System.Windows.Media.Imaging.BitmapSource> ZeSchowka = () => { var o = Clipboard.ContainsImage() ? Clipboard.GetImage() : null; if (o == null) return null; var b = new System.Windows.Media.Imaging.FormatConvertedBitmap(o, PixelFormats.Bgr32, null, 0); b.Freeze(); return b; };   // w próbach podstawiane
        void PodgladZrzutu(Powiadomienie p, ImageSource obraz)
        {
            var f = p.Plik; if (f != null && (obraz != null || FilmTla.ToFilm(Path.GetExtension(f).ToLowerInvariant()))) { PokazPodglad(f, obraz as System.Windows.Media.Imaging.BitmapSource, Path.GetFileName(f)); Przeczytane(p); return; }
            // zapisywanie zrzutów wyłączone w Windows: obraz jest tylko w schowku, więc do okienka idzie jedna robocza kopia, zawsze ta sama
            System.Windows.Media.Imaging.BitmapSource b = null; if (f == null) try { b = ZeSchowka(); } catch (Exception ex) when (ex is System.Runtime.InteropServices.ExternalException || ex is ArgumentException || ex is InvalidOperationException) { Dziennik.Blad(ex, "zrzut ekranu"); }
            void Meldunek() => Melduj(Meldunki.Nowe, p.Tytul, p.Tresc, p.A == null ? null : Tr(p.Guzik), () => { Przeczytane(p); p.A(); }, IkonaPowiadomienia(p)); if (b == null) { Meldunek(); return; }
            ThreadPool.QueueUserWorkItem(_ =>
            {
                string k = null; try { var r = Path.Combine(Dziennik.Folder, Tr("Zrzut ekranu") + ".png"); File.Delete(r); using (var s = new FileStream(r, FileMode.CreateNew)) { var e = new System.Windows.Media.Imaging.PngBitmapEncoder(); e.Frames.Add(System.Windows.Media.Imaging.BitmapFrame.Create(b)); e.Save(s); } k = r; } catch (Exception ex) { Dziennik.Blad(ex, "zrzut ekranu"); }
                Dispatcher.BeginInvoke(new Action(() => { if (k == null) { Meldunek(); return; } PokazPodglad(k, b, Tr("Jest w schowku. Windows nie zapisuje zrzutów w plikach")); Przeczytane(p); }));
            });
        }
        void PokazZrzut(Powiadomienie p, Action ogolnie)
        {
            var f = p.Plik; if (f != null && !File.Exists(f)) { Powiedz(Tr("Tego pliku już tu nie ma. Mógł zostać przeniesiony albo usunięty, zajrzyj do czarnej dziury")); return; }
            // bez zapisywania w Windows zrzut jest tylko w schowku, więc zapisujemy go dopiero, gdy ktoś chce go zobaczyć
            if (f == null && Skrzynka.FirstOrDefault(x => Zrzuty.Jest(x.App)) == p) try { var b = ZeSchowka(); if (b != null) p.Plik = f = ZapiszZdjecie(b, Environment.GetFolderPath(Environment.SpecialFolder.MyPictures), Tr("Zrzut ekranu"), p.Czas); } catch (Exception ex) when (ex is System.Runtime.InteropServices.ExternalException || ex is IOException || ex is UnauthorizedAccessException || ex is ArgumentException || ex is NotSupportedException) { Dziennik.Blad(ex, "zrzut ekranu"); }
            if (f == null) { ogolnie?.Invoke(); return; } if (!WidacKosmos) DoKregow(); Zobacz(new Rzecz { Id = f.ToLowerInvariant(), Nazwa = Path.GetFileName(f), Otworz = f, Dom = "pliki" });
        }
        void Zapowiedz(Powiadomienie p, bool wazne = false) => Melduj(Meldunki.Nowe, p.Program + ": " + p.Tytul, p.Tresc, p.A == null ? null : Tr("Otwórz"), p.A == null ? (Action)null : () => { Przeczytane(p); p.A(); }, IkonaPowiadomienia(p), wazne: wazne);
        void DoSkrzynki(Powiadomienie p) { Skrzynka.Insert(0, p); while (Skrzynka.Count > NajPowiadomien) Skrzynka.RemoveAt(Skrzynka.Count - 1); }
        void SkrzynkaZmieniona() { OznaczWiadomosci(); dolny.Dzwonek(); listwa?.Dzwonek(); foreach (var e in ekrany) e.Dzwonek(); if (listaP && nakladka.Visibility == Visibility.Visible) RysujPowiadomienia(); }
        void Przeczytane(Powiadomienie p) { if (!p.Nowe) return; p.Nowe = false; SkrzynkaZmieniona(); }
        // program z ikoną przy zegarze przedstawia się Windowsowi numerem, a nie sobą, więc szukamy go też po nazwie
        Rzecz RzeczPowiadomienia(string app, string nazwa) => Wszystko.FirstOrDefault(x => x.Aumid != null && x.Aumid.Equals(app, StringComparison.OrdinalIgnoreCase)) ?? (nazwa == "" ? null : Wszystko.FirstOrDefault(x => x.Program && Krotka(x.Nazwa).Equals(nazwa, StringComparison.CurrentCultureIgnoreCase)));
        ImageSource IkonaPowiadomienia(Powiadomienie p) => p.Obraz ?? p.R?.Ikona ?? PanelWindows.Obraz(p.Znak, p.Barwa);

        internal void OtworzPowiadomienia()
        {
            if (!WidacKosmos) DoKregow(); DymekSwiata.Zamknij(); if (listaP && nakladka.Visibility == Visibility.Visible) { ZamknijNakladke(); return; } PowiadomieniaWindows.Zapytaj(); Dzwiek.Graj("menu"); Nakladka(); listaP = true; stronaP = 0; RysujPowiadomienia(); PierwszyRaz("powiadomienia");
            poZamknieciu = () => { listaP = false; foreach (var p in Skrzynka) p.Nowe = false; SkrzynkaZmieniona(); };   // obejrzane = przeczytane
        }
        void RysujPowiadomienia()
        {
            const double W = 1100, H = 800; nakladka.Children.Clear(); var kap = Kapsula(new Size(W, H), true); var c = new Canvas(); kap.Children.Add(c); void Na(FrameworkElement e, double x, double y, bool zPrawej = false) { if (zPrawej) Canvas.SetRight(e, x); else Canvas.SetLeft(e, x); Canvas.SetTop(e, y); c.Children.Add(e); } c.Width = W; c.Height = H;
            var ty = NapisOkna(Tr("Powiadomienia"), 36, true, Kolo.Mieta, 0); ty.Measure(new Size(900, 100)); Na(ty, 42, 20); int n = Nieprzeczytane; Na(NapisOkna(n == 0 ? Tr("wszystko przeczytane") : Tr("nieprzeczytane: ") + n, 18, false, Kolo.Szary, 0), 42 + ty.DesiredSize.Width + 20, 38); var zam = ZamknijOkno(); Na(zam, 36, 24, true);
            Button P(string t, Action a, bool wybrany, string opis = null) { var b = Przycisk(t, 15, a, wybrany); b.Height = 42; if (opis != null) b.ToolTip = Listwa.Dymek(opis); return b; } StackPanel Rzad(params UIElement[] e) { var s = new StackPanel { Orientation = Orientation.Horizontal }; foreach (var x in e.Where(x => x != null)) { if (s.Children.Count > 0) ((FrameworkElement)x).Margin = new Thickness(10, 0, 0, 0); s.Children.Add(x); } return s; }
            var sort = Rzad(P(Tr("Najnowsze"), () => { azP = false; stronaP = 0; RysujPowiadomienia(); }, !azP), P(Tr("Program A–Z"), () => { azP = true; stronaP = 0; RysujPowiadomienia(); }, azP)); Na(sort, 42, 92); if (Skrzynka.Count > 0) Na(P(Tr("Wyczyść wszystkie"), () => { foreach (var p in Skrzynka.Where(x => x.Id != 0)) PowiadomieniaWindows.Usun(p.Id); Skrzynka.Clear(); stronaP = 0; SkrzynkaZmieniona(); }, false), 42, 92, true);
            var l = (azP ? Skrzynka.OrderBy(x => x.Program, StringComparer.CurrentCultureIgnoreCase).ThenByDescending(x => x.Czas) : Skrzynka.OrderByDescending(x => x.Czas)).ToList(); int stron = Math.Max(1, (l.Count + NaStronie - 1) / NaStronie); stronaP = Math.Max(0, Math.Min(stronaP, stron - 1));
            if (stron > 1)
            {
                void Dodaj(FrameworkElement e, double lewy) { e.Margin = new Thickness(lewy, 0, 0, 0); sort.Children.Add(e); }
                Dodaj(P("‹  " + Tr("Nowsze"), () => { stronaP--; RysujPowiadomienia(); }, false).Czynny(stronaP > 0), 34); Dodaj(NapisOkna(stronaP + 1 + Tr(" z ") + stron, 15, false, Kolo.Szary, 0).Srodkiem(), 12); Dodaj(P(Tr("Starsze") + "  ›", () => { stronaP++; RysujPowiadomienia(); }, false).Czynny(stronaP < stron - 1), 12);
            }
            if (l.Count == 0) { var g = new Grid { Width = W - 84, Height = 400 }; var t = NapisOkna(Tr(brakZgody ? "Windows nie pozwala Orbitowi czytać powiadomień programów, więc pokazuje je po staremu.\nTutaj zobaczysz ostrzeżenia o komputerze." : "Nic nie czeka. Nowe powiadomienia pojawią się tutaj"), 20, false, Kolo.Szary, 700); t.TextAlignment = TextAlignment.Center; t.HorizontalAlignment = HorizontalAlignment.Center; t.VerticalAlignment = VerticalAlignment.Center; g.Children.Add(t); Na(g, 42, 170); if (brakZgody) { var b = P(Tr("Zmień w Windows"), () => { ZamknijNakladke(); Strona("privacy-notifications"); }, true); var gb = new Grid { Width = W - 84 }; b.HorizontalAlignment = HorizontalAlignment.Center; gb.Children.Add(b); Na(gb, 42, 440); } }
            int i = 0; foreach (var p in l.Skip(stronaP * NaStronie).Take(NaStronie))
            {
                var w = new Grid { Width = W - 84, Height = 78 }; w.Children.Add(new Border { CornerRadius = new CornerRadius(24), Background = Kolo.Wiersz, BorderBrush = p.Nowe ? Zloty : Kolo.Linia, BorderThickness = new Thickness(1) }); var pr = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 0, 16, 0) };
                var kto = new StackPanel { Width = 170, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 0, 14, 0) }; TextBlock K(string x, Brush b) { var q = Kolo.T(x, 14, FontWeights.Normal, b); q.TextAlignment = TextAlignment.Right; q.HorizontalAlignment = HorizontalAlignment.Right; q.TextWrapping = TextWrapping.NoWrap; return q; } kto.Children.Add(new Przewijany(K(p.Program, Kolo.Mieta), 170) { HorizontalAlignment = HorizontalAlignment.Right }); kto.Children.Add(K(p.Czas.Date == DateTime.Today ? p.Czas.ToString("HH:mm") : p.Czas.ToString("d MMM, HH:mm", Ku), Kolo.Szary)); pr.Children.Add(kto);
                if (p.A != null) { var b = P(Tr(p.Guzik), () => { ZamknijNakladke(); p.A(); }, false); b.Height = 36; pr.Children.Add(b); } var x1 = new Kolo(36, Kolo.TloProgram, Kolo.Linia) { Margin = new Thickness(10, 0, 0, 0) }; x1.Sama(PanelWindows.Obraz("M7,7 L17,17 M17,7 L7,17", 0xFFB5A6FF), Tr("Usuń z listy"), 18); x1.ToolTip = Listwa.Dymek(Tr("Usuń z listy")); x1.Click += (s, e) => { if (p.Id != 0) PowiadomieniaWindows.Usun(p.Id); Skrzynka.Remove(p); SkrzynkaZmieniona(); }; pr.Children.Add(x1); w.Children.Add(pr); pr.Measure(new Size(double.PositiveInfinity, double.PositiveInfinity));
                w.Children.Add(new Image { Source = IkonaPowiadomienia(p), Width = 38, Height = 38, HorizontalAlignment = HorizontalAlignment.Left, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(20, 0, 0, 0) }); double wolne = W - 84 - 76 - pr.DesiredSize.Width - 30; var op = new StackPanel { Width = wolne, HorizontalAlignment = HorizontalAlignment.Left, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(76, 0, 0, 0) }; Przewijany L(string x, double pt, FontWeight g, Brush b) { var q = Kolo.T(x, pt, g, b); q.TextAlignment = TextAlignment.Left; q.HorizontalAlignment = HorizontalAlignment.Left; q.TextWrapping = TextWrapping.NoWrap; return new Przewijany(q, wolne) { HorizontalAlignment = HorizontalAlignment.Left }; }
                op.Children.Add(L(p.Tytul, 18, FontWeights.Bold, Kolo.Napis)); if (p.Tresc != "") op.Children.Add(L(p.Tresc, 14.5, FontWeights.Normal, Kolo.Szary)); w.Children.Add(op); w.ToolTip = Listwa.Dymek(p.Tytul + (p.Tresc == "" ? "" : "\n" + p.Tresc)); System.Windows.Automation.AutomationProperties.SetName(w, p.Program + ". " + p.Tytul + ". " + p.Tresc); Na(w, 42, 152 + i++ * 86);
            }
            if (!DymkiWindows.Mozna) Na(Rzad(NapisOkna(Tr("Nowe pokazuje:"), 16, true, Kolo.Napis, 0).Srodkiem(), P("Windows", () => { ZamknijNakladke(); Strona("notifications"); }, true, Tr("Nowe pokazuje Windows, a Orbit zbiera je tutaj") + "\n" + Tr("Kliknij, żeby zmienić je w Windows"))), 42, 716);
            else Na(Rzad(NapisOkna(Tr("Nowe pokazuje:"), 16, true, Kolo.Napis, 0).Srodkiem(), P("Orbit", () => KtoPokazuje(0), U.Powiadomienia == 0, Tr("Powiadomienia programów wysuwają się u góry ekranu jako meldunki Orbita")), P("Windows", () => KtoPokazuje(1), U.Powiadomienia != 0, Tr("Powiadomienia pokazują się w rogu, jak zawsze w Windows"))), 42, 716);
            Na(Rzad(P(Tr("Skupienie"), () => { U.Skupienie = !U.Skupienie; Zapisz(); RysujPowiadomienia(); }, U.Skupienie, Tr("Gdy gra, film albo program zajmuje cały ekran, nic się nie wysuwa i nic nie dzwoni. Wszystko czeka na liście. Alarmy i Glucose Monitor odzywają się zawsze")), P(Tr("Zawsze na wierzchu"), () => { U.NadWszystkim = !U.NadWszystkim; Zapisz(); RysujPowiadomienia(); }, U.NadWszystkim, Tr("Powiadomienia wysuwają się także, gdy Orbit jest schowany. Nad grą i filmem na pełnym ekranie tylko przy wyłączonym Skupieniu")), DymkiWindows.Mozna ? P(Tr("Nie przeszkadzaj"), () => { U.NiePrzeszkadzaj = !U.NiePrzeszkadzaj; Zapisz(); RysujPowiadomienia(); }, U.NiePrzeszkadzaj, Tr("Powiadomienia programów zbierają się tylko na liście. Ostrzeżenia o komputerze widać dalej")) : null, P(Tr("Ostrzeżenia: ") + Tr(U.Ostrzezenia ? "włączone" : "wyłączone"), () => { PrzelaczOstrzezenia(); RysujPowiadomienia(); }, U.Ostrzezenia, Tr("Mało miejsca, słaba bateria, brak internetu, program nie odpowiada, podłączony dysk"))), 42, 716, true);
            NaSrodek(kap, W, H); zam.Focus();
        }
        void KtoPokazuje(int kto) { U.Powiadomienia = kto; if (kto != 0) DymkiWindows.Przywroc(); else DymekZrzutu(); Zapisz(); if (listaP) RysujPowiadomienia(); }
    }

    // gdzie Narzędzie Wycinanie odkłada zrzuty i nagrania ekranu
    static class Zrzuty
    {
        internal static Func<string[]> Gdzie = () => { var l = new List<string> { Foldery.Rozwin("{b7bede81-df94-4682-a7d8-57a52620b86f}") }; var fi = Environment.GetFolderPath(Environment.SpecialFolder.MyVideos); if (Directory.Exists(fi)) l.AddRange(Directory.GetDirectories(fi)); return l.ToArray(); };
        internal const string Wycinanie = "Microsoft.ScreenSketch_8wekyb3d8bbwe!App";
        internal static bool Jest(string app) => app.IndexOf("ScreenSketch", StringComparison.OrdinalIgnoreCase) >= 0;
        // najnowszy obraz albo nagranie z tej chwili; starszego nigdy, bo byłby to cudzy zrzut
        internal static string Znajdz(DateTime kiedy) => Gdzie().Where(Directory.Exists).SelectMany(x => new DirectoryInfo(x).EnumerateFiles()).Where(x => x.Length > 0 && (x.Extension.ToLowerInvariant() is var e && (e == ".png" || e == ".jpg" || e == ".jpeg" || e == ".gif" || e == ".mp4")) && Math.Abs((x.LastWriteTime - kiedy).TotalSeconds) < 20).OrderBy(x => Math.Abs((x.LastWriteTime - kiedy).TotalSeconds)).FirstOrDefault()?.FullName;
    }

    static class DoPowiadomien
    {
        internal static Button Czynny(this Button b, bool tak) { b.IsEnabled = tak; b.Opacity = tak ? 1 : 0.4; return b; }
        internal static TextBlock Srodkiem(this TextBlock t) { t.VerticalAlignment = VerticalAlignment.Center; return t; }
    }
}
