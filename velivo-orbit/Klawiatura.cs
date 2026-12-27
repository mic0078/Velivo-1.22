using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;
using static Velivo.Jezyk;

namespace VelivoOrbit
{
    // ⌨ język klawiatury zamiast literek przy zegarze Windows. Przycisk jest tylko u kogoś, kto ma więcej niż jeden układ
    static class Klawiatura
    {
        [DllImport("user32.dll")] static extern int GetKeyboardLayoutList(int n, [Out] IntPtr[] l);
        [DllImport("user32.dll")] static extern IntPtr GetKeyboardLayout(uint watek);
        [DllImport("user32.dll")] static extern IntPtr ActivateKeyboardLayout(IntPtr k, uint fl);
        [DllImport("user32.dll")] static extern bool PostMessage(IntPtr h, uint m, IntPtr w, IntPtr l);
        [DllImport("user32.dll")] static extern uint GetWindowThreadProcessId(IntPtr h, IntPtr pid);
        [DllImport("shlwapi.dll", CharSet = CharSet.Unicode)] static extern int SHLoadIndirectString(string s, StringBuilder b, int n, IntPtr z);

        internal static Func<List<IntPtr>> Uklady = () => { int n = GetKeyboardLayoutList(0, null); if (n <= 0) return new List<IntPtr>(); var l = new IntPtr[n]; n = GetKeyboardLayoutList(n, l); return l.Take(n).ToList(); };
        internal static Func<IntPtr, IntPtr> Teraz = h => GetKeyboardLayout(h == IntPtr.Zero ? 0 : GetWindowThreadProcessId(h, IntPtr.Zero));
        // prośba, nie rozkaz: okno samo przełącza swój układ, a Orbit nie czeka na zajęty program
        internal static Action<IntPtr, IntPtr> Ustaw = (h, k) => { if (h == IntPtr.Zero) ActivateKeyboardLayout(k, 0); else PostMessage(h, 0x50, IntPtr.Zero, k); };
        static CultureInfo Jezyk(IntPtr k) { try { return CultureInfo.GetCultureInfo((int)(k.ToInt64() & 0xFFFF)); } catch (CultureNotFoundException) { return null; } }
        internal static string Skrot(IntPtr k) => Jezyk(k)?.TwoLetterISOLanguageName.ToUpperInvariant() ?? "?";
        // „polski (Programisty)”: język, a w nawiasie układ, gdy Windows zna jego nazwę
        internal static string Nazwa(IntPtr k)
        {
            var j = Jezyk(k)?.NativeName ?? "?"; int i = j.IndexOf(" (", StringComparison.Ordinal); if (i > 0) j = j.Substring(0, i); int u = (int)(k.ToInt64() >> 16 & 0xFFFF); string id = u.ToString("x8"); if ((u & 0xF000) == 0xF000) id = null;
            try
            {
                using (var r = Microsoft.Win32.Registry.LocalMachine.OpenSubKey(@"SYSTEM\CurrentControlSet\Control\Keyboard Layouts"))
                {
                    if (r == null) return j; if (id == null) id = r.GetSubKeyNames().FirstOrDefault(n => { using (var x = r.OpenSubKey(n)) return int.TryParse(x?.GetValue("Layout Id") as string, NumberStyles.HexNumber, null, out int q) && q == (u & 0xFFF); }); if (id == null) return j;
                    using (var x = r.OpenSubKey(id)) { var b = new StringBuilder(200); var t = x?.GetValue("Layout Display Name") is string s && SHLoadIndirectString(s, b, 200, IntPtr.Zero) == 0 ? b.ToString() : x?.GetValue("Layout Text") as string; return string.IsNullOrEmpty(t) ? j : j + " (" + t + ")"; }
                }
            }
            catch (System.Security.SecurityException) { return j; }
        }
        internal static IntPtr Nastepny(List<IntPtr> l, IntPtr teraz) => l[(l.IndexOf(teraz) + 1) % l.Count];
    }

    sealed partial class Okno
    {
        IntPtr jezykTeraz; internal string SkrotJezyka => Klawiatura.Skrot(jezykTeraz); internal string NazwaJezyka => Klawiatura.Nazwa(jezykTeraz);
        // false = jeden układ, przycisku nie ma
        internal bool SprawdzJezyk(IntPtr program) { var l = Klawiatura.Uklady(); if (l.Count < 2) return false; var t = Klawiatura.Teraz(program); if (l.Contains(t)) jezykTeraz = t; else if (!l.Contains(jezykTeraz)) jezykTeraz = l[0]; return true; }   // okno konsoli nie podaje swojego układu
        internal void ZmienJezyk(IntPtr program)
        {
            var l = Klawiatura.Uklady(); if (l.Count < 2) return; var n = Klawiatura.Nastepny(l, jezykTeraz); Klawiatura.Ustaw(program, n); if (program != IntPtr.Zero) Klawiatura.Ustaw(IntPtr.Zero, n); jezykTeraz = n; Dzwiek.Graj("wiecej", 4); Powiedz(Tr("Klawiatura: ") + Klawiatura.Nazwa(n)); dolny.Jezyk(); listwa?.Jezyk();
        }
    }
}
