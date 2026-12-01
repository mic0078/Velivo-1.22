using System;
using System.IO;
using System.Linq;
using System.Runtime.CompilerServices;
using System.Security.Cryptography;
using System.Text;

namespace Velivo.Rdzen
{
    // 🔐 rdzeń Velivo: każde połączenie między moimi urządzeniami dostaje własne, jednorazowe klucze (ECDH P-256, nowe na każde połączenie - jak Signal/WhatsApp:
    // ukradziony kiedyś klucz nie odszyfruje nagranego wcześniej ruchu). Uzgodnienie potwierdzone kluczem moich urządzeń (z parowania) - obcy nie wyliczy kluczy sesji.
    // Ramki: licznik w podpisie (powtórzona, przestawiona albo zmieniona ramka - odrzucona). Pośrednik (serwer Velivo, mój komputer w domu) przepuszcza bajty - nie zna kluczy sesji.
    static class Sesja
    {
        internal sealed class Klucze { public byte[] Enc, Mac; public long Wyslane, Odebrane; }
        static readonly ConditionalWeakTable<Stream, Klucze> tab = new ConditionalWeakTable<Stream, Klucze>();
        static readonly byte[] Znak = Encoding.ASCII.GetBytes("VRZ1");
        internal static Klucze Dla(Stream s) => tab.TryGetValue(s, out var k) ? k : null;

        // klient zaczyna (po połączeniu), serwer odpowiada; obie strony kończą potwierdzeniem - bez klucza grupy nie przejdzie
        internal static void Klient(Stream s, byte[] grupa) => Uzgodnij(s, grupa, true);
        internal static void Serwer(Stream s, byte[] grupa, bool znakPrzeczytany = false) => Uzgodnij(s, grupa, false, znakPrzeczytany);   // znakPrzeczytany: serwer zajrzał już w pierwsze 4 bajty (VRZ1 / prośba o dołączenie)
        static void Uzgodnij(Stream s, byte[] grupa, bool klient, bool znakPrzeczytany = false)
        {
            using (var ja = new ECDiffieHellmanCng(256) { KeyDerivationFunction = ECDiffieHellmanKeyDerivationFunction.Hash, HashAlgorithm = CngAlgorithm.Sha256 })
            {
                var moj = ja.PublicKey.ToByteArray(); var nonce = new byte[16]; using (var r = RandomNumberGenerator.Create()) r.GetBytes(nonce);
                var wyj = new byte[4 + 2 + moj.Length + 16]; Buffer.BlockCopy(Znak, 0, wyj, 0, 4); wyj[4] = (byte)(moj.Length >> 8); wyj[5] = (byte)moj.Length; Buffer.BlockCopy(moj, 0, wyj, 6, moj.Length); Buffer.BlockCopy(nonce, 0, wyj, 6 + moj.Length, 16);
                s.Write(wyj, 0, wyj.Length); s.Flush();
                var z = znakPrzeczytany ? Znak.Concat(Czytaj(s, 2)).ToArray() : Czytaj(s, 6); if (!z.Take(4).SequenceEqual(Znak)) throw new IOException("to nie jest Velivo (rdzeń)");
                int n = z[4] << 8 | z[5]; if (n < 32 || n > 512) throw new IOException("zły klucz sesji");
                var jego = Czytaj(s, n); var jegoNonce = Czytaj(s, 16);
                var wspolny = ja.DeriveKeyMaterial(ECDiffieHellmanCngPublicKey.FromByteArray(jego, CngKeyBlobFormat.EccPublicBlob));
                // zapis rozmowy w stałej kolejności (klient, serwer) - obie strony liczą to samo
                var (pk, nk, ps, ns) = klient ? (moj, nonce, jego, jegoNonce) : (jego, jegoNonce, moj, nonce);
                byte[] mat; using (var h = new HMACSHA256(grupa)) mat = h.ComputeHash(Laczy(Encoding.ASCII.GetBytes("Velivo Rdzen v1"), wspolny, pk, nk, ps, ns));
                byte[] Wyprowadz(string co) { using (var h = new HMACSHA256(mat)) return h.ComputeHash(Encoding.ASCII.GetBytes(co)); }
                var k = new Klucze { Enc = Wyprowadz("szyfr"), Mac = Wyprowadz("podpis") };
                // potwierdzenie: każda strona pokazuje, że wyliczyła te same klucze (czyli zna klucz moich urządzeń)
                byte[] Potw(bool odKlienta) { using (var h = new HMACSHA256(k.Mac)) return h.ComputeHash(Encoding.ASCII.GetBytes(odKlienta ? "potwierdzam-klient" : "potwierdzam-serwer")); }
                var mojeP = Potw(klient); s.Write(mojeP, 0, 32); s.Flush();
                var jegoP = Czytaj(s, 32); var oczek = Potw(!klient); int r0 = 0; for (int i = 0; i < 32; i++) r0 |= jegoP[i] ^ oczek[i];
                if (r0 != 0) throw new IOException("nie od mojego urządzenia (inny klucz)");
                tab.Remove(s); tab.Add(s, k);
            }
        }
        static byte[] Laczy(params byte[][] cz) { var o = new byte[cz.Sum(x => x.Length)]; int p = 0; foreach (var c in cz) { Buffer.BlockCopy(c, 0, o, p, c.Length); p += c.Length; } return o; }
        static byte[] Czytaj(Stream s, int n) { var b = new byte[n]; int o = 0; while (o < n) { int r = s.Read(b, o, n - o); if (r <= 0) throw new EndOfStreamException(); o += r; } return b; }

        // ramka sesji: IV (16) + szyfrogram + podpis (32) z licznikiem kierunku
        internal static byte[] Szyfruj(Klucze k, byte[] plain)
        {
            using (var aes = Aes.Create())
            {
                aes.Key = k.Enc; aes.GenerateIV(); aes.Mode = CipherMode.CBC; aes.Padding = PaddingMode.PKCS7;
                byte[] c; using (var t = aes.CreateEncryptor()) c = t.TransformFinalBlock(plain, 0, plain.Length);
                var o = new byte[16 + c.Length + 32]; Buffer.BlockCopy(aes.IV, 0, o, 0, 16); Buffer.BlockCopy(c, 0, o, 16, c.Length);
                var mac = Podpis(k.Mac, k.Wyslane++, o, 16 + c.Length); Buffer.BlockCopy(mac, 0, o, 16 + c.Length, 32);
                return o;
            }
        }
        internal static byte[] Odszyfruj(Klucze k, byte[] o, int n)
        {
            if (n < 16 + 16 + 32) return null;
            var mac = Podpis(k.Mac, k.Odebrane, o, n - 32); int r = 0; for (int i = 0; i < 32; i++) r |= mac[i] ^ o[n - 32 + i]; if (r != 0) return null;
            k.Odebrane++;
            using (var aes = Aes.Create())
            {
                aes.Key = k.Enc; var iv = new byte[16]; Buffer.BlockCopy(o, 0, iv, 0, 16); aes.IV = iv; aes.Mode = CipherMode.CBC; aes.Padding = PaddingMode.PKCS7;
                using (var t = aes.CreateDecryptor()) return t.TransformFinalBlock(o, 16, n - 16 - 32);
            }
        }
        static byte[] Podpis(byte[] klucz, long licznik, byte[] b, int n) { using (var h = new HMACSHA256(klucz)) { h.TransformBlock(BitConverter.GetBytes(licznik), 0, 8, null, 0); h.TransformFinalBlock(b, 0, n); return h.Hash; } }
    }
}
