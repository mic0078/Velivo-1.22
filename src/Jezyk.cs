global using static Velivo.Jezyk;
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;

namespace Velivo
{
    // 🌐 język modułów Velivo: wybór zapisany wspólnie (HKCU\Software\Velivo\Wspolne\jezyk – instalator albo ustawienia Velivo),
    // potem język instalatora tego programu (language.txt obok programu), na końcu język Windows; teksty angielskie w Ang (plik modułu)
    static partial class Jezyk
    {
        public static readonly bool En = Ustal();

        static bool Ustal()
        {
            string v = null;
            try { using (var r = Microsoft.Win32.Registry.CurrentUser.OpenSubKey(@"Software\Velivo\Wspolne")) v = (r?.GetValue("jezyk") as string)?.Trim().ToLowerInvariant(); } catch (Exception) { }
            if (v != "pl" && v != "en")
                try { var f = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "language.txt"); if (File.Exists(f)) v = File.ReadAllText(f).Trim().ToLowerInvariant(); } catch (Exception) { }
            if (v == "pl") return false;
            if (v == "en") return true;
            return CultureInfo.CurrentUICulture.TwoLetterISOLanguageName != "pl";
        }

        public static string Tr(string pl) => En && pl != null && Ang.TryGetValue(pl, out var en) ? en : pl;
    }
}
