using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Web.Script.Serialization;

namespace VelivoOrbit
{
    // 💾 wybory użytkownika (osobno dla każdego konta Windows): co gdzie mieszka, co jest w środku. Pliki i skróty na dysku zostają nietknięte.
    sealed class Uklad
    {
        public Dictionary<string, string> Miejsca { get; set; } = new Dictionary<string, string>();   // rzecz -> krąg wybrany ręcznie
        public List<string> Przypiete { get; set; } = new List<string>();   // położone w środku przez użytkownika (idą pierwsze)
        public List<string> Zdjete { get; set; } = new List<string>();      // są na pulpicie Windows, ale użytkownik zdjął je ze środka
        public Dictionary<string, string> Nazwy { get; set; } = new Dictionary<string, string>();   // krąg -> nazwa nadana przez użytkownika; własne kręgi mają identyfikator „w:…”
        public List<string> Kolejnosc { get; set; } = new List<string>();
        public List<string> Ukryte { get; set; } = new List<string>();
        public int Sort { get; set; }
        public int Wielkosc { get; set; } = 1;   // 0 małe, 1 średnie, 2 duże
        public int Powitanie { get; set; }   // 0 planety, 1 wschód, 2 dźwięk, 3 bez
        public int Dzwieki { get; set; } = 2;   // 0 wyłączone, 1 cicho, 2 średnio, 3 głośno
        public List<string> Listwa { get; set; }   // ulubione na listwie pod programem; null = jeszcze nie ułożone (pierwszy odczyt bierze przypięte na pasku zadań)
        public bool Jasny { get; set; } = true;   // podstawowy wygląd jest jasny (właściciel 2026-12-23)
        public bool BezAnimacji { get; set; }
        public bool ZnaPowrot { get; set; }   // choć raz wrócił z programu listwą
        public bool Poznane { get; set; }   // podpowiedzi na start już pokazane
        public bool ZwykleOkna { get; set; }   // programy w zwykłych oknach Windows (bez naszej przestrzeni)
        public List<string> Wolne { get; set; } = new List<string>();   // programy (plik), którym użytkownik zostawił zwykłe okno

        internal static string Plik = Path.Combine(Dziennik.Folder, "uklad.json");

        internal static Uklad Wczytaj()
        {
            if (!File.Exists(Plik)) return new Uklad();
            try { var u = new JavaScriptSerializer { MaxJsonLength = int.MaxValue }.Deserialize<Uklad>(File.ReadAllText(Plik, Encoding.UTF8)); if (u != null) { u.Miejsca = u.Miejsca ?? new Dictionary<string, string>(); u.Przypiete = u.Przypiete ?? new List<string>(); u.Zdjete = u.Zdjete ?? new List<string>(); u.Nazwy = u.Nazwy ?? new Dictionary<string, string>(); u.Kolejnosc = u.Kolejnosc ?? new List<string>(); u.Ukryte = u.Ukryte ?? new List<string>(); u.Wolne = u.Wolne ?? new List<string>(); u.Powitanie = Math.Max(0, Math.Min(3, u.Powitanie)); u.Dzwieki = Math.Max(0, Math.Min(3, u.Dzwieki)); return u; } }
            catch (Exception ex) { Dziennik.Blad(ex, "uklad.json"); try { File.Copy(Plik, Plik + ".zly", true); } catch (IOException) { } }
            return new Uklad();
        }
        // false = nie zapisano (komunikat w oknie)
        internal bool Zapisz()
        {
            try
            {
                Directory.CreateDirectory(Path.GetDirectoryName(Plik)); var t = Plik + ".tmp"; File.WriteAllText(t, new JavaScriptSerializer { MaxJsonLength = int.MaxValue }.Serialize(this), new UTF8Encoding(false));
                if (File.Exists(Plik)) File.Replace(t, Plik, null); else File.Move(t, Plik); return true;
            }
            catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException) { Dziennik.Blad(ex, "uklad.json"); return false; }
        }

        static readonly string[] Stale = { "muzyka", "gry", "programy", "kino", "praca", "rozmowy", "pliki", "internet", "komputer" };
        internal string Nazwa(string m) => Nazwy.TryGetValue(m, out var n) ? n : Tr(m == "" ? "Programy" : char.ToUpperInvariant(m[0]) + m.Substring(1));
        // kręgi wokół środka: tylko te, w których coś jest (Programy, Pliki, Komputer i własne zawsze), w kolejności użytkownika
        internal List<string> Kregi(IEnumerable<Rzecz> l)
        {
            var pelne = new HashSet<string>(l.Select(Miejsce)); var w = Kolejnosc.Where(k => Stale.Contains(k) || Nazwy.ContainsKey(k)).Concat(Stale).Concat(Nazwy.Keys.Where(k => k.StartsWith("w:", StringComparison.Ordinal))).Distinct();
            return w.Where(k => !Ukryte.Contains(k) && (pelne.Contains(k) || k == "programy" || k == "pliki" || k == "komputer" || k.StartsWith("w:", StringComparison.Ordinal))).ToList();
        }
        internal string Nowy(string nazwa) { int i = 1; while (Nazwy.ContainsKey("w:" + i)) i++; Nazwy["w:" + i] = nazwa; return "w:" + i; }
        internal void UsunKrag(string k) { Nazwy.Remove(k); Kolejnosc.Remove(k); Ukryte.Remove(k); foreach (var r in Miejsca.Where(x => x.Value == k).Select(x => x.Key).ToList()) Miejsca.Remove(r); }
        internal void Przestaw(IEnumerable<Rzecz> l, string co, string gdzie) { var k = Kregi(l); int do_ = k.IndexOf(gdzie); k.Remove(co); k.Insert(Math.Min(do_, k.Count), co); Kolejnosc = k.Concat(Ukryte).ToList(); }

        internal void Zamien(IEnumerable<Rzecz> l, string a, string b) { var k = Kregi(l); int i = k.IndexOf(a), j = k.IndexOf(b); if (i < 0 || j < 0) return; k[i] = b; k[j] = a; Kolejnosc = k.Concat(Ukryte).ToList(); }
        internal string Miejsce(Rzecz r) => Miejsca.TryGetValue(r.Id, out var m) ? m : r.Dom;
        internal bool Srodek(Rzecz r) => Przypiete.Contains(r.Id) || r.Pulpit && !Zdjete.Contains(r.Id);
        internal void Poloz(Rzecz r) { Zdjete.Remove(r.Id); if (!Przypiete.Contains(r.Id)) Przypiete.Add(r.Id); }
        internal void Zdejmij(Rzecz r) { Przypiete.Remove(r.Id); if (r.Pulpit && !Zdjete.Contains(r.Id)) Zdjete.Add(r.Id); }
        internal IEnumerable<Rzecz> Srodkowe(IEnumerable<Rzecz> l) => l.Where(Srodek).OrderBy(r => { int i = Przypiete.IndexOf(r.Id); return i < 0 ? int.MaxValue : i; }).ThenByDescending(r => r.Ile).ThenByDescending(r => r.Ostatnio);
    }
}
