using System;
using System.Diagnostics;
using System.IO;
using System.Runtime.InteropServices;
using System.Threading;
using System.Threading.Tasks;

namespace VelivoOrbit
{
    // 🎬 nagrywanie ekranu (właściciel 2026-12-27: „zamiast przypnij może nagrywanie ekranu”): obraz ze wskaźnikiem myszy i to, co słychać z głośników, do pliku MP4. Koduje sam Windows (Media Foundation, H.264 i AAC), zwykle na karcie graficznej.
    // Obraz i dźwięk mają osobne wątki; zapis trzyma je razem, a gdy komputer nie nadąża, ubywa klatek, nie czasu
    interface IZapisFilmu : IDisposable { void Obraz(Action<IntPtr> wypelnij, long czas); void Dzwiek(byte[] b, int ile, long czas); void Koniec(); }

    sealed class Nagranie
    {
        internal const int Klatki = 30, Hz = 48000; const long Sekunda = 10000000;
        readonly Przestrzen.Prostokat pole; readonly int skala; internal readonly int W, H; readonly Func<int, int, IZapisFilmu> otworz; readonly Action<string> koniec; readonly Stopwatch zegar = new Stopwatch(); volatile bool stop; volatile string blad; Thread obraz; internal string Plik { get; private set; } internal int Ile;
        internal TimeSpan Czas => zegar.Elapsed; internal bool Trwa => !stop; internal static int Wybrane; internal readonly int Dzwieki = Wybrane; internal static bool ZKursorem = true; readonly bool kursorWidac = ZKursorem; internal volatile bool BezMikrofonu;   // Dzwieki - jak w Okno.DzwiekiNagrania; BezMikrofonu - miał być, a Windows go nie dał

        // koniec: null = zapisane, inaczej powód; wołany w wątku nagrania
        internal Nagranie(Przestrzen.Prostokat pole, string plik, Action<string> koniec, Func<int, int, IZapisFilmu> otworz = null)
        {
            this.pole = pole; Plik = plik; this.koniec = koniec; skala = pole.H > 1600 ? 2 : 1; W = pole.W / skala & ~1; H = pole.H / skala & ~1; this.otworz = otworz ?? ((w, h) => { var z = ZapisMp4.Otworz(plik, w, h, Dzwieki != 2); Plik = z.Plik; return z; });   // ekran 4K zapisuje się w połowie wielkości, z uśrednionych punktów
            obraz = new Thread(Praca) { IsBackground = true, Name = "Velivo-nagranie" }; obraz.Start();
        }
        internal void Zatrzymaj() => stop = true;
        internal bool Poczekaj(int ms) => obraz.Join(ms);

        void Praca()
        {
            Thread dzwiek = null; try
            {
                using (var z = otworz(W, H)) using (var p = new Rogi.Plotno())
                {
                    if (!p.Ustaw(pole.W, pole.H)) throw new InvalidOperationException("brak miejsca na obraz"); zegar.Start(); if (Dzwieki != 2) { dzwiek = new Thread(() => Dzwiek(z)) { IsBackground = true, Name = "Velivo-nagranie-dzwiek" }; dzwiek.Start(); }
                    try { Obrazy(z, p); } finally { stop = true; dzwiek?.Join(); }
                    zegar.Stop(); if (blad == null) z.Koniec();
                }
            }
            catch (Exception ex) { Dziennik.Blad(ex, "nagrywanie"); blad = blad ?? ex.Message; } finally { stop = true; zegar.Stop(); }
            koniec(blad);
        }
        void Obrazy(IZapisFilmu z, Rogi.Plotno p)
        {
            var ek = GetDC(IntPtr.Zero); if (ek == IntPtr.Zero) throw new InvalidOperationException("Windows nie dał obrazu ekranu");
            try
            {
                long nast = 0, co = Sekunda / Klatki, miejsce = 0; while (!stop)
                {
                    while (!stop && zegar.Elapsed.Ticks < nast) { long s = zegar.ElapsedMilliseconds; if (DwmFlush() != 0 || zegar.ElapsedMilliseconds == s) Thread.Sleep(4); } if (stop) break; long t = zegar.Elapsed.Ticks;
                    if (!BitBlt(p.Dc, 0, 0, pole.W, pole.H, ek, pole.L, pole.T, 0x00CC0020)) { Thread.Sleep(50); if (t - nast > 30 * Sekunda) throw new InvalidOperationException("Windows nie dał obrazu ekranu"); continue; }   // blokada ekranu i pytanie administratora: chwilę bez obrazu
                    Wskaznik(p.Dc); GdiFlush(); z.Obraz(d => NaNv12(p.Bity, pole.W, skala, d, W, H), t); Ile++; nast += co; if (nast < t) nast = t + co / 4;
                    if (t - miejsce > 5 * Sekunda) { miejsce = t; if (MaloMiejsca(Plik)) { blad = null; Pelny = true; break; } }
                }
            }
            finally { ReleaseDC(IntPtr.Zero, ek); }
        }
        internal volatile bool Pelny;   // zatrzymane samo, bo kończyło się miejsce na dysku
        internal static bool MaloMiejsca(string plik) { try { return new DriveInfo(Path.GetPathRoot(plik)).AvailableFreeSpace < 500L << 20; } catch (Exception ex) when (ex is IOException || ex is ArgumentException || ex is UnauthorizedAccessException) { return false; } }

        // ---------- wskaźnik myszy ----------
        // zrzut ekranu go nie zawiera
        IntPtr kursor; int kx, ky;
        void Wskaznik(IntPtr dc)
        {
            if (!kursorWidac) return; var i = new Kursor { Cb = Marshal.SizeOf(typeof(Kursor)) }; if (!GetCursorInfo(ref i) || (i.Fl & 1) == 0 || i.H == IntPtr.Zero) return;
            if (i.H != kursor) { if (!GetIconInfo(i.H, out var o)) return; kursor = i.H; kx = o.X; ky = o.Y; if (o.Maska != IntPtr.Zero) DeleteObject(o.Maska); if (o.Barwa != IntPtr.Zero) DeleteObject(o.Barwa); } DrawIconEx(dc, i.X - pole.L - kx, i.Y - pole.T - ky, i.H, 0, 0, 0, IntPtr.Zero, 3);
        }

        // ---------- barwy ----------
        // punkty ekranu (B G R x) na NV12, w którym pracuje koder: jasność dla każdego punktu, barwa dla czwórki. BT.709, zakres telewizyjny
        internal static unsafe void NaNv12(IntPtr skad, int skadW, int skala, IntPtr dokad, int w, int h)
        {
            byte* z = (byte*)skad, d = (byte*)dokad; int pasy = Math.Max(1, Math.Min(4, Environment.ProcessorCount / 2)), pas = (h / 2 + pasy - 1) / pasy; Parallel.For(0, pasy, new ParallelOptions { MaxDegreeOfParallelism = pasy }, n =>
            {
                for (int y2 = n * pas; y2 < Math.Min(h / 2, (n + 1) * pas); y2++)
                {
                    byte* uv = d + w * h + y2 * w; byte* y0 = d + 2 * y2 * w; for (int x2 = 0; x2 < w / 2; x2++)
                    {
                        int R = 0, G = 0, B = 0; for (int i = 0; i < 4; i++)
                        {
                            int x = 2 * x2 + (i & 1), y = 2 * y2 + (i >> 1), r, g, b; byte* p = z + ((long)y * skala * skadW + x * skala) * 4;
                            if (skala == 1) { b = p[0]; g = p[1]; r = p[2]; } else { byte* q = p + (long)skadW * 4; b = p[0] + p[4] + q[0] + q[4] + 2 >> 2; g = p[1] + p[5] + q[1] + q[5] + 2 >> 2; r = p[2] + p[6] + q[2] + q[6] + 2 >> 2; }
                            y0[(i >> 1) * w + x] = (byte)(16 + (47 * r + 157 * g + 16 * b + 128 >> 8)); R += r; G += g; B += b;
                        }
                        uv[2 * x2] = (byte)(128 + (-26 * R - 86 * G + 112 * B + 512 >> 10)); uv[2 * x2 + 1] = (byte)(128 + (112 * R - 102 * G - 10 * B + 512 >> 10));
                    }
                }
            });
        }

        // ---------- dźwięk komputera ----------
        // to, co idzie na głośniki. W ciszy Windows nie daje nic, więc brakujący czas wypełnia cisza i dźwięk zostaje przy obrazie; zmiana słuchawek na głośniki otwiera nowe wyjście
        void Dzwiek(IZapisFilmu z)
        {
            long ile = 0; var b = new byte[Hz * 4]; int n = 0; SluchGlosnikow s = null; long proba = -Sekunda * 9, wyjscie = 0; SluchGlosnikow mik = null; var dom = Dzwieki == 1 ? new Domieszka() : null; var mb = new byte[Hz * 4]; long probaM = -Sekunda * 9; void Oddaj() { if (n == 0) return; dom?.Dolacz(b, n, ile); z.Dzwiek(b, n, ile * Sekunda / Hz); ile += n / 4; n = 0; }
            void Cisza(long ramek) { while (ramek > 0) { Oddaj(); int r = (int)Math.Min(ramek, Hz / 2); Array.Clear(b, 0, r * 4); n = r * 4; ramek -= r; } Oddaj(); }
            // odłączony mikrofon nie przerywa filmu: próbuje wrócić co sekundę
            void Mikrofon()
            {
                long t = zegar.Elapsed.Ticks; try
                {
                    if (mik == null) { if (t - probaM < Sekunda) return; bool pierwszy = probaM < 0; probaM = t; try { mik = new SluchGlosnikow(true); BezMikrofonu = false; } catch (Exception ex) when (ex is COMException || ex is InvalidCastException || ex is UnauthorizedAccessException) { if (pierwszy) { BezMikrofonu = true; Dziennik.Blad(ex, "nagrywanie: mikrofon"); } return; } }
                    int mn = 0; while (mik.Czytaj(ref mb, ref mn)) { } dom.Dodaj(mb, mn, zegar.Elapsed.Ticks * Hz / Sekunda);
                }
                catch (COMException) { mik?.Dispose(); mik = null; dom.Przerwa(); }
            }
            try
            {
                for (bool ostatni = false; ; )
                {
                    ostatni = stop; long t = zegar.Elapsed.Ticks; if (s != null && t - wyjscie > 2 * Sekunda) { wyjscie = t; if (Sterowanie.IdWyjscia() != s.Id) { s.Dispose(); s = null; proba = -Sekunda * 9; } if (mik != null && Sterowanie.IdMikrofonu() != mik.Id) { mik.Dispose(); mik = null; dom.Przerwa(); probaM = -Sekunda * 9; } }
                    if (dom != null) Mikrofon();
                    if (s == null && t - proba > Sekunda) { proba = t; try { s = new SluchGlosnikow(); } catch (Exception ex) when (ex is COMException || ex is InvalidCastException) { if (proba == t && ile == 0) Dziennik.Blad(ex, "nagrywanie: dźwięk"); } }
                    if (s != null) try { while (s.Czytaj(ref b, ref n)) { } } catch (COMException) { s.Dispose(); s = null; }   // odłączone wyjście
                    long brak = zegar.Elapsed.Ticks * Hz / Sekunda - ile - n / 4; if (n == 0 ? brak > Hz / 5 : brak > Hz * 3 / 20)
                    {
                        if (n == 0) Cisza(brak - Hz / 10); else { var graja = new byte[n]; Buffer.BlockCopy(b, 0, graja, 0, n); n = 0; Cisza(brak); if (b.Length < graja.Length) b = new byte[graja.Length]; Buffer.BlockCopy(graja, 0, b, 0, graja.Length); n = graja.Length; }
                    }
                    Oddaj(); if (ostatni) return; Thread.Sleep(40);
                }
            }
            catch (Exception ex) { Dziennik.Blad(ex, "nagrywanie: dźwięk"); blad = blad ?? ex.Message; stop = true; } finally { s?.Dispose(); mik?.Dispose(); }
        }

        [StructLayout(LayoutKind.Sequential)] struct Kursor { internal int Cb, Fl; internal IntPtr H; internal int X, Y; } [StructLayout(LayoutKind.Sequential)] struct Ikona { internal int Jest, X, Y; internal IntPtr Maska, Barwa; }
        [DllImport("user32.dll")] static extern bool GetCursorInfo(ref Kursor k); [DllImport("user32.dll")] static extern bool GetIconInfo(IntPtr h, out Ikona i); [DllImport("user32.dll")] static extern bool DrawIconEx(IntPtr dc, int x, int y, IntPtr h, int w, int wy, uint klatka, IntPtr tlo, uint fl);
        [DllImport("gdi32.dll")] static extern bool DeleteObject(IntPtr o); [DllImport("gdi32.dll")] static extern bool GdiFlush(); [DllImport("user32.dll")] static extern IntPtr GetDC(IntPtr h); [DllImport("user32.dll")] static extern int ReleaseDC(IntPtr h, IntPtr dc); [DllImport("dwmapi.dll")] static extern int DwmFlush();
        [DllImport("gdi32.dll")] static extern bool BitBlt(IntPtr d, int x, int y, int w, int h, IntPtr s, int sx, int sy, uint co);
    }

    // dźwięk z głośników albo z mikrofonu, od razu w 48 kHz, stereo, 16 bitów
    sealed class SluchGlosnikow : IDisposable
    {
        [ComImport, Guid("1CB9AD4C-DBFA-4C32-B178-C2F568A703B2"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        interface IKlient { [PreserveSig] int Initialize(int tryb, uint fl, long bufor, long okres, ref Format f, IntPtr sesja); [PreserveSig] int GetBufferSize(out uint n); void A3(); void A4(); void A5(); void A6(); void A7(); [PreserveSig] int Start(); [PreserveSig] int Stop(); void A10(); void A11(); [PreserveSig] int GetService(ref Guid iid, [MarshalAs(UnmanagedType.IUnknown)] out object o); }
        [ComImport, Guid("C8ADBD64-E71E-48A0-A4DE-185C395CD317"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        interface ISluch { [PreserveSig] int GetBuffer(out IntPtr p, out uint ramek, out uint fl, out ulong poz, out ulong czas); [PreserveSig] int ReleaseBuffer(uint ramek); [PreserveSig] int GetNextPacketSize(out uint n); }
        [StructLayout(LayoutKind.Sequential, Pack = 2)] struct Format { internal ushort Typ, Kanaly; internal int Hz, Bajty; internal ushort Blok, Bity, Wiecej; }
        IKlient k; ISluch s; internal readonly string Id;
        static void Musi(int hr, string co) { if (hr < 0) throw new COMException(co, hr); }
        internal SluchGlosnikow(bool mikrofon = false)
        {
            if (mikrofon) k = Sterowanie.SkladnikMikrofonu(typeof(IKlient).GUID, out Id) as IKlient; else { Id = Sterowanie.IdWyjscia(); k = Sterowanie.Skladnik(typeof(IKlient).GUID) as IKlient; } if (k == null) throw new COMException("brak głośników", unchecked((int)0x80070490)); var f = new Format { Typ = 1, Kanaly = 2, Hz = Nagranie.Hz, Bajty = Nagranie.Hz * 4, Blok = 4, Bity = 16 };
            try { Musi(k.Initialize(0, mikrofon ? 0x88000000 : 0x88020000, 10000000, 0, ref f, IntPtr.Zero), "Initialize"); var g = typeof(ISluch).GUID; Musi(k.GetService(ref g, out var o), "GetService"); s = (ISluch)o; Musi(k.Start(), "Start"); } catch { Dispose(); throw; }   // to, co gra, przeliczone przez Windows na nasz format
        }
        // dokłada jedną porcję; false = na razie nic więcej
        internal bool Czytaj(ref byte[] b, ref int n)
        {
            Musi(s.GetNextPacketSize(out var ile), "GetNextPacketSize"); if (ile == 0) return false; Musi(s.GetBuffer(out var p, out ile, out var fl, out _, out _), "GetBuffer"); int c = (int)ile * 4; if (b.Length < n + c) Array.Resize(ref b, (n + c) * 2); if ((fl & 2) != 0) Array.Clear(b, n, c); else Marshal.Copy(p, b, n, c); n += c; Musi(s.ReleaseBuffer(ile), "ReleaseBuffer"); return true;
        }
        public void Dispose() { if (k == null) return; if (s != null) { k.Stop(); Marshal.ReleaseComObject(s); s = null; } Marshal.ReleaseComObject(k); k = null; }
    }

    // MP4 pisany przez Windows
    sealed class ZapisMp4 : IZapisFilmu
    {
        [DllImport("mfplat.dll")] static extern int MFStartup(uint w, uint f); [DllImport("mfplat.dll")] static extern int MFCreateMediaType(out ITyp t); [DllImport("mfplat.dll")] static extern int MFCreateAttributes(out ITyp a, uint ile); [DllImport("mfplat.dll")] static extern int MFCreateSample(out IProbka p); [DllImport("mfplat.dll")] static extern int MFCreateMemoryBuffer(int ile, out IBufor b);
        [DllImport("mfreadwrite.dll", CharSet = CharSet.Unicode)] static extern int MFCreateSinkWriterFromURL(string u, IntPtr strumien, ITyp a, out IPisarz p);
        [ComImport, Guid("2CD2D921-C447-44A7-A13C-4ADABFC247E3"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        interface ITyp { void A1(); void A2(); void A3(); void A4(); void A5(); void A6(); void A7(); void A8(); void A9(); void B1(); void B2(); void B3(); void B4(); void B5(); void B6(); void B7(); void B8(); void B9(); [PreserveSig] int SetUINT32(ref Guid k, int v); [PreserveSig] int SetUINT64(ref Guid k, long v); void C3(); [PreserveSig] int SetGUID(ref Guid k, ref Guid v); }
        [ComImport, Guid("C40A00F2-B93A-4D80-AE8C-5A1C634F58E4"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        interface IProbka { void A1(); void A2(); void A3(); void A4(); void A5(); void A6(); void A7(); void A8(); void A9(); void B1(); void B2(); void B3(); void B4(); void B5(); void B6(); void B7(); void B8(); void B9(); void C1(); void C2(); void C3(); void C4(); void C5(); void C6(); void C7(); void C8(); void C9(); void D1(); void D2(); void D3(); void E1(); void E2(); void E3(); [PreserveSig] int SetSampleTime(long t); void E5(); [PreserveSig] int SetSampleDuration(long t); void E7(); void E8(); void E9(); [PreserveSig] int AddBuffer(IBufor b); }
        [ComImport, Guid("045FA593-8799-42B8-BC8D-8968C6453507"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        interface IBufor { [PreserveSig] int Lock(out IntPtr p, out int naj, out int ile); [PreserveSig] int Unlock(); void A3(); [PreserveSig] int SetCurrentLength(int n); }
        [ComImport, Guid("3137F1CD-FE5E-4805-A5D8-FB477448CB3D"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        interface IPisarz { [PreserveSig] int AddStream(ITyp t, out int nr); [PreserveSig] int SetInputMediaType(int nr, ITyp t, IntPtr a); [PreserveSig] int BeginWriting(); [PreserveSig] int WriteSample(int nr, IProbka p); void A5(); void A6(); void A7(); void A8(); [PreserveSig] int DoFinalize(); }
        static Guid F(uint kod) => new Guid(kod, 0, 0x10, 0x80, 0, 0, 0xAA, 0, 0x38, 0x9B, 0x71); static bool start;
        IPisarz p; int obraz, dzwiek; readonly int bajtow;
        internal static void Musi(int hr, string co) { if (hr < 0) throw new COMException(co + " " + hr.ToString("X8"), hr); }
        readonly System.Collections.Generic.List<object> opisy = new System.Collections.Generic.List<object>();   // opisy formatów zwalniane od razu, bo trzymałyby plik
        ITyp Typ(bool film, uint rodzaj, params (string k, long v)[] w)
        {
            Musi(MFCreateMediaType(out var t), "MFCreateMediaType"); opisy.Add(t); void G(string k, Guid v) { var g = new Guid(k); Musi(t.SetGUID(ref g, ref v), "SetGUID"); } G("48eba18e-f8c9-4687-bf11-0a74c9f96a8f", F(film ? 0x73646976u : 0x73647561u)); G("f7e34c9a-42e8-4714-b74b-cb29d72c35e5", F(rodzaj)); foreach (var (k, v) in w) { var g = new Guid(k); Musi(v >> 32 != 0 ? t.SetUINT64(ref g, v) : t.SetUINT32(ref g, (int)v), k); } return t;
        }
        // najpierw koder karty graficznej, a gdy sterownik go nie daje - programowy
        // Windows trzyma jeszcze chwilę plik po nieudanej próbie, więc druga dostaje własną nazwę, a pusty plik znika
        internal static ZapisMp4 Otworz(string plik, int w, int h, bool glos)
        {
            try { return new ZapisMp4(plik, w, h, true, glos); } catch (COMException ex) { Dziennik.Uwaga("nagrywanie bez karty: " + ex.Message); }
            Sprzatnij(plik); var drugi = Path.Combine(Path.GetDirectoryName(plik), Path.GetFileNameWithoutExtension(plik) + " (2).mp4"); try { return new ZapisMp4(drugi, w, h, false, glos); } catch { Sprzatnij(drugi); throw; }
        }
        internal static void Sprzatnij(string plik) => ThreadPool.QueueUserWorkItem(_ => { for (int i = 0; i < 20 && File.Exists(plik); i++) { try { File.Delete(plik); } catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException) { GC.Collect(); GC.WaitForPendingFinalizers(); Thread.Sleep(300); } } });
        internal readonly string Plik;
        ZapisMp4(string plik, int w, int h, bool karta, bool glos)
        {
            Plik = plik; if (!start) { Musi(MFStartup(0x20070, 0), "MFStartup"); start = true; } bajtow = w * h * 3 / 2; long wym = (long)w << 32 | (uint)h, kl = (long)Nagranie.Klatki << 32 | 1u, jeden = 1L << 32 | 1; const string Wym = "1652c33d-d6b2-4012-b834-72030849a37d", Kl = "c459a2e8-3d2c-4e44-b132-fee5156c7bb0", Prop = "c6376a1e-8d0a-4027-be45-6d9a0ad39bb6", Prz = "e2724bb8-e676-4806-b4b2-a8d6efb44ccd", Kan = "37e48bf5-645e-4c5b-89de-ada9e29b696a", Cz = "5faeeae7-0290-4c31-9e8a-c534f68d9dba", Baj = "1aab75c8-cfef-451c-ab95-ac034b8e1731", Bit = "f2deb57f-40fa-4764-aa33-ed4f2d1ff669", Blok = "322de230-9eeb-43bd-ab7a-ff412251541d";
            try
            {
                Musi(MFCreateAttributes(out var a, 1), "MFCreateAttributes"); opisy.Add(a); if (karta) { var g = new Guid("a634a91c-822b-41b9-a494-4de4643612b0"); Musi(a.SetUINT32(ref g, 1), "atrybut"); } Musi(MFCreateSinkWriterFromURL(plik, IntPtr.Zero, a, out p), "MFCreateSinkWriterFromURL");
                long bity = Math.Max(4000000, Math.Min(20000000, (long)w * h * Nagranie.Klatki / 8)); Musi(p.AddStream(Typ(true, 0x34363248, ("20332624-fb0d-4d9e-bd0d-cbf6786c102e", bity), (Prz, 2), (Wym, wym), (Kl, kl), (Prop, jeden)), out obraz), "AddStream H.264"); if (glos) Musi(p.AddStream(Typ(false, 0x1610, (Bit, 16), (Cz, Nagranie.Hz), (Kan, 2), (Baj, 24000)), out dzwiek), "AddStream AAC");
                Musi(p.SetInputMediaType(obraz, Typ(true, 0x3231564E, (Prz, 2), (Wym, wym), (Kl, kl), (Prop, jeden)), IntPtr.Zero), "koder obrazu"); if (glos) Musi(p.SetInputMediaType(dzwiek, Typ(false, 1, (Bit, 16), (Cz, Nagranie.Hz), (Kan, 2), (Blok, 4), (Baj, Nagranie.Hz * 4)), IntPtr.Zero), "koder dźwięku"); Musi(p.BeginWriting(), "BeginWriting");
            }
            catch { Dispose(); throw; } finally { foreach (var o in opisy) Marshal.ReleaseComObject(o); opisy.Clear(); }
        }
        void Pisz(int nr, int ile, Action<IntPtr> wypelnij, long czas, long trwa)
        {
            Musi(MFCreateMemoryBuffer(ile, out var b), "bufor"); try
            {
                Musi(b.Lock(out var d, out _, out _), "bufor"); try { wypelnij(d); } finally { b.Unlock(); } Musi(b.SetCurrentLength(ile), "bufor"); Musi(MFCreateSample(out var s), "próbka"); try { Musi(s.AddBuffer(b), "próbka"); Musi(s.SetSampleTime(czas), "próbka"); Musi(s.SetSampleDuration(trwa), "próbka"); Musi(p.WriteSample(nr, s), "WriteSample"); } finally { Marshal.ReleaseComObject(s); }
            }
            finally { Marshal.ReleaseComObject(b); }
        }
        public void Obraz(Action<IntPtr> wypelnij, long czas) => Pisz(obraz, bajtow, wypelnij, czas, 10000000 / Nagranie.Klatki);
        public void Dzwiek(byte[] b, int ile, long czas) => Pisz(dzwiek, ile, d => Marshal.Copy(b, 0, d, ile), czas, ile / 4 * 10000000L / Nagranie.Hz);
        public void Koniec() => Musi(p.DoFinalize(), "zamknięcie pliku");
        public void Dispose() { if (p == null) return; Marshal.FinalReleaseComObject(p); p = null; }
    }
}
