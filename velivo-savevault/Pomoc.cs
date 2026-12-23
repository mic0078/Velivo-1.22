using System;
using System.Collections;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;
using System.Web.Script.Serialization;

namespace VelivoSaveVault
{
    static class Json
    {
        static JavaScriptSerializer Ser()
        {
            JavaScriptSerializer s = new JavaScriptSerializer();
            s.MaxJsonLength = int.MaxValue;
            s.RecursionLimit = 200;
            return s;
        }

        public static object Parse(string text)
        {
            if (string.IsNullOrEmpty(text)) return null;
            text = text.Trim();
            if (text.Length > 0 && text[0] == '\uFEFF') text = text.Substring(1);
            if (text.Length == 0) return null;
            return Ser().DeserializeObject(text);
        }

        public static object Load(string path)
        {
            try
            {
                if (!File.Exists(path)) return null;
                return Parse(FileX.ReadText(path));
            }
            catch { return null; }
        }

        public static Dictionary<string, object> LoadObj(string path)
        {
            return Load(path) as Dictionary<string, object>;
        }

        public static Dictionary<string, object> Obj(object o) { return o as Dictionary<string, object>; }

        public static List<object> Arr(object o)
        {
            List<object> r = new List<object>();
            if (o == null) return r;
            if (o is string) { r.Add(o); return r; }
            object[] a = o as object[];
            if (a != null) { r.AddRange(a); return r; }
            ArrayList al = o as ArrayList;
            if (al != null) { foreach (object x in al) r.Add(x); return r; }
            IEnumerable e = o as IEnumerable;
            if (e != null && !(o is IDictionary)) { foreach (object x in e) r.Add(x); return r; }
            r.Add(o);
            return r;
        }

        public static object Get(Dictionary<string, object> d, string key)
        {
            if (d == null) return null;
            object v;
            if (d.TryGetValue(key, out v)) return v;
            // wielkosc liter - JSON pisany recznie bywa niekonsekwentny
            foreach (KeyValuePair<string, object> kv in d)
                if (string.Equals(kv.Key, key, StringComparison.OrdinalIgnoreCase)) return kv.Value;
            return null;
        }

        public static string Str(object o, string def)
        {
            if (o == null) return def;
            string s = Convert.ToString(o, CultureInfo.InvariantCulture);
            return s;
        }
        public static string Str(object o) { return Str(o, ""); }

        public static double Dbl(object o, double def)
        {
            if (o == null) return def;
            try
            {
                if (o is string)
                {
                    double v;
                    string s = ((string)o).Replace(',', '.');
                    if (double.TryParse(s, NumberStyles.Float, CultureInfo.InvariantCulture, out v)) return v;
                    return def;
                }
                if (o is bool) return ((bool)o) ? 1 : 0;
                return Convert.ToDouble(o, CultureInfo.InvariantCulture);
            }
            catch { return def; }
        }

        public static int Int(object o, int def)
        {
            double d = Dbl(o, double.NaN);
            if (double.IsNaN(d)) return def;
            return (int)Math.Round(d);
        }

        public static bool Bool(object o, bool def)
        {
            if (o == null) return def;
            if (o is bool) return (bool)o;
            string s = Convert.ToString(o, CultureInfo.InvariantCulture).Trim().ToLowerInvariant();
            if (s == "true" || s == "1" || s == "yes" || s == "tak") return true;
            if (s == "false" || s == "0" || s == "no" || s == "nie") return false;
            return def;
        }

        public static List<string> StrList(object o)
        {
            List<string> r = new List<string>();
            foreach (object x in Arr(o))
            {
                if (x == null) continue;
                string s = Convert.ToString(x, CultureInfo.InvariantCulture);
                if (!string.IsNullOrEmpty(s)) r.Add(s);
            }
            return r;
        }

        // Czytelny zapis (pliki ustawien bywaja edytowane recznie w notatniku).
        public static string Serialize(object o)
        {
            StringBuilder sb = new StringBuilder();
            Write(sb, o, 0);
            return sb.ToString();
        }

        static void Indent(StringBuilder sb, int n) { sb.Append(' ', n * 2); }

        static void Write(StringBuilder sb, object o, int ind)
        {
            if (o == null) { sb.Append("null"); return; }
            if (o is string) { Quote(sb, (string)o); return; }
            if (o is bool) { sb.Append(((bool)o) ? "true" : "false"); return; }
            if (o is DateTime) { Quote(sb, ((DateTime)o).ToString("o")); return; }
            if (o is double || o is float || o is decimal)
            {
                double d = Convert.ToDouble(o, CultureInfo.InvariantCulture);
                if (double.IsNaN(d) || double.IsInfinity(d)) { sb.Append("0"); return; }
                sb.Append(d.ToString("R", CultureInfo.InvariantCulture));
                return;
            }
            if (o is int || o is long || o is short || o is byte || o is uint || o is ulong)
            {
                sb.Append(Convert.ToString(o, CultureInfo.InvariantCulture));
                return;
            }
            IDictionary dict = o as IDictionary;
            if (dict != null)
            {
                if (dict.Count == 0) { sb.Append("{}"); return; }
                sb.Append("{\r\n");
                int i = 0;
                foreach (DictionaryEntry kv in dict)
                {
                    Indent(sb, ind + 1);
                    Quote(sb, Convert.ToString(kv.Key, CultureInfo.InvariantCulture));
                    sb.Append(": ");
                    Write(sb, kv.Value, ind + 1);
                    if (++i < dict.Count) sb.Append(',');
                    sb.Append("\r\n");
                }
                Indent(sb, ind); sb.Append('}');
                return;
            }
            IEnumerable en = o as IEnumerable;
            if (en != null)
            {
                List<object> items = new List<object>();
                foreach (object x in en) items.Add(x);
                if (items.Count == 0) { sb.Append("[]"); return; }
                bool simple = true;
                foreach (object x in items) if (x is IDictionary || (x is IEnumerable && !(x is string))) { simple = false; break; }
                if (simple && items.Count <= 32)
                {
                    sb.Append('[');
                    for (int i = 0; i < items.Count; i++)
                    {
                        if (i > 0) sb.Append(", ");
                        Write(sb, items[i], ind + 1);
                    }
                    sb.Append(']');
                    return;
                }
                sb.Append("[\r\n");
                for (int i = 0; i < items.Count; i++)
                {
                    Indent(sb, ind + 1);
                    Write(sb, items[i], ind + 1);
                    if (i < items.Count - 1) sb.Append(',');
                    sb.Append("\r\n");
                }
                Indent(sb, ind); sb.Append(']');
                return;
            }
            Quote(sb, Convert.ToString(o, CultureInfo.InvariantCulture));
        }

        static void Quote(StringBuilder sb, string s)
        {
            sb.Append('"');
            foreach (char c in s)
            {
                switch (c)
                {
                    case '"': sb.Append("\\\""); break;
                    case '\\': sb.Append("\\\\"); break;
                    case '\n': sb.Append("\\n"); break;
                    case '\r': sb.Append("\\r"); break;
                    case '\t': sb.Append("\\t"); break;
                    default:
                        if (c < 0x20) sb.Append("\\u").Append(((int)c).ToString("x4"));
                        else sb.Append(c);
                        break;
                }
            }
            sb.Append('"');
        }

        public static bool Save(string path, object o)
        {
            return FileX.WriteAtomic(path, Serialize(o));
        }
    }

    static class FileX
    {
        static readonly UTF8Encoding Utf8NoBom = new UTF8Encoding(false);
        public static readonly UTF8Encoding Utf8Bom = new UTF8Encoding(true);

        public static void EnsureDir(string d) { try { if (!Directory.Exists(d)) Directory.CreateDirectory(d); } catch (Exception) { } }

        public static string ReadText(string path)
        {
            // FileShare.ReadWrite: plik moze byc wlasnie pisany przez inny proces.
            using (FileStream fs = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete))
            using (StreamReader sr = new StreamReader(fs, Encoding.UTF8, true))
                return sr.ReadToEnd();
        }

        public static string TryRead(string path)
        {
            try { return File.Exists(path) ? ReadText(path) : null; } catch { return null; }
        }

        // Zapis przez plik tymczasowy + podmiana: czytelnik nigdy nie trafi na pol pliku.
        public static bool WriteAtomic(string path, string text)
        {
            return WriteAtomic(path, text, Utf8Bom);
        }

        public static bool WriteAtomic(string path, string text, Encoding enc)
        {
            string tmp = path + ".tmp" + Thread.CurrentThread.ManagedThreadId;
            try
            {
                string dir = Path.GetDirectoryName(path);
                if (!string.IsNullOrEmpty(dir)) EnsureDir(dir);
                File.WriteAllText(tmp, text, enc);
                if (File.Exists(path))
                {
                    try { File.Replace(tmp, path, null, true); return true; }
                    catch
                    {
                        File.Copy(tmp, path, true);
                        File.Delete(tmp);
                        return true;
                    }
                }
                File.Move(tmp, path);
                return true;
            }
            catch
            {
                try { if (File.Exists(tmp)) File.Delete(tmp); } catch (Exception) { }
                try { File.WriteAllText(path, text, enc); return true; } catch { return false; }
            }
        }

        public static bool IsReparse(string path)
        {
            try
            {
                FileAttributes a = File.GetAttributes(path);
                return (a & FileAttributes.ReparsePoint) != 0;
            }
            catch { return false; }
        }


        [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
        static extern bool RemoveDirectory(string path);

        // Usuwa SAM link (junction), nigdy jego zawartosci.
        public static bool RemoveLink(string path)
        {
            try
            {
                if (!IsReparse(path)) return false;
                if (RemoveDirectory(path)) return true;
                Directory.Delete(path, false);
                return true;
            }
            catch { return false; }
        }

        // Rekurencyjne kasowanie, ktore NIE wchodzi w junctiony (kasuje sam link).
        // Remove-Item -Recurse w PowerShellu potrafil przejsc przez link i skasowac cel.
        public static void DeleteTree(string path)
        {
            try
            {
                if (File.Exists(path))
                {
                    try { File.SetAttributes(path, FileAttributes.Normal); } catch (Exception) { }
                    File.Delete(path);
                    return;
                }
                if (!Directory.Exists(path)) return;
                if (IsReparse(path)) { RemoveLink(path); return; }
                foreach (string f in SafeFiles(path))
                {
                    try { File.SetAttributes(f, FileAttributes.Normal); File.Delete(f); } catch (Exception) { }
                }
                foreach (string d in SafeDirs(path)) DeleteTree(d);
                try { Directory.Delete(path, false); } catch (Exception) { }
            }
            catch (Exception) { }
        }

        public static string[] SafeFiles(string dir)
        {
            try { return Directory.GetFiles(dir); } catch { return new string[0]; }
        }
        public static string[] SafeDirs(string dir)
        {
            try { return Directory.GetDirectories(dir); } catch { return new string[0]; }
        }

        // Rekurencyjna lista plikow z limitem glebokosci; -1 = bez limitu. Nie wchodzi w linki.
        public static void Walk(string dir, int depth, Action<FileInfo> onFile, Action<DirectoryInfo> onDir)
        {
            WalkInner(new DirectoryInfo(dir), 0, depth, onFile, onDir);
        }

        static void WalkInner(DirectoryInfo di, int level, int depth, Action<FileInfo> onFile, Action<DirectoryInfo> onDir)
        {
            FileSystemInfo[] items;
            try { items = di.GetFileSystemInfos(); } catch { return; }
            foreach (FileSystemInfo fi in items)
            {
                DirectoryInfo sub = fi as DirectoryInfo;
                if (sub != null)
                {
                    if (onDir != null) onDir(sub);
                    if ((sub.Attributes & FileAttributes.ReparsePoint) != 0) continue;
                    if (depth < 0 || level < depth) WalkInner(sub, level + 1, depth, onFile, onDir);
                }
                else if (onFile != null) onFile((FileInfo)fi);
            }
        }

        public static string SanitizeName(string s)
        {
            if (s == null) return "";
            StringBuilder sb = new StringBuilder();
            foreach (char c in s) sb.Append("<>:\"/\\|?*".IndexOf(c) >= 0 ? '_' : c);
            return sb.ToString();
        }

        public static string TrimSlash(string p)
        {
            if (p == null) return "";
            return p.TrimEnd('\\');
        }

        public static bool PathEqualsOrUnder(string path, string root)
        {
            string a = TrimSlash(path).ToLowerInvariant();
            string b = TrimSlash(root).ToLowerInvariant();
            return a == b || a.StartsWith(b + "\\");
        }

        public static string FormatSize(double bytes)
        {
            if (bytes >= 1099511627776.0) return (bytes / 1099511627776.0).ToString("0.00") + " TB";
            if (bytes >= 1073741824.0) return (bytes / 1073741824.0).ToString("0.00") + " GB";
            if (bytes >= 1048576.0) return (bytes / 1048576.0).ToString("0.0") + " MB";
            if (bytes >= 1024.0) return (bytes / 1024.0).ToString("0.0") + " KB";
            return ((long)bytes).ToString() + " B";
        }
    }

    static class RamDrive
    {
        static string _cache;
        static DateTime _cacheTime = DateTime.MinValue;

        // Litera RAM-dysku WYKRYWANA, nie zakladana (jak Get-RamDiskLetter w Vault).
        public static string Letter()
        {
            if ((DateTime.Now - _cacheTime).TotalSeconds < (_cache == null ? 3 : 60)) return _cache;
            string found = null;
            try
            {
                foreach (DriveInfo d in DriveInfo.GetDrives())
                {
                    if (d.DriveType == DriveType.Network || !d.IsReady) continue;
                    string lab = "";
                    try { lab = d.VolumeLabel ?? ""; } catch (Exception) { }
                    string lo = lab.ToLowerInvariant();
                    if (lo.Contains("ramdisk") || lo.Contains("ram disk") || lo.Contains("imdisk")) { found = d.Name.Substring(0, 2).ToUpperInvariant(); break; }
                }
                if (found == null)
                {
                    foreach (DriveInfo d in DriveInfo.GetDrives())
                    {
                        if (d.DriveType == DriveType.Network || !d.IsReady) continue;
                        // AIM Toolkit montuje też zwykłe obrazy dysków - RAM poznaje się po folderze Temp, który tworzy na dysku RAM
                        if (Directory.Exists(Path.Combine(d.Name, "Temp")) && (Directory.Exists(Path.Combine(d.Name, "BrowserRAM")) || DyskModel.Aim(d.Name)))
                        { found = d.Name.Substring(0, 2).ToUpperInvariant(); break; }
                    }
                }
            }
            catch (Exception) { }
            _cache = found;
            _cacheTime = DateTime.Now;
            return found;
        }
    }

    // okno na wierzchu (gra na pełnym ekranie), nazwa programu, uruchamianie
    static class Okna
    {
        [DllImport("user32.dll")] static extern IntPtr GetForegroundWindow();
        [DllImport("user32.dll")] static extern uint GetWindowThreadProcessId(IntPtr h, out uint pid);
        [DllImport("user32.dll")] static extern bool GetWindowRect(IntPtr h, out RECT r);
        [StructLayout(LayoutKind.Sequential)] struct RECT { public int L, T, R, B; }
        [DllImport("kernel32.dll")] static extern IntPtr OpenProcess(int dostep, bool dziedzicz, int pid);
        [DllImport("kernel32.dll", CharSet = CharSet.Unicode)] static extern bool QueryFullProcessImageName(IntPtr h, int flagi, StringBuilder nazwa, ref int dlugosc);
        [DllImport("kernel32.dll")] static extern bool CloseHandle(IntPtr h);

        internal static readonly int Ja = Process.GetCurrentProcess().Id;
        internal static int ProcesNaWierzchu() { var h = GetForegroundWindow(); if (h == IntPtr.Zero) return 0; GetWindowThreadProcessId(h, out var pid); return (int)pid; }
        // działa też dla programów z wyższymi uprawnieniami i 32/64-bitowych
        internal static string Sciezka(int pid)
        {
            var h = OpenProcess(0x1000, false, pid); if (h == IntPtr.Zero) return null;
            try { var sb = new StringBuilder(1024); int n = sb.Capacity; return QueryFullProcessImageName(h, 0, sb, ref n) ? sb.ToString() : null; } finally { CloseHandle(h); }
        }
        // programy, które bywają na pełnym ekranie, a grami nie są
        static readonly System.Text.RegularExpressions.Regex Programy = new System.Text.RegularExpressions.Regex(@"^(velivo.*|chrome|msedge|firefox|opera|brave|vivaldi|vlc|mpc-(hc|be)\d*|potplayer.*|wmplayer|jellyfin.*|explorer|devenv|code|obs\d*|mstsc|(microsoft\.)?photos|zoom|(ms-)?teams|powerpnt|winword|excel|outlook|snippingtool|screenclippinghost|screensketch|sharex|greenshot|lightshot|applicationframehost|searchhost|startmenuexperiencehost|shellexperiencehost|lockapp|logonui|taskmgr|notepad|mspaint|steam|steamwebhelper|epicgameslauncher|galaxyclient|discord|spotify)$", System.Text.RegularExpressions.RegexOptions.IgnoreCase | System.Text.RegularExpressions.RegexOptions.Compiled);
        static readonly System.Text.RegularExpressions.Regex GryMicrosoftu = new System.Text.RegularExpressions.Regex(@"minecraft|solitaire|mahjong|sudoku|forza|gears|halo|ageof|flightsim|seaofthieves", System.Text.RegularExpressions.RegexOptions.IgnoreCase);
        // liczy się miejsce: nic z folderu Windows ani wbudowane aplikacje Microsoftu (paczki z jego znakiem _8wekyb3d8bbwe albo _cw5n1h2txyewy, bez pliku opisu gry). Gry ze sklepu Microsoft zostają
        internal static bool NieGra(string exe)
        {
            if (Programy.IsMatch(Path.GetFileNameWithoutExtension(exe)) || FileX.PathEqualsOrUnder(exe, Environment.GetFolderPath(Environment.SpecialFolder.Windows))) return true;
            var m = System.Text.RegularExpressions.Regex.Match(exe, @"^.*?\\(?:WindowsApps|SystemApps)\\([^\\]+_(?:8wekyb3d8bbwe|cw5n1h2txyewy))", System.Text.RegularExpressions.RegexOptions.IgnoreCase); if (!m.Success || GryMicrosoftu.IsMatch(m.Groups[1].Value)) return false;
            try { return !File.Exists(Path.Combine(m.Value, "MicrosoftGame.config")); } catch (Exception) { return true; }
        }
        // okno na wierzchu zajmuje cały ekran (gra, film)
        internal static bool PelnyEkran()
        {
            try
            {
                var h = GetForegroundWindow(); if (h == IntPtr.Zero) return false;
                GetWindowThreadProcessId(h, out var pid); if (pid == Ja) return false;
                switch (Path.GetFileNameWithoutExtension(Sciezka((int)pid) ?? "").ToLowerInvariant()) { case "": case "explorer": case "shellexperiencehost": case "searchhost": case "startmenuexperiencehost": case "dwm": return false; }
                if (!GetWindowRect(h, out var r)) return false;
                foreach (var s in System.Windows.Forms.Screen.AllScreens) { var b = s.Bounds; if (r.L <= b.Left + 2 && r.T <= b.Top + 2 && r.R >= b.Right - 2 && r.B >= b.Bottom - 2) return true; }
            }
            catch (Exception) { }
            return false;
        }
        internal static void Otworz(string p) { try { Process.Start(new ProcessStartInfo(p) { UseShellExecute = true }); } catch (Exception) { } }
        internal static void Folder(string p) { if (Directory.Exists(p)) Otworz(p); }
        internal static void Cicho(string exe, string arg, int ms)
        {
            using (var p = Process.Start(new ProcessStartInfo(Path.Combine(Environment.SystemDirectory, exe), arg) { UseShellExecute = false, CreateNoWindow = true })) if (!p.WaitForExit(ms)) p.Kill();
        }
        // cel skrótu .lnk
        internal static string CelSkrotu(string lnk)
        {
            try { dynamic sh = Activator.CreateInstance(Type.GetTypeFromProgID("WScript.Shell")); return (string)sh.CreateShortcut(lnk).TargetPath; } catch (Exception) { return null; }
        }
    }

    // dziennik z limitem wielkości (jeden starszy plik obok)
    sealed class FileLog
    {
        readonly string plik; readonly long max; readonly object zamek = new object();
        public FileLog(string p, long m) { plik = p; max = m; }
        public void Write(string t)
        {
            lock (zamek)
                try
                {
                    var fi = new FileInfo(plik);
                    if (fi.Exists && fi.Length > max) { File.Delete(plik + ".1"); File.Move(plik, plik + ".1"); }
                    FileX.EnsureDir(Path.GetDirectoryName(plik)); File.AppendAllText(plik, "[" + DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss") + "] " + t + "\r\n", FileX.Utf8Bom);
                }
                catch (Exception) { }
        }
    }
}
