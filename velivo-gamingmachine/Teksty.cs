using System.Collections.Generic;

namespace Velivo
{
    // teksty obu części i te kilka, które ma tylko wspólny program
    static partial class Jezyk
    {
        static Dictionary<string, string> ang;
        static Dictionary<string, string> Ang
        {
            get
            {
                if (ang != null) return ang; var d = new Dictionary<string, string> { { "Zapisy gier", "Game saves" } };
                foreach (var czesc in new[] { AngZapisy, AngRam, AngKontroler }) foreach (var x in czesc) if (!d.ContainsKey(x.Key)) d[x.Key] = x.Value; return ang = d;
            }
        }
    }
}
