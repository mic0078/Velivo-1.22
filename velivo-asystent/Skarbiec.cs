using System;
using System.IO;
using System.Security.Cryptography;

namespace VelivoAsystent
{
    // 🔐 pliki nauki: folder Asystent\Nauka, zaszyfrowane kontem Windows (cechy głosu i Twoje zdania - tylko Ty, tylko na tym komputerze); zapis przez .tmp - brak prądu nie psuje pliku
    static class Skarbiec
    {
        internal static string Folder => Path.Combine(Mowa.Folder, "Nauka");
        static readonly byte[] Znak = { (byte)'V', (byte)'X', (byte)'1', 0 };

        internal static void Zapisz(string nazwa, byte[] dane)
        {
            try
            {
                Directory.CreateDirectory(Folder); var p = Path.Combine(Folder, nazwa); var e = ProtectedData.Protect(dane, Znak, DataProtectionScope.CurrentUser);
                using (var f = File.Create(p + ".tmp")) { f.Write(Znak, 0, 4); f.Write(e, 0, e.Length); }
                if (File.Exists(p)) File.Replace(p + ".tmp", p, null); else File.Move(p + ".tmp", p);
            }
            catch (Exception ex) { Mowa.Dziennik("nauka, zapis " + nazwa + ": " + ex.Message); }
        }

        // plik sprzed 22.12 (niezaszyfrowany, w folderze Asystenta) wczytany, zapisany od nowa zaszyfrowany i usunięty
        internal static byte[] Czytaj(string nazwa)
        {
            try
            {
                var p = Path.Combine(Folder, nazwa); var stary = Path.Combine(Mowa.Folder, nazwa);
                if (File.Exists(p))
                {
                    var b = File.ReadAllBytes(p); if (b.Length < 4 || b[0] != Znak[0] || b[1] != Znak[1] || b[2] != Znak[2]) return null;
                    var e = new byte[b.Length - 4]; Buffer.BlockCopy(b, 4, e, 0, e.Length); return ProtectedData.Unprotect(e, Znak, DataProtectionScope.CurrentUser);
                }
                if (!File.Exists(stary)) return null;
                var d = File.ReadAllBytes(stary); Zapisz(nazwa, d); if (File.Exists(p)) File.Delete(stary); return d;
            }
            catch (Exception ex) { Mowa.Dziennik("nauka, odczyt " + nazwa + ": " + ex.Message); return null; }
        }
        internal static void Usun(string nazwa) { foreach (var f in new[] { Folder, Mowa.Folder }) try { var p = Path.Combine(f, nazwa); if (File.Exists(p)) File.Delete(p); } catch (Exception ex) { Mowa.Dziennik("nauka, usuwanie: " + ex.Message); } }
    }
}
