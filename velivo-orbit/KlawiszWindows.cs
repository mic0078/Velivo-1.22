using System;
using System.Runtime.InteropServices;
using System.Threading;

namespace VelivoOrbit
{
    // ⊞ sam klawisz Windows pokazuje Orbita zamiast menu Start i paska (właściciel 2026-12-26). Skróty z tym klawiszem (Win+L, Win+E, Win+Shift+S…) działają jak zawsze.
    // Hak stoi na własnym wątku, który nic innego nie robi, więc nie spowalnia pisania. Klawisza nigdy nie zatrzymuje: Windows nie otwiera Startu, gdy w trakcie trzymania przyszedł jakikolwiek inny klawisz, więc dostaje jeden pusty (0xE8, niczego nie znaczy)
    static class KlawiszWindows
    {
        delegate IntPtr Hak(int kod, IntPtr w, IntPtr l);
        [DllImport("user32.dll", SetLastError = true)] static extern IntPtr SetWindowsHookEx(int rodzaj, Hak f, IntPtr mod, uint watek);
        [DllImport("user32.dll")] static extern IntPtr CallNextHookEx(IntPtr h, int kod, IntPtr w, IntPtr l);
        [DllImport("user32.dll")] static extern int GetMessage(out Wiadomosc m, IntPtr h, uint od, uint do_);
        [DllImport("user32.dll")] static extern bool PostThreadMessage(uint watek, uint m, IntPtr w, IntPtr l);
        [DllImport("user32.dll")] static extern void keybd_event(byte vk, byte skan, uint fl, UIntPtr znak);
        [DllImport("kernel32.dll")] static extern uint GetCurrentThreadId();
        [DllImport("kernel32.dll", CharSet = CharSet.Unicode)] static extern IntPtr GetModuleHandle(string n);
        [StructLayout(LayoutKind.Sequential)] struct Wiadomosc { internal IntPtr H; internal uint M; internal IntPtr W, L; internal uint Czas; internal int X, Y; }

        const int Lewy = 0x5B, Prawy = 0x5C, Pusty = 0xE8; const uint DajPusty = 0x8001; static Hak hak; static uint watek; static Action naSam; static bool trzymany, inny; static int kiedy;

        internal static void Wlacz(Action sam)
        {
            if (hak != null) return; naSam = sam; hak = Klawisz;
            new Thread(() =>
            {
                watek = GetCurrentThreadId(); if (SetWindowsHookEx(13, hak, GetModuleHandle(null), 0) == IntPtr.Zero) { Dziennik.Blad(new System.ComponentModel.Win32Exception(Marshal.GetLastWin32Error()), "klawisz Windows"); return; }
                while (GetMessage(out var m, IntPtr.Zero, 0, 0) > 0) if (m.M == DajPusty) { keybd_event(Pusty, 0, 0, UIntPtr.Zero); keybd_event(Pusty, 0, 2, UIntPtr.Zero); }
            }) { IsBackground = true, Name = "Velivo-klawisz", Priority = ThreadPriority.Highest }.Start();
        }
        static IntPtr Klawisz(int kod, IntPtr w, IntPtr l)
        {
            if (kod >= 0)
            {
                int vk = Marshal.ReadInt32(l); bool dol = w.ToInt32() == 0x100 || w.ToInt32() == 0x104;
                if (vk == Lewy || vk == Prawy)
                {
                    int t = Environment.TickCount;
                    // po zablokowaniu ekranu (Win+L) puszczenie klawisza nie przychodzi, dlatego dłuższa cisza oznacza nowe naciśnięcie, a nie powtarzanie
                    if (dol) { if (!trzymany || unchecked(t - kiedy) > 1200) { trzymany = true; inny = false; PostThreadMessage(watek, DajPusty, IntPtr.Zero, IntPtr.Zero); } kiedy = t; }
                    else { if (trzymany && !inny) naSam(); trzymany = false; }
                }
                else if (vk != Pusty && dol) inny = true;
            }
            return CallNextHookEx(IntPtr.Zero, kod, w, l);
        }
    }
}
