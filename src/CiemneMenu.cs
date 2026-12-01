namespace Velivo
{
    // 🎨 ciemne menu ikony przy zegarze (WinForms ContextMenuStrip) w kolorach Velivo - wspólne dla wszystkich modułów
    sealed class CiemneMenu : System.Windows.Forms.ToolStripProfessionalRenderer
    {
        public CiemneMenu() : base(new Kolory()) { RoundedEdges = false; }
        protected override void OnRenderItemText(System.Windows.Forms.ToolStripItemTextRenderEventArgs e) { e.TextColor = e.Item.Enabled ? System.Drawing.Color.FromArgb(232, 235, 240) : System.Drawing.Color.FromArgb(154, 163, 178); base.OnRenderItemText(e); }
        // tło pozycji rysowane samemu: tabela kolorów bywa pomijana i Windows rysował jasnoniebieskie podświetlenie z białym tekstem (nieczytelne po najechaniu)
        protected override void OnRenderMenuItemBackground(System.Windows.Forms.ToolStripItemRenderEventArgs e)
        {
            var r = new System.Drawing.Rectangle(2, 0, e.Item.Width - 4, e.Item.Height);
            using (var b = new System.Drawing.SolidBrush(e.Item.Selected && e.Item.Enabled ? System.Drawing.Color.FromArgb(76, 56, 140) : System.Drawing.Color.FromArgb(43, 43, 43))) e.Graphics.FillRectangle(b, r);
        }
        protected override void OnRenderSeparator(System.Windows.Forms.ToolStripSeparatorRenderEventArgs e) { using (var p = new System.Drawing.Pen(System.Drawing.Color.FromArgb(70, 70, 76))) e.Graphics.DrawLine(p, 8, e.Item.Height / 2, e.Item.Width - 8, e.Item.Height / 2); }
        protected override void OnRenderItemCheck(System.Windows.Forms.ToolStripItemImageRenderEventArgs e)
        {   // ✓ przy włączonych pozycjach (jasny na ciemnym)
            using (var p = new System.Drawing.Pen(System.Drawing.Color.FromArgb(134, 239, 172), 2)) { var r = e.ImageRectangle; e.Graphics.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias; e.Graphics.DrawLines(p, new[] { new System.Drawing.Point(r.Left + 3, r.Top + r.Height / 2), new System.Drawing.Point(r.Left + r.Width / 2 - 1, r.Bottom - 4), new System.Drawing.Point(r.Right - 3, r.Top + 3) }); }
        }
        protected override void OnRenderImageMargin(System.Windows.Forms.ToolStripRenderEventArgs e) { using (var b = new System.Drawing.SolidBrush(System.Drawing.Color.FromArgb(43, 43, 43))) e.Graphics.FillRectangle(b, e.AffectedBounds); }
        sealed class Kolory : System.Windows.Forms.ProfessionalColorTable
        {
            static readonly System.Drawing.Color T = System.Drawing.Color.FromArgb(43, 43, 43), H = System.Drawing.Color.FromArgb(62, 62, 66), L = System.Drawing.Color.FromArgb(58, 58, 58);
            public override System.Drawing.Color ToolStripDropDownBackground => T; public override System.Drawing.Color MenuBorder => L; public override System.Drawing.Color MenuItemBorder => H;
            public override System.Drawing.Color MenuItemSelected => H; public override System.Drawing.Color MenuItemSelectedGradientBegin => H; public override System.Drawing.Color MenuItemSelectedGradientEnd => H;
            public override System.Drawing.Color SeparatorDark => L; public override System.Drawing.Color SeparatorLight => L;
            public override System.Drawing.Color ImageMarginGradientBegin => T; public override System.Drawing.Color ImageMarginGradientMiddle => T; public override System.Drawing.Color ImageMarginGradientEnd => T;
        }
    }
}
