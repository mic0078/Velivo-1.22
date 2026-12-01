// 🎨 Velivo Echo Sync - wygląd Velivo dla okien WinForms (zatwierdzona makieta dokumentacja/makieta-echosync.html, wariant B):
// tapeta właściciela (niebieski → fiolet → zieleń po skosie), półprzezroczyste ciemne karty, własne kolory najechania,
// zaznaczenia i stanu wyłączonego - nigdy domyślne jasnoniebieskie Windows. Jedno miejsce dla głównego okna i wszystkich okienek.
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Linq;
using System.Runtime.CompilerServices;
using System.Windows.Forms;

namespace MojSync
{
    static class Motyw
    {
        public static readonly Color T1 = Color.FromArgb(0x1E, 0x3A, 0x5F), T2 = Color.FromArgb(0x4B, 0x2A, 0x6B), T3 = Color.FromArgb(0x24, 0x55, 0x3F);
        // karta pełnym kolorem (tak wygląda ciemna karta 60 % na tapecie): elementy na karcie mają ten sam pełny kolor tła - bez przezroczystości,
        // bo w WinForms każdy przezroczysty element przerysowuje wszystko pod sobą i okno „budowało się” element po elemencie
        public static readonly Color Karta = Color.FromArgb(32, 27, 56), KartaRamka = Color.FromArgb(40, 255, 255, 255);
        public static readonly Color Pole = Color.FromArgb(20, 20, 38), Linia = Color.FromArgb(92, 86, 138), Przycisk = Color.FromArgb(44, 40, 82);
        public static readonly Color Tekst = Color.FromArgb(0xEC, 0xE8, 0xFF), Szary = Color.FromArgb(0xA9, 0xA3, 0xCC), Wylaczony = Color.FromArgb(160, 155, 192);   // tekst wyłączonych elementów - przygaszony, ale czytelny na ciemnym
        public static readonly Color Akcent = Color.FromArgb(0x6A, 0x3B, 0xE0), AkcentJasny = Color.FromArgb(0x8B, 0x6B, 0xF0), Turkus = Color.FromArgb(0x2D, 0xD4, 0xBF);
        public static readonly Color Zaznaczone = Color.FromArgb(0x4A, 0x3F, 0x8A), Najechane = Color.FromArgb(0x3F, 0x38, 0x70);
        public static readonly Color Ok = Color.FromArgb(0x86, 0xEF, 0xAC), Zle = Color.FromArgb(0xFC, 0xA5, 0xA5), Uwaga = Color.FromArgb(0xFC, 0xD3, 0x4D), Nieb = Color.FromArgb(0x9C, 0xC3, 0xFF);

        public static void Tapeta(Graphics g, Rectangle r)
        {
            if (r.Width <= 0 || r.Height <= 0) return;
            using (var br = new LinearGradientBrush(r, T1, T3, LinearGradientMode.ForwardDiagonal))
            {
                br.InterpolationColors = new ColorBlend { Colors = new[] { T1, T2, T3 }, Positions = new[] { 0f, 0.6f, 1f } };
                g.FillRectangle(br, r);
            }
        }

        public static GraphicsPath Zaokraglony(RectangleF r, float p)
        {
            var g = new GraphicsPath(); float d = p * 2;
            if (d <= 0 || r.Width < d || r.Height < d) { g.AddRectangle(r); return g; }
            g.AddArc(r.X, r.Y, d, d, 180, 90); g.AddArc(r.Right - d, r.Y, d, d, 270, 90);
            g.AddArc(r.Right - d, r.Bottom - d, d, d, 0, 90); g.AddArc(r.X, r.Bottom - d, d, d, 90, 90);
            g.CloseFigure(); return g;
        }

        // karta: zaokrąglone, półprzezroczyste ciemne tło na tapecie (rysowane przez Paint pojemnika - dzieci przezroczyste je pokazują)
        static readonly ConditionalWeakTable<Control, object> karty = new ConditionalWeakTable<Control, object>();
        public static void OznaczKarte(Control c) { if (!karty.TryGetValue(c, out _)) karty.Add(c, null); }

        // tło elementu: na karcie - pełny kolor karty, bezpośrednio na tapecie - przezroczyste (tylko tam)
        public static Color Tlo(Control c)
        {
            for (var p = c.Parent; p != null; p = p.Parent) if (karty.TryGetValue(p, out _)) return Karta;
            return Color.Transparent;
        }

        static void PodwojnyBufor(Control c)
        {
            try { typeof(Control).GetProperty("DoubleBuffered", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic).SetValue(c, true, null); } catch { }
        }

        public static void JakoKarta(Control c, Color? tlo = null, Color? ramka = null)
        {
            OznaczKarte(c); PodwojnyBufor(c);
            c.BackColor = Color.Transparent;
            c.Paint += (s, e) =>
            {
                var g = e.Graphics; g.SmoothingMode = SmoothingMode.AntiAlias;
                using (var p = Zaokraglony(new RectangleF(0.5f, 0.5f, c.Width - 1.5f, c.Height - 1.5f), 9))
                using (var b = new SolidBrush(tlo ?? Karta)) using (var pen = new Pen(ramka ?? KartaRamka)) { g.FillPath(b, p); g.DrawPath(pen, p); }
            };
        }

        public static void Akcentuj(Button b)
        {
            b.BackColor = Akcent; b.ForeColor = Color.White;
            b.FlatAppearance.BorderColor = AkcentJasny; b.FlatAppearance.MouseOverBackColor = Color.FromArgb(0x7C, 0x4F, 0xF0); b.FlatAppearance.MouseDownBackColor = Color.FromArgb(0x58, 0x30, 0xC0);
            b.Font = new Font(b.Font, FontStyle.Bold);
        }

        // jasny odpowiednik koloru zapisanego w kodzie dla białego tła (ciemnoczerwony, ciemnoniebieski…) - czytelny na tapecie
        public static Color Jasny(Color c)
        {
            if (c.A == 0 || c == SystemColors.ControlText || c == SystemColors.WindowText || c == Color.Black) return Tekst;
            if (c == Color.Gray || c == Color.DimGray || c == SystemColors.GrayText) return Szary;
            float h = c.GetHue(), s = c.GetSaturation(), l = c.GetBrightness();
            if (s < 0.15f) return l < 0.3f ? Tekst : Szary;   // szarości: prawie czarne = zwykły tekst, szare = przygaszony
            if (h < 20 || h >= 340) return Zle;
            if (h < 65) return Uwaga;
            if (h < 170) return Ok;
            if (h < 260) return Nieb;
            return Color.FromArgb(0xC4, 0xB5, 0xFD);
        }

        // jasne tło pasków informacji (żółte „uwaga”, jasnoniebieskie) - ciemny bursztyn, tekst na nim jasny
        public static Color Ciemny(Color c) => c.A < 255 || c.GetBrightness() < 0.6f ? c : Color.FromArgb(70, 56, 24);

        // ---------- okno: tapeta jako tło (bitmapa w rozmiarze okna - przezroczyste kontrolki ją pokazują bez rozciągania) ----------
        public static void Okno(Form f)
        {
            f.BackColor = T2; f.ForeColor = Tekst; f.BackgroundImageLayout = ImageLayout.None;
            PodwojnyBufor(f);
            // okno pokazuje się dopiero narysowane w całości - wcześniej przez sekundę widać było białe prostokąty kolejnych elementów (nagranie właściciela)
            if (!f.Visible)
            {
                f.Opacity = 0;
                f.Shown += delegate { f.Refresh(); f.Opacity = 1; };
            }
            Size ost = Size.Empty;
            void Odswiez()
            {
                var s = f.ClientSize; if (s.Width <= 0 || s.Height <= 0 || s == ost) return; ost = s;
                var b = new Bitmap(s.Width, s.Height);
                using (var g = Graphics.FromImage(b)) Tapeta(g, new Rectangle(Point.Empty, s));
                var stary = f.BackgroundImage; f.BackgroundImage = b; stary?.Dispose();
            }
            Odswiez(); f.SizeChanged += delegate { Odswiez(); };
            Zastosuj(f);
            if (!(ToolStripManager.Renderer is Rysownik)) ToolStripManager.Renderer = new Rysownik();
        }

        static readonly ConditionalWeakTable<Control, object> gotowe = new ConditionalWeakTable<Control, object>();

        public static void Zastosuj(Control c)
        {
            Styl(c);
            foreach (Control k in c.Controls.Cast<Control>().ToList()) Zastosuj(k);   // kopia listy: pasek zakładek dokładany w trakcie przesuwał kolejność i ostatnia kontrolka (całe „Ustawienia zadania”) zostawała bez wyglądu
            if (gotowe.TryGetValue(c, out _)) return;
            gotowe.Add(c, null);
            c.ControlAdded += (s, e) => Zastosuj(e.Control);   // wiersze dodawane później (cele, okienka) - ten sam wygląd
            Zdarzenia(c);
        }

        static bool Systemowy(Color c) => c.IsEmpty || c == SystemColors.Control || c == SystemColors.Window || c == Color.White || c == SystemColors.ButtonFace || c == Color.Transparent;

        static void Styl(Control c)
        {
            if ("wlasny".Equals(c.Tag)) return;   // kontrolka rysuje się sama (strzałka, wykres, pasek postępu)
            switch (c)
            {
                case TextBoxBase t: t.BackColor = Pole; t.ForeColor = Tekst; if (t is TextBox tb && tb.BorderStyle == BorderStyle.Fixed3D) tb.BorderStyle = BorderStyle.FixedSingle; break;
                case ListBox l: l.BackColor = Pole; l.ForeColor = Tekst; break;
                case ListView v: v.BackColor = Pole; v.ForeColor = Tekst; v.BorderStyle = BorderStyle.FixedSingle; break;
                case NumericUpDown n: n.BackColor = Pole; n.ForeColor = Tekst; n.BorderStyle = BorderStyle.FixedSingle; break;
                case ComboBox cb: cb.BackColor = Pole; cb.ForeColor = Tekst; cb.FlatStyle = FlatStyle.Flat; break;
                case Button b:
                    bool kolor = !b.UseVisualStyleBackColor && !Systemowy(b.BackColor) && b.BackColor.GetBrightness() > 0.6f;   // np. pomarańczowy „Zdecyduj” - zostaje wyróżniony, ciemniej
                    b.FlatStyle = FlatStyle.Flat; b.UseVisualStyleBackColor = false;
                    if (b.BackColor != Akcent) { b.BackColor = kolor ? Color.FromArgb(120, 88, 20) : Przycisk; b.ForeColor = Tekst; b.FlatAppearance.BorderColor = kolor ? Uwaga : Linia; b.FlatAppearance.MouseOverBackColor = kolor ? Color.FromArgb(150, 112, 30) : Najechane; b.FlatAppearance.MouseDownBackColor = Zaznaczone; }
                    break;
                case CheckBox ch: ch.BackColor = Tlo(ch); ch.ForeColor = Jasny(ch.ForeColor); break;
                case RadioButton rb: rb.BackColor = Tlo(rb); rb.ForeColor = Jasny(rb.ForeColor); break;
                case LinkLabel ll: ll.BackColor = Tlo(ll); ll.LinkColor = Nieb; ll.ActiveLinkColor = Tekst; ll.VisitedLinkColor = Nieb; ll.DisabledLinkColor = Wylaczony; break;
                case Label lb: lb.BackColor = Systemowy(lb.BackColor) ? Tlo(lb) : Ciemny(lb.BackColor); lb.ForeColor = Jasny(lb.ForeColor); break;
                case TabControl _: break;
                case TabPage tp: tp.UseVisualStyleBackColor = false; tp.BackColor = Color.FromArgb(24, 22, 44); tp.ForeColor = Tekst; break;
                case SplitContainer sc: sc.BackColor = Color.Transparent; break;
                case GroupBox gb: gb.BackColor = Color.Transparent; gb.ForeColor = Tekst; break;   // ForeColor dziedziczą kontrolki w środku - musi być jasny tekst
                case Panel _:   // też TableLayoutPanel, FlowLayoutPanel, SplitterPanel (dziedziczą po Panel)
                    if (!karty.TryGetValue(c, out _)) c.BackColor = Systemowy(c.BackColor) ? Tlo(c) : Ciemny(c.BackColor);
                    c.ForeColor = Tekst; PodwojnyBufor(c); break;
            }
        }

        // rysowanie, którego Windows nie daje w ciemnych kolorach - podpinane raz na kontrolkę
        static void Zdarzenia(Control c)
        {
            if ("wlasny".Equals(c.Tag)) return;
            switch (c)
            {
                case CheckBox ch: ch.Paint += Kratka; ch.MouseEnter += delegate { ch.Invalidate(); }; ch.MouseLeave += delegate { ch.Invalidate(); }; break;
                case RadioButton rb: rb.Paint += Kolko; break;
                case Label lb when !(lb is LinkLabel):
                    // wyłączony napis Windows rysuje ciemniejszym odcieniem tła - na ciemnej karcie znikał; rysujemy jasnoszaro
                    lb.Paint += (s, e) =>
                    {
                        if (lb.Enabled || lb.BackColor.A < 255) return;
                        using (var b = new SolidBrush(lb.BackColor)) e.Graphics.FillRectangle(b, lb.ClientRectangle);
                        var a = lb.TextAlign; var fl = TextFormatFlags.WordBreak | TextFormatFlags.NoPrefix |
                            (a == ContentAlignment.MiddleLeft || a == ContentAlignment.MiddleCenter || a == ContentAlignment.MiddleRight ? TextFormatFlags.VerticalCenter : a >= ContentAlignment.BottomLeft ? TextFormatFlags.Bottom : TextFormatFlags.Top) |
                            (a == ContentAlignment.TopCenter || a == ContentAlignment.MiddleCenter || a == ContentAlignment.BottomCenter ? TextFormatFlags.HorizontalCenter : a == ContentAlignment.TopRight || a == ContentAlignment.MiddleRight || a == ContentAlignment.BottomRight ? TextFormatFlags.Right : TextFormatFlags.Left);
                        TextRenderer.DrawText(e.Graphics, lb.Text, lb.Font, Rectangle.Inflate(lb.ClientRectangle, -lb.Padding.Left / 2, 0), Wylaczony, fl);
                    };
                    lb.EnabledChanged += delegate { lb.Invalidate(); };
                    break;
                case Button b when !"wlasny".Equals(b.Tag) && b.Text.Length > 0:
                    // wyłączony płaski przycisk Windows pisze ciemnoszarym tekstem - na ciemnym tle nieczytelny; rysujemy go sami
                    b.Paint += (s, e) =>
                    {
                        if (b.Enabled) return;
                        var r = b.ClientRectangle;
                        using (var br = new SolidBrush(Color.FromArgb(34, 32, 58))) e.Graphics.FillRectangle(br, r);
                        using (var p = new Pen(Color.FromArgb(70, 66, 104))) e.Graphics.DrawRectangle(p, 0, 0, r.Width - 1, r.Height - 1);
                        TextRenderer.DrawText(e.Graphics, b.Text, b.Font, r, Wylaczony, TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix | TextFormatFlags.EndEllipsis);
                    };
                    b.EnabledChanged += delegate { b.Invalidate(); };
                    break;
                case ComboBox cb when cb.DropDownStyle == ComboBoxStyle.DropDownList && cb.DrawMode == DrawMode.Normal:
                    cb.DrawMode = DrawMode.OwnerDrawFixed;
                    cb.DrawItem += (s, e) =>
                    {
                        bool zazn = (e.State & DrawItemState.Selected) != 0 && (e.State & DrawItemState.ComboBoxEdit) == 0;
                        using (var b = new SolidBrush(zazn ? Zaznaczone : Pole)) e.Graphics.FillRectangle(b, e.Bounds);
                        if (e.Index >= 0) TextRenderer.DrawText(e.Graphics, cb.GetItemText(cb.Items[e.Index]), cb.Font, Rectangle.Inflate(e.Bounds, -3, 0), cb.Enabled ? Tekst : Wylaczony,
                            TextFormatFlags.VerticalCenter | TextFormatFlags.Left | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix);
                    };
                    new WylaczonaLista(cb);
                    break;
                case ComboBox cbx: new WylaczonaLista(cbx); break;
                case ListView lv: Lista(lv); break;
                case TabControl tc: Zakladki(tc); break;
            }
        }

        // wyłączoną listę wyboru Windows rysuje na biało, z pominięciem kolorów - po jej rysowaniu malujemy ją po swojemu
        sealed class WylaczonaLista : NativeWindow
        {
            readonly ComboBox cb;
            public WylaczonaLista(ComboBox c)
            {
                cb = c;
                if (c.IsHandleCreated) AssignHandle(c.Handle);
                c.HandleCreated += delegate { AssignHandle(cb.Handle); };
                c.HandleDestroyed += delegate { ReleaseHandle(); };
                c.EnabledChanged += delegate { cb.Invalidate(); };
            }
            protected override void WndProc(ref Message m)
            {
                base.WndProc(ref m);
                if (m.Msg != 0x000F || cb.Enabled) return;   // WM_PAINT
                using (var g = Graphics.FromHwnd(cb.Handle))
                {
                    var r = cb.ClientRectangle;
                    using (var b = new SolidBrush(Color.FromArgb(34, 32, 58))) g.FillRectangle(b, r);
                    using (var p = new Pen(Color.FromArgb(70, 66, 104))) g.DrawRectangle(p, 0, 0, r.Width - 1, r.Height - 1);
                    TextRenderer.DrawText(g, cb.Text, cb.Font, new Rectangle(4, 0, r.Width - 22, r.Height), Wylaczony, TextFormatFlags.VerticalCenter | TextFormatFlags.Left | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix);
                    TextRenderer.DrawText(g, "▾", cb.Font, new Rectangle(r.Width - 18, 0, 16, r.Height), Wylaczony, TextFormatFlags.VerticalCenter | TextFormatFlags.HorizontalCenter);
                }
            }
        }

        // kratka: przykrywa systemowy kwadracik własnym (ciemne pole, fioletowe zaznaczenie, ✓) - tekst rysuje Windows w kolorze Tekst
        static void Kratka(object s, PaintEventArgs e)
        {
            var c = (CheckBox)s; float sk = e.Graphics.DpiX / 96f; int d = (int)Math.Round(15 * sk);
            var r = new Rectangle(0, (c.Height - d) / 2, d, d);
            if (c.CheckAlign == ContentAlignment.MiddleRight) r.X = c.Width - d - 1;
            if (!c.Enabled && c.BackColor.A == 255)
            {   // wyłączony podpis kratki - jasnoszary zamiast prawie niewidocznego systemowego
                var rt = new Rectangle(r.Right + 1, 0, c.Width - r.Right - 1, c.Height);
                using (var b = new SolidBrush(c.BackColor)) e.Graphics.FillRectangle(b, rt);
                TextRenderer.DrawText(e.Graphics, c.Text, c.Font, new Rectangle(r.Right + (int)(3 * sk), 0, rt.Width, c.Height), Wylaczony, TextFormatFlags.VerticalCenter | TextFormatFlags.Left | TextFormatFlags.NoPrefix | TextFormatFlags.EndEllipsis);
            }
            var g = e.Graphics; g.SmoothingMode = SmoothingMode.AntiAlias;
            bool najech = c.ClientRectangle.Contains(c.PointToClient(Cursor.Position));
            using (var p = Zaokraglony(new RectangleF(r.X + 0.5f, r.Y + 0.5f, r.Width - 1, r.Height - 1), 3 * sk))
            {
                using (var b = new SolidBrush(!c.Enabled ? Color.FromArgb(40, 38, 60) : c.Checked ? Akcent : Pole)) g.FillPath(b, p);
                using (var pen = new Pen(c.Checked ? AkcentJasny : najech ? AkcentJasny : Linia)) g.DrawPath(pen, p);
            }
            if (c.Checked)
                using (var pen = new Pen(c.Enabled ? Color.White : Wylaczony, 2f * sk) { StartCap = LineCap.Round, EndCap = LineCap.Round })
                    g.DrawLines(pen, new[] { new PointF(r.X + d * 0.25f, r.Y + d * 0.52f), new PointF(r.X + d * 0.43f, r.Y + d * 0.70f), new PointF(r.X + d * 0.76f, r.Y + d * 0.32f) });
        }

        static void Kolko(object s, PaintEventArgs e)
        {
            var c = (RadioButton)s; float sk = e.Graphics.DpiX / 96f; int d = (int)Math.Round(15 * sk);
            var r = new Rectangle(0, (c.Height - d) / 2, d, d);
            var g = e.Graphics; g.SmoothingMode = SmoothingMode.AntiAlias;
            using (var b = new SolidBrush(Pole)) g.FillEllipse(b, r);
            using (var pen = new Pen(c.Checked ? AkcentJasny : Linia)) g.DrawEllipse(pen, r);
            if (c.Checked) using (var b = new SolidBrush(c.Enabled ? AkcentJasny : Wylaczony)) g.FillEllipse(b, Rectangle.Inflate(r, -(int)(4 * sk), -(int)(4 * sk)));
        }

        // lista ze szczegółami: ciemne wiersze, nagłówki i zaznaczenie w kolorach Velivo (bez systemowego niebieskiego)
        static void Lista(ListView lv)
        {
            if (lv.View != View.Details) return;
            lv.OwnerDraw = true; lv.GridLines = false;   // systemowe linie siatki są jasne - na ciemnym tle raziły
            lv.DrawColumnHeader += (s, e) =>
            {
                using (var b = new SolidBrush(Color.FromArgb(34, 30, 62))) e.Graphics.FillRectangle(b, e.Bounds);
                using (var p = new Pen(Linia)) { e.Graphics.DrawLine(p, e.Bounds.Right - 1, e.Bounds.Top + 3, e.Bounds.Right - 1, e.Bounds.Bottom - 4); e.Graphics.DrawLine(p, e.Bounds.Left, e.Bounds.Bottom - 1, e.Bounds.Right, e.Bounds.Bottom - 1); }
                TextRenderer.DrawText(e.Graphics, e.Header.Text, lv.Font, Rectangle.Inflate(e.Bounds, -5, 0), Szary, Wyrownanie(e.Header.TextAlign) | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis);
            };
            lv.DrawItem += (s, e) => { e.DrawDefault = false; };
            lv.DrawSubItem += (s, e) =>
            {
                bool zazn = e.Item.Selected;
                Color tlo = zazn ? Zaznaczone : e.Item.BackColor.A == 255 && !Systemowy(e.Item.BackColor) && e.Item.BackColor != Pole ? Color.FromArgb(70, 60, 30) : Pole;
                using (var b = new SolidBrush(tlo)) e.Graphics.FillRectangle(b, e.Bounds);
                var kol = e.Item.UseItemStyleForSubItems ? e.Item.ForeColor : e.SubItem.ForeColor;
                var font = e.Item.UseItemStyleForSubItems ? e.Item.Font : e.SubItem.Font;
                var al = e.ColumnIndex < lv.Columns.Count ? lv.Columns[e.ColumnIndex].TextAlign : HorizontalAlignment.Left;
                var rt = Rectangle.Inflate(e.Bounds, -4, 0);
                if (lv.CheckBoxes && e.ColumnIndex == 0)
                {   // kratka wiersza (zaznaczanie działa jak zwykle - klik na niej przełącza Checked)
                    var g = e.Graphics; g.SmoothingMode = SmoothingMode.AntiAlias; int d = 14;
                    var r = new Rectangle(e.Bounds.X + 4, e.Bounds.Y + (e.Bounds.Height - d) / 2, d, d);
                    using (var p = Zaokraglony(new RectangleF(r.X + 0.5f, r.Y + 0.5f, d - 1, d - 1), 3)) using (var b = new SolidBrush(e.Item.Checked ? Akcent : Pole)) using (var pen = new Pen(e.Item.Checked ? AkcentJasny : Linia)) { g.FillPath(b, p); g.DrawPath(pen, p); }
                    if (e.Item.Checked) using (var pen = new Pen(Color.White, 2f) { StartCap = LineCap.Round, EndCap = LineCap.Round })
                        g.DrawLines(pen, new[] { new PointF(r.X + d * 0.25f, r.Y + d * 0.52f), new PointF(r.X + d * 0.43f, r.Y + d * 0.70f), new PointF(r.X + d * 0.76f, r.Y + d * 0.32f) });
                    rt = new Rectangle(r.Right + 4, e.Bounds.Y, Math.Max(0, e.Bounds.Right - r.Right - 6), e.Bounds.Height);
                }
                TextRenderer.DrawText(e.Graphics, e.SubItem.Text, font ?? lv.Font, rt, Jasny(kol),
                    Wyrownanie(al) | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix);
            };
            lv.MouseUp += delegate { lv.Invalidate(); };
            // ostatnia kolumna do prawej krawędzi - inaczej za kolumnami zostaje systemowy biały kawałek nagłówka
            void Wypelnij() { if (lv.Columns.Count > 0 && lv.IsHandleCreated) lv.Columns[lv.Columns.Count - 1].Width = -2; }
            lv.SizeChanged += delegate { Wypelnij(); };
            lv.HandleCreated += delegate { Wypelnij(); };
            lv.ItemChecked += delegate { lv.Invalidate(); };   // OwnerDraw nie odświeża czasem zaznaczenia po kliknięciu
        }

        static TextFormatFlags Wyrownanie(HorizontalAlignment a) => a == HorizontalAlignment.Right ? TextFormatFlags.Right : a == HorizontalAlignment.Center ? TextFormatFlags.HorizontalCenter : TextFormatFlags.Left;

        // zakładki: systemowe nagłówki schowane, nad nimi własne „pigułki” (systemowego paska zakładek nie da się pokolorować)
        static void Zakladki(TabControl tc)
        {
            if (tc.Parent == null) { tc.ParentChanged += delegate { if (tc.Parent != null && !(tc.Tag is FlowLayoutPanel)) Zakladki(tc); }; return; }
            tc.Appearance = TabAppearance.FlatButtons; tc.ItemSize = new Size(0, 1); tc.SizeMode = TabSizeMode.Fixed;
            var pasek = new FlowLayoutPanel { Dock = DockStyle.Top, Height = 32, BackColor = Color.Transparent, Padding = new Padding(2, 4, 0, 0), WrapContents = false };
            tc.Tag = pasek;
            void Odswiez()
            {
                for (int i = 0; i < pasek.Controls.Count; i++)
                {
                    var b = (Button)pasek.Controls[i]; bool a = i == tc.SelectedIndex;
                    b.BackColor = a ? Zaznaczone : Color.FromArgb(30, 28, 52); b.ForeColor = a ? Tekst : Szary; b.FlatAppearance.BorderColor = a ? AkcentJasny : Linia;
                }
            }
            for (int i = 0; i < tc.TabPages.Count; i++)
            {
                int n = i;
                var b = new Button { Text = tc.TabPages[i].Text, AutoSize = true, Height = 26, FlatStyle = FlatStyle.Flat, UseVisualStyleBackColor = false, Margin = new Padding(0, 0, 4, 0), Cursor = Cursors.Hand, Padding = new Padding(8, 0, 8, 0) };
                b.FlatAppearance.MouseOverBackColor = Najechane; b.FlatAppearance.MouseDownBackColor = Zaznaczone;
                b.Click += delegate { tc.SelectedIndex = n; };
                b.Tag = "wlasny";
                pasek.Controls.Add(b);
            }
            tc.SelectedIndexChanged += delegate { Odswiez(); };
            // zakładka przycięta do obszaru strony - systemowa jasna ramka TabControl (koloru nie da się zmienić) znika
            void Klip() { var r = tc.DisplayRectangle; if (r.Width > 0 && r.Height > 0) { var s = tc.Region; tc.Region = new Region(r); s?.Dispose(); } }
            tc.SizeChanged += delegate { Klip(); }; tc.HandleCreated += delegate { Klip(); };
            Odswiez();
            var rodzic = tc.Parent; int idx = rodzic.Controls.GetChildIndex(tc);
            rodzic.Controls.Add(pasek); rodzic.Controls.SetChildIndex(pasek, idx + 1);   // dokowanie: pasek nad zakładkami
        }

        // menu (ikona przy zegarze, menu kontekstowe): ciemne tło, własne najechanie i ✓ rysowane samemu
        sealed class Rysownik : ToolStripProfessionalRenderer
        {
            public Rysownik() : base(new Barwy()) { RoundedEdges = false; }
            protected override void OnRenderItemText(ToolStripItemTextRenderEventArgs e) { e.TextColor = e.Item.Enabled ? Tekst : Wylaczony; base.OnRenderItemText(e); }
            protected override void OnRenderArrow(ToolStripArrowRenderEventArgs e) { e.ArrowColor = Tekst; base.OnRenderArrow(e); }
            protected override void OnRenderItemCheck(ToolStripItemImageRenderEventArgs e)
            {
                var g = e.Graphics; g.SmoothingMode = SmoothingMode.AntiAlias; var r = e.ImageRectangle;
                using (var p = new Pen(Ok, 2f) { StartCap = LineCap.Round, EndCap = LineCap.Round })
                    g.DrawLines(p, new[] { new PointF(r.X + r.Width * 0.2f, r.Y + r.Height * 0.52f), new PointF(r.X + r.Width * 0.42f, r.Y + r.Height * 0.74f), new PointF(r.X + r.Width * 0.8f, r.Y + r.Height * 0.28f) });
            }
        }

        sealed class Barwy : ProfessionalColorTable
        {
            static readonly Color tlo = Color.FromArgb(28, 26, 48);
            public override Color ToolStripDropDownBackground => tlo;
            public override Color ImageMarginGradientBegin => tlo;
            public override Color ImageMarginGradientMiddle => tlo;
            public override Color ImageMarginGradientEnd => tlo;
            public override Color MenuBorder => Linia;
            public override Color MenuItemBorder => AkcentJasny;
            public override Color MenuItemSelected => Najechane;
            public override Color MenuItemSelectedGradientBegin => Najechane;
            public override Color MenuItemSelectedGradientEnd => Najechane;
            public override Color MenuItemPressedGradientBegin => Zaznaczone;
            public override Color MenuItemPressedGradientEnd => Zaznaczone;
            public override Color SeparatorDark => Linia;
            public override Color SeparatorLight => tlo;
            public override Color CheckBackground => tlo;
            public override Color CheckSelectedBackground => Najechane;
            public override Color CheckPressedBackground => Zaznaczone;
            public override Color ToolStripBorder => Linia;
            public override Color ToolStripGradientBegin => tlo;
            public override Color ToolStripGradientMiddle => tlo;
            public override Color ToolStripGradientEnd => tlo;
        }
    }
}
