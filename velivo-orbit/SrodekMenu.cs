using System;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Threading;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;

namespace VelivoOrbit
{
    // środek menu nigdy nie jest pustą kulą (właściciel 2026-12-28: „uciekajmy od pustych kul”; makieta zatwierdzona tego dnia): program ma ikonę, zdjęcie, film i dokument swój podgląd, a lista wyboru obrazek tego, na co się wskazuje
    sealed partial class Okno
    {
        static readonly string[] _dokumenty = { ".pdf", ".doc", ".docx", ".xls", ".xlsx", ".ppt", ".pptx", ".odt", ".ods", ".odp", ".rtf", ".epub", ".psd", ".svg" };
        enum Co { Nic, Zdjecie, Tekst, Windows }
        static Co JakiPodglad(string plik)
        {
            if (string.IsNullOrEmpty(plik) || plik.Length < 4) return Co.Nic; string e; try { e = Path.GetExtension(plik).ToLowerInvariant(); } catch (ArgumentException) { return Co.Nic; }
            return Ikony.JestZdjeciem(e) ? Co.Zdjecie : FilmTla.ToFilm(e) || Array.IndexOf(_dokumenty, e) >= 0 ? Co.Windows : JakiPlik(new Rzecz { Otworz = plik }) == Rodzaj.Tekst ? Co.Tekst : Co.Nic;
        }
        // plik, którego podgląd stoi w środku menu; skrót prowadzi do prawdziwego
        static string PlikRzeczy(Rzecz r) => r == null || r.Folder || r.Program ? null : r.Otworz.EndsWith(".lnk", StringComparison.OrdinalIgnoreCase) && r.Cel != "" ? r.Cel : r.Otworz;
        // menu stoi od razu z ikoną, a podgląd dochodzi, gdy się przeczyta. Pliku, który jest tylko w chmurze, Orbit nie ściąga
        void PodgladDoMenu(Kolo k, string plik, string napis)
        {
            var co = JakiPodglad(plik); ThreadPool.QueueUserWorkItem(_ =>
            {
                ImageSource i = null; string t = null; try
                {
                    bool chmura = ((int)File.GetAttributes(plik) & 0x401000) != 0; if (co == Co.Tekst) t = chmura ? null : Tekst(plik); else { if (co == Co.Zdjecie && !chmura) try { i = Zdjecie(plik, 700); } catch (Exception ex) when (ex is NotSupportedException || ex is InvalidOperationException || ex is ArgumentException || ex is COMException || ex is OverflowException || ex is FileFormatException) { } if (i == null) i = Ikony.Klatka(plik); }
                }
                catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException || ex is ArgumentException || ex is NotSupportedException) { }   // bez podglądu zostaje ikona
                if (i == null && string.IsNullOrWhiteSpace(t)) return; Dispatcher.BeginInvoke(new Action(() => { if (k.Parent == nakladka) k.Nagranie(i ?? Kartka(t), null, napis, "", false, true); }));
            });
        }
        // początek tekstu na białej kartce
        static ImageSource Kartka(string t)
        {
            const double Bok = 400; var g = new DrawingGroup(); using (var d = g.Open())
            {
                d.DrawRectangle(Kolo.B(0xFFF7F6FB), null, new Rect(0, 0, Bok, Bok)); var linie = string.Join("\n", t.Replace("\r", "").Replace("\t", "    ").Split('\n').Take(24).Select(x => x.Length > 90 ? x.Substring(0, 90) : x));
                var f = new FormattedText(linie, System.Globalization.CultureInfo.CurrentCulture, FlowDirection.LeftToRight, new Typeface(Kolo.Czcionka, FontStyles.Normal, FontWeights.Normal, FontStretches.Normal), 17, Kolo.B(0xFF2A2C48), 1) { MaxTextWidth = Bok - 110, MaxTextHeight = Bok - 60, Trimming = TextTrimming.None }; d.DrawText(f, new Point(65, 48));
            }
            g.ClipGeometry = new RectangleGeometry(new Rect(0, 0, Bok, Bok)); g.Freeze(); var i = new DrawingImage(g); i.Freeze(); return i;
        }

        // lista wyboru: w środku duży obrazek tego, na co wskazuje mysz albo klawiatura; gdy mysz zejdzie, wraca to, co jest wybrane
        Image srodekListy; ImageSource wybranyListy;
        void WskazywanyWSrodku(Kolo k, string rysunek)
        {
            var im = srodekListy; if (im == null || string.IsNullOrEmpty(rysunek)) return; var o = Kolo.Rysunek(rysunek); if (im.Source == null) im.Source = wybranyListy = o; k.MouseEnter += (s, e) => im.Source = o; k.MouseLeave += (s, e) => im.Source = wybranyListy; k.GotFocus += (s, e) => im.Source = o;
        }
        void WybranyWSrodku(string rysunek) { if (srodekListy != null && !string.IsNullOrEmpty(rysunek)) srodekListy.Source = wybranyListy = Kolo.Rysunek(rysunek); }
    }
}
