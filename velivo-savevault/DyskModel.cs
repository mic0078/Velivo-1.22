using System;
using System.Runtime.InteropServices;
using System.Text;
using Microsoft.Win32.SafeHandles;

namespace VelivoSaveVault
{
    // producent i nazwa dysku tak, jak podaje je sterownik („Arsenal …” = AIM Toolkit, następca ImDisk Toolkit); bez uprawnień administratora
    static class DyskModel
    {
        [DllImport("kernel32.dll", CharSet = CharSet.Unicode)] static extern SafeFileHandle CreateFile(string n, uint dostep, uint wspol, IntPtr sa, uint tryb, uint flagi, IntPtr wzor);
        [DllImport("kernel32.dll")] static extern bool DeviceIoControl(SafeFileHandle h, uint kod, byte[] we, int weDl, byte[] wy, int wyDl, out int ile, IntPtr o);
        internal static string Nazwa(string litera)
        {
            using (var h = CreateFile(@"\\.\" + litera.Substring(0, 2), 0, 3, IntPtr.Zero, 3, 0, IntPtr.Zero))
            {
                var b = new byte[1024]; if (h.IsInvalid || !DeviceIoControl(h, 0x2D1400, new byte[12], 12, b, b.Length, out int n, IntPtr.Zero) || n < 24) return ""; var t = new StringBuilder();
                foreach (int p in new[] { 12, 16 }) { int i = BitConverter.ToInt32(b, p); if (i <= 0) continue; for (; i < n && b[i] != 0; i++) t.Append((char)b[i]); t.Append(' '); } return t.ToString().Trim();
            }
        }
        internal static bool Aim(string litera) => Nazwa(litera).IndexOf("Arsenal", StringComparison.OrdinalIgnoreCase) >= 0;
    }
}
