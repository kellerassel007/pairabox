// Titles of the Pairabox levels in the languages of the game. The files keep their English names
// ("27 Twin Bodies.txt"); only what the player reads is replaced: the list of custom levels in the
// menu and the title in the pause menu. Records and paths use the file and do not change.
// Applies below any folder of custom_levels whose name contains the pack name.
using System.Collections.Generic;
using System.IO;
using HarmonyLib;

namespace Parablox.Mods
{
    internal static class Titles
    {
        // column order of Texts.Codes: en, de, fr, es, it, pt, ru, ja, zh, ko
        private static readonly string[][] table =
        {
            new[] { "Box Pipe", "Kistenrohr", "Tuyau à boîtes", "Tubería de cajas", "Tubo per scatole", "Cano de caixas", "Труба для ящиков", "箱のパイプ", "箱子管道", "상자 파이프" },
            new[] { "Room in the Void", "Zimmer im Nichts", "Chambre dans le vide", "Habitación en el vacío", "Stanza nel vuoto", "Quarto no vazio", "Комната в пустоте", "虚空の部屋", "虚空中的房间", "허공 속의 방" },
            new[] { "Switchman", "Weichensteller", "Aiguilleur", "Guardagujas", "Deviatore", "Guarda-chaves", "Стрелочник", "転轍手", "扳道工", "전철수" },
            new[] { "Anchor Throw", "Ankerwurf", "Jeter l'ancre", "Echar el ancla", "Gettare l'ancora", "Lançar âncora", "Бросок якоря", "錨を投げて", "投锚", "닻 던지기" },
            new[] { "Change Trains", "Umsteigen", "Correspondance", "Transbordo", "Cambio treno", "Baldeação", "Пересадка", "乗り換え", "换乘", "환승" },
            new[] { "Shuttle Service", "Pendelverkehr", "Navette", "Lanzadera", "Navetta", "Vaivém", "Челночный рейс", "シャトル便", "穿梭班车", "셔틀 운행" },
            new[] { "Ride Share", "Mitfahrgelegenheit", "Trajet partagé", "Viaje compartido", "Passaggio in auto", "Carona", "Попутка", "相乗り", "顺风车", "합승" },
            new[] { "Pneumatic Post", "Rohrpost", "Poste pneumatique", "Correo neumático", "Posta pneumatica", "Correio pneumático", "Пневмопочта", "気送管", "气送管", "기송관" },
            new[] { "Matryoshka", "Matroschka", "Matriochka", "Matrioska", "Matrioska", "Matriosca", "Матрёшка", "マトリョーシカ", "俄罗斯套娃", "마트료시카" },
            new[] { "Droste Effect", "Droste-Effekt", "Effet Droste", "Efecto Droste", "Effetto Droste", "Efeito Droste", "Эффект Дросте", "ドロステ効果", "德罗斯特效应", "드로스테 효과" },
            new[] { "Box Mail", "Kistenpost", "Courrier en boîte", "Correo en caja", "Posta in scatola", "Correio em caixa", "Почта в ящике", "箱の郵便", "箱子邮递", "상자 우편" },
            new[] { "Throw-In", "Einwurf", "Remise en touche", "Saque de banda", "Rimessa laterale", "Arremesso lateral", "Вбрасывание", "スローイン", "掷界外球", "스로인" },
            new[] { "About-Face", "Kehrtwende", "Volte-face", "Media vuelta", "Dietrofront", "Meia-volta", "Кругом!", "回れ右", "向后转", "뒤로 돌아" },
            new[] { "Hall of Mirrors", "Spiegelkabinett", "Palais des glaces", "Sala de los espejos", "Sala degli specchi", "Sala dos espelhos", "Зеркальный лабиринт", "鏡の間", "镜子迷宫", "거울의 방" },
            new[] { "Shedding Skin", "Häutung", "Mue", "Muda de piel", "Muta", "Troca de pele", "Линька", "脱皮", "蜕皮", "허물벗기" },
            new[] { "Turned Inside Out", "Hinausgestülpt", "Retourné comme un gant", "Del revés", "Rivoltato", "Virado do avesso", "Наизнанку", "裏返し", "里外翻转", "안팎 뒤집기" },
            new[] { "A Little Push", "Anschubser", "Un petit coup de pouce", "Un empujoncito", "Una spintina", "Um empurrãozinho", "Лёгкий толчок", "ちょっとひと押し", "轻轻一推", "살짝 밀기" },
            new[] { "Box Carousel", "Kistenkreisel", "Manège à boîtes", "Carrusel de cajas", "Giostra di scatole", "Carrossel de caixas", "Карусель ящиков", "箱の回転木馬", "箱子旋转木马", "상자 회전목마" },
            new[] { "Box Swap", "Kistentausch", "Échange de boîtes", "Intercambio de cajas", "Scambio di scatole", "Troca de caixas", "Обмен ящиками", "箱の交換", "交换箱子", "상자 교환" },
            new[] { "Serving Hatch", "Durchreiche", "Passe-plat", "Pasaplatos", "Passavivande", "Passa-pratos", "Окно раздачи", "配膳口", "传菜窗口", "배식구" },
            new[] { "Swing Door", "Pendeltür", "Porte battante", "Puerta batiente", "Porta a vento", "Porta vaivém", "Маятниковая дверь", "スイングドア", "弹簧门", "스윙 도어" },
            new[] { "Door in the Box", "Tür im Kasten", "Une porte dans la boîte", "Puerta en la caja", "Porta nella scatola", "Porta na caixa", "Дверь в ящике", "箱の中の扉", "箱中之门", "상자 속의 문" },
            new[] { "Trapdoor", "Falltür", "Trappe", "Trampilla", "Botola", "Alçapão", "Люк", "落とし戸", "活板门", "함정문" },
            new[] { "Breakout", "Befreiung", "Évasion", "Fuga", "Evasione", "Fuga", "Побег", "脱出", "脱身", "탈출" },
            new[] { "Caravan", "Wohnwagen", "Caravane", "Caravana", "Roulotte", "Trailer", "Дом на колёсах", "キャンピングカー", "房车", "캠핑카" },
            new[] { "Carpool", "Fahrgemeinschaft", "Covoiturage", "Coche compartido", "Auto di gruppo", "Carona solidária", "Совместная поездка", "カープール", "拼车", "카풀" },
            new[] { "Twin Bodies", "Zwillingskörper", "Corps jumeaux", "Cuerpos gemelos", "Corpi gemelli", "Corpos gêmeos", "Тела-близнецы", "双子の体", "孪生身体", "쌍둥이 몸" },
            new[] { "After You", "Vortritt", "Après vous", "Usted primero", "Dopo di lei", "Você primeiro", "После вас", "お先にどうぞ", "您先请", "먼저 가세요" },
            new[] { "Never Full", "Nimmersatt", "Jamais rassasié", "Insaciable", "Mai sazio", "Nunca satisfeito", "Ненасытный", "満腹知らず", "永远吃不饱", "배부름을 몰라" },
            new[] { "Eaters First", "Vorfahrt fürs Fressen", "Priorité aux gourmands", "Primero los que comen", "Precedenza a chi mangia", "Preferência para quem come", "Едокам дорогу", "食べるのが優先", "吃者优先", "먹기가 먼저" },
        };

        private static Dictionary<string, string[]> byEnglish;

        /// <summary>Title to show for a level file, number included ("27 Zwillingskörper"); null when the
        /// file is not one of ours.</summary>
        internal static string For(string path)
        {
            string title = English(path);
            if (title == null) return null;
            string name = Path.GetFileNameWithoutExtension(path);
            int i = System.Array.IndexOf(Texts.Codes, Texts.Current());
            return name.Substring(0, name.IndexOf(' ') + 1) + byEnglish[title][i < 0 ? 0 : i];
        }

        /// <summary>English title of a level file without its number ("Twin Bodies"); null when the file is
        /// not one of ours.</summary>
        internal static string English(string path)
        {
            if (string.IsNullOrEmpty(path)) return null;
            string dir = Path.GetFileName(Path.GetDirectoryName(path) ?? "");
            if (dir.IndexOf(CouchCoop.PackName, System.StringComparison.OrdinalIgnoreCase) < 0) return null;
            string name = Path.GetFileNameWithoutExtension(path);
            int cut = name.IndexOf(' ');
            if (cut <= 0) return null;
            if (byEnglish == null)
            {
                byEnglish = new Dictionary<string, string[]>();
                foreach (string[] r in table) byEnglish[r[0]] = r;
            }
            string title = name.Substring(cut + 1);
            return byEnglish.ContainsKey(title) ? title : null;
        }

        private static string shownPath, shownLanguage;

        /// <summary>Every frame: the title of the running level, also after the language was changed.</summary>
        internal static void Update()
        {
            string path = World.lastLoadedCustomLevelPath, language = Texts.Current();
            if (path == shownPath && language == shownLanguage) return;
            shownPath = path;
            shownLanguage = language;
            Apply();
        }

        internal static void Apply()
        {
            string t = For(World.lastLoadedCustomLevelPath);
            if (t != null) World.lastLoadedCustomLevelName = t;
        }
    }

    /// <summary>The list of custom levels in the menu. The game loads by CustomLevelItems (paths), the
    /// names are only shown.</summary>
    [HarmonyPatch(typeof(PauseMenu), nameof(PauseMenu.UpdateOptionNames))]
    internal static class TitlesMenuPatch
    {
        private static void Postfix()
        {
            if (PauseMenu.Menu != PauseMenu.M.CustomLevels) return;
            var items = PauseMenu.CustomLevelItems;
            var names = PauseMenu.OptionNames;
            if (items == null || names == null || items.Count != names.Count) return;
            for (int i = 0; i < items.Count; i++)
            {
                if (items[i].isdir) continue;
                string t = Titles.For(items[i].path);
                if (t != null) names[i] = t;
            }
        }
    }

    [HarmonyPatch(typeof(LoadLevel), nameof(LoadLevel.LoadWithFailsafe))]
    internal static class TitlesLoadPatch
    {
        private static void Prefix() { Titles.Apply(); }
    }
}
