using System;
using System.Runtime.InteropServices;
using System.Threading;

namespace VelivoOrbit
{
    // ⊞ sam klawisz Windows pokazuje Orbita zamiast menu Start i paska (właściciel 2026-12-26). Skróty z tym klawiszem (Win+L, Win+E, Win+Shift+S…) działają jak zawsze.
    // Hak stoi na własnym wątku, który nic innego nie robi, więc nie spowalnia pisania. Windows w ogóle nie dostaje samego klawisza (pusty klawisz w trakcie trzymania nie wystarczył: menu Start i tak mignęło, właściciel 2026-12-26); dopiero gdy dojdzie drugi klawisz, dostaje oba naraz, w tej kolejności
    static class KlawiszWindows
    {
        delegate IntPtr Hak(int kod, IntPtr w, IntPtr l);
        [DllImport("user32.dll", SetLastError = true)] static extern IntPtr SetWindowsHookEx(int rodzaj, Hak f, IntPtr mod, uint watek);
        [DllImport("user32.dll")] static extern IntPtr CallNextHookEx(IntPtr h, int kod, IntPtr w, IntPtr l);
        [DllImport("user32.dll")] static extern int GetMessage(out Wiadomosc m, IntPtr h, uint od, uint do_);
        [DllImport("user32.dll")] static extern void keybd_event(byte vk, byte skan, uint fl, UIntPtr znak);
        [DllImport("user32.dll")] static extern bool LockWorkStation();
        [DllImport("kernel32.dll", CharSet = CharSet.Unicode)] static extern IntPtr GetModuleHandle(string n);
        [StructLayout(LayoutKind.Sequential)] struct Wiadomosc { internal IntPtr H; internal uint M; internal IntPtr W, L; internal uint Czas; internal int X, Y; }

        const int Lewy = 0x5B, Prawy = 0x5C, L = 0x4C, Pusty = 0xE8; static readonly UIntPtr Nasz = new UIntPtr(0x4F524249); static Hak hak; static Action naSam; static int trzymany, kiedy; static bool oddany;   // trzymany - który z dwóch; oddany - Windows już o nim wie

        // Ctrl + Windows + strzałka albo cyfra: pulpity Orbita zamiast pulpitów Windows (właściciel 2026-12-29). Ile = liczba pulpitów, poniżej dwóch skrót działa w Windows jak zawsze; Skok(0, ±1) - sąsiedni, Skok(nr, 0) - ten
        internal static Func<bool> BezNarratora; internal static Action Zatrzymany;   // skrót Narratora przy Orbicie: czy go zatrzymać i co wtedy powiedzieć
        internal static Func<int> Ile; internal static Action<int, int> Skok; static bool skrot; static int wcisniety; [DllImport("user32.dll")] static extern short GetAsyncKeyState(int vk); static bool Trzyma(int vk) => GetAsyncKeyState(vk) < 0;
        static bool DlaOrbita(int vk, int t)
        {
            if (vk == 0x0D && Trzyma(0x11) && !Trzyma(0x10) && !Trzyma(0x12) && unchecked(t - kiedy) <= 5000 && (wcisniety == vk || BezNarratora?.Invoke() == true)) { kiedy = t; skrot = true; if (wcisniety == vk) return true; wcisniety = vk; keybd_event(Pusty, 0, 0, Nasz); keybd_event(Pusty, 0, 2, Nasz); Zatrzymany(); return true; }
            int kier = vk == 0x25 ? -1 : vk == 0x27 ? 1 : 0, nr = vk >= 0x31 && vk <= 0x39 ? vk - 0x30 : vk >= 0x61 && vk <= 0x69 ? vk - 0x60 : 0; if (kier == 0 && nr == 0 || unchecked(t - kiedy) > 5000 || !Trzyma(0x11) || Trzyma(0x10) || Trzyma(0x12)) return false; int ile = Ile?.Invoke() ?? 0; if (ile < 2 || nr > ile) return false;
            kiedy = t; skrot = true; if (wcisniety == vk) return true; wcisniety = vk; keybd_event(Pusty, 0, 0, Nasz); keybd_event(Pusty, 0, 2, Nasz); Skok(nr, kier); return true;   // przytrzymany klawisz przełącza raz
        }
        internal static void Wlacz(Action sam)
        {
            if (hak != null) return; naSam = sam; hak = Klawisz;
            new Thread(() =>
            {
                if (SetWindowsHookEx(13, hak, GetModuleHandle(null), 0) == IntPtr.Zero) { Dziennik.Blad(new System.ComponentModel.Win32Exception(Marshal.GetLastWin32Error()), "klawisz Windows"); return; }
                while (GetMessage(out _, IntPtr.Zero, 0, 0) > 0) { }
            }) { IsBackground = true, Name = "Velivo-klawisz", Priority = ThreadPriority.Highest }.Start();
        }
        // menu Start otwarte mimo Orbita: w dzienniku zostaje, przy jakim programie i czy klawisz w ogóle doszedł (przy programie uruchomionym jako administrator Windows go nie przekazuje)
        static int ostatni = Environment.TickCount - 60000, slad = Environment.TickCount - 60000;
        internal static void Slad(IntPtr start, IntPtr przed)
        {
            int t = Environment.TickCount; if (hak == null || unchecked(t - slad) < 10000 || !Win.Plik(Win.Program(start)).Equals("StartMenuExperienceHost.exe", StringComparison.OrdinalIgnoreCase)) return; slad = t; var p = Win.Plik(Win.Program(przed)); Dziennik.Uwaga("menu Start mimo Orbita, przedtem na wierzchu: " + (p == "" ? "nieznane" : p) + ", klawisz Windows " + (unchecked(t - ostatni) < 2000 ? "doszedł do Orbita" : "nie doszedł do Orbita"));
        }
        static IntPtr Klawisz(int kod, IntPtr w, IntPtr l)
        {
            if (kod >= 0 && Marshal.ReadIntPtr(l, 16) != (IntPtr)(long)Nasz.ToUInt64())
            {
                int vk = Marshal.ReadInt32(l), t = Environment.TickCount; bool dol = w.ToInt32() == 0x100 || w.ToInt32() == 0x104;
                if (vk == Lewy || vk == Prawy)
                {
                    ostatni = t;
                    // po zablokowaniu ekranu puszczenie klawisza nie przychodzi, dlatego dłuższa cisza oznacza nowe naciśnięcie, a nie powtarzanie
                    if (dol) { if (trzymany == 0 || unchecked(t - kiedy) > 1200) { trzymany = vk; oddany = skrot = false; wcisniety = 0; } kiedy = t; if (!oddany) return (IntPtr)1; }
                    else if (trzymany != 0) { bool sam = !oddany; trzymany = 0; if (sam && skrot) return (IntPtr)1; if (sam) { keybd_event(Pusty, 0, 0, Nasz); keybd_event(Pusty, 0, 2, Nasz); naSam(); return (IntPtr)1; } }   // pusty klawisz od Orbita: Windows pozwala wejść na wierzch temu, kto pisał ostatni
                }
                else if (!dol && vk == wcisniety) { wcisniety = 0; return (IntPtr)1; }
                else if (dol && trzymany != 0 && DlaOrbita(vk, t)) return (IntPtr)1;
                else if (dol && trzymany != 0 && !oddany && unchecked(t - kiedy) <= 1200)
                {
                    if (vk == L) { trzymany = 0; LockWorkStation(); return (IntPtr)1; }   // Win+L od programu Windows ignoruje
                    oddany = true; keybd_event((byte)trzymany, 0, 1, Nasz); keybd_event((byte)vk, (byte)Marshal.ReadInt32(l, 4), (uint)(Marshal.ReadInt32(l, 8) & 1), Nasz); return (IntPtr)1;
                }
            }
            return CallNextHookEx(IntPtr.Zero, kod, w, l);
        }
    }
}
