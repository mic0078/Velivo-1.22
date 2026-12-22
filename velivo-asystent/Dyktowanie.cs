using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Globalization;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using static VelivoAsystent.Jezyk;
using WF = System.Windows.Forms;

namespace VelivoAsystent
{
    // 🎤 dyktowanie Windows (Win+H) jako słuch Asystenta (właściciel 2026-12-22: „jak mówię do Ciebie, tekst jest idealny – też tak chcę”; próba w Notatniku - dobrze).
    // Pasek „Słucham” ma prawdziwe pole tekstowe z kursorem - Windows wpisuje w nie słowa tak samo jak w Notatniku. Głos idzie przez internet do Microsoftu,
    // dlatego tylko za zgodą (dyktowanie = 1). Równolegle słucha model na komputerze (Vosk): mówi, kiedy zdanie się skończyło, i zastępuje dyktowanie bez internetu.
    partial class App
    {
        sealed class PasekMowy : WF.Form
        {
            internal readonly WF.TextBox Pole = new WF.TextBox { BorderStyle = WF.BorderStyle.None, Font = new Font("Segoe UI", 20f), BackColor = Color.FromArgb(0x1C, 0x22, 0x3A), ForeColor = Color.White };
            internal string Tytul = "";
            internal PasekMowy()
            {
                FormBorderStyle = WF.FormBorderStyle.None; TopMost = true; ShowInTaskbar = false; StartPosition = WF.FormStartPosition.Manual; DoubleBuffered = true; Text = "Velivo Asystent"; KeyPreview = true;
                Controls.Add(Pole);
            }
            internal void Ustaw()
            {
                var e = WF.Screen.PrimaryScreen.WorkingArea; Size = new Size(Math.Min(900, e.Width * 9 / 10), 130); Location = new Point(e.Left + (e.Width - Width) / 2, e.Top + e.Height / 4);
                Pole.SetBounds(28, 66, Width - 56, 44);
            }
            protected override void OnPaintBackground(WF.PaintEventArgs e)
            {
                using (var b = new LinearGradientBrush(ClientRectangle, Color.Black, Color.Black, 20f))
                {
                    b.InterpolationColors = new ColorBlend { Colors = new[] { Color.FromArgb(0x1E, 0x3A, 0x5F), Color.FromArgb(0x4B, 0x2A, 0x6B), Color.FromArgb(0x24, 0x55, 0x3F) }, Positions = new[] { 0f, 0.6f, 1f } };
                    e.Graphics.FillRectangle(b, ClientRectangle);
                }
                using (var p = new Pen(Color.FromArgb(0x7C, 0x5C, 0xFF), 3)) e.Graphics.DrawRectangle(p, 1, 1, Width - 3, Height - 3);
                using (var b = new SolidBrush(Pole.BackColor)) e.Graphics.FillRectangle(b, 18, 58, Width - 36, 56);
                using (var f = new Font("Segoe UI Semibold", 16f)) WF.TextRenderer.DrawText(e.Graphics, Tytul, f, new Point(20, 14), Color.White);
            }
        }

        PasekMowy pasek; IntPtr przedPaskiem; DateTime ostatniTekst; int bezTekstu;
        internal bool Dyktuje => Ust("dyktowanie") == "1";

        void DyktowanieStart()
        {
            Mowa.Zaczyna += () => Dispatcher.BeginInvoke(new Action(DyktujStart));
            Mowa.Dyktowanie = byl => Dispatcher.Invoke(() => DyktujTekst(byl));
        }

        // pasek na wierzch, kursor w polu, Win+H; sygnał dźwiękowy dopiero, gdy Windows zdążył włączyć mikrofon - początek zdania się nie gubi
        async void DyktujStart()
        {
            try
            {
                if (!Dyktuje || Mowa.Teraz != Mowa.Stan.Slucha) return;
                if (pasek == null)
                {
                    pasek = new PasekMowy();
                    pasek.Pole.TextChanged += (s, e) => { ostatniTekst = DateTime.UtcNow; if (pasek.Pole.TextLength > 0) Mowa.Slyszy(); };
                    pasek.KeyDown += (s, e) => { if (e.KeyCode == WF.Keys.Escape) { e.SuppressKeyPress = true; pytanie = null; Mowa.Stop(); DyktujKoniec(); } };
                }
                bool nowy = !pasek.Visible; pasek.Tytul = "🎤 " + T("Chwileczkę…"); pasek.Pole.Clear();
                if (nowy)
                {
                    przedPaskiem = GetForegroundWindow(); pasek.Ustaw(); pasek.Show();
                    keybd_event(0x12, 0, 0, UIntPtr.Zero); keybd_event(0x12, 0, 2, UIntPtr.Zero);   // Alt - bez niego Windows nie odda pierwszego planu programowi z zasobnika
                    SetForegroundWindow(pasek.Handle);
                }
                pasek.Activate(); pasek.Pole.Focus(); pasek.Invalidate();
                try { var j = WF.InputLanguage.FromCulture(new CultureInfo(En ? "en-GB" : "pl-PL")) ?? (En ? WF.InputLanguage.FromCulture(new CultureInfo("en-US")) : null); if (j != null) WF.InputLanguage.CurrentInputLanguage = j; } catch (Exception) { }   // dyktowanie słucha w języku klawiatury
                await Task.Delay(150);
                if (!pasek.Visible) return;
                if (GetForegroundWindow() != pasek.Handle) { Mowa.Dziennik("dyktowanie: pasek nie dostał pierwszego planu - słucha model na komputerze"); DyktujKoniec(); return; }
                pasek.Pole.Clear(); if (nowy) Win(0x48);   // Win+H
                await Task.Delay(nowy ? 900 : 100);
                if (!pasek.Visible) return;
                pasek.Tytul = "🎤 " + T("Słucham – mów teraz"); pasek.Invalidate(); System.Media.SystemSounds.Asterisk.Play(); Mowa.OdNowa();
            }
            catch (Exception ex) { Mowa.Dziennik("dyktowanie: " + ex.Message); DyktujKoniec(); }
        }

        // po końcu zdania: tekst z pola, gdy przestał się zmieniać (Windows poprawia go jeszcze chwilę po ostatnim słowie); null = nic nie napisał
        async Task<string> DyktujTekst(bool bylGlos)
        {
            if (pasek == null || !pasek.Visible) return null;
            var start = DateTime.UtcNow; double Od(DateTime t) => (DateTime.UtcNow - t).TotalSeconds;
            while (pasek.Visible)
            {
                bool jest = pasek.Pole.Text.Trim().Length > 0;
                if (jest && Od(ostatniTekst) > 0.8 || Od(start) > (jest ? 6 : bylGlos ? 3.5 : 0.5)) break;
                await Task.Delay(100);
            }
            var w = Regex.Replace(pasek.Pole.Text, @"[.,!?…]+(?=\s|$)", " "); w = Regex.Replace(w, @"\s+", " ").Trim();
            Mowa.Dziennik("dyktowanie Windows: „" + w + "”");
            if (w.Length > 0) { bezTekstu = 0; return w; }
            if (bylGlos && ++bezTekstu == 2) Dymek(T("Dyktowanie Windows nic nie napisało. Sprawdź internet i mikrofon – Asystent słucha teraz sam."), false, true);
            return null;
        }

        void DyktujKoniec()
        {
            if (pasek == null || !pasek.Visible) return;
            bool nasz = GetForegroundWindow() == pasek.Handle; pasek.Hide();   // pole traci kursor - Windows sam kończy dyktowanie
            if (nasz && przedPaskiem != IntPtr.Zero) SetForegroundWindow(przedPaskiem);   // po nieudanym poleceniu wraca okno, w którym pracowałeś
        }
    }
}
