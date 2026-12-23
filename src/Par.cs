// Par of the Pairabox levels (fewest moves we know) and the players' own best move count.
// No spoiler: nothing is shown before the level was solved once. From then on a line at the bottom
// left shows moves, best and par; a win shows the same for a few seconds.
// Best move counts: BepInEx/config/Pairabox-records.tsv (English level title, tab, moves).
// Does nothing while LevelTools is installed: it has its own counter, records and medals.
using System.Collections.Generic;
using System.IO;
using BepInEx;
using UnityEngine;

namespace Parablox.Mods
{
    internal static class Par
    {
        // English title -> par, as in release/pairabox/levels.tsv (a test compares them)
        private static readonly Dictionary<string, int> pars = new Dictionary<string, int>
        {
            ["Box Pipe"] = 41,
            ["Room in the Void"] = 39,
            ["Switchman"] = 43,
            ["Anchor Throw"] = 43,
            ["Change Trains"] = 25,
            ["Shuttle Service"] = 35,
            ["Ride Share"] = 29,
            ["Pneumatic Post"] = 26,
            ["Matryoshka"] = 33,
            ["Droste Effect"] = 35,
            ["Box Mail"] = 32,
            ["Throw-In"] = 41,
            ["About-Face"] = 25,
            ["Hall of Mirrors"] = 49,
            ["Shedding Skin"] = 54,
            ["Turned Inside Out"] = 42,
            ["A Little Push"] = 36,
            ["Box Carousel"] = 85,
            ["Box Swap"] = 31,
            ["Serving Hatch"] = 51,
            ["Swing Door"] = 41,
            ["Door in the Box"] = 43,
            ["Trapdoor"] = 43,
            ["Breakout"] = 36,
            ["Caravan"] = 35,
            ["Carpool"] = 49,
            ["Twin Bodies"] = 57,
            ["After You"] = 33,
            ["Never Full"] = 57,
            ["Eaters First"] = 64,
        };

        private const float WinSeconds = 5f;

        private static Dictionary<string, int> best;
        private static bool looked, levelTools, wasWinning;
        private static string winText;
        private static float winUntil;
        private static GUIStyle style, winStyle;

        /// <summary>Records are kept even while both lines are switched off (ShowMoves, ShowPar).</summary>
        private static bool On
        {
            get
            {
                if (!looked)
                {
                    looked = true;
                    levelTools = BepInEx.Bootstrap.Chainloader.PluginInfos.ContainsKey(CoopZoom.LevelToolsGuid);
                }
                return !levelTools;
            }
        }

        private static string RecordFile
        {
            get { return Path.Combine(Paths.ConfigPath, CouchCoop.PackName + "-records.tsv"); }
        }

        private static void Load()
        {
            best = new Dictionary<string, int>();
            try
            {
                if (!File.Exists(RecordFile)) return;
                foreach (string line in File.ReadAllLines(RecordFile))
                {
                    string[] f = line.Split('\t');
                    int n;
                    if (f.Length >= 2 && int.TryParse(f[1], out n) && n > 0) best[f[0]] = n;
                }
            }
            catch (System.Exception e) { Debug.LogWarning(CouchCoop.PackName + ": records not readable: " + e.Message); }
        }

        private static void Save()
        {
            var lines = new List<string>();
            foreach (var kv in best) lines.Add(kv.Key + "\t" + kv.Value);
            lines.Sort(System.StringComparer.Ordinal);
            try { File.WriteAllLines(RecordFile, lines.ToArray()); }
            catch (System.Exception e) { Debug.LogWarning(CouchCoop.PackName + ": records not saved: " + e.Message); }
        }

        /// <summary>English title of the running level when it is one of ours with a par, else null.</summary>
        private static string Current()
        {
            if (World.currentLevelName != "custom_level" || !CouchCoop.IsCoopLevel()) return null;
            string t = Titles.English(World.lastLoadedCustomLevelPath);
            return t != null && pars.ContainsKey(t) ? t : null;
        }

        /// <summary>Every frame: notices a win and keeps the best move count.</summary>
        internal static void Update()
        {
            bool winning = World.Winning;
            bool won = winning && !wasWinning;
            wasWinning = winning;
            if (!won || !On) return;
            string title = Current();
            if (title == null || World.MoveCount <= 0) return;
            if (best == null) Load();
            int moves = World.MoveCount, before;
            if (!best.TryGetValue(title, out before) || moves < before)
            {
                best[title] = moves;
                Save();
            }
            winText = Texts.Get("solved") + "  " + Line(moves, best[title], pars[title]);
            winUntil = Time.unscaledTime + WinSeconds;
        }

        private static string Line(int moves, int record, int par)
        {
            string text = CouchCoop.ShowMoves.Value
                ? Texts.Get("moves") + ": " + moves + "   " + Texts.Get("best") + ": " + record : "";
            if (CouchCoop.ShowPar.Value) text += (text.Length > 0 ? "   " : "") + Texts.Get("par") + ": " + par;
            return text;
        }

        internal static void OnGUI()
        {
            if (Event.current.type != EventType.Repaint || !On || World.State != World.WS.Playing
                || !(CouchCoop.ShowMoves.Value || CouchCoop.ShowPar.Value)) return;
            string title = Current();
            if (title == null) return;
            if (best == null) Load();
            int record;
            if (!best.TryGetValue(title, out record)) return;   // not solved yet: no spoiler
            if (style == null)
            {
                style = new GUIStyle(GUI.skin.label)
                {
                    font = Texts.GameFont(), fontSize = Mathf.Max(14, Screen.height / 40),
                    alignment = TextAnchor.LowerLeft, wordWrap = false,
                };
                style.normal.textColor = new Color(1f, 1f, 1f, 0.85f);
                winStyle = new GUIStyle(style) { fontSize = Mathf.Max(20, Screen.height / 24), alignment = TextAnchor.LowerCenter };
                winStyle.normal.textColor = new Color(1f, 0.9f, 0.4f, 1f);
            }
            Matrix4x4 old = CouchCoop.BeginSafeArea();
            try
            {
                bool showWin = winText != null && Time.unscaledTime < winUntil;
                GUIStyle s = showWin ? winStyle : style;
                float h = s.fontSize * 2f;
                string text = showWin ? winText : Line(World.MoveCount, record, pars[title]);
                var r = new Rect(12, Screen.height - h - 8, Screen.width - 24, h);
                // a dark shadow: the line can lie on a bright part of the level
                Color front = s.normal.textColor;
                s.normal.textColor = new Color(0f, 0f, 0f, 0.7f);
                GUI.Label(new Rect(r.x + 2, r.y + 2, r.width, r.height), text, s);
                s.normal.textColor = front;
                GUI.Label(r, text, s);
            }
            finally { GUI.matrix = old; }
        }
    }
}
