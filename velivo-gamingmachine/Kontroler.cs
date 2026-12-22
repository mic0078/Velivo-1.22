using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Threading;
using VelivoSaveVault;

namespace VelivoGamingMachine
{
    // co robi przycisk: klawisze (jeden = trzymany tak długo jak przycisk, kilka = skrót), przycisk myszy albo czynność specjalna
    sealed class Akcja { internal string Id, Nazwa, Grupa; internal ushort[] Klawisze; internal int Mysz; }

    static class Akcje
    {
        internal const string Brak = "None", Wylacz = "Exit";
        internal static readonly List<Akcja> Lista = new List<Akcja>(); static readonly Dictionary<string, Akcja> spis = new Dictionary<string, Akcja>(StringComparer.OrdinalIgnoreCase);
        internal static Akcja Znajdz(string id) => id != null && spis.TryGetValue(id, out var a) ? a : spis[Brak];
        // identyfikatory te same co w Konfiguratorze kontrolera właściciela
        static Akcje()
        {
            string g = null; void D(string id, string nazwa, params ushort[] k) { var a = new Akcja { Id = id, Nazwa = nazwa, Grupa = g, Klawisze = k }; Lista.Add(a); spis[id] = a; } void M(string id, string nazwa, int nr) { D(id, nazwa); spis[id].Mysz = nr; }
            const ushort Ctrl = 0xA2, Shift = 0xA0, Alt = 0xA4, Win = 0x5B;
            g = Tr("Mysz"); D(Brak, Tr("Nic nie rób")); M("LeftClick", Tr("Lewy przycisk myszy"), 1); M("RightClick", Tr("Prawy przycisk myszy"), 2); M("MiddleClick", Tr("Środkowy przycisk myszy"), 3); M("DoubleClick", Tr("Podwójne kliknięcie"), 4);
            g = Tr("Klawisze"); D("Enter", "Enter", 0x0D); D("Escape", "Escape", 0x1B); D("Tab", "Tab", 0x09); D("Space", Tr("Spacja"), 0x20); D("Backspace", "Backspace", 0x08); D("Delete", "Delete", 0x2E); D("Key_Up", Tr("Strzałka w górę"), 0x26); D("Key_Down", Tr("Strzałka w dół"), 0x28); D("Key_Left", Tr("Strzałka w lewo"), 0x25); D("Key_Right", Tr("Strzałka w prawo"), 0x27);
            D("Key_LShift", Tr("Lewy Shift"), Shift); D("Key_RShift", Tr("Prawy Shift"), 0xA1); D("Key_LControl", Tr("Lewy Ctrl"), Ctrl); D("Key_RControl", Tr("Prawy Ctrl"), 0xA3); D("Key_LAlt", Tr("Lewy Alt"), Alt); D("Key_RAlt", Tr("Prawy Alt"), 0xA5); D("Key_LWin", Tr("Lewy Windows"), Win); D("Key_RWin", Tr("Prawy Windows"), 0x5C);
            D("Key_Home", "Home", 0x24); D("Key_End", "End", 0x23); D("Key_PageUp", "Page Up", 0x21); D("Key_PageDown", "Page Down", 0x22); D("Key_Insert", "Insert", 0x2D); D("Key_CapsLock", "Caps Lock", 0x14); D("Key_NumLock", "Num Lock", 0x90); D("Key_ScrollLock", "Scroll Lock", 0x91); D("Key_Pause", "Pause", 0x13); D("Key_PrintScreen", "Print Screen", 0x2C);
            g = Tr("Litery i cyfry"); for (char c = 'A'; c <= 'Z'; c++) D("Key_" + c, c.ToString(), c); for (char c = '0'; c <= '9'; c++) D("Key_" + c, c.ToString(), c);
            foreach (var x in new[] { ("Semicolon", ";", 0xBA), ("Equals", "=", 0xBB), ("Comma", ",", 0xBC), ("Minus", "-", 0xBD), ("Period", ".", 0xBE), ("Slash", "/", 0xBF), ("Backquote", "`", 0xC0), ("LeftBracket", "[", 0xDB), ("Backslash", "\\", 0xDC), ("RightBracket", "]", 0xDD), ("Quote", "'", 0xDE) }) D("Key_" + x.Item1, x.Item2, (ushort)x.Item3);
            g = Tr("F1–F12 i numeryczne"); for (int i = 1; i <= 12; i++) D("Key_F" + i, "F" + i, (ushort)(0x6F + i)); for (int i = 0; i < 10; i++) D("Key_Numpad" + i, "Num " + i, (ushort)(0x60 + i)); D("Key_NumpadAdd", "Num +", 0x6B); D("Key_NumpadSubtract", "Num -", 0x6D); D("Key_NumpadMultiply", "Num *", 0x6A); D("Key_NumpadDivide", "Num /", 0x6F); D("Key_NumpadDecimal", "Num .", 0x6E); D("Key_NumpadEnter", "Num Enter", 0x10D);
            g = Tr("Edycja"); D("Copy", Tr("Kopiuj (Ctrl+C)"), Ctrl, 'C'); D("Paste", Tr("Wklej (Ctrl+V)"), Ctrl, 'V'); D("Cut", Tr("Wytnij (Ctrl+X)"), Ctrl, 'X'); D("Undo", Tr("Cofnij (Ctrl+Z)"), Ctrl, 'Z'); D("Redo", Tr("Ponów (Ctrl+Y)"), Ctrl, 'Y'); D("SelectAll", Tr("Zaznacz wszystko (Ctrl+A)"), Ctrl, 'A'); D("Save", Tr("Zapisz (Ctrl+S)"), Ctrl, 'S'); D("Find", Tr("Szukaj (Ctrl+F)"), Ctrl, 'F');
            g = "Windows"; D("StartMenu", Tr("Menu Start"), Win); D("ShowDesktop", Tr("Pokaż pulpit (Win+D)"), Win, 'D'); D("TaskView", Tr("Widok zadań (Win+Tab)"), Win, 0x09); D("AltTab", Tr("Przełącz okna (Alt+Tab)"), Alt, 0x09); D("CloseWindow", Tr("Zamknij okno (Alt+F4)"), Alt, 0x73); D("MinimizeAll", Tr("Minimalizuj wszystko (Win+M)"), Win, 'M'); D("Explorer", Tr("Eksplorator plików (Win+E)"), Win, 'E'); D("Run", Tr("Uruchom (Win+R)"), Win, 'R'); D("Screenshot", Tr("Zrzut ekranu (Win+Shift+S)"), Win, Shift, 'S'); D("LockPC", Tr("Zablokuj komputer")); D("Refresh", Tr("Odśwież (F5)"), 0x74);
            g = Tr("Multimedia i internet"); D("VolumeUp", Tr("Głośniej"), 0xAF); D("VolumeDown", Tr("Ciszej"), 0xAE); D("VolumeMute", Tr("Wycisz"), 0xAD); D("MediaPlay", Tr("Odtwórz / pauza"), 0xB3); D("MediaNext", Tr("Następny utwór"), 0xB0); D("MediaPrevious", Tr("Poprzedni utwór"), 0xB1); D("SeekBack5s", Tr("Przewiń w tył (strzałka w lewo)"), 0x25); D("SeekForward5s", Tr("Przewiń w przód (strzałka w prawo)"), 0x27);
            D("BrowserBack", Tr("Przeglądarka: wstecz"), Alt, 0x25); D("BrowserForward", Tr("Przeglądarka: dalej"), Alt, 0x27); D("OpenBrowser", Tr("Otwórz przeglądarkę")); D("OpenEmail", Tr("Otwórz pocztę")); D(Wylacz, Tr("Wyłącz kontroler"));
        }
    }

    sealed class ProfilKontrolera
    {
        internal static readonly string[] Przyciski = { "ButtonA", "ButtonB", "ButtonX", "ButtonY", "ButtonLB", "ButtonRB", "LeftTrigger", "RightTrigger", "ButtonLStick", "ButtonRStick", "ButtonStart", "ButtonBack", "DPadUp", "DPadDown", "DPadLeft", "DPadRight" };
        internal static readonly string[] Galki = { "None", "Mouse", "Scroll", "WASD", "Arrows", "Camera" };
        internal string Nazwa, Exe = ""; internal bool Aktywny = true, OdwrocKamere, Spusty = true, Sama;   // Sama: gra sama obsługuje pada
        internal int Kursor = 8, Przewijanie = 400, Martwa = 8000, Kamera = 15; internal string Lewa = "Mouse", Prawa = "Scroll"; // trzy czynności przycisku: krótkie naciśnięcie, przytrzymanie i razem z LB. Zmiana tworzy nowy słownik, więc wątek kontrolera może w tym czasie spokojnie czytać stary.
        volatile Dictionary<string, string>[] czynnosci = { new Dictionary<string, string>(), new Dictionary<string, string>(), new Dictionary<string, string>() };
        internal string Akcja(string przycisk, int jak = 0) => czynnosci[jak].TryGetValue(przycisk, out var a) ? a : Akcje.Brak;
        internal void Ustaw(string przycisk, int jak, string id) { var n = czynnosci.Select(x => new Dictionary<string, string>(x)).ToArray(); if (id == Akcje.Brak) n[jak].Remove(przycisk); else n[jak][przycisk] = id; czynnosci = n; }
        internal bool DrugiZestaw => czynnosci[2].Count > 0;
        internal ProfilKontrolera Kopia(string nazwa, string exe) { var p = (ProfilKontrolera)MemberwiseClone(); p.Nazwa = nazwa; p.Exe = exe; p.Sama = false; p.Aktywny = true; return p; }
        // gotowe zestawy: 0 pulpit i internet, 1 gra (klawiatura i mysz), 2 filmy i muzyka, 3 gra na samą mysz (przygodowa, strategia)
        internal void Zestaw(int nr)
        {
            var a = nr == 1 ? new[] { "Space", "Key_LControl", "Key_R", "Key_E", "Key_Q", "Key_F", "RightClick", "LeftClick", "Key_LShift", "Key_C", "Escape", "Tab", "Key_1", "Key_3", "Key_4", "Key_2" }
                : nr == 2 ? new[] { "MediaPlay", "Escape", "Key_F", "VolumeMute", "MediaPrevious", "MediaNext", "None", "None", "LeftClick", "None", "StartMenu", "AltTab", "VolumeUp", "VolumeDown", "SeekBack5s", "SeekForward5s" }
                : nr == 3 ? new[] { "LeftClick", "RightClick", "Space", "DoubleClick", "None", "None", "None", "None", "MiddleClick", "None", "Escape", "Tab", "Key_Up", "Key_Down", "Key_Left", "Key_Right" }
                : new[] { "LeftClick", "RightClick", "Enter", "Escape", "Copy", "Paste", "None", "None", "MiddleClick", "Refresh", "StartMenu", "AltTab", "VolumeUp", "VolumeDown", "SeekBack5s", "SeekForward5s" };
            czynnosci = new[] { Enumerable.Range(0, a.Length).Where(i => a[i] != Akcje.Brak).ToDictionary(i => Przyciski[i], i => a[i]), new Dictionary<string, string>(), new Dictionary<string, string>() }; Lewa = nr == 1 ? "WASD" : "Mouse"; Prawa = nr == 1 ? "Camera" : "Scroll"; Kursor = 8; Przewijanie = 400; Martwa = 8000; Kamera = 15; OdwrocKamere = false; Spusty = true;
        }
        internal Dictionary<string, object> Zapis() => new Dictionary<string, object> { ["Name"] = Nazwa, ["Exe"] = Exe, ["Active"] = Aktywny, ["CursorSpeed"] = Kursor, ["ScrollSpeed"] = Przewijanie, ["Deadzone"] = Martwa, ["CameraSpeed"] = Kamera, ["LeftStick"] = Lewa, ["RightStick"] = Prawa, ["InvertCamera"] = OdwrocKamere, ["TriggerSpeed"] = Spusty, ["NativePad"] = Sama, ["Buttons"] = Slownik(0), ["Hold"] = Slownik(1), ["WithLB"] = Slownik(2) };
        Dictionary<string, object> Slownik(int jak) => czynnosci[jak].ToDictionary(x => x.Key, x => (object)x.Value);
        internal static ProfilKontrolera Odczyt(Dictionary<string, object> j)
        {
            var p = new ProfilKontrolera(); p.Zestaw(0); int L(string k, int v, int min, int max) => Math.Max(min, Math.Min(max, Json.Int(Json.Get(j, k), v))); string G(string k, string v) { var x = Json.Str(Json.Get(j, k), v); return Galki.Contains(x) ? x : v; }
            p.Nazwa = Json.Str(Json.Get(j, "Name")); p.Exe = Json.Str(Json.Get(j, "Exe")); p.Aktywny = Json.Bool(Json.Get(j, "Active"), true); p.Kursor = L("CursorSpeed", 8, 1, 30); p.Przewijanie = L("ScrollSpeed", 400, 100, 1000); p.Martwa = L("Deadzone", 8000, 1000, 20000); p.Kamera = L("CameraSpeed", 15, 1, 50); p.Lewa = G("LeftStick", "Mouse"); p.Prawa = G("RightStick", "Scroll"); p.OdwrocKamere = Json.Bool(Json.Get(j, "InvertCamera"), false); p.Spusty = Json.Bool(Json.Get(j, "TriggerSpeed"), true);
            p.Sama = Json.Bool(Json.Get(j, "NativePad"), false);
            p.czynnosci = new[] { "Buttons", "Hold", "WithLB" }.Select(k => { var b = Json.Obj(Json.Get(j, k)); return b == null ? new Dictionary<string, string>() : b.Where(x => Przyciski.Contains(x.Key)).Select(x => new { x.Key, Akcje.Znajdz(Json.Str(x.Value)).Id }).Where(x => x.Id != Akcje.Brak).ToDictionary(x => x.Key, x => x.Id); }).ToArray(); return p;
        }
    }

    [StructLayout(LayoutKind.Sequential)] struct StanPada { internal uint Nr; internal ushort Przyciski; internal byte LT, RT; internal short LX, LY, RX, RY; }

    // 🎮 Kontroler jako mysz i klawiatura (XInput: Xbox i zgodne). Wątek działa tylko, gdy kontroler jest włączony w programie.
    // Każdy wciśnięty klawisz jest zapamiętany i puszczany przy zmianie profilu, odłączeniu pada, wyłączeniu i zamknięciu - nic nie zostaje „przyklejone”.
    sealed class Kontroler
    {
        internal static string Folder => Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Velivo", "Kontroler"); static string Plik => Path.Combine(Folder, "profile.json");
        static readonly int[] Maski = { 0x1000, 0x2000, 0x4000, 0x8000, 0x0100, 0x0200, 0, 0, 0x0040, 0x0080, 0x0010, 0x0020, 1, 2, 4, 8 };   // kolejność jak ProfilKontrolera.Przyciski; 0 = spusty
        internal readonly List<ProfilKontrolera> Profile = new List<ProfilKontrolera>(); internal volatile bool Wlaczony, Rozpoznawaj = true, Podlaczony; internal volatile ProfilKontrolera Teraz; internal event Action Zmiana; internal event Action<string, bool> Dziennik; internal event Action<string> Powiadom;
        internal volatile bool Podglad, Wycisz;   // Podglad: widać zakładkę, pad jest czytany także przy wyłączonym kontrolerze; Wycisz: przyciski tylko się podświetlają
        internal volatile string Propozycja; internal int Bateria = -1; internal readonly StanPada[] Ostatni = new StanPada[1]; readonly HashSet<string> zapytane = new HashSet<string>(StringComparer.OrdinalIgnoreCase);   // Bateria: 0-3 poziom, 4 kabel, -1 nieznana
        Thread watek; readonly object zamek = new object(), start = new object(); volatile bool koniec;

        // gra = folder i plik („Syberia 2\Game.exe”): sam „Game.exe” ma wiele gier, a pełna ścieżka zmienia się po przeniesieniu na inny dysk
        internal static string Klucz(string s) { var c = s.Split('\\'); return c.Length < 3 ? c[c.Length - 1] : c[c.Length - 2] + "\\" + c[c.Length - 1]; }

        internal Kontroler()
        {
            var j = Json.LoadObj(Plik); if (j != null) { Wlaczony = Json.Bool(Json.Get(j, "Enabled"), false); Rozpoznawaj = Json.Bool(Json.Get(j, "KnownGames"), true); zapytane.UnionWith(Json.StrList(Json.Get(j, "Asked"))); foreach (var x in Json.Arr(Json.Get(j, "Profiles")) ?? new List<object>()) if (Json.Obj(x) is Dictionary<string, object> o) Profile.Add(ProfilKontrolera.Odczyt(o)); }
            if (Profile.Count == 0 || Profile[0].Exe != "") { var p = new ProfilKontrolera(); p.Zestaw(0); p.Aktywny = false; Profile.Insert(0, p); } Profile[0].Nazwa = Tr("Poza grami"); Teraz = Profile[0]; Pad = CzytajPad; CzytajBaterie = PoziomBaterii;
        }
        internal void Zapisz()
        {
            FileX.EnsureDir(Folder); bool ok; lock (zamek) ok = Json.Save(Plik, new Dictionary<string, object> { ["Enabled"] = Wlaczony, ["KnownGames"] = Rozpoznawaj, ["Asked"] = zapytane.Cast<object>().ToList(), ["Profiles"] = Profile.Select(p => (object)p.Zapis()).ToList() }); if (!ok) Dziennik?.Invoke(Tr("Kontroler: nie da się zapisać ustawień"), true);
        }
        internal void Rusza() { if (Wlaczony) Uruchom(); }
        internal void Wlacz(bool on) { if (Wlaczony == on) return; Wlaczony = on; Zapisz(); if (on) Uruchom(); Dziennik?.Invoke(on ? Tr("Kontroler włączony") : Tr("Kontroler wyłączony"), false); Zmiana?.Invoke(); }
        internal void UstawPodglad(bool on) { Podglad = on; if (on) Uruchom(); }
        internal void Dodaj(ProfilKontrolera p) { lock (zamek) { Profile.RemoveAll(x => x.Exe != "" && x.Exe.Equals(p.Exe, StringComparison.OrdinalIgnoreCase)); Profile.Add(p); zapytane.Add(p.Exe); } if (Propozycja != null && Klucz(Propozycja).Equals(p.Exe, StringComparison.OrdinalIgnoreCase)) Propozycja = null; Zapisz(); }
        internal void Usun(ProfilKontrolera p) { lock (zamek) if (p.Exe != "") Profile.Remove(p); Zapisz(); }
        internal void Zamien(ProfilKontrolera stary, ProfilKontrolera nowy) { lock (zamek) { int i = Profile.IndexOf(stary); if (i >= 0) Profile[i] = nowy; } Zapisz(); }
        internal static bool Wcisniety(StanPada s, int i) => Maski[i] != 0 ? (s.Przyciski & Maski[i]) != 0 : i == 6 ? s.LT > 100 : s.RT > 100;
        internal ProfilKontrolera[] Lista() { lock (zamek) return Profile.ToArray(); }
        void Uruchom() { lock (start) { if (watek != null || koniec) return; watek = new Thread(Petla) { IsBackground = true, Name = "kontroler", Priority = ThreadPriority.AboveNormal }; watek.Start(); } }
        // zamknięcie programu: czeka, aż wątek puści wszystkie klawisze
        internal void Stop() { Thread w; lock (start) { koniec = true; w = watek; } w?.Join(1500); }

        // ---------- pętla ----------
        internal Func<StanPada?> Pad; internal Action<Wejscie[]> Wyslij = Wejscie.Wyslij;
        internal Func<string> OknoProgramu = () => { try { return Klucz(Okna.Sciezka(Okna.ProcesNaWierzchu()) ?? ""); } catch (Exception) { return ""; } };
        readonly bool[] byl = new bool[16]; readonly double[] czeka = new double[16]; readonly string[] trzymane = new string[32]; readonly double[] pusc = new double[32]; bool lbUzyte; readonly HashSet<ushort> wcisniete = new HashSet<ushort>(); readonly bool[] mysz = new bool[4]; double resztaX, resztaY, resztaS, resztaH;
        internal const double Dlugo = 0.4; const double Puls = 0.05; const int LB = 4;
        void Petla()
        {
            var z = Stopwatch.StartNew(); double ost = 0, profilO = -1, graO = -1, batO = -1, padO = -1;
            try
            {
                while (true)
                {
                    if (koniec || !Wlaczony && !Podglad) { PuscWszystko(); lock (start) if (koniec || !Wlaczony && !Podglad) { watek = null; return; } }
                    // na wierzchu nie ma gry z listy: przyciski nie są czytane, wątek tylko cztery razy na sekundę patrzy, jaki program jest na wierzchu
                    if (Wlaczony && !Podglad && !Teraz.Aktywny) { WybierzProfil(); if (!Teraz.Aktywny) { Szybko(false); double c = z.Elapsed.TotalSeconds; if (c - padO > 3 || padO < 0) { padO = c; bool jest = Pad().HasValue; if (jest != Podlaczony) { Podlaczony = jest; Zmiana?.Invoke(); } } if (Podlaczony && c - graO > 1) { graO = c; NowaGra(c); } Thread.Sleep(250); ost = z.Elapsed.TotalSeconds; continue; } }
                    Szybko(true);
                    var s = Pad(); if (s.HasValue != Podlaczony) { Podlaczony = s.HasValue; if (!s.HasValue) { PuscWszystko(); Bateria = -1; Ostatni[0] = default(StanPada); } batO = -1; Zmiana?.Invoke(); }
                    double t = z.Elapsed.TotalSeconds; if (!s.HasValue) { for (int i = 0; i < 10 && !koniec; i++) Thread.Sleep(100); ost = z.Elapsed.TotalSeconds; continue; }
                    Ostatni[0] = s.Value; double dt = Math.Min(0.05, t - ost); ost = t; if (batO < 0 || t - batO > 60) { batO = t; SprawdzBaterie(); }
                    if (!Wlaczony) { PuscWszystko(); Thread.Sleep(15); continue; }
                    if (t - profilO > 0.25 || profilO < 0) { profilO = t; WybierzProfil(); } if (t - graO > 1) { graO = t; NowaGra(t); }
                    Krok(s.Value, t, dt); Thread.Sleep(8);
                }
            }
            catch (Exception ex) { Dziennik?.Invoke(Tr("Kontroler: ") + ex.Message, true); PuscWszystko(); lock (start) { watek = null; Wlaczony = false; } Zmiana?.Invoke(); }
            finally { Szybko(false); }
        }
        bool szybko; void Szybko(bool on) { if (szybko == on) return; szybko = on; if (on) timeBeginPeriod(1); else timeEndPeriod(1); }   // dokładny zegar Windows tylko podczas pracy
        void WybierzProfil()
        {
            ProfilKontrolera p; lock (zamek) { p = Profile[0]; if (Profile.Count > 1) { var e = OknoProgramu(); p = Profile.Skip(1).FirstOrDefault(x => x.Exe.Equals(e, StringComparison.OrdinalIgnoreCase)) ?? p; } } if (p == Teraz) return; PuscWszystko(); Teraz = p; if (p.Exe != "" && p.Aktywny && ZnaPada() != p.Sama) { p.Sama = !p.Sama; Zapisz(); if (p.Sama) Dziennik?.Invoke(p.Nazwa + Tr(": gra sama też obsługuje pada. Gdyby coś działało podwójnie, wyłącz ją na liście w zakładce Kontroler."), false); } Zmiana?.Invoke();
        }
        internal void Krok(StanPada s, double t, double dt)
        {
            var p = Teraz; for (int i = 0; i < 32; i++) if (pusc[i] > 0 && t >= pusc[i]) { pusc[i] = 0; Zwolnij(i); }
            bool lt = s.LT > 100, rt = s.RT > 100; if (!p.Aktywny) { PuscWszystko(); return; } double mnoznik = !p.Spusty ? 1 : rt && Wolny(p, "RightTrigger") ? 0.25 : lt && Wolny(p, "LeftTrigger") ? 2.5 : 1;
            for (int i = 0; i < 16; i++) Przycisk(i, !Wycisz && Wcisniety(s, i), p, t); if (!Wlaczony) return;
            var kier = new HashSet<ushort>(); Galka(p.Lewa, s.LX, s.LY, p, mnoznik, dt, kier); Galka(p.Prawa, s.RX, s.RY, p, mnoznik, dt, kier); if (Wycisz) kier.Clear();
            foreach (var k in Kierunki) { bool ma = kier.Contains(k); if (ma == zGalki.Contains(k)) continue; if (ma) { zGalki.Add(k); Klawisz(k, true); } else { zGalki.Remove(k); if (!TrzymaPrzycisk(k)) Klawisz(k, false); } }
        }
        static bool Wolny(ProfilKontrolera p, string n) => p.Akcja(n) == Akcje.Brak && p.Akcja(n, 1) == Akcje.Brak;
        static readonly ushort[] Kierunki = { 'W', 'A', 'S', 'D', 0x26, 0x25, 0x28, 0x27 }; readonly HashSet<ushort> zGalki = new HashSet<ushort>();
        // martwa strefa odjęta płynnie: tuż za nią ruch zaczyna się od zera, bez skoku; dalej kwadratowo jak w pierwowzorze
        static double Os(double v, double martwa) { double a = Math.Abs(v); if (a <= martwa) return 0; double n = Math.Min(1, (a - martwa) / (32767 - martwa)); return Math.Sign(v) * n * n; }
        void Galka(string rola, short x, short y, ProfilKontrolera p, double mnoznik, double dt, HashSet<ushort> kier)
        {
            if (rola == "None") return; double nx = Os(x, p.Martwa), ny = Os(y, p.Martwa);
            if (rola == "WASD" || rola == "Arrows") { int b = rola == "WASD" ? 0 : 4; double d = Math.Sqrt((double)x * x + (double)y * y); if (d <= p.Martwa) return; if (y > d * 0.38) kier.Add(Kierunki[b]); if (x < -d * 0.38) kier.Add(Kierunki[b + 1]); if (y < -d * 0.38) kier.Add(Kierunki[b + 2]); if (x > d * 0.38) kier.Add(Kierunki[b + 3]); return; }
            if (nx == 0 && ny == 0) return;
            if (rola == "Scroll") { double v = p.Przewijanie * 6 * mnoznik * dt; resztaS += ny * v; resztaH += nx * v; int a = (int)resztaS, h = (int)resztaH; resztaS -= a; resztaH -= h; if (a != 0) Wyslij(new[] { Wejscie.Ruch(0, 0, a, 0x0800) }); if (h != 0) Wyslij(new[] { Wejscie.Ruch(0, 0, h, 0x1000) }); return; }
            bool kamera = rola == "Camera"; double s = (kamera ? p.Kamera * 80 : p.Kursor * 100 * mnoznik) * dt; resztaX += nx * s; resztaY += (kamera && p.OdwrocKamere ? ny : -ny) * s; int mx = (int)resztaX, my = (int)resztaY; resztaX -= mx; resztaY -= my; if (mx != 0 || my != 0) { if (kamera) Wyslij(new[] { Wejscie.Ruch(mx, my, 0, 1) }); else Kursor(mx, my); }
        }
        internal Action<int, int> Kursor = (x, y) => { if (GetCursorPos(out var p)) SetCursorPos(p.X + x, p.Y + y); };

        // krótkie naciśnięcie działa od razu; dopiero gdy przycisk ma też „przytrzymanie” (albo LB włącza drugi zestaw), program czeka, co to będzie
        void Przycisk(int i, bool teraz, ProfilKontrolera p, double t)
        {
            var n = ProfilKontrolera.Przyciski[i]; if (teraz && byl[i] && czeka[i] > 0 && i != LB && t - czeka[i] >= Dlugo) { czeka[i] = 0; Wcisnij(i, p.Akcja(n, 1)); } if (teraz == byl[i]) return; byl[i] = teraz;
            if (!teraz) { if (czeka[i] > 0) { czeka[i] = 0; if (i != LB || !lbUzyte) { Zwolnij(i + 16); Wcisnij(i + 16, p.Akcja(n)); pusc[i + 16] = t + Puls; } } else Zwolnij(i); return; }
            if (i == LB && p.DrugiZestaw) { lbUzyte = false; czeka[i] = t; return; }
            if (p.DrugiZestaw && byl[LB] && czeka[LB] > 0 && p.Akcja(n, 2) != Akcje.Brak) { lbUzyte = true; Wcisnij(i, p.Akcja(n, 2)); return; }
            if (p.Akcja(n, 1) != Akcje.Brak) czeka[i] = t; else Wcisnij(i, p.Akcja(n));
        }
        void Wcisnij(int m, string id)
        {
            var a = Akcje.Znajdz(id); trzymane[m] = a.Id; if (a.Mysz > 0 && a.Mysz < 4) { Mysz(a.Mysz, true); return; }
            if (a.Id == "AltTab") { Klawisz(0xA4, true); Klawisz(0x09, true); Klawisz(0x09, false); return; }   // Alt trzymany razem z przyciskiem, jak w pierwowzorze
            if (a.Klawisze.Length == 1) { Klawisz(a.Klawisze[0], true); return; }
            if (a.Klawisze.Length > 1) { Wyslij(a.Klawisze.Select(k => Wejscie.Klawisz(k, true)).Concat(a.Klawisze.Reverse().Select(k => Wejscie.Klawisz(k, false))).ToArray()); return; }
            if (a.Mysz == 4) Wyslij(new[] { Wejscie.Mysz(1, true), Wejscie.Mysz(1, false), Wejscie.Mysz(1, true), Wejscie.Mysz(1, false) });
            else if (a.Id == "LockPC") LockWorkStation(); else if (a.Id == "OpenBrowser") Okna.Otworz("https://www.google.com"); else if (a.Id == "OpenEmail") Okna.Otworz("mailto:"); else if (a.Id == Akcje.Wylacz) Wlacz(false);
        }
        void Zwolnij(int m)
        {
            var id = trzymane[m]; trzymane[m] = null; pusc[m] = 0; if (id == null) return; var a = Akcje.Znajdz(id);
            if (a.Mysz > 0 && a.Mysz < 4) { if (!trzymane.Contains(id)) Mysz(a.Mysz, false); } else if (a.Id == "AltTab") { if (!TrzymaPrzycisk(0xA4)) Klawisz(0xA4, false); } else if (a.Klawisze.Length == 1 && !zGalki.Contains(a.Klawisze[0]) && !TrzymaPrzycisk(a.Klawisze[0])) Klawisz(a.Klawisze[0], false);
        }
        bool TrzymaPrzycisk(ushort k) => trzymane.Any(id => id != null && Akcje.Znajdz(id).Klawisze is ushort[] t && t.Length == 1 && t[0] == k);
        void Klawisz(ushort k, bool dol) { if (dol ? !wcisniete.Add(k) : !wcisniete.Remove(k)) return; Wyslij(new[] { Wejscie.Klawisz(k, dol) }); }
        void Mysz(int nr, bool dol) { if (mysz[nr] == dol) return; mysz[nr] = dol; Wyslij(new[] { Wejscie.Mysz(nr, dol) }); }
        // przyciski trzymane podczas zmiany profilu zaczną działać dopiero po ponownym wciśnięciu
        void PuscWszystko() { foreach (var k in wcisniete.ToList()) Klawisz(k, false); for (int i = 1; i < 4; i++) Mysz(i, false); zGalki.Clear(); for (int i = 0; i < 32; i++) { trzymane[i] = null; pusc[i] = 0; } Array.Clear(czeka, 0, 16); resztaX = resztaY = resztaS = resztaH = 0; }

        // ---------- gry: czy same obsługują pada, propozycja profilu ----------
        internal Func<string> PelnyEkran = () => { int pid = Okna.ProcesNaWierzchu(); return pid > 0 && Okna.PelnyEkran() ? Okna.Sciezka(pid) : null; }; internal Func<bool> ZnaPada = () => MaXInput(Okna.ProcesNaWierzchu()); string gra; double graOd, graSpr;
        void NowaGra(double t)
        {
            var e = PelnyEkran(); if (e == null || Okna.NieGra(Path.GetFileNameWithoutExtension(e))) { if (Propozycja != null && gra == Propozycja) { gra = null; Powiadom?.Invoke(Tr("Gra spoza listy kontrolera: ") + Path.GetFileNameWithoutExtension(Propozycja) + Tr(". Możesz ją dodać w zakładce Kontroler.")); } return; }
            var exe = Klucz(e); lock (zamek) if (Profile.Any(x => x.Exe.Equals(exe, StringComparison.OrdinalIgnoreCase)) || zapytane.Contains(exe)) return; if (gra != e) { gra = e; graOd = t; graSpr = -1; } if (t - graSpr < 5) return; graSpr = t;
            if (Rozpoznawaj && ZnaneGry.Znajdz(e) is (string, int) zn) { var p = new ProfilKontrolera(); p.Zestaw(zn.Item2); p.Nazwa = zn.Item1; p.Exe = exe; p.Martwa = Profile[0].Martwa; Dodaj(p); Dziennik?.Invoke(Tr("Kontroler: rozpoznana gra bez obsługi pada, dodana do listy: ") + p.Nazwa, false); Zmiana?.Invoke(); }
            else if (!ZnaPada() && t - graOd > 60) { lock (zamek) zapytane.Add(exe); Propozycja = e; Zapisz(); Zmiana?.Invoke(); }   // pytanie dopiero po wyjściu z gry
        }
        [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)] struct Modul { internal int Rozmiar; internal uint Id, Pid, a, b; internal IntPtr Baza; internal uint Dl; internal IntPtr Uchwyt; [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 256)] internal string Nazwa; [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 260)] internal string Sciezka; }
        [DllImport("kernel32.dll")] static extern IntPtr CreateToolhelp32Snapshot(uint co, int pid); [DllImport("kernel32.dll", CharSet = CharSet.Unicode)] static extern bool Module32FirstW(IntPtr h, ref Modul m); [DllImport("kernel32.dll", CharSet = CharSet.Unicode)] static extern bool Module32NextW(IntPtr h, ref Modul m); [DllImport("kernel32.dll")] static extern bool CloseHandle(IntPtr h);
        // gra wczytała bibliotekę pada (także gra 32-bitowa); gdy Windows nie pozwala zajrzeć - traktowana jak nieznana
        static bool MaXInput(int pid)
        {
            var h = CreateToolhelp32Snapshot(0x18, pid); if (h == new IntPtr(-1)) return false; try { var m = new Modul { Rozmiar = Marshal.SizeOf(typeof(Modul)) }; for (bool ok = Module32FirstW(h, ref m); ok; ok = Module32NextW(h, ref m)) if (m.Nazwa.StartsWith("xinput", StringComparison.OrdinalIgnoreCase)) return true; return false; } finally { CloseHandle(h); }
        }

        // ---------- bateria ----------
        [DllImport("xinput1_4.dll")] static extern int XInputGetBatteryInformation(int nr, byte co, out ushort typPoziom); bool ostrzezona;
        internal Func<int> CzytajBaterie; int PoziomBaterii() { try { if (stary || XInputGetBatteryInformation(pad, 0, out var v) != 0) return -1; int typ = v & 0xFF; return typ == 1 ? 4 : typ == 2 || typ == 3 ? Math.Min(3, v >> 8) : -1; } catch (EntryPointNotFoundException) { return -1; } }
        void SprawdzBaterie()
        {
            int b = CzytajBaterie(); if (b != Bateria) { Bateria = b; Zmiana?.Invoke(); } if (b >= 2) ostrzezona = false; else if (b >= 0 && !ostrzezona) { ostrzezona = true; Powiadom?.Invoke(Tr("Bateria pada jest prawie rozładowana.")); }
        }

        // ---------- XInput ----------
        [DllImport("xinput1_4.dll", EntryPoint = "XInputGetState")] static extern int Stan14(int nr, out StanPada s); [DllImport("xinput9_1_0.dll", EntryPoint = "XInputGetState")] static extern int Stan91(int nr, out StanPada s);
        int pad; bool stary; int Stan(int nr, out StanPada s) { if (!stary) try { return Stan14(nr, out s); } catch (DllNotFoundException) { stary = true; } return Stan91(nr, out s); }
        StanPada? CzytajPad() { if (Stan(pad, out var s) == 0) return s; for (int i = 0; i < 4; i++) if (i != pad && Stan(i, out s) == 0) { pad = i; return s; } return null; }
        [StructLayout(LayoutKind.Sequential)] struct Punkt { internal int X, Y; }
        [DllImport("user32.dll")] static extern bool GetCursorPos(out Punkt p); [DllImport("user32.dll")] static extern bool SetCursorPos(int x, int y); [DllImport("user32.dll")] static extern bool LockWorkStation(); [DllImport("winmm.dll")] static extern uint timeBeginPeriod(uint ms); [DllImport("winmm.dll")] static extern uint timeEndPeriod(uint ms);
    }

    // jedno zdarzenie klawiatury albo myszy dla Windows (SendInput) - z kodem fizycznym klawisza, którego wymagają gry
    [StructLayout(LayoutKind.Explicit, Size = 40)]
    struct Wejscie
    {
        [FieldOffset(0)] internal int Typ; [FieldOffset(8)] internal int X; [FieldOffset(12)] internal int Y; [FieldOffset(16)] internal int Dane; [FieldOffset(20)] internal int Flagi;   // mysz
        [FieldOffset(8)] internal ushort Vk; [FieldOffset(10)] internal ushort Kod; [FieldOffset(12)] internal int KFlagi;   // klawiatura
        [DllImport("user32.dll", SetLastError = true)] static extern uint SendInput(int n, Wejscie[] w, int rozmiar); [DllImport("user32.dll")] static extern uint MapVirtualKey(uint kod, uint typ);
        static readonly HashSet<int> Rozszerzone = new HashSet<int> { 0x21, 0x22, 0x23, 0x24, 0x25, 0x26, 0x27, 0x28, 0x2D, 0x2E, 0x5B, 0x5C, 0x6F, 0x90, 0xA3, 0xA5, 0xAD, 0xAE, 0xAF, 0xB0, 0xB1, 0xB3 };
        internal static Wejscie Klawisz(ushort k, bool dol) { ushort vk = (ushort)(k & 0xFF); return new Wejscie { Typ = 1, Vk = vk, Kod = (ushort)MapVirtualKey(vk, 0), KFlagi = (dol ? 0 : 2) | (k > 0xFF || Rozszerzone.Contains(vk) ? 1 : 0) }; }   // powyżej 0xFF: ten sam klawisz z bloku numerycznego (Num Enter)
        internal static Wejscie Mysz(int nr, bool dol) => new Wejscie { Flagi = nr == 1 ? dol ? 2 : 4 : nr == 2 ? dol ? 8 : 0x10 : dol ? 0x20 : 0x40 };
        internal static Wejscie Ruch(int x, int y, int dane, int flagi) => new Wejscie { X = x, Y = y, Dane = dane, Flagi = flagi };
        internal static void Wyslij(Wejscie[] w) => SendInput(w.Length, w, 40);
    }
}
