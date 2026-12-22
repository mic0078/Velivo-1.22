using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.Sockets;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;

namespace VelivoRamSilnik
{
    // 🧠 Silnik RAM-dysku Velivo: dysk iSCSI (RFC 7143) widoczny tylko na tym komputerze (127.0.0.1). Windows łączy się z nim własnym, wbudowanym inicjatorem - bez cudzego sterownika.
    // Dane idą z gniazda wprost do pamięci dysku i z powrotem, bez dodatkowego kopiowania.
    sealed class Silnik : IDisposable
    {
        internal readonly Pamiec Pamiec; internal readonly string Nazwa, Seria; internal readonly int Port; internal Action<string> Dziennik = t => { };
        internal readonly byte Rodzaj, Ziarno;   // jak dysk przedstawia się Windows: 2 = miejsce brane w miarę zapisu, 0 = jak SSD; ziarno zwalniania: 8 = 4 KB, 128 = 64 KB
        internal readonly long[] Licznik = new long[256]; internal long Bajty, Zwolnione, Praca; internal string Ustalenia = "", Nieznane = "";
        readonly TcpListener nasluch; readonly HashSet<Sesja> sesje = new HashSet<Sesja>(); int nr; volatile bool koniec;
        internal long Sektory => Pamiec.Rozmiar / Sesja.Sektor;

        internal Silnik(long rozmiar, string nazwa, string seria, int port = 0, byte rodzaj = 2, byte ziarno = 8)
        {
            Rodzaj = rodzaj; Ziarno = ziarno;
            Pamiec = new Pamiec(rozmiar); Nazwa = nazwa; Seria = seria; nasluch = new TcpListener(IPAddress.Loopback, port); nasluch.Server.ReceiveBufferSize = nasluch.Server.SendBufferSize = 4 << 20; nasluch.Start();   // okno TCP ustala się przy nawiązaniu połączenia, więc bufor trzeba dać już nasłuchowi
            Port = ((IPEndPoint)nasluch.LocalEndpoint).Port;
            new Thread(() => { while (!koniec) try { var g = nasluch.AcceptSocket(); var s = new Sesja(this, g); lock (sesje) sesje.Add(s); new Thread(s.Praca) { IsBackground = true, Name = "iscsi", Priority = ThreadPriority.Highest }.Start(); } catch (Exception) when (koniec) { } catch (SocketException ex) { Dziennik(ex.Message); } }) { IsBackground = true, Name = "nasluch" }.Start();
        }
        internal ushort NowyNumer() => (ushort)(Interlocked.Increment(ref nr) % 65535 + 1);
        internal void Usun(Sesja s) { lock (sesje) sesje.Remove(s); }
        // ten sam komputer łączy się od nowa - poprzednie połączenie jest martwe
        internal void ZamknijPoprzednie(Sesja nowa) { Sesja[] l; lock (sesje) l = sesje.Where(x => x != nowa && x.Kto == nowa.Kto).ToArray(); foreach (var x in l) x.Zamknij(); }
        public void Dispose() { koniec = true; nasluch.Stop(); Sesja[] l; lock (sesje) l = sesje.ToArray(); foreach (var x in l) x.Zamknij(); foreach (var x in l) x.Skonczona.WaitOne(3000); if (l.All(x => x.Skonczona.WaitOne(0))) Pamiec.Dispose(); }
    }

    sealed unsafe class Sesja
    {
        internal const int Sektor = 512, MaxDane = 262144, MaxSeria = 16776192; const int Okno = 128, Paczka = 8;
        [StructLayout(LayoutKind.Sequential)] struct Buf { public uint Dl; public byte* Dane; }
        [DllImport("ws2_32.dll", SetLastError = true)] static extern int recv(IntPtr s, byte* b, int n, int flagi);
        [DllImport("ws2_32.dll", SetLastError = true)] static extern int WSASend(IntPtr s, Buf* b, int ile, out int wyslane, int flagi, IntPtr o, IntPtr r);

        sealed class Zapis { public uint Itt, Ttt; public long Od, Bylo, Dlugosc, Seria; public uint R2t, Sn; public byte Blad; public bool Parametry; public byte[] Lista, Cdb; public long Reszta; public bool Nadmiar; }

        readonly Silnik silnik; readonly Socket g; readonly IntPtr h; readonly Pamiec p; internal string Kto; internal readonly ManualResetEvent Skonczona = new ManualResetEvent(false);
        readonly byte[] we = new byte[48]; readonly Dictionary<uint, Zapis> zapisy = new Dictionary<uint, Zapis>(); uint stat = 1, ocz, ttt; int maxWysylka = 8192, maxSeria = 262144, pierwsza = 65536; bool zalogowany, odkrywanie; ushort tsih; byte[] smieci;

        internal Sesja(Silnik s, Socket gniazdo) { silnik = s; p = s.Pamiec; g = gniazdo; g.NoDelay = true; h = g.Handle; g.Blocking = false; try { g.IOControl(unchecked((int)0x98000017), BitConverter.GetBytes(1), null); } catch (SocketException) { } }   // potwierdzenia TCP od razu, bez zbierania
        internal void Zamknij() { try { g.Shutdown(SocketShutdown.Both); } catch (Exception) { } g.Close(); }
        internal void Praca()
        {
            try { while (Pakiet()) { } }
            catch (IOException) { }
            catch (Exception ex) { silnik.Dziennik(ex.ToString()); }
            finally { Zamknij(); Marshal.FreeHGlobal((IntPtr)bufor); silnik.Usun(this); Skonczona.Set(); }
        }

        // ---------- gniazdo ----------
        // Między poleceniami krótkie czuwanie (do 0,1 ms), dopiero potem sen: budzenie wątku trwa dłużej niż obsługa polecenia. Bez ruchu silnik nie zajmuje procesora.
        const int Bufor = 131072; readonly byte* bufor = (byte*)Marshal.AllocHGlobal(Bufor); int bOd, bDo; static readonly long Czuwanie = Environment.ProcessorCount >= 4 ? Stopwatch.Frequency / 10000 : 0;
        int Odbierz(byte* b, int n)
        {
            long od = 0; while (true)
            {
                int k = recv(h, b, n, 0); if (k > 0) return k; if (k == 0 || Marshal.GetLastWin32Error() != 10035) throw new IOException(); long t = Stopwatch.GetTimestamp(); if (od == 0) od = t;
                if (t - od < Czuwanie) Thread.SpinWait(30); else { g.Poll(-1, SelectMode.SelectRead); od = 0; }
            }
        }
        void Czytaj(byte* b, int n)
        {
            while (n > 0)
            {
                if (bOd == bDo) { if (n >= 32768) { int k = Odbierz(b, n); b += k; n -= k; continue; } bOd = 0; bDo = Odbierz(bufor, Bufor); }
                int m = Math.Min(n, bDo - bOd); Buffer.MemoryCopy(bufor + bOd, b, n, m); bOd += m; b += m; n -= m;
            }
        }
        byte[] CzytajTablice(int n) { var t = new byte[n]; if (n > 0) fixed (byte* b = t) Czytaj(b, n); return t; }
        void Pomin(int n) { if (smieci == null) smieci = new byte[65536]; fixed (byte* b = smieci) while (n > 0) { int k = Math.Min(n, 65536); Czytaj(b, k); n -= k; } }
        void Wyslij(Buf* b, int ile)
        {
            while (ile > 0)
            {
                if (WSASend(h, b, ile, out int w, 0, IntPtr.Zero, IntPtr.Zero) != 0) { if (Marshal.GetLastWin32Error() != 10035) throw new IOException(); g.Poll(-1, SelectMode.SelectWrite); continue; }
                while (ile > 0 && w >= b->Dl) { w -= (int)b->Dl; b++; ile--; }
                if (ile > 0) { b->Dane += w; b->Dl -= (uint)w; }
            }
        }
        void Wyslij(byte[] n, byte[] dane = null)
        {
            int d = dane?.Length ?? 0; n[5] = (byte)(d >> 16); n[6] = (byte)(d >> 8); n[7] = (byte)d; var t = new byte[48 + (d + 3 & ~3)]; Buffer.BlockCopy(n, 0, t, 0, 48); if (d > 0) Buffer.BlockCopy(dane, 0, t, 48, d);
            fixed (byte* b = t) { var x = new Buf { Dl = (uint)t.Length, Dane = b }; Wyslij(&x, 1); }
        }
        static uint U32(byte[] b, int i) => (uint)(b[i] << 24 | b[i + 1] << 16 | b[i + 2] << 8 | b[i + 3]);
        static ulong U64(byte[] b, int i) => (ulong)U32(b, i) << 32 | U32(b, i + 4);
        static long Lba(byte[] c) { ulong v = U64(c, 2); return v > long.MaxValue ? long.MaxValue : (long)v; }
        static int U16(byte[] b, int i) => b[i] << 8 | b[i + 1];
        static void P32(byte[] b, int i, uint v) { b[i] = (byte)(v >> 24); b[i + 1] = (byte)(v >> 16); b[i + 2] = (byte)(v >> 8); b[i + 3] = (byte)v; }
        static void P64(byte[] b, int i, ulong v) { P32(b, i, (uint)(v >> 32)); P32(b, i + 4, (uint)v); }
        byte[] Naglowek(byte op, byte flagi, uint itt, bool licz = true) { var n = new byte[48]; n[0] = op; n[1] = flagi; P32(n, 16, itt); P32(n, 24, licz ? stat++ : stat); P32(n, 28, ocz); P32(n, 32, ocz + Okno - 1); return n; }

        bool Pakiet()
        {
            fixed (byte* b = we) Czytaj(b, 48); long start = Stopwatch.GetTimestamp(); try { return Obsluz(); } finally { silnik.Praca += Stopwatch.GetTimestamp() - start; }
        }
        bool Obsluz()
        {
            int op = we[0] & 0x3F, dl = we[5] << 16 | we[6] << 8 | we[7]; bool pilny = (we[0] & 0x40) != 0; if (we[4] > 0) Pomin(we[4] * 4);
            if (!zalogowany && op != 3 || dl > MaxDane) return false; uint itt = U32(we, 16);
            if (op == 3) { Logowanie(CzytajPary(dl), itt); return !koniecLogowania; }
            if (op != 5 && op != 0x10 && !pilny) { if (U32(we, 24) != ocz) { Pomin(dl + 3 & ~3); return true; } ocz++; }   // powtórzony albo spoza kolejki numer polecenia - pomijany
            switch (op)
            {
                case 0: { var d = CzytajTablice(dl); Pomin(-dl & 3); if (itt != uint.MaxValue) { var n = Naglowek(0x20, 0x80, itt); P32(n, 20, uint.MaxValue); Wyslij(n, d.Length > maxWysylka ? d.Take(maxWysylka).ToArray() : d); } return true; }
                case 1: Polecenie(itt, dl); return true;
                case 2: { Pomin(dl + 3 & ~3); int f = we[1] & 0x7F; if (f == 1) zapisy.Remove(U32(we, 20)); else zapisy.Clear(); var n = Naglowek(0x22, 0x80, itt); if (f == 8 || f > 8) n[2] = 5; Wyslij(n); return true; }
                case 4: { var q = CzytajPary(dl); var n = Naglowek(0x24, 0x80, itt); P32(n, 20, uint.MaxValue); Wyslij(n, Pary(q.Any(x => x.Key == "SendTargets") ? new[] { "TargetName=" + silnik.Nazwa, "TargetAddress=127.0.0.1:" + silnik.Port + ",1" } : new string[0])); return true; }
                case 5: DaneZapisu(itt, dl); return true;
                case 6: Pomin(dl + 3 & ~3); Wyslij(Naglowek(0x26, 0x80, itt)); return false;
                default: { var zly = (byte[])we.Clone(); Pomin(dl + 3 & ~3); var n = Naglowek(0x3F, 0x80, uint.MaxValue); n[2] = 5; Wyslij(n, zly); return true; }
            }
        }

        // ---------- logowanie ----------
        bool koniecLogowania;
        List<KeyValuePair<string, string>> CzytajPary(int dl) { var t = CzytajTablice(dl); Pomin(-dl & 3); return Encoding.UTF8.GetString(t).Split(new[] { '\0' }, StringSplitOptions.RemoveEmptyEntries).Where(x => x.IndexOf('=') > 0).Select(x => new KeyValuePair<string, string>(x.Substring(0, x.IndexOf('=')), x.Substring(x.IndexOf('=') + 1))).ToList(); }
        static byte[] Pary(IEnumerable<string> l) => Encoding.UTF8.GetBytes(string.Concat(l.Select(x => x + "\0")));
        void Logowanie(List<KeyValuePair<string, string>> q, uint itt)
        {
            int teraz = we[1] >> 2 & 3, dalej = we[1] & 3; bool przejscie = (we[1] & 0x80) != 0; ocz = U32(we, 24); var o = new List<string>(); int blad = 0;
            foreach (var x in q)
            {
                int.TryParse(x.Value, out int v); int Mniej(int moje) => Math.Min(moje, v);
                switch (x.Key)
                {
                    case "InitiatorName": Kto = x.Value + "|" + BitConverter.ToString(we, 8, 6); break;
                    case "SessionType": odkrywanie = x.Value == "Discovery"; break;
                    case "TargetName": if (x.Value != silnik.Nazwa) blad = 0x0203; break;
                    case "InitiatorAlias": break;
                    case "AuthMethod": if (x.Value.Split(',').Contains("None")) o.Add("AuthMethod=None"); else blad = 0x0201; break;
                    case "HeaderDigest": case "DataDigest": o.Add(x.Key + "=None"); if (!x.Value.Split(',').Contains("None")) blad = 0x0200; break;
                    case "MaxRecvDataSegmentLength": if (v >= 512) maxWysylka = Math.Min(v, MaxDane); o.Add("MaxRecvDataSegmentLength=" + MaxDane); break;
                    case "InitialR2T": o.Add("InitialR2T=Yes"); break;
                    case "ImmediateData": o.Add("ImmediateData=" + x.Value); break;
                    case "MaxBurstLength": o.Add("MaxBurstLength=" + (maxSeria = Mniej(MaxSeria))); break;
                    case "FirstBurstLength": o.Add("FirstBurstLength=" + (pierwsza = Mniej(MaxDane))); break;
                    case "MaxConnections": case "MaxOutstandingR2T": o.Add(x.Key + "=1"); break;
                    case "DataPDUInOrder": case "DataSequenceInOrder": o.Add(x.Key + "=Yes"); break;
                    case "DefaultTime2Wait": o.Add("DefaultTime2Wait=" + Math.Max(2, v)); break;
                    case "DefaultTime2Retain": case "ErrorRecoveryLevel": o.Add(x.Key + "=0"); break;
                    case "IFMarker": case "OFMarker": o.Add(x.Key + "=No"); break;
                    default: o.Add(x.Key + "=NotUnderstood"); break;
                }
            }
            if (!odkrywanie) silnik.Ustalenia += string.Concat(q.Where(x => x.Key.Contains("Length") || x.Key == "InitialR2T" || x.Key == "ImmediateData").Select(x => x.Key + "=" + x.Value + " "));
            if (Kto == null) blad = 0x0207; if (q.Any(x => x.Key == "InitiatorName") && !odkrywanie) { o.Add("TargetPortalGroupTag=1"); if (!q.Any(x => x.Key == "TargetName")) blad = 0x0207; }
            bool gotowe = przejscie && dalej == 3 && blad == 0; if (gotowe && tsih == 0) tsih = silnik.NowyNumer();
            var n = Naglowek(0x23, (byte)((przejscie && blad == 0 ? 0x80 : 0) | teraz << 2 | (przejscie && blad == 0 ? dalej : 0)), itt); Buffer.BlockCopy(we, 8, n, 8, 6); n[14] = (byte)(tsih >> 8); n[15] = (byte)tsih; n[36] = (byte)(blad >> 8); n[37] = (byte)blad;
            Wyslij(n, Pary(blad == 0 ? o : new List<string>())); if (blad != 0) { koniecLogowania = true; return; }
            if (gotowe) { zalogowany = true; if (!odkrywanie) silnik.ZamknijPoprzednie(this); }
        }

        // ---------- polecenia dysku (SCSI) ----------
        void Stan(uint itt, byte stan, byte[] sens = null, long reszta = 0, bool nadmiar = false) { var n = Naglowek(0x21, (byte)(0x80 | (reszta > 0 ? nadmiar ? 4 : 2 : 0)), itt); n[3] = stan; P32(n, 44, (uint)reszta); Wyslij(n, sens); }
        static byte[] Sens(byte klucz, byte asc, byte ascq = 0) { var s = new byte[20]; s[1] = 18; s[2] = 0x70; s[4] = klucz; s[9] = 10; s[14] = asc; s[15] = ascq; return s; }
        void Blad(uint itt, byte klucz, byte asc, byte ascq, uint oczekiwane) => Stan(itt, 2, Sens(klucz, asc, ascq), oczekiwane);

        void Polecenie(uint itt, int dl)
        {
            var c = new byte[16]; Buffer.BlockCopy(we, 32, c, 0, 16); uint chce = U32(we, 20); silnik.Licznik[c[0]]++; silnik.Bajty += chce; bool pisze = (we[1] & 0x20) != 0; bool lun0 = U64(we, 8) == 0; int op = c[0];
            if (op == 0x0A || op == 0x2A || op == 0xAA || op == 0x8A || op == 0x42 || op == 0x41 || op == 0x93 || (op == 0x2F || op == 0xAF || op == 0x8F) && (c[1] & 6) == 2) { if (lun0) { Zapisuj(c, itt, chce, dl); return; } }
            Pomin(dl + 3 & ~3); if (pisze && chce > dl) { zapisy[itt] = new Zapis { Itt = itt, Blad = 0x20, Dlugosc = chce, Bylo = dl, Cdb = c }; ProsODane(zapisy[itt]); return; }
            if (!lun0 && op != 0x12 && op != 0xA0 && op != 3) { Blad(itt, 5, 0x25, 0, chce); return; }
            switch (op)
            {
                case 0x00: case 0x1B: case 0x1E: case 0x35: case 0x91: Stan(itt, 0, null, chce); return;
                case 0x08: Odczyt(itt, (c[1] & 0x1F) << 16 | c[2] << 8 | c[3], c[4] == 0 ? 256 : c[4], chce); return;
                case 0x28: Odczyt(itt, U32(c, 2), U16(c, 7), chce, c[1]); return;
                case 0xA8: Odczyt(itt, U32(c, 2), U32(c, 6), chce, c[1]); return;
                case 0x88: Odczyt(itt, Lba(c), U32(c, 10), chce, c[1]); return;
                case 0x2F: Zakres(itt, U32(c, 2), U16(c, 7), chce, c[1]); return;
                case 0xAF: Zakres(itt, U32(c, 2), U32(c, 6), chce, c[1]); return;
                case 0x8F: Zakres(itt, Lba(c), U32(c, 10), chce, c[1]); return;
                case 0x03: Odpowiedz(itt, Sens(0, 0).Skip(2).ToArray(), c[4], chce); return;
                case 0x12: Kartoteka(itt, c, lun0, chce); return;
                case 0x1A: Odpowiedz(itt, Tryb(c, false), c[4], chce, c); return;
                case 0x5A: Odpowiedz(itt, Tryb(c, true), (uint)U16(c, 7), chce, c); return;
                case 0x25: { if ((c[8] & 1) == 0 && U32(c, 2) != 0) { Blad(itt, 5, 0x24, 0, chce); return; } var o = new byte[8]; P32(o, 0, (uint)Math.Min(uint.MaxValue, silnik.Sektory - 1)); P32(o, 4, Sektor); Odpowiedz(itt, o, 8, chce); return; }
                case 0x9E: { if ((c[1] & 0x1F) == 0x12) { StanMiejsca(itt, c, chce); return; } if ((c[1] & 0x1F) != 0x10) { Blad(itt, 5, 0x20, 0, chce); return; } var o = new byte[32]; P64(o, 0, (ulong)silnik.Sektory - 1); P32(o, 8, Sektor); o[13] = 3; o[14] = 0xC0; Odpowiedz(itt, o, U32(c, 10), chce); return; }   // 4 KB fizycznie; zwalnianie pamięci obsługiwane, zwolnione = zera
                case 0xA0: { var o = new byte[16]; o[3] = 8; Odpowiedz(itt, o, U32(c, 6), chce); return; }
                case 0xA3: if ((c[1] & 0x1F) == 0x0C) Odpowiedz(itt, Obslugiwane(c), U32(c, 6), chce, c); else Blad(itt, 5, 0x20, 0, chce); return;
                default: silnik.Nieznane += op.ToString("X2") + " "; Blad(itt, 5, 0x20, 0, chce); return;
            }
        }
        void Odpowiedz(uint itt, byte[] o, uint miejsce, uint chce, byte[] c = null)
        {
            if (o == null) { Blad(itt, 5, 0x24, 0, chce); return; } uint n = (uint)Math.Min(o.Length, miejsce); fixed (byte* b = o) Dane(itt, null, b, 0, n, chce);
        }
        // GET LBA STATUS: od podanego miejsca kolejne odcinki zajęte / zwolnione
        void StanMiejsca(uint itt, byte[] c, uint chce)
        {
            long lba = Lba(c); if (lba >= silnik.Sektory) { Blad(itt, 5, 0x21, 0, chce); return; } int max = (int)Math.Min(64, Math.Max(1, ((long)U32(c, 10) - 8) / 16)); var o = new byte[8 + max * 16]; int n = 0;
            while (n < max && lba < silnik.Sektory) { long dl = p.Odcinek(lba * Sektor, out bool zajety) / Sektor; P64(o, 8 + n * 16, (ulong)lba); P32(o, 16 + n * 16, (uint)Math.Min(dl, uint.MaxValue)); o[20 + n * 16] = (byte)(zajety ? 0 : 1); lba += dl; n++; }
            Array.Resize(ref o, 8 + n * 16); P32(o, 0, (uint)(4 + n * 16)); Odpowiedz(itt, o, U32(c, 10), chce);
        }
        // REPORT SUPPORTED OPERATION CODES
        static readonly byte[][] Znane = { new byte[] { 0x00, 6 }, new byte[] { 0x03, 6 }, new byte[] { 0x08, 6 }, new byte[] { 0x0A, 6 }, new byte[] { 0x12, 6 }, new byte[] { 0x1A, 6 }, new byte[] { 0x1B, 6 }, new byte[] { 0x1E, 6 }, new byte[] { 0x25, 10 }, new byte[] { 0x28, 10 }, new byte[] { 0x2A, 10 }, new byte[] { 0x2F, 10 }, new byte[] { 0x35, 10 }, new byte[] { 0x41, 10 }, new byte[] { 0x42, 10 }, new byte[] { 0x5A, 10 },
            new byte[] { 0x88, 16 }, new byte[] { 0x8A, 16 }, new byte[] { 0x8F, 16 }, new byte[] { 0x91, 16 }, new byte[] { 0x93, 16 }, new byte[] { 0x9E, 16, 0x10 }, new byte[] { 0x9E, 16, 0x12 }, new byte[] { 0xA0, 12 }, new byte[] { 0xA3, 12, 0x0C }, new byte[] { 0xA8, 12 }, new byte[] { 0xAA, 12 }, new byte[] { 0xAF, 12 } };
        static byte[] Obslugiwane(byte[] c)
        {
            int jak = c[2] & 7; if (jak == 0 && (c[2] & 0x80) == 0) { var o = new byte[4 + Znane.Length * 8]; P32(o, 0, (uint)(Znane.Length * 8)); for (int i = 0; i < Znane.Length; i++) { var z = Znane[i]; o[4 + i * 8] = z[0]; if (z.Length > 2) { o[7 + i * 8] = z[2]; o[9 + i * 8] = 1; } o[11 + i * 8] = z[1]; } return o; }
            if (jak > 3 || (c[2] & 0x80) != 0) return null; var x = Znane.FirstOrDefault(y => y[0] == c[3] && (y.Length == 2 || y[2] == U16(c, 4))); bool pod = Znane.Any(y => y[0] == c[3] && y.Length > 2); if (jak == 1 && pod || jak == 2 && !pod) return null; if (x == null) return new byte[] { 0, 1, 0, 0 };
            var w = new byte[4 + x[1]]; w[1] = 3; w[3] = x[1]; for (int i = 5; i < w.Length - 1; i++) w[i] = 0xFF; w[4] = x[0]; if (x.Length > 2) w[5] = 0x1F; else if (x[0] == 0x28 || x[0] == 0xA8 || x[0] == 0x88 || x[0] == 0x2A || x[0] == 0xAA || x[0] == 0x8A) w[5] = 0x18; else w[5] = (byte)(x[0] == 0x2F || x[0] == 0xAF || x[0] == 0x8F ? 0x12 : 0); return w;
        }
        bool Dobry(uint itt, long lba, long ile, uint chce, byte flagi) { if ((flagi & 0xE0) != 0) { Blad(itt, 5, 0x24, 0, chce); return false; } if (lba < 0 || lba > silnik.Sektory || ile > silnik.Sektory - lba) { Blad(itt, 5, 0x21, 0, chce); return false; } return true; }
        void Zakres(uint itt, long lba, long ile, uint chce, byte flagi) { if ((flagi & 6) != 0) Blad(itt, 5, 0x24, 0, chce); else if (Dobry(itt, lba, ile, chce, flagi)) Stan(itt, 0, null, chce); }
        void Odczyt(uint itt, long lba, long ile, uint chce, byte flagi = 0) { if (Dobry(itt, lba, ile, chce, flagi)) Dane(itt, p, null, lba * Sektor, ile * Sektor, chce); }

        // dane dla Windows: nagłówek i pamięć dysku jednym wysłaniem, ostatni pakiet niesie od razu stan
        void Dane(uint itt, Pamiec z, byte* b, long od, long dl, uint chce)
        {
            long wyslij = Math.Min(dl, chce), poszlo = 0; uint nr = 0; bool nadmiar = dl > chce; long reszta = Math.Abs(dl - chce); if (wyslij == 0) { Stan(itt, 0, null, reszta, nadmiar); return; } uint zero = 0; int k = 0, pak = 0; var bufy = stackalloc Buf[Paczka * (MaxDane / Pamiec.Strona + 4)]; var nag = stackalloc byte[Paczka * 48];
            while (poszlo < wyslij)
            {
                int n = (int)Math.Min(wyslij - poszlo, Math.Min(maxWysylka, maxSeria - poszlo % maxSeria)); bool ost = poszlo + n == wyslij, seria = ost || (poszlo + n) % maxSeria == 0; var h2 = Naglowek(0x25, (byte)((seria ? 0x80 : 0) | (ost ? 1 : 0) | (ost && reszta > 0 ? nadmiar ? 4 : 2 : 0)), itt, ost); if (!ost) P32(h2, 24, 0);
                h2[5] = (byte)(n >> 16); h2[6] = (byte)(n >> 8); h2[7] = (byte)n; P32(h2, 20, uint.MaxValue); P32(h2, 36, nr++); P32(h2, 40, (uint)poszlo); if (ost) P32(h2, 44, (uint)reszta);
                Marshal.Copy(h2, 0, (IntPtr)(nag + pak * 48), 48); bufy[k++] = new Buf { Dl = 48, Dane = nag + pak++ * 48 }; int r = n; long m = od + poszlo; while (r > 0) { int j = r; var a = z == null ? b + m : z.Czytaj(m, r, out j); bufy[k++] = new Buf { Dl = (uint)j, Dane = a }; m += j; r -= j; }
                if ((n & 3) != 0) bufy[k++] = new Buf { Dl = (uint)(-n & 3), Dane = (byte*)&zero }; poszlo += n; if (ost || pak == Paczka) { Wyslij(bufy, k); k = pak = 0; }
            }
        }

        // ---------- zapis ----------
        void Zapisuj(byte[] c, uint itt, uint chce, int dl)
        {
            int op = c[0]; long lba = op == 0x0A ? (c[1] & 0x1F) << 16 | c[2] << 8 | c[3] : op == 0x8A || op == 0x93 || op == 0x8F ? Lba(c) : U32(c, 2), ile = op == 0x0A ? c[4] == 0 ? 256 : c[4] : op == 0x2A || op == 0x41 || op == 0x2F ? U16(c, 7) : op == 0xAA || op == 0xAF ? U32(c, 6) : U32(c, 10);
            var z = new Zapis { Itt = itt, Cdb = c, Od = lba * Sektor, Dlugosc = ile * Sektor }; bool porownaj = op == 0x2F || op == 0xAF || op == 0x8F, par = op == 0x42 || op == 0x41 || op == 0x93 || porownaj;
            if (par) { z.Parametry = true; z.Dlugosc = porownaj ? ile * Sektor : op == 0x42 ? U16(c, 7) : (c[1] & 1) != 0 && op == 0x93 ? 0 : Sektor; if (Math.Min(z.Dlugosc, chce) > MaxSeria || porownaj && (c[1] & 0xE0) != 0) z.Blad = 0x24; z.Lista = new byte[z.Blad != 0 ? 0 : Math.Min(z.Dlugosc, chce)]; if (op != 0x42 && !porownaj && ((c[1] & 0xE6) != 0 || (c[1] & 0x10) != 0 && (c[1] & 8) == 0 || chce != z.Dlugosc || ile > 4194303)) z.Blad = 0x24; }
            else if ((op != 0x0A) && (c[1] & 0xE0) != 0) z.Blad = 0x24;
            if (op != 0x42 && z.Blad == 0 && (lba < 0 || lba > silnik.Sektory || ile > silnik.Sektory - lba)) z.Blad = 0x21;
            z.Reszta = Math.Abs(z.Dlugosc - chce); z.Nadmiar = z.Dlugosc > chce; bool obciete = !par && z.Nadmiar; if (z.Blad != 0 || !z.Nadmiar) z.Dlugosc = chce; else z.Dlugosc = chce;
            long uzyteczne = par ? z.Lista.Length : Math.Min(ile * Sektor, chce); z.Seria = uzyteczne; if (obciete) z.Dlugosc = uzyteczne;
            if (z.Blad == 0 && !par && uzyteczne > 0 && !p.Przygotuj(z.Od, uzyteczne)) z.Blad = 0xFF;
            Przyjmij(z, 0, dl); z.Bylo = dl; if (z.Bylo >= z.Dlugosc) Skoncz(z); else { zapisy[itt] = z; ProsODane(z); }
        }
        // z.Seria = tyle bajtów naprawdę należy do zapisu; resztę (nadmiar od Windows) odbieram i wyrzucam
        void Przyjmij(Zapis z, long od, int dl)
        {
            int dobre = z.Blad != 0 || z.Cdb == null ? 0 : (int)Math.Max(0, Math.Min(dl, z.Seria - od)); if (dobre > 0) { if (z.Parametry) fixed (byte* b = z.Lista) Czytaj(b + od, dobre); else Czytaj(p.Adres(z.Od + od), dobre); }
            Pomin(dl - dobre + (-dl & 3));
        }
        void ProsODane(Zapis z)
        {
            z.Sn = 0; z.Ttt = ++ttt; if (z.Ttt == uint.MaxValue) z.Ttt = ttt = 1; var n = Naglowek(0x31, 0x80, z.Itt, false); P32(n, 20, z.Ttt); P32(n, 36, z.R2t++); P32(n, 40, (uint)z.Bylo); P32(n, 44, (uint)Math.Min(maxSeria, z.Dlugosc - z.Bylo)); Wyslij(n);
        }
        void DaneZapisu(uint itt, int dl)
        {
            uint od = U32(we, 40); bool f = (we[1] & 0x80) != 0; if (!zapisy.TryGetValue(itt, out var z)) { Pomin(dl + 3 & ~3); return; }   // zapis już odwołany
            if (U32(we, 20) != z.Ttt || U32(we, 36) != z.Sn++ || od != z.Bylo || od + (long)dl > z.Dlugosc) throw new IOException();   // dane nie po kolei: zerwanie połączenia, Windows powtórzy zapis
            Przyjmij(z, od, dl); z.Bylo += dl; if (z.Bylo >= z.Dlugosc) { zapisy.Remove(itt); Skoncz(z); } else if (f) ProsODane(z);
        }
        void Skoncz(Zapis z)
        {
            if (z.Blad == 0xFF) { Stan(z.Itt, 2, Sens(7, 0x27, 7)); return; }   // w komputerze zabrakło pamięci: „dysk pełny”, a nie błąd urządzenia
            if (z.Blad != 0) { Stan(z.Itt, 2, Sens(5, z.Blad)); return; }
            if (z.Parametry && !(z.Cdb[0] == 0x42 ? Kasuj(z) : z.Cdb[0] == 0x41 || z.Cdb[0] == 0x93 ? Wypelnij(z) : Porownaj(z))) return;
            Stan(z.Itt, 0, null, z.Reszta, z.Nadmiar);
        }
        bool Zle(Zapis z, byte klucz, byte asc, byte ascq = 0) { Stan(z.Itt, 2, Sens(klucz, asc, ascq)); return false; }
        bool Porownaj(Zapis z)
        {
            int i = 0, n = z.Lista.Length; while (i < n) { var a = p.Czytaj(z.Od + i, n - i, out int j); for (int k = 0; k < j; k++) if (a[k] != z.Lista[i + k]) return Zle(z, 0x0E, 0x1D); i += j; } return true;
        }
        bool Kasuj(Zapis z)
        {
            var l = z.Lista; if ((z.Cdb[1] & 1) != 0) return Zle(z, 5, 0x24); if (l.Length == 0) return true; if (l.Length < 8) return Zle(z, 5, 0x1A); int n = Math.Min(U16(l, 2), l.Length - 8) / 16;
            for (int i = 0; i < n; i++) { ulong a = U64(l, 8 + i * 16); uint k = U32(l, 16 + i * 16); if (a > (ulong)silnik.Sektory || k > (ulong)silnik.Sektory - a) return Zle(z, 5, 0x21); }
            for (int i = 0; i < n; i++) { long dl = (long)U32(l, 16 + i * 16) * Sektor; silnik.Zwolnione += dl; p.Zwolnij((long)U64(l, 8 + i * 16) * Sektor, dl); } return true;
        }
        bool Wypelnij(Zapis z)
        {
            long ile = z.Cdb[0] == 0x41 ? U16(z.Cdb, 7) : U32(z.Cdb, 10); if (ile == 0) ile = silnik.Sektory - z.Od / Sektor; long dl = ile * Sektor; if ((z.Cdb[1] & 8) != 0 || z.Lista.All(x => x == 0)) { p.Zwolnij(z.Od, dl); return true; }
            if (z.Lista.Length < Sektor) return Zle(z, 5, 0x24); if (!p.Przygotuj(z.Od, dl)) return Zle(z, 7, 0x27, 7); for (long i = 0; i < dl; i += Sektor) Marshal.Copy(z.Lista, 0, (IntPtr)p.Adres(z.Od + i), Sektor); return true;
        }

        // ---------- kim jest ten dysk ----------
        static void Tekst(byte[] o, int i, int n, string t) { for (int k = 0; k < n; k++) o[i + k] = (byte)(k < t.Length ? t[k] : ' '); }
        void Kartoteka(uint itt, byte[] c, bool lun0, uint chce)
        {
            byte[] o = null; byte typ = (byte)(lun0 ? 0 : 0x7F);
            if ((c[1] & 1) == 0) { if (c[2] == 0) { o = new byte[96]; o[2] = 6; o[3] = 2; o[4] = 91; o[7] = 2; Tekst(o, 8, 8, "VELIVO"); Tekst(o, 16, 16, "RAM-dysk"); Tekst(o, 32, 4, "1.24"); int i = 58; foreach (var w in new[] { 0x0960, 0x0460, 0x04C0 }) { o[i++] = (byte)(w >> 8); o[i++] = (byte)w; } } }   // iSCSI, SPC-4, SBC-3
            else
                switch (c[2])
                {
                    case 0x00: o = new byte[] { 0, 0, 0, 6, 0, 0x80, 0x83, 0xB0, 0xB1, 0xB2 }; break;
                    case 0x80: o = new byte[4 + silnik.Seria.Length]; Tekst(o, 4, silnik.Seria.Length, silnik.Seria); break;
                    case 0x83: { var id = "VELIVO  " + silnik.Seria; o = new byte[8 + id.Length + 12]; o[4] = 2; o[5] = 1; o[7] = (byte)id.Length; Tekst(o, 8, id.Length, id); int i = 8 + id.Length; o[i] = 1; o[i + 1] = 3; o[i + 3] = 8; uint x = 0; foreach (char z in silnik.Seria) x = x * 31 + z; P32(o, i + 4, 0x30000000 | x >> 4); P32(o, i + 8, x); break; }
                    case 0xB0: o = new byte[64]; P32(o, 8, 32768); P32(o, 12, 2048); P32(o, 20, 1048576); P32(o, 24, 256); P32(o, 28, silnik.Ziarno); o[32] = 0x80; P64(o, 36, 4194303); o[7] = 8; break;   // UNMAP po 4 KB
                    case 0xB1: o = new byte[64]; o[5] = 1; break;   // nie obraca się = SSD (Windows wysyła zwalnianie miejsca, nie defragmentuje)
                    case 0xB2: o = new byte[8]; o[5] = 0xE4; o[6] = silnik.Rodzaj; break;   // miejsce brane w miarę zapisu
                }
            if (o != null) { o[0] = typ; if ((c[1] & 1) != 0) { o[1] = c[2]; o[2] = (byte)(o.Length - 4 >> 8); o[3] = (byte)(o.Length - 4); } } Odpowiedz(itt, o, (uint)U16(c, 3), chce);
        }
        byte[] Tryb(byte[] c, bool dlugi)
        {
            int str = c[2] & 0x3F, pod = c[3]; if (c[2] >> 6 == 3 || pod != 0 && pod != 0xFF) return null; var s = new List<byte>(); bool zmienne = c[2] >> 6 == 1;
            void Strona(int nr, int n, Action<byte[]> f) { if (str != nr && str != 0x3F) return; var x = new byte[n]; if (!zmienne) f(x); x[0] = (byte)nr; x[1] = (byte)(n - 2); s.AddRange(x); }
            Strona(0x08, 20, x => x[2] = 0); Strona(0x0A, 12, x => x[2] = 2);   // bez pamięci podręcznej zapisu: zapisane = już w pamięci dysku
            if (s.Count == 0) return null; int g = dlugi ? 8 : 4; var o = new byte[g + s.Count]; if (dlugi) { o[0] = (byte)(o.Length - 2 >> 8); o[1] = (byte)(o.Length - 2); o[3] = 0x10; } else { o[0] = (byte)(o.Length - 1); o[2] = 0x10; } s.CopyTo(o, g); return o;   // 0x10: rozumie natychmiastowy zapis
        }
    }
}
