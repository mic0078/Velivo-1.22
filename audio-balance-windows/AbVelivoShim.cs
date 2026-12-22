using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;

namespace Velivo
{

    // to, czego panel kompresora z Velivo (Silnik/AudioBalanceDynamicsUi.cs) potrzebuje od okna Velivo - tu z ustawień i silnika programu samodzielnego
    public partial class MainWindow
    {
        internal static AbMain Host; internal static bool AbPreNoSrc, AbPreApps;
        static AbProcessor AbProc => Host.Eng.Proc;
        // Audio Balance for Windows po instalacji: wybór właściciela 2026-12-14 (zrzut) – „Delikatnie (równoległa)” z RMS (właściciel 2026-12-21; było Peak): próg -20 dB, 4:1, 10/150 ms, kolano 6, +2 dB, Mix 60 %, ekspander -52/1,5, bez progu automatycznego
        internal static DynParams AbPreStartDef() { var p = DynParams.Parallel(); p.AutoThreshold = true; return p; }   // próg automatyczny: idzie za celem LUFS (sztywne -20 dB było dobre tylko dla jednego celu), podbicie dokładnie oddaje ściszenie - wynik trafia w cel;   // „Delikatnie (równoległa)”, wykrywanie RMS – spokojnie na mowie i muzyce, szczyty łapie limiter True Peak
        static string AbPreStartName => L.T("Domyślne");   // nazwa ustawienia pokazywana w panelu, dopóki użytkownik go nie zmieni
        const string AbQuietDef = "1";   // bardzo ciche nagrania domyślnie włączone (ustawienia właściciela 08.12)
        static string GetPref(string k) => Host.Get(k.StartsWith("ab-") ? k.Substring(3) : k);
        static void SetPref(string k, string v) => Host.Put(k.StartsWith("ab-") ? k.Substring(3) : k, v);
        static bool AbFlowing() => Host.Eng.Running && !AbProc.Bypass;
        static readonly SolidColorBrush AbDark = new SolidColorBrush(Color.FromRgb(0x14, 0x16, 0x1F));
        void AbNeedsRestartHint() { }
        static void ShowToast(string text, object _) => Host.Toast(text);
        static string DataDir => App.DataDir;
        static readonly SolidColorBrush AbRed = new SolidColorBrush(Color.FromRgb(0xF8, 0x71, 0x71));
        static void AbWriteLatest(string file, string text) { System.IO.Directory.CreateDirectory(App.DataDir); System.IO.File.WriteAllText(file, text); }
        static string Prompt(string text, string def, Window owner) => Host.Ask(text, def, owner);
    }
}
