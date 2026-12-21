// Zoom for co-op levels: the game keeps the camera fixed on Draw.MultiplePlayerFocusBlock there,
// so a player deep inside a box is only seen small. A double press of a zoom button toggles a
// view that focuses the box the player(s) of the active controller stand in and follows them
// into and out of boxes. Double press again: back to the fixed overview.
//
// The camera move reuses the game's own transition (Draw.SetCameraOffset, the same mechanism as
// entering a box or the mouse inspect zoom), so it animates like the game and is instant with
// the game's "instant zoom" option.
//
// Buttons: [Zoom] Bindings (Input System control paths; default the right trigger of every
// gamepad and the L key; the game uses no trigger). In co-op levels these buttons do nothing else in the game.
// The LevelTools plugin (our development tools) has the same zoom: when it is loaded, this one
// stays off, so the view is never zoomed twice.
using System;
using System.Collections.Generic;
using System.Reflection;
using BepInEx.Bootstrap;
using BepInEx.Configuration;
using BepInEx.Logging;
using HarmonyLib;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.Controls;

namespace Parablox.Mods
{
    internal static class CoopZoom
    {
        internal const string LevelToolsGuid = "parablox.leveltools";

        internal static ConfigEntry<bool> Enabled;
        internal static ConfigEntry<string> Bindings;
        internal static ConfigEntry<float> DoublePressSeconds;
        private static ManualLogSource log;

        /// <summary>Zoom switched on by the players (reset on level load and restart).</summary>
        private static bool on;
        /// <summary>Block the zoomed camera currently shows (null = the game's own focus).</summary>
        private static Block shown;
        /// <summary>Next refocus jumps instead of animating (after undo: the game resets its camera too).</summary>
        private static bool snapNext;

        // controls that toggle the zoom; in co-op levels their inputs are taken away from the game
        private static readonly List<InputControl> controls = new List<InputControl>();
        private static readonly HashSet<InputControl> controlSet = new HashSet<InputControl>();
        private static readonly Dictionary<InputControl, bool> wasPressed = new Dictionary<InputControl, bool>();
        private static string devicesSeen = "", bindingsSeen;
        private static InputControl lastPress;
        private static float lastPressTime;
        private static GUIStyle style, shadow;
        private const string DefaultBindings = "<Gamepad>/rightTrigger,<Keyboard>/l";
        private const string OldDefaultBindings = "<Gamepad>/rightShoulder,<Keyboard>/l";

        internal static void Init(ConfigFile config, ManualLogSource logger)
        {
            log = logger;
            Enabled = config.Bind("Zoom", "Enabled", true,
                "Double press of a zoom button in co-op levels: the camera zooms onto the box of the active controller's player and follows it");
            Bindings = config.Bind("Zoom", "Bindings", DefaultBindings,
                "Comma list of Input System control paths that toggle the zoom with a double press " +
                "(e.g. <Gamepad>/rightTrigger, <Gamepad>/leftTrigger, <Keyboard>/z; paths that match nothing are ignored). " +
                "A button bound here does nothing else in co-op levels: the right shoulder button restarts the level in the game");
            // 0.9.0 used the right shoulder button, which took the game's restart away on controllers
            if (Bindings.Value == OldDefaultBindings) Bindings.Value = DefaultBindings;
            DoublePressSeconds = config.Bind("Zoom", "DoublePressSeconds", 0.4f, "Maximum time between the two presses of a double press");
        }

        // -- LevelTools ------------------------------------------------------------------

        private static bool levelToolsChecked, levelToolsLoaded;

        /// <summary>LevelTools is loaded (it brings its own zoom); checked once, after all plugins are loaded.</summary>
        private static bool LevelToolsLoaded()
        {
            if (levelToolsChecked) return levelToolsLoaded;
            levelToolsChecked = true;
            levelToolsLoaded = Chainloader.PluginInfos.ContainsKey(LevelToolsGuid);
            if (!levelToolsLoaded) return false;
            if (log != null) log.LogInfo("zoom: LevelTools is loaded and has its own zoom, the " + CouchCoop.PackName + " zoom stays off");
            return true;
        }

        /// <summary>Our zoom works at all: switched on in the config and LevelTools is not loaded.</summary>
        internal static bool Running
        {
            get { return Enabled != null && Enabled.Value && !LevelToolsLoaded(); }
        }

        /// <summary>The zoom applies now: on, in a co-op level, playing or paused.</summary>
        private static bool Applicable()
        {
            return on && Running && CouchCoop.Active && Draw.MultiplePlayerFocusBlock != null
                && (World.State == World.WS.Playing || World.State == World.WS.Paused)
                && (Draw.CameraMode == Draw.CM.Synced || Draw.CameraMode == Draw.CM.Gradual);
        }

        internal static void Reset()
        {
            on = false;
            shown = null;
            snapNext = false;
            lastPress = null;
        }

        internal static void OnUndo()
        {
            snapNext = true;
        }

        // -- input ------------------------------------------------------------------------

        internal static void Update()
        {
            if (!Running) return;
            RefreshControls();
            InputControl pressed = null;
            foreach (InputControl c in controls)
            {
                bool p, down;
                try
                {
                    // wasPressedThisFrame also catches taps shorter than a frame
                    var b = c as ButtonControl;
                    p = c.device.added && c.IsPressed();
                    down = c.device.added && b != null && b.wasPressedThisFrame;
                }
                catch (Exception) { p = false; down = false; }
                bool before;
                wasPressed.TryGetValue(c, out before);
                wasPressed[c] = p;
                if ((down || (p && !before)) && pressed == null) pressed = c;
            }
            if (pressed == null) return;
            if (World.State != World.WS.Playing || !CouchCoop.Active || CouchCoop.OverlayOpen())
            {
                lastPress = null;
                return;
            }
            float now = Time.unscaledTime;
            if (pressed == lastPress && now - lastPressTime <= DoublePressSeconds.Value)
            {
                on = !on;
                lastPress = null;
                log.LogInfo("zoom " + (on ? "on" : "off") + " (" + pressed.path + ")");
            }
            else
            {
                lastPress = pressed;
                lastPressTime = now;
            }
        }

        /// <summary>Rebuilds the zoom controls when the devices or the bindings change.</summary>
        private static void RefreshControls()
        {
            var ids = new System.Text.StringBuilder();
            foreach (InputDevice d in InputSystem.devices) ids.Append(d.deviceId).Append(',');
            string devices = ids.ToString();
            if (devices == devicesSeen && Bindings.Value == bindingsSeen) return;
            devicesSeen = devices;
            bindingsSeen = Bindings.Value;
            controls.Clear();
            controlSet.Clear();
            wasPressed.Clear();
            lastPress = null;
            foreach (string raw in (Bindings.Value ?? "").Split(','))
            {
                string p = raw.Trim();
                if (p.Length == 0) continue;
                try
                {
                    using (var found = InputSystem.FindControls(p))
                        foreach (InputControl c in found)
                            if (c != null && controlSet.Add(c)) controls.Add(c);
                }
                catch (Exception e)
                {
                    log.LogWarning("zoom: bad control path '" + p + "': " + e.Message);
                }
            }
            var list = new List<string>();
            foreach (InputControl c in controls) list.Add(c.path);
            log.LogInfo("zoom: buttons " + (list.Count == 0 ? "(none)" : string.Join(", ", list.ToArray())));
        }

        /// <summary>The control driving a game action is a zoom button.</summary>
        internal static bool IsZoomControl(InputControl c)
        {
            return c != null && controlSet.Contains(c);
        }

        // -- camera -----------------------------------------------------------------------

        /// <summary>Box to zoom onto: the innermost box containing all players of the active controller.</summary>
        private static Block Target()
        {
            List<Block> players = World.FindPlayerBlocks();
            if (players == null || players.Count == 0) return null;
            var mine = new List<Block>();
            foreach (Block p in players) if (p != null && Ownership.OwnerOf(p) == CouchCoop.ActiveController) mine.Add(p);
            if (mine.Count == 0) mine.Add(players[0]);

            List<Block> common = null;
            foreach (Block p in mine)
            {
                Block box = FlipView.BoxOf(p.OuterLevel);
                if (box == null) return null;
                List<Block> chain = FlipView.Chain(box);
                if (common == null) { common = chain; continue; }
                int k = 0;
                while (k < common.Count && !chain.Contains(common[k])) k++;
                if (k == common.Count) return FlipView.BoxOf(mine[0].OuterLevel);   // no common box: first player
                common.RemoveRange(0, k);
            }
            return common != null && common.Count > 0 ? common[0] : null;
        }

        /// <summary>The zoom view is mirrored against the game's own view (the zoom target lies behind an
        /// odd number of flipped boxes). Valid outside of drawing only.</summary>
        internal static bool ViewFlip
        {
            get
            {
                if (shown == null || swapped) return false;
                Block baseFocus = Draw.MultiplePlayerFocusBlock;
                return baseFocus != null && FlipView.Parity(baseFocus, shown);
            }
        }

        /// <summary>Starts the game's camera transition from one focus block to another, like the game
        /// does for a player that leaves and enters boxes.</summary>
        private static void Transition(Block from, Block to)
        {
            List<Block> up, down;
            int i, j;
            if (snapNext || from == null || to == null || !FlipView.Path(from, to, out up, out down, out i, out j))
            {
                Draw.ResetCameraOffset();
                return;
            }
            float dx = 0f, dy = 0f, xs = 1f, ys = 1f, sign = 1f;
            bool flip = false;
            // newest move first: the boxes entered (innermost first), then the boxes left (outermost first)
            for (int k = 0; k < j; k++)
            {
                Block b = down[k];
                Level fromLevel = b.OuterLevel;
                if (b.FlipH) { sign *= -1f; flip = !flip; }
                dx += ((float)b.xpos - (float)(fromLevel.width - 1) / 2f) / xs * sign;
                dy -= ((float)b.ypos - (float)(fromLevel.height - 1) / 2f) / ys;
                xs /= fromLevel.width;
                ys /= fromLevel.height;
            }
            for (int k = i - 1; k >= 0; k--)
            {
                Block b = up[k];
                Level toLevel = b.OuterLevel;
                xs *= toLevel.width;
                ys *= toLevel.height;
                dx -= ((float)b.xpos - (float)(toLevel.width - 1) / 2f) / xs * sign;
                dy += ((float)b.ypos - (float)(toLevel.height - 1) / 2f) / ys;
                if (b.FlipH) { sign *= -1f; flip = !flip; }
            }
            xs *= from.SubLevel.CamZoomFactor;
            ys *= from.SubLevel.CamZoomFactor;
            // the game skips camera offsets in multi-player levels unless the mouse is in use
            bool idle = World.InspectMouseIdle;
            World.InspectMouseIdle = false;
            try { Draw.SetCameraOffset(dx, dy, xs, ys, Projection.GetEnterLength(), flip); }
            finally { World.InspectMouseIdle = idle; }
        }

        // the game's own values while the zoom target is swapped in (drawing is not reentrant)
        private static bool swapped;
        private static Block savedFocus;
        private static bool savedFlipH;

        /// <summary>Before the game draws: show the zoom target instead of the fixed overview.</summary>
        internal static void BeforeDraw()
        {
            AfterDraw();
            if (!Running) return;
            Block baseFocus = Draw.MultiplePlayerFocusBlock;
            if (!World.MultiplePlayers() || baseFocus == null)
            {
                shown = null;   // the game follows a single player itself
                snapNext = false;
                return;
            }
            Block want = Applicable() ? Target() : null;
            if (want == baseFocus) want = null;
            if (want != shown)
            {
                Transition(shown ?? baseFocus, want ?? baseFocus);
                shown = want;
            }
            snapNext = false;
            if (shown == null) return;
            swapped = true;
            savedFocus = baseFocus;
            savedFlipH = Draw.FlipH;
            Draw.MultiplePlayerFocusBlock = shown;
            Draw.FlipH = Draw.FlipH ^ FlipView.Parity(baseFocus, shown);
        }

        internal static void AfterDraw()
        {
            if (!swapped) return;
            swapped = false;
            Draw.MultiplePlayerFocusBlock = savedFocus;
            Draw.FlipH = savedFlipH;
        }

        internal static void OnGUI()
        {
            if (!Applicable() || World.State != World.WS.Playing || CouchCoop.OverlayOpen()) return;
            if (Event.current.type != EventType.Repaint) return;
            if (style == null)
            {
                style = new GUIStyle(GUI.skin.label)
                {
                    font = Texts.GameFont(), fontSize = Mathf.Max(14, Screen.height / 40),
                    alignment = TextAnchor.UpperCenter, fontStyle = FontStyle.Bold,
                };
                style.normal.textColor = new Color(1f, 1f, 1f, 0.85f);
                shadow = new GUIStyle(style);
                shadow.normal.textColor = new Color(0f, 0f, 0f, 0.6f);
            }
            string text = Texts.Get("zoom");
            var r = new Rect(Screen.width * 0.35f, 8 + style.fontSize * 1.6f, Screen.width * 0.3f, style.fontSize * 2);
            Matrix4x4 old = CouchCoop.BeginSafeArea();
            try
            {
                GUI.Label(new Rect(r.x + 2, r.y + 2, r.width, r.height), text, shadow);
                GUI.Label(r, text, style);
            }
            finally { GUI.matrix = old; }
        }
    }

    /// <summary>Swaps the focus block (and the view's mirroring) while the game draws.</summary>
    [HarmonyPatch(typeof(Draw), "DrawBlocks")]
    internal static class CoopZoomDrawPatch
    {
        private static void Prefix()
        {
            CoopZoom.BeforeDraw();
        }

        // a finalizer runs even if drawing throws, so the game's own state is always restored
        private static void Finalizer()
        {
            CoopZoom.AfterDraw();
        }
    }

    /// <summary>Zoom buttons do not reach the level: clear every game action they drive this frame.</summary>
    [HarmonyPatch(typeof(Controls), nameof(Controls.Update))]
    internal static class CoopZoomInputPatch
    {
        private struct Slot
        {
            internal FieldInfo Action;
            internal FieldInfo Held;
            internal FieldInfo Pressed;
        }

        private static List<Slot> slots;

        private static void Postfix()
        {
            if (!CoopZoom.Running || !CouchCoop.Active) return;
            if (slots == null) slots = BuildSlots();
            foreach (Slot s in slots)
            {
                var action = s.Action.GetValue(null) as InputAction;
                if (action == null || !CoopZoom.IsZoomControl(action.activeControl)) continue;
                s.Held.SetValue(null, false);
                s.Pressed.SetValue(null, false);
            }
        }

        private static List<Slot> BuildSlots()
        {
            // input action field of the game's Controls, then its held/pressed flags
            var map = new[]
            {
                "upR", "up", "upN", "up", "downR", "down", "downN", "down",
                "leftR", "left", "leftN", "left", "rightR", "right", "rightN", "right",
                "undoR", "undo", "undoN", "undo", "redoR", "redo", "restartR", "restart",
                "pauseN", "escape", "submitN", "confirm", "cancelN", "cancel", "unbindN", "unbind",
            };
            var list = new List<Slot>();
            for (int i = 0; i < map.Length; i += 2)
            {
                FieldInfo a = AccessTools.Field(typeof(Controls), map[i]);
                FieldInfo h = AccessTools.Field(typeof(Controls), map[i + 1]);
                FieldInfo p = AccessTools.Field(typeof(Controls), map[i + 1] + "Pressed");
                if (a != null && h != null && p != null) list.Add(new Slot { Action = a, Held = h, Pressed = p });
                else UnityEngine.Debug.LogWarning(CouchCoop.PackName + " zoom: Controls." + map[i] + " not found, its input is not filtered");
            }
            return list;
        }
    }

    [HarmonyPatch(typeof(LoadLevel), nameof(LoadLevel.Load))]
    internal static class CoopZoomLoadPatch
    {
        private static void Postfix() { CoopZoom.Reset(); }
    }

    [HarmonyPatch(typeof(UndoManager), nameof(UndoManager.RestartLevel))]
    internal static class CoopZoomRestartPatch
    {
        private static void Postfix() { CoopZoom.Reset(); }
    }

    [HarmonyPatch(typeof(UndoManager), nameof(UndoManager.Undo))]
    internal static class CoopZoomUndoPatch
    {
        private static void Postfix(bool __result) { if (__result) CoopZoom.OnUndo(); }
    }
}
