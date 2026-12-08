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
        // Audio Balance for Windows po instalacji: ustawienia właściciela z 2026-12-08 („Delikatnie (równoległa)” + próg automatyczny: cel LUFS +6 dB) - symulacja całego silnika (cel −20, Normalnie, TV):
        // dialog z tłem −21,0 ±0,1, muzyka po dialogach trzymana, wybuchy ±1,9 dB (obecne wcześniej 1,7), skok cichy→głośny jak wcześniej; bardzo ciche nagranie dociągnięte do celu
        internal static DynParams AbPreStartDef() => new DynParams { IsEnabled = true, DetectionMode = DynDetection.Peak, ThresholdDb = -20, Ratio = 4, AttackMs = 10, ReleaseMs = 300, KneeDb = 6, MakeupGainDb = 2, MixPercent = 60, ExpanderThresholdDb = -52, ExpanderRatio = 1.5f, AutoThreshold = true, AutoOffsetDb = 6 };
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
