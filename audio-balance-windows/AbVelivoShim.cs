using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;

namespace Velivo
{
    static class Edycja { public const bool Premium = true; }   // program samodzielny: wtyczki VST3 zawsze dostępne

    // to, czego panel kompresora z Velivo (Silnik/AudioBalanceDynamicsUi.cs) potrzebuje od okna Velivo - tu z ustawień i silnika programu samodzielnego
    public partial class MainWindow
    {
        internal static AbMain Host; internal static bool AbPreNoSrc, AbPreApps;
        static AbProcessor AbProc => Host.Eng.Proc;
        // Audio Balance for Windows po instalacji: kompresor włączony, jak najbardziej stabilny (właściciel 2026-12-08: bez pompowania, bez nagłego ściskania i podgłaśniania) - pomiar na stanowisku
        // (film: dialog z pauzami i wybuchy, muzyka: stopa na tle) wobec ustawień właściciela 10/150 ms 4:1: pompowanie przy muzyce 0,57 → 0,20 dB, największy skok w 50 ms 3,2 → 2,0 dB, wybuch nad dialogiem 12,6 → 13,3 dB (bez kompresora 15,6)
        internal static DynParams AbPreStartDef() => new DynParams { IsEnabled = true, DetectionMode = DynDetection.Rms, ThresholdDb = -20, Ratio = 2.5f, AttackMs = 30, ReleaseMs = 600, KneeDb = 12, MakeupGainDb = 2, MixPercent = 60, ExpanderThresholdDb = -58, ExpanderRatio = 1.2f, AutoOffsetDb = 6 };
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
