// The few texts Pairabox shows in game, in the ten languages of Patrick's Parabox.
// Config [General] Language: "auto" (default) follows the language chosen in the game
// (Prefs.Language), or one of the codes below. Unknown keys and languages fall back to English.
//
// Fonts: the HUD uses the game's own main font (Draw.MainFont). The game draws its Japanese,
// Chinese and Korean texts with the same font through Unity's dynamic font fallback, so our
// texts render wherever the game's own texts do.
using System.Collections.Generic;
using HarmonyLib;
using UnityEngine;

namespace Parablox.Mods
{
    internal static class Texts
    {
        /// <summary>Language codes of the config, in the column order of the table.</summary>
        internal static readonly string[] Codes = { "en", "de", "fr", "es", "it", "pt", "ru", "ja", "zh", "ko" };

        // key -> en, de, fr, es, it, pt, ru, ja, zh, ko ({0} = number)
        private static readonly Dictionary<string, string[]> table = new Dictionary<string, string[]>
        {
            ["coop"] = new[] { "Co-op", "Koop", "Coop", "Cooperativo", "Cooperativa", "Cooperativo",
                "Кооператив", "協力プレイ", "合作模式", "협동" },
            ["coop.switch"] = new[] { "Co-op (L/Tab switches)", "Koop (L/Tab wechselt)", "Coop (L/Tab pour changer)",
                "Cooperativo (L/Tab cambia)", "Cooperativa (L/Tab per cambiare)", "Cooperativo (L/Tab alterna)",
                "Кооператив (L/Tab — смена)", "協力プレイ（L/Tabで切り替え）", "合作模式（L/Tab 切换）", "협동 (L/Tab으로 전환)" },
            ["coop.onePad"] = new[] { "Co-op with one controller (L swaps the sticks)", "Koop mit einem Controller (L tauscht die Sticks)",
                "Coop avec une manette (L échange les sticks)", "Cooperativo con un mando (L cambia los joysticks)",
                "Cooperativa con un controller (L scambia le levette)", "Cooperativo com um controle (L troca os analógicos)",
                "Кооператив на одном геймпаде (L меняет стики)", "1つのコントローラーで協力プレイ（Lでスティック切り替え）",
                "单手柄合作（L 交换摇杆）", "컨트롤러 하나로 협동 (L로 스틱 교체)" },
            ["controller"] = new[] { "Controller {0}", "Controller {0}", "Manette {0}", "Mando {0}", "Controller {0}",
                "Controle {0}", "Геймпад {0}", "コントローラー{0}", "手柄 {0}", "컨트롤러 {0}" },
            ["stick.left"] = new[] { "Stick L", "Stick L", "Stick G", "Stick izq.", "Levetta S", "Analógico E",
                "Левый стик", "Lスティック", "左摇杆", "L 스틱" },
            ["stick.right"] = new[] { "Stick R", "Stick R", "Stick D", "Stick der.", "Levetta D", "Analógico D",
                "Правый стик", "Rスティック", "右摇杆", "R 스틱" },
            ["zoom"] = new[] { "Zoom", "Lupe", "Loupe", "Lupa", "Lente", "Lupa", "Лупа", "ズーム", "放大", "확대" },
            ["solved"] = new[] { "Solved!", "Gelöst!", "Résolu !", "¡Resuelto!", "Risolto!", "Resolvido!",
                "Решено!", "クリア！", "已通关！", "해결!" },
            ["moves"] = new[] { "Moves", "Züge", "Coups", "Movimientos", "Mosse", "Movimentos", "Ходы", "手数", "步数", "이동" },
            ["best"] = new[] { "Best", "Rekord", "Record", "Récord", "Record", "Recorde", "Рекорд", "ベスト", "最佳", "최고" },
            ["par"] = new[] { "Par", "Par", "Par", "Par", "Par", "Par", "Пар", "パー", "标准", "파" },
        };

        // Prefs.Language of the game -> our code
        private static readonly Dictionary<string, string> gameCodes = new Dictionary<string, string>
        {
            ["EN"] = "en", ["DE"] = "de", ["FR"] = "fr", ["ES"] = "es", ["IT"] = "it",
            ["PTBR"] = "pt", ["RU"] = "ru", ["JA"] = "ja", ["ZHCN"] = "zh", ["KO"] = "ko",
        };

        /// <summary>Text of a key in the current language.</summary>
        internal static string Get(string key)
        {
            string[] row;
            if (!table.TryGetValue(key, out row)) return key;
            int i = System.Array.IndexOf(Codes, Current());
            return row[i < 0 ? 0 : i];
        }

        internal static string Get(string key, object arg)
        {
            return string.Format(Get(key), arg);
        }

        /// <summary>Language code in use: the config value, or with "auto" the game's language
        /// (English while the game has none yet).</summary>
        internal static string Current()
        {
            string v = CouchCoop.Language == null ? "auto" : (CouchCoop.Language.Value ?? "").Trim().ToLowerInvariant();
            if (v != "auto") return System.Array.IndexOf(Codes, v) >= 0 ? v : "en";
            return FromGame(Prefs.Language);
        }

        /// <summary>Our code for the game's Prefs.Language value ("Default" or unknown: English).</summary>
        internal static string FromGame(string gameLanguage)
        {
            string c;
            return gameLanguage != null && gameCodes.TryGetValue(gameLanguage, out c) ? c : "en";
        }

        private static Font gameFont;
        private static bool fontLooked;

        /// <summary>The font the game draws its own texts with, or null (then the default GUI font).</summary>
        internal static Font GameFont()
        {
            if (gameFont == null && !fontLooked && Draw.instance != null)
            {
                fontLooked = true;
                var f = AccessTools.Field(typeof(Draw), "MainFont");
                if (f != null) gameFont = f.GetValue(Draw.instance) as Font;
            }
            return gameFont;
        }
    }
}
