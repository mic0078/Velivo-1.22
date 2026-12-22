using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;

namespace VelivoGamingMachine
{
    // Gry na komputer sterowane myszą i klawiaturą, bez własnej obsługi pada. Rozpoznawane po nazwie folderu gry albo nazwie zapisanej w pliku .exe.
    // Bez tytułów, których nowsze wydanie o tej samej nazwie obsługuje pada (Thief, Myst, Black Mirror), i bez gier sieciowych z ochroną przed oszustami.
    static class ZnaneGry
    {
        internal static readonly string[] Mysz =   // zestaw 3: gałka rusza kursorem, A klika
        {
            "Syberia", "Syberia 2", "Still Life", "Still Life 2", "Post Mortem", "Black Mirror 2", "Black Mirror 3", "Runaway: A Road Adventure", "Runaway 2", "The Longest Journey", "The Whispered World", "Gray Matter", "Memento Mori", "Secret Files: Tunguska", "Sanitarium", "Gemini Rue", "Primordia", "Resonance", "Samorost 2", "Botanicula",
            "Anno 1404", "Anno 2070", "Anno 2205", "Heroes of Might and Magic 3", "Heroes of Might and Magic 5", "Age of Mythology", "Company of Heroes", "Stronghold", "Stronghold Crusader", "The Settlers 3", "The Settlers 4", "Commandos 2", "Desperados", "Knights and Merchants", "Cossacks", "Caesar 3", "Pharaoh", "Zeus", "SimCity 4", "RollerCoaster Tycoon 2", "Zoo Tycoon 2", "Banished", "Rome: Total War", "Medieval 2: Total War", "Crusader Kings 2", "Europa Universalis 4", "Hearts of Iron 4", "Victoria 2", "The Sims 2", "The Sims 3", "The Sims 4",
            "Diablo", "Diablo 2", "Fallout", "Fallout 2", "Baldur's Gate", "Baldur's Gate 2", "Icewind Dale", "Planescape: Torment", "Neverwinter Nights", "Titan Quest", "Dungeon Keeper 2", "Theme Hospital"
        };
        internal static readonly string[] Klawiatura =   // zestaw 1: gałki to chodzenie i rozglądanie się
        {
            "Penumbra: Overture", "Penumbra: Black Plague", "Penumbra: Requiem", "Gothic", "Gothic 2", "Gothic 3", "The Witcher", "Morrowind", "Vampire: The Masquerade - Bloodlines", "Deus Ex", "System Shock 2", "Thief Gold", "Thief 2", "Max Payne", "Max Payne 2", "Mafia", "Arx Fatalis", "Cryostasis", "Far Cry", "Doom 3", "S.T.A.L.K.E.R.: Shadow of Chernobyl", "S.T.A.L.K.E.R.: Clear Sky", "S.T.A.L.K.E.R.: Call of Pripyat", "Painkiller Black Edition", "Star Wars: Knights of the Old Republic", "Star Wars: Knights of the Old Republic 2"
        };
        // nazwy folderów inne niż tytuł
        static readonly Dictionary<string, string> Inne = new Dictionary<string, string>
        {
            ["Heroes of Might and Magic 3 Complete"] = "Heroes of Might and Magic 3", ["Heroes of Might & Magic 3 - HD Edition"] = "Heroes of Might and Magic 3", ["Might & Magic Heroes 5"] = "Heroes of Might and Magic 5", ["Gothic 2 Gold"] = "Gothic 2", ["The Witcher Enhanced Edition"] = "The Witcher", ["Thief 2 The Metal Age"] = "Thief 2", ["Max Payne 2 The Fall of Max Payne"] = "Max Payne 2", ["swkotor"] = "Star Wars: Knights of the Old Republic", ["Knights of the Old Republic 2"] = "Star Wars: Knights of the Old Republic 2", ["The Elder Scrolls 3 Morrowind"] = "Morrowind", ["Rome Total War Gold"] = "Rome: Total War", ["SimCity 4 Deluxe"] = "SimCity 4", ["Commandos 2 Men of Courage"] = "Commandos 2", ["Desperados Wanted Dead or Alive"] = "Desperados", ["STALKER Shadow of Chernobyl"] = "S.T.A.L.K.E.R.: Shadow of Chernobyl", ["STALKER Clear Sky"] = "S.T.A.L.K.E.R.: Clear Sky", ["STALKER Call of Pripyat"] = "S.T.A.L.K.E.R.: Call of Pripyat", ["Vampire The Masquerade Bloodlines"] = "Vampire: The Masquerade - Bloodlines", ["Pharaoh Gold"] = "Pharaoh", ["Baldurs Gate 2 Shadows of Amn"] = "Baldur's Gate 2"
        };
        static Dictionary<string, string> klucze;
        static readonly string[] Rzymskie = { "ii", "iii", "iv", "v", "vi" };
        // „The Witcher™”, „Syberia II” i „syberia_2” dają ten sam klucz co tytuł z listy
        static string Klucz(string s) => string.Concat(Regex.Matches(Regex.Replace(s.ToLowerInvariant(), "['’.™®]", ""), "[a-z0-9]+").Cast<Match>().Select(m => m.Value).Where(x => x != "the" && x != "and").Select(x => { int i = Array.IndexOf(Rzymskie, x); return i < 0 ? x : (i + 2).ToString(); }));
        internal static (string Nazwa, int Zestaw)? Znajdz(string exe)
        {
            if (klucze == null) { var k = Mysz.Concat(Klawiatura).ToDictionary(Klucz); foreach (var x in Inne) k[Klucz(x.Key)] = x.Value; klucze = k; }
            var nazwy = (Path.GetDirectoryName(exe) ?? "").Split('\\').Skip(1).Reverse().ToList(); try { var v = FileVersionInfo.GetVersionInfo(exe); nazwy.Add(v.ProductName); nazwy.Add(v.FileDescription); } catch (Exception) { }
            foreach (var n in nazwy) if (!string.IsNullOrWhiteSpace(n) && klucze.TryGetValue(Klucz(n), out var t)) return (t, Mysz.Contains(t) ? 3 : 1); return null;
        }
    }
}
