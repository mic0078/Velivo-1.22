// Velivo Echo Sync – okna dialogowe w wyglądzie Velivo (zamiast szarych okien Windows): pytania, usuwanie plików i zadania,
// decyzja o pozycjach skasowanych po drugiej stronie, archiwum kopii.
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;

namespace MojSync
{
    // okno pytania / informacji: treść, przyciski w kolorach Velivo, Enter = przycisk domyślny, Esc / ✕ = „anuluj”
    static class Dlg
    {
        internal static Window Nowe(Window owner, string tytul, double w, double h, bool rozmiar = false)
        {
            var o = new Window { Title = tytul, Width = w, Height = h, ShowInTaskbar = false, ResizeMode = rozmiar ? ResizeMode.CanResize : ResizeMode.NoResize, WindowStartupLocation = owner != null && owner.IsVisible ? WindowStartupLocation.CenterOwner : WindowStartupLocation.CenterScreen };
            if (owner != null && owner.IsVisible) o.Owner = owner;
            S.Okno(o);
            return o;
        }

        internal static int Pytaj(Window owner, string tresc, string tytul, string[] przyciski, int domyslny, int anuluj, Brush kolor = null)
        {
            int wynik = anuluj;
            var o = Nowe(owner, tytul, 560, 260);
            o.SizeToContent = SizeToContent.Height;
            var sp = new StackPanel { Margin = new Thickness(20, 18, 20, 16) };
            var t = S.Txt(tresc, 13.5, kolor ?? S.Tekst, false, true); t.MaxWidth = 520; sp.Children.Add(t);
            var rz = new WrapPanel { HorizontalAlignment = HorizontalAlignment.Right, Margin = new Thickness(0, 18, 0, 0) };
            for (int i = 0; i < przyciski.Length; i++)
            {
                int k = i; var b = S.Btn(przyciski[i], () => { wynik = k; o.Close(); }, null, i == domyslny && i != anuluj);
                b.Margin = new Thickness(8, 0, 0, 0); b.MinWidth = 96; if (i == domyslny) b.IsDefault = true; if (i == anuluj) b.IsCancel = true;
                rz.Children.Add(b);
            }
            sp.Children.Add(rz);
            o.Content = sp;
            o.ShowDialog();
            return wynik;
        }

        internal static void Info(Window owner, string tresc, string tytul = "Velivo Echo Sync") => Pytaj(owner, tresc, tytul, new[] { "OK" }, 0, 0);
    }

    public partial class Okno
    {
        // ---------- usuwanie zaznaczonych plików z listy (wybór strony)
        void DeleteSelectedFiles()
        {
            var acts = SelectedActions();
            var t = editing;
            if (acts.Count == 0 || t == null || busy) return;
            if (dirty) { Dlg.Info(this, Tr("Najpierw zapisz lub odrzuć zmiany w ustawieniach zadania.")); return; }
            var left = acts.Select(LeftPathOf).Where(PathExists).ToList();
            var right = acts.Select(RightPathOf).Where(PathExists).ToList();
            if (left.Count == 0 && right.Count == 0) { Dlg.Info(this, Tr("Zaznaczone pliki już nie istnieją na dysku. Kliknij „Analizuj”, aby odświeżyć listę.")); return; }
            string modeText = t.DeleteMode == DeleteMode.Archive ? Tr("przeniesione do folderu _SyncArchive (można je odzyskać)")
                            : t.DeleteMode == DeleteMode.RecycleBin ? Tr("przeniesione do Kosza Windows (na dyskach sieciowych – usunięte trwale!)")
                            : Tr("USUNIĘTE TRWALE – bez możliwości odzyskania!");
            string opisL = t.Direction == SyncDirection.LeftToRight ? Tr(" (źródło)") : t.Direction == SyncDirection.RightToLeft ? " (cel)" : "";
            string opisP = t.Direction == SyncDirection.LeftToRight ? " (cel)" : t.Direction == SyncDirection.RightToLeft ? Tr(" (źródło)") : "";

            var o = Dlg.Nowe(this, Tr("Usuń wybrane pliki"), 600, 360); o.SizeToContent = SizeToContent.Height;
            var sp = new StackPanel { Margin = new Thickness(20, 16, 20, 16) };
            sp.Children.Add(S.Txt(Tr("Usunąć ") + acts.Count + Tr(" wybranych elementów?"), 16, S.Tekst, true));
            var rbL = S.Rad(Tr("Z folderu LEWEGO") + opisL + ":   " + left.Count + Tr(" elem. (") + FmtSize(left.Sum(SizeOf)) + ")", "strona"); rbL.IsEnabled = left.Count > 0;
            var rbP = S.Rad(Tr("Z folderu PRAWEGO") + opisP + ":   " + right.Count + Tr(" elem. (") + FmtSize(right.Sum(SizeOf)) + ")", "strona"); rbP.IsEnabled = right.Count > 0;
            var rbO = S.Rad(Tr("Z OBU folderów:   ") + (left.Count + right.Count) + " elem.", "strona"); rbO.IsEnabled = left.Count > 0 && right.Count > 0;
            rbL.Margin = new Thickness(0, 14, 0, 4);
            // domyślnie strona docelowa (tam, gdzie trafiają kopie), jeśli coś tam jest
            bool targetRight = t.Direction != SyncDirection.RightToLeft;
            if (targetRight && right.Count > 0) rbP.IsChecked = true; else if (!targetRight && left.Count > 0) rbL.IsChecked = true; else if (right.Count > 0) rbP.IsChecked = true; else rbL.IsChecked = true;
            sp.Children.Add(rbL); sp.Children.Add(rbP); sp.Children.Add(rbO);
            var info = S.Txt(Tr("Pliki zostaną ") + modeText + Tr("\n(zgodnie z ustawieniem „Usuwane pliki” tego zadania).") +
                (t.Direction == SyncDirection.TwoWay ? Tr("\n\n⚠ Zadanie jest DWUKIERUNKOWE – plik usunięty tylko z jednej strony zostanie przy następnej synchronizacji skopiowany z powrotem z drugiej.") : ""),
                12.5, t.DeleteMode == DeleteMode.Permanent ? S.Zle : S.Szary, false, true);
            info.Margin = new Thickness(0, 12, 0, 0); sp.Children.Add(info);
            bool ok = false;
            var rz = new WrapPanel { HorizontalAlignment = HorizontalAlignment.Right, Margin = new Thickness(0, 16, 0, 0) };
            var bU = S.Btn(Tr("🗑 Usuń"), () => { ok = true; o.Close(); }); bU.Foreground = S.Zle; bU.MinWidth = 96;
            var bA = S.Btn(Tr("Anuluj"), o.Close, null, true); bA.IsCancel = true; bA.IsDefault = true; bA.MinWidth = 96; bA.Margin = new Thickness(8, 0, 0, 0);   // Enter nie usuwa przez przypadek
            rz.Children.Add(bU); rz.Children.Add(bA); sp.Children.Add(rz);
            o.Content = sp; o.Loaded += delegate { bA.Focus(); };
            o.ShowDialog();
            if (!ok) return;
            var chosen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            if (rbL.IsChecked == true || rbO.IsChecked == true) chosen.UnionWith(left);
            if (rbP.IsChecked == true || rbO.IsChecked == true) chosen.UnionWith(right);
            RunDeleteFiles(t, acts, chosen, rbL.IsChecked == true ? "lewy" : rbP.IsChecked == true ? "prawy" : "oba");
        }

        // ---------- usuwanie zadania (opcjonalnie z folderami na dysku)
        void DeleteTask()
        {
            var c = Current;
            if (c == null) return;
            // ścieżki ROZWIĄZANE (Resolved) - te, które widać jako cel; surowe Left/Right przy podfolderze mogłyby trafić np. w korzeń dysku
            var r = c.Resolved();
            string lewy, prawy;
            try { lewy = Engine.Norm(r.Left); } catch (Exception) { lewy = r.Left ?? ""; }
            try { prawy = Engine.Norm(r.Right); } catch (Exception) { prawy = r.Right ?? ""; }
            bool korzenL = lewy.Length > 0 && lewy.TrimEnd('\\').Length <= 3, korzenP = prawy.Length > 0 && prawy.TrimEnd('\\').Length <= 3;   // np. „X:” - cały dysk
            bool maL = lewy.Length > 0 && Directory.Exists(lewy) && !korzenL, maP = prawy.Length > 0 && Directory.Exists(prawy) && !korzenP;
            string opisL = c.Direction == SyncDirection.LeftToRight ? Tr(" (źródło)") : c.Direction == SyncDirection.RightToLeft ? " (cel)" : "";
            string opisP = c.Direction == SyncDirection.LeftToRight ? " (cel)" : c.Direction == SyncDirection.RightToLeft ? Tr(" (źródło)") : "";

            var o = Dlg.Nowe(this, Tr("Usuń zadanie"), 660, 420); o.SizeToContent = SizeToContent.Height;
            var sp = new StackPanel { Margin = new Thickness(20, 16, 20, 16) };
            sp.Children.Add(S.Txt(Tr("Usunąć zadanie „") + c.Name + Tr("” z listy?"), 16, S.Tekst, true));
            var g1 = new StackPanel();
            var rbZ = S.Rad(Tr("Zostaw oba foldery bez zmian (najbezpieczniejsze)"), "co"); rbZ.IsChecked = true;
            var rbL = S.Rad(Tr("Usuń też folder LEWY") + opisL + Tr(" z dysku:  ") + (korzenL ? Tr("(cały dysk - pominięte)") : lewy.Length > 0 ? lewy : Tr("(nie ustawiono)")), "co"); rbL.IsEnabled = maL;
            var rbP = S.Rad(Tr("Usuń też folder PRAWY") + opisP + Tr(" z dysku:  ") + (korzenP ? Tr("(cały dysk - pominięte)") : prawy.Length > 0 ? prawy : Tr("(nie ustawiono)")), "co"); rbP.IsEnabled = maP;
            var rbO = S.Rad(Tr("Usuń OBA foldery z dysku"), "co"); rbO.IsEnabled = maL || maP;
            foreach (var x in new[] { rbZ, rbL, rbP, rbO }) g1.Children.Add(x);
            sp.Children.Add(Grupa(Tr("Co zrobić z folderami na dysku?"), g1));
            var g2 = new StackPanel { IsEnabled = false };
            var rbK = S.Rad(Tr("Do Kosza Windows (bezpieczne, można cofnąć)"), "jak"); rbK.IsChecked = true;
            var rbT = S.Rad(Tr("Trwale – bez możliwości cofnięcia"), "jak"); rbT.Foreground = S.Zle;
            g2.Children.Add(rbK); g2.Children.Add(rbT);
            sp.Children.Add(Grupa(Tr("Jak usunąć?"), g2));
            foreach (var x in new[] { rbZ, rbL, rbP, rbO }) x.Checked += delegate { g2.IsEnabled = rbZ.IsChecked != true; };
            bool ok = false;
            var rz = new WrapPanel { HorizontalAlignment = HorizontalAlignment.Right, Margin = new Thickness(0, 14, 0, 0) };
            var bU = S.Btn(Tr("Usuń zadanie"), () => { ok = true; o.Close(); }, null, true); bU.IsDefault = true; bU.MinWidth = 120;
            var bA = S.Btn(Tr("Anuluj"), o.Close); bA.IsCancel = true; bA.MinWidth = 96; bA.Margin = new Thickness(8, 0, 0, 0);
            rz.Children.Add(bU); rz.Children.Add(bA); sp.Children.Add(rz);
            o.Content = sp;
            o.ShowDialog();
            if (!ok) return;

            bool usunL = (rbL.IsChecked == true || rbO.IsChecked == true) && maL, usunP = (rbP.IsChecked == true || rbO.IsChecked == true) && maP;
            if (usunL || usunP)
            {
                var lista = new List<string>();
                if (usunL) lista.Add(Tr("LEWY:   ") + lewy);
                if (usunP) lista.Add(Tr("PRAWY:  ") + prawy);
                bool trwale = rbT.IsChecked == true;
                if (Dlg.Pytaj(this, Tr("Na pewno usunąć z dysku poniższe foldery razem z ich całą zawartością?\n\n") + string.Join("\n", lista) + "\n\n" +
                        (trwale ? Tr("To jest USUWANIE TRWAŁE – bez możliwości cofnięcia.") : Tr("Trafią do Kosza Windows – da się je stamtąd przywrócić.")),
                        Tr("Potwierdź usuwanie folderów"), new[] { Tr("Usuń foldery"), Tr("Anuluj") }, 1, 1, trwale ? S.Zle : S.Uwaga) != 0) return;
                foreach (var para in new[] { (usunL, lewy, "lewy"), (usunP, prawy, "prawy") })
                {
                    if (!para.Item1) continue;
                    try
                    {
                        if (trwale) Archiwum.UsunDrzewo(para.Item2);
                        else Microsoft.VisualBasic.FileIO.FileSystem.DeleteDirectory(para.Item2, Microsoft.VisualBasic.FileIO.UIOption.OnlyErrorDialogs, Microsoft.VisualBasic.FileIO.RecycleOption.SendToRecycleBin);
                        AppendLog(Tr("Usunięto z dysku folder ") + para.Item3 + Tr(" zadania \"") + c.Name + "\": " + para.Item2 + (trwale ? " (trwale)" : Tr(" (do Kosza)")));
                    }
                    catch (Exception ex)
                    {
                        AppendLog(Tr("BŁĄD usuwania folderu ") + para.Item3 + Tr(" zadania \"") + c.Name + "\": " + ex.Message);
                        Dlg.Pytaj(this, Tr("Nie udało się usunąć folderu ") + para.Item3 + ":\n" + para.Item2 + "\n\n" + ex.Message, Tr("Błąd usuwania"), new[] { "OK" }, 0, 0, S.Zle);
                    }
                }
            }
            int i = cfg.Tasks.IndexOf(c);
            cfg.Tasks.Remove(c);
            dirty = false; editing = null;
            SaveConfig();
            RefreshTaskList(Math.Max(0, i));
        }

        static Border Grupa(string tytul, UIElement w)
        {
            var sp = new StackPanel(); var t = S.Txt(tytul, 12.5, S.Szary, true); t.Margin = new Thickness(0, 0, 0, 4); sp.Children.Add(t); sp.Children.Add(w);
            return new Border { Background = S.Karta, BorderBrush = S.KartaRamka, BorderThickness = new Thickness(1), CornerRadius = new CornerRadius(8), Padding = new Thickness(12, 8, 12, 8), Margin = new Thickness(0, 12, 0, 0), Child = sp };
        }

        // ---------- decyzja o pozycjach, które zniknęły po drugiej stronie: przywróć / usuń także / później (nic nie dzieje się samo)
        class DecyzjaZnikniete
        {
            public List<ZnikloPoDrugiejStronie> Przywroc = new List<ZnikloPoDrugiejStronie>();
            public List<ZnikloPoDrugiejStronie> Usun = new List<ZnikloPoDrugiejStronie>();
        }
        sealed class Zniknieta { public ZnikloPoDrugiejStronie Z; public CheckBox Chk; }

        DecyzjaZnikniete OknoZnikniete(SyncTask t, List<ZnikloPoDrugiejStronie> lista, SyncTask oryginal = null)
        {
            var wynik = new DecyzjaZnikniete();
            if (!IsVisible) ShowFromTray();
            var o = Dlg.Nowe(this, Tr("Velivo Echo Sync – po drugiej stronie coś skasowano"), 920, 640, true); o.MinWidth = 760; o.MinHeight = 460;
            var dp = new DockPanel { Margin = new Thickness(16) };
            var nag = S.Txt(lista.Count + (lista.Count == 1 ? Tr(" pozycja zniknęła") : lista.Count < 5 ? Tr(" pozycje zniknęły") : Tr(" pozycji zniknęło")) + Tr(" po drugiej stronie – zadanie „") + t.Name + "”.\n" +
                            Tr("Były przy poprzedniej synchronizacji, teraz ich nie ma. Ktoś je skasował."), 15, S.Uwaga, true, true);
            DockPanel.SetDock(nag, Dock.Top); dp.Children.Add(nag);
            // legenda przycisków kolorami - do przeczytania jednym spojrzeniem
            var leg = new Grid { Margin = new Thickness(0, 10, 0, 8) };
            leg.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(160) }); leg.ColumnDefinitions.Add(new ColumnDefinition());
            int wr = 0;
            foreach (var (co, k, op) in new[] { (Tr("↩ PRZYWRÓĆ"), S.Ok, Tr("odtworzy je tam, gdzie zniknęły – nadal masz je po drugiej stronie")), (Tr("🗑 USUŃ TAKŻE"), S.Zle, Tr("skasuje je też po tej stronie; ostatnia kopia i tak trafi najpierw do _SyncArchive")), (Tr("PÓŹNIEJ"), S.Szary, Tr("nic nie robię – zapytam znowu przy następnej synchronizacji")) })
            {
                leg.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
                var a = S.Txt(co, 13, k, true); Grid.SetRow(a, wr); leg.Children.Add(a);
                var b = S.Txt(op, 13, S.Tekst); Grid.SetRow(b, wr); Grid.SetColumn(b, 1); leg.Children.Add(b); wr++;
            }
            DockPanel.SetDock(leg, Dock.Top); dp.Children.Add(leg);
            var pod = S.Txt(Tr("Zaznacz pozycje, których ma dotyczyć decyzja:"), 13, S.Szary); pod.Margin = new Thickness(0, 0, 0, 6); DockPanel.SetDock(pod, Dock.Top); dp.Children.Add(pod);

            int odp = 2;   // 0 przywróć, 1 usuń, 2 później
            var dol = new WrapPanel { Margin = new Thickness(0, 12, 0, 0) }; DockPanel.SetDock(dol, Dock.Bottom);
            var bP = S.Btn(Tr("↩ Przywróć zaznaczone"), () => { odp = 0; o.Close(); }, Tr("Odtworzy zaznaczone pozycje tam, gdzie zniknęły."), true); bP.IsDefault = true;   // Enter = odtworzenie, nic nie ginie
            var bU = S.Btn(Tr("🗑 Usuń także po drugiej stronie"), () => { odp = 1; o.Close(); }, Tr("Skasuje zaznaczone pozycje także po tej stronie, na której jeszcze są.\nTrafią najpierw do _SyncArchive – nawet przy usuwaniu trwałym.")); bU.Foreground = S.Zle;
            var bL = S.Btn(Tr("Później"), o.Close, Tr("Zostawia sprawę otwartą. Pliki czekają w _SyncPending, zapytam ponownie.")); bL.IsCancel = true;   // Esc = nie decyduję teraz
            var pozycje = new List<Zniknieta>();
            var bZ = S.Btn(Tr("Zaznacz wszystko"), () => pozycje.ForEach(x => x.Chk.IsChecked = true)); bZ.Margin = new Thickness(24, 0, 8, 0);
            var bO = S.Btn(Tr("Odznacz wszystko"), () => pozycje.ForEach(x => x.Chk.IsChecked = false));
            foreach (var b in new[] { bP, bU, bL }) b.Margin = new Thickness(0, 0, 8, 0);
            dol.Children.Add(bP); dol.Children.Add(bU); dol.Children.Add(bL); dol.Children.Add(bZ); dol.Children.Add(bO);
            dp.Children.Add(dol);

            var lv = S.Tabela(); lv.SelectionMode = SelectionMode.Extended;
            VirtualizingPanel.SetIsVirtualizing(lv, false);   // w wierszach są kratki (elementy okna) - bez przenoszenia ich między wierszami
            var gv = new GridView();
            var kz = new GridViewColumn { Header = "", Width = 34 };
            kz.CellTemplate = new DataTemplate { VisualTree = new FrameworkElementFactory(typeof(ContentPresenter)) };
            kz.CellTemplate.VisualTree.SetBinding(ContentPresenter.ContentProperty, new System.Windows.Data.Binding("Chk"));
            gv.Columns.Add(kz);
            gv.Columns.Add(S.Kolumna(Tr("Pozycja"), "Pozycja", 500)); gv.Columns.Add(S.Kolumna(Tr("Rozmiar"), "Rozmiar", 90, true)); gv.Columns.Add(S.Kolumna(Tr("Co się stało"), "Opis", 250));
            lv.View = gv;
            var wiersze = new List<object>();
            foreach (var z in lista.OrderBy(x => x.Rel, StringComparer.OrdinalIgnoreCase))
            {
                var p = new Zniknieta { Z = z, Chk = new CheckBox { IsChecked = true } }; pozycje.Add(p);
                wiersze.Add(new WierszZnikniety { Chk = p.Chk, Pozycja = (z.IsDir ? "📁 " : "") + z.Rel, Rozmiar = z.IsDir ? "" : FmtSize(z.Size), Opis = z.UsunPoPrawej ? Tr("skasowane po LEWEJ, jest po prawej") : Tr("skasowane po PRAWEJ, jest po lewej"), Kolor = S.Tekst, Waga = FontWeights.Normal });
            }
            lv.ItemsSource = wiersze;
            lv.KeyDown += (s, e) => { if (e.Key == Key.Space) { foreach (WierszZnikniety w in lv.SelectedItems) w.Chk.IsChecked = !(w.Chk.IsChecked == true); e.Handled = true; } };
            dp.Children.Add(lv);
            o.Content = dp;
            o.ShowDialog();

            if (odp == 0 || odp == 1)
            {
                var wybrane = pozycje.Where(x => x.Chk.IsChecked == true).Select(x => x.Z).ToList();
                if (odp == 0) wynik.Przywroc = wybrane; else wynik.Usun = wybrane;
                // propozycja zapamiętania decyzji NA STAŁE dla tego zadania (wycofanie: link „Stała decyzja” obok Zapisz)
                if (wybrane.Count > 0 && oryginal != null && oryginal.StalaDecyzjaZnikniete.Length == 0)
                {
                    bool przywracaj = odp == 0;
                    if (Dlg.Pytaj(this, Tr("Czy zapamiętać tę decyzję NA STAŁE dla zadania „") + oryginal.Name + "”?\n\n" +
                            (przywracaj ? Tr("Od teraz wszystko, co zniknie po drugiej stronie, będzie automatycznie PRZYWRACANE – bez pytania.")
                                        : Tr("Od teraz każde usunięcie po drugiej stronie będzie automatycznie PRZYJMOWANE (kasowanie także u siebie, z kopią w _SyncArchive) – bez pytania.")) +
                            Tr("\n\nDecyzję możesz w każdej chwili wycofać w ustawieniach zadania (link „Stała decyzja” obok przycisku Zapisz)."),
                            Tr("Velivo Echo Sync – zapamiętać decyzję?"), new[] { Tr("Tak, zapamiętaj"), Tr("Nie, tylko teraz") }, 1, 1) == 0)
                    {
                        oryginal.StalaDecyzjaZnikniete = przywracaj ? "przywroc" : "usun";
                        SaveConfig();
                        OdswiezLinkStalejDecyzji();
                        AppendLog(Tr("Zadanie \"") + oryginal.Name + Tr("\": zapamiętano stałą decyzję – ") + (przywracaj ? Tr("PRZYWRACAJ zniknięte") : Tr("USUWAJ także po drugiej stronie")) + ".");
                    }
                }
            }
            AppendLog(Tr("Zniknięte po drugiej stronie w \"") + t.Name + "\": " + lista.Count + Tr("  –  przywracam: ") + wynik.Przywroc.Count + Tr(", usuwam także po drugiej stronie: ") + wynik.Usun.Count +
                      Tr(", zostawiam na później: ") + (lista.Count - wynik.Przywroc.Count - wynik.Usun.Count));
            return wynik;
        }
        public sealed class WierszZnikniety { public CheckBox Chk { get; set; } public string Pozycja { get; set; } public string Rozmiar { get; set; } public string Opis { get; set; } public Brush Kolor { get; set; } public FontWeight Waga { get; set; } }

        // ---------- tymczasowy schowek na czas decyzji: dopóki sprawa czeka, plik jest tylko po JEDNEJ stronie - kopia do _SyncPending na czas decyzji
        static string SchowekKorzen(SyncTask t, ZnikloPoDrugiejStronie z) => Path.Combine(Engine.Norm(z.UsunPoPrawej ? t.Right : t.Left), Engine.PendingDir);

        static void ZabezpieczNaCzasDecyzji(SyncTask t, List<ZnikloPoDrugiejStronie> lista, Action<string> log)
        {
            int zrobione = 0; long bajty = 0;
            foreach (var z in lista.Where(x => !x.IsDir))
            {
                try
                {
                    string zrodlo = Path.Combine(Engine.Norm(z.UsunPoPrawej ? t.Right : t.Left), z.Rel);
                    if (!File.Exists(zrodlo)) continue;
                    string cel = Path.Combine(SchowekKorzen(t, z), z.Rel);
                    if (File.Exists(cel)) continue;   // już zabezpieczone przy poprzednim przebiegu
                    Directory.CreateDirectory(Path.GetDirectoryName(cel));
                    File.Copy(zrodlo, cel, false);
                    zrobione++; bajty += z.Size;
                }
                catch (Exception) { }
            }
            if (zrobione > 0) log(Tr("  Kopia bezpieczeństwa na czas decyzji: ") + zrobione + Tr(" plików (") + FmtSize(bajty) + ") w " + Engine.PendingDir);
        }

        // czy treść spod tej ścieżki da się jeszcze skądkolwiek odzyskać: z którejś ze stron albo z _SyncArchive
        static bool DaSieOdzyskac(SyncTask t, string rel)
        {
            foreach (string korzen in new[] { Engine.Norm(t.Left), Engine.Norm(t.Right) })
            {
                if (File.Exists(Path.Combine(korzen, rel))) return true;
                string arch = Path.Combine(korzen, Engine.ArchiveDir);
                if (!Directory.Exists(arch)) continue;
                try { foreach (string stempel in Directory.GetDirectories(arch)) if (File.Exists(Path.Combine(stempel, rel))) return true; } catch (Exception) { }
            }
            return false;
        }

        // sprzątanie schowka po decyzji - tylko to, co da się odzyskać skądinąd; ostatnia kopia zostaje i mówimy o tym głośno
        static int SprzatnijSchowek(SyncTask t, Action<string> log)
        {
            int uratowane = 0;
            foreach (string korzen in new[] { Path.Combine(Engine.Norm(t.Left), Engine.PendingDir), Path.Combine(Engine.Norm(t.Right), Engine.PendingDir) })
            {
                if (!Directory.Exists(korzen)) continue;
                try
                {
                    foreach (string plik in Directory.GetFiles(korzen, "*", SearchOption.AllDirectories))
                    {
                        string rel = plik.Substring(korzen.Length).TrimStart('\\');
                        if (DaSieOdzyskac(t, rel)) { try { File.Delete(plik); } catch (Exception) { } }
                        else { uratowane++; log?.Invoke(Tr("  URATOWANE: ") + rel + Tr(" - ostatnia kopia zniknęła w trakcie decyzji, plik leży w ") + Engine.PendingDir); }
                    }
                    foreach (string d in Directory.GetDirectories(korzen, "*", SearchOption.AllDirectories).OrderByDescending(x => x.Length))
                        try { if (Directory.GetFileSystemEntries(d).Length == 0) Directory.Delete(d); } catch (Exception) { }
                    if (Directory.GetFileSystemEntries(korzen).Length == 0) Directory.Delete(korzen);
                }
                catch (Exception) { }
            }
            return uratowane;
        }

        // ---------- archiwum kopii: co leży w _SyncArchive zadania, ile zajmuje, kasowanie ręczne, czas życia starych paczek
        public sealed class WierszPaczki { public PaczkaArchiwum P; public CheckBox Chk { get; set; } public string Kiedy { get; set; } public string Wiek { get; set; } public string Plikow { get; set; } public string Rozmiar { get; set; } public string Folder { get; set; } public Brush Kolor { get; set; } public FontWeight Waga { get; set; } }

        void OtworzArchiwum()
        {
            var oryginal = Current;
            if (oryginal == null) { Dlg.Info(this, Tr("Najpierw zaznacz zadanie na liście.")); return; }
            if (busy) { Dlg.Info(this, Tr("Trwa synchronizacja – spróbuj za chwilę.")); return; }
            var t = oryginal.Resolved();
            var o = Dlg.Nowe(this, Tr("Archiwum kopii – ") + oryginal.Name, 780, 540, true); o.MinWidth = 640; o.MinHeight = 380;
            var dp = new DockPanel { Margin = new Thickness(16) };
            var gdzie = S.Txt(Tr("Tu trafia wszystko, co program usunął lub nadpisał. Dzięki temu da się cofnąć pomyłkę.\n") + string.Join("     ", Archiwum.Korzenie(t).ToArray()), 12.5, S.Szary, false, true);
            DockPanel.SetDock(gdzie, Dock.Top); dp.Children.Add(gdzie);
            var razem = S.Txt("", 13, S.Tekst, true); razem.Margin = new Thickness(0, 8, 0, 6); DockPanel.SetDock(razem, Dock.Top); dp.Children.Add(razem);

            var dol = new StackPanel { Margin = new Thickness(0, 12, 0, 0) }; DockPanel.SetDock(dol, Dock.Bottom);
            var r1 = new WrapPanel(); var r2 = new WrapPanel { Margin = new Thickness(0, 10, 0, 0) };
            dol.Children.Add(r1); dol.Children.Add(r2); dp.Children.Add(dol);

            var lv = S.Tabela(); lv.SelectionMode = SelectionMode.Extended;
            VirtualizingPanel.SetIsVirtualizing(lv, false);   // w wierszach są kratki (elementy okna) - bez przenoszenia ich między wierszami
            var gv = new GridView();
            var kz = new GridViewColumn { Header = "", Width = 34, CellTemplate = new DataTemplate { VisualTree = new FrameworkElementFactory(typeof(ContentPresenter)) } };
            kz.CellTemplate.VisualTree.SetBinding(ContentPresenter.ContentProperty, new System.Windows.Data.Binding("Chk"));
            gv.Columns.Add(kz);
            gv.Columns.Add(S.Kolumna(Tr("Kiedy"), "Kiedy", 130)); gv.Columns.Add(S.Kolumna(Tr("Wiek"), "Wiek", 80)); gv.Columns.Add(S.Kolumna(Tr("Plików"), "Plikow", 70, true)); gv.Columns.Add(S.Kolumna(Tr("Rozmiar"), "Rozmiar", 90, true)); gv.Columns.Add(S.Kolumna(Tr("Folder"), "Folder", 320));
            lv.View = gv; dp.Children.Add(lv);

            var paczki = new List<WierszPaczki>();
            Action odswiez = delegate
            {
                paczki.Clear();
                foreach (var p in Archiwum.Spis(t))
                {
                    int wiek = (int)(DateTime.Now - p.Kiedy).TotalDays;
                    paczki.Add(new WierszPaczki { P = p, Chk = new CheckBox(), Kiedy = p.Kiedy.ToString("dd.MM.yyyy HH:mm"), Wiek = wiek <= 0 ? Tr("dziś") : wiek + (wiek == 1 ? Tr(" dzień") : Tr(" dni")), Plikow = p.Plikow.ToString(), Rozmiar = FmtSize(p.Bajtow), Folder = p.Sciezka, Kolor = S.Tekst, Waga = FontWeights.Normal });
                }
                lv.ItemsSource = null; lv.ItemsSource = paczki;
                razem.Text = paczki.Count == 0 ? Tr("Archiwum jest puste – nic nie zajmuje miejsca.") : Tr("Razem: ") + paczki.Count + Tr(" paczek, ") + paczki.Sum(p => p.P.Plikow) + Tr(" plików, ") + FmtSize(paczki.Sum(p => p.P.Bajtow));
            };
            odswiez();

            Action<List<PaczkaArchiwum>, string> kasuj = (lista, co) =>
            {
                if (lista.Count == 0) { Dlg.Info(o, Tr("Nic nie zaznaczono.")); return; }
                if (Dlg.Pytaj(o, Tr("Usunąć ") + co + "?\n\n" + lista.Count + Tr(" paczek, ") + lista.Sum(p => p.Plikow) + Tr(" plików, ") + FmtSize(lista.Sum(p => p.Bajtow)) +
                        Tr("\n\nTo jest KASOWANIE TRWAŁE i nieodwracalne.\nPo nim nie da się już cofnąć decyzji objętych tymi paczkami."), Tr("Czyszczenie archiwum"), new[] { Tr("Usuń trwale"), Tr("Anuluj") }, 1, 1, S.Zle) != 0) return;
                o.Cursor = Cursors.Wait;
                int n = Archiwum.Usun(lista, AppendLog, out long zwolnione);
                o.Cursor = null;
                AppendLog(Tr("Archiwum \"") + oryginal.Name + Tr("\": usunięto ") + n + Tr(" paczek, zwolniono ") + FmtSize(zwolnione));
                odswiez();
            };
            Func<List<PaczkaArchiwum>> zaznaczone = () =>
            {
                var l = paczki.Where(p => p.Chk.IsChecked == true).Select(p => p.P).ToList();
                return l.Count > 0 ? l : lv.SelectedItems.Cast<WierszPaczki>().Select(p => p.P).ToList();
            };
            foreach (var b in new[]
            {
                S.Btn(Tr("🗑 Usuń zaznaczone"), () => kasuj(zaznaczone(), Tr("zaznaczone paczki"))),
                S.Btn(Tr("🗑 Usuń całą zawartość"), () => kasuj(paczki.Select(p => p.P).ToList(), Tr("CAŁĄ zawartość archiwum"))),
                S.Btn(Tr("📂 Otwórz folder"), () => { foreach (string k in Archiwum.Korzenie(t)) if (Directory.Exists(k)) { try { System.Diagnostics.Process.Start("explorer.exe", "\"" + k + "\""); } catch (Exception) { } break; } }),
                S.Btn(Tr("Odśwież"), () => odswiez()),
                S.Btn(Tr("Zamknij"), o.Close, null, true)
            }) { b.Margin = new Thickness(0, 0, 8, 0); r1.Children.Add(b); }
            int idx = Array.IndexOf(Archiwum.DNI, oryginal.ArchiwumDni);
            var cmbDni = new Wybor(Archiwum.NAZWY_DNI, 220) { Indeks = idx >= 0 ? idx : 0 };
            r2.Children.Add(S.Txt(Tr("Kasuj stare paczki same:"), 13, S.Szary)); cmbDni.Margin = new Thickness(8, 0, 10, 0); r2.Children.Add(cmbDni);
            r2.Children.Add(S.Txt(Tr("Sprzątanie robi się po każdej synchronizacji tego zadania."), 12, S.Szary));
            o.Content = dp;
            o.ShowDialog();

            int nowe = Archiwum.DNI[Math.Max(0, Math.Min(Archiwum.DNI.Length - 1, cmbDni.Indeks))];
            if (nowe != oryginal.ArchiwumDni)
            {
                oryginal.ArchiwumDni = nowe;
                SaveConfig();
                AppendLog(Tr("Archiwum zadania \"") + oryginal.Name + Tr("\": stare kopie kasowane ") + Archiwum.OpisOkresu(nowe) + ".");
                if (editing == oryginal && !dirty) LoadEditor();
            }
        }

        // ---------- Kopiuj / Przenieś (robocopy) - jedno okno naraz
        KopiujPrzenies roboOkno;
        void OpenRobo()
        {
            if (roboOkno == null || !roboOkno.IsLoaded) { roboOkno = new KopiujPrzenies(s => AppendLog(s)) { Owner = IsVisible ? this : null }; roboOkno.Show(); }
            else { if (roboOkno.WindowState == WindowState.Minimized) roboOkno.WindowState = WindowState.Normal; roboOkno.Activate(); }
        }
    }
}
