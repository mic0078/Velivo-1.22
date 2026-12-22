using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text;

namespace VelivoAsystent
{
    // ⌨ wiedza z Velivo Klawiatury dla Velivo Vox (właściciel 2026-12-22: „Velivo to jeden wielki ekosystem”): Mój słownik (imiona, nazwy) i poprawki, których nauczył się przy pisaniu.
    // TYLKO ODCZYT - pliku klawiatury Asystent nigdy nie zapisuje. W pamięci, bez kopii na dysku i bez słów w dzienniku; zdań, które piszesz, nie bierze.
    static class Klawiatura
    {
        internal sealed class Wiedza { internal readonly HashSet<string> Slowa = new HashSet<string>(); internal readonly Dictionary<string, string> Poprawki = new Dictionary<string, string>(); }
        internal static volatile Wiedza Teraz = new Wiedza();
        static DateTime zPliku;

        // ten sam folder danych co programy Velivo (VelivoData: spis w rejestrze, inaczej Velivo\Dane)
        static string Plik
        {
            get
            {
                string d = null; try { using (var k = Microsoft.Win32.Registry.CurrentUser.OpenSubKey(@"Software\Velivo")) d = k?.GetValue("Dane") as string; } catch (Exception) { }
                if (string.IsNullOrEmpty(d) || !Directory.Exists(d)) d = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Velivo", "Dane");
                return Path.Combine(d, "klawiatura-slowa.bin");
            }
        }

        // true = przybyło albo ubyło słów lub poprawek (wtedy Velivo Vox uczy się od nowa); zajęty lub niepełny plik (klawiatura właśnie zapisuje) - zostaje poprzednia wiedza
        internal static bool Odswiez()
        {
            try
            {
                var p = Plik; if (!File.Exists(p)) return false; var t = File.GetLastWriteTimeUtc(p); if (t == zPliku) return false;
                byte[] b; using (var f = new FileStream(p, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete)) using (var m = new MemoryStream()) { f.CopyTo(m); b = m.ToArray(); }
                var w = Czytaj(Encoding.UTF8.GetString(ProtectedData.Unprotect(b, Encoding.UTF8.GetBytes("Velivo.Keyboard.v1"), DataProtectionScope.CurrentUser)));
                zPliku = t; var s = Teraz; if (s.Slowa.SetEquals(w.Slowa) && s.Poprawki.Count == w.Poprawki.Count && w.Poprawki.All(x => s.Poprawki.TryGetValue(x.Key, out var y) && y == x.Value)) return false;
                Teraz = w; Mowa.Dziennik("klawiatura: " + w.Slowa.Count + " słów, " + w.Poprawki.Count + " poprawek"); return true;
            }
            catch (Exception ex) { Mowa.Dziennik("klawiatura: " + ex.Message); return false; }
        }

        // zapis klawiatury (SwipeTyping.SaveLearned): „+słowo” = Mój słownik, „>błąd<TAB>dobrze” = poprawka; reszta (ślady ręki, pary, zdania) pominięta
        internal static Wiedza Czytaj(string tekst)
        {
            var w = new Wiedza();
            foreach (var l in tekst.Split('\n'))
            {
                if (l.Length < 3) continue;
                if (l[0] == '+') { var s = l.Substring(1).Trim().ToLowerInvariant(); if (s.Length > 2 && s.Length <= 40 && s.All(char.IsLetter)) w.Slowa.Add(s); }
                else if (l[0] == '>') { var q = l.Substring(1).Split('\t'); if (q.Length == 2 && q[0].Length > 1 && q[1].Trim().Length > 1) w.Poprawki[q[0].ToLowerInvariant()] = q[1].Trim(); }
            }
            return w;
        }

        // zdanie wpisane ręką - z Twoimi poprawkami z klawiatury
        internal static string Popraw(string zdanie) => string.Join(" ", (zdanie ?? "").Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries).Select(s => Teraz.Poprawki.TryGetValue(s.ToLowerInvariant(), out var d) ? d : s));
    }
}
