// Parablox CouchCoop (public name: Pairabox): in levels with several players every controller steers
// only its own player(s) instead of all players moving together.
//
// Ownership is fixed (Ownership.cs): at level start player i of the game's player
// order gets controller i % Controllers and keeps it, whatever the blocks do;
// only possession hands it on (the new body inherits the owner of the block that
// possessed it). Undo, redo and restart restore the owners with the board.
// A key press still moves the controller's own players in the game's player order.
// A gamepad's controller is its index in Gamepad.all (or, with the optional controller
// bridge of PadNames.cs, its bridge slot); on the keyboard the arrow keys are controller 0
// and WASD is controller 1 (handy for testing without pads).
//
// Who moves (CoopInput.cs): the game merges the directions of all devices into one and
// repeats a held direction on its own. In co-op with several devices CoopInput gives
// every pad (and arrows/WASD) its own direction and lets exactly one of them through
// per turn, so a held direction on one pad never moves the players of another pad and
// a direction is never paired with the wrong controller. New presses are served first
// (in order), held directions take turns after each animation.
//
// Solo mode: with a single device (one pad, the Steam Link touch pad on a
// phone, or only the keyboard) one person plays both: on a pad the left stick
// and the d-pad steer one controller, the right stick the other one; the L
// shoulder button or Tab swaps which controller the left side plays.
// Solo with the optional controller bridge (PadNames.cs) has a hysteresis (a bridge client
// may pause sending, so live.tsv drops a slot now and then): solo starts only when every
// other slot has been silent (not in live.tsv) for SoloAfterSeconds and its pad gave
// no input meanwhile, or right away for a slot that never sent anything since the
// game started; solo ends as soon as another pad gives any input. The mode never
// changes while a turn is being played out (World.multiPlayerQueued).
//
// Devices: only the Input System's generic Gamepad controls are used (dpad, leftStick,
// rightStick, leftShoulder, any non-synthetic button for "this pad was used"), so Xbox/XInput,
// DualShock 4 / DualSense, Switch Pro, 8BitDo and other pads Unity recognises as a Gamepad
// behave the same, with Steam Input on or off. Pads are told apart by deviceId and get their
// controller by their index in Gamepad.all (connection order). Devices that Unity only sees as
// a Joystick (some generic HID pads in DirectInput mode) are no Gamepad and are not used.
// With Steam Input on Linux every wrapped pad appears twice; DropWrappedPads hides the real ones.
// Debug.LogDevices logs every pad and the split.
//
// Owner markers (OwnerMarkers.cs): every player block carries a small badge
// with its controller's number and colour; the HUD repeats the colours.
//
// Screen directions (FlipView.cs): a player inside a flipped box moves left/right as seen on
// screen (MirrorFlippedControls). Zoom (Zoom.cs): a double press of the right trigger (or
// the L key) zooms onto the active controller's box.
// Texts (Texts.cs): ten languages, by default the game's own.
//
// Public release: "Pairabox" (PackName). Works on its own; the optional parts (controller
// bridge, LevelTools overlay and autoplay) are found at run time and do nothing when absent.
// Co-op applies to custom levels below one of the CoopFolders (config), by default the
// release's level folder and our own pack folder.
using System.Linq;
using System.Collections.Generic;
using BepInEx;
using BepInEx.Configuration;
using HarmonyLib;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.Controls;

namespace Parablox.Mods
{
    // The GUID stays "parablox.couchcoop" (also the Harmony id): config file name
    // (BepInEx/config/parablox.couchcoop.cfg) and LevelTools' [HarmonyBefore] depend on it.
    [BepInPlugin("parablox.couchcoop", PackName, Version)]
    public class CouchCoop : BaseUnityPlugin
    {
        /// <summary>Public name of the release (mod and level pack); the level folder has the same name.</summary>
        internal const string PackName = "Pairabox";
        /// <summary>Plugin version (VERSION file, via PairaboxVersion.g.cs written by the csproj); BepInEx
        /// needs plain numbers here, the full version (with -dev+sha) is VersionFull.</summary>
        internal const string Version = PairaboxVersion.Plugin;
        internal const string VersionFull = PairaboxVersion.Full;
        /// <summary>Level folders below custom_levels whose levels are played in co-op (CoopFolders default).</summary>
        internal const string DefaultCoopFolders = PackName + ", Parablox_Koop";

        internal static ConfigEntry<bool> Enabled;
        internal static ConfigEntry<int> Controllers;
        internal static ConfigEntry<bool> ShowHud;
        internal static ConfigEntry<bool> ShowOwnerMarkers;
        internal static ConfigEntry<bool> ShowMoves;
        internal static ConfigEntry<bool> ShowPar;
        internal static ConfigEntry<string> Language;
        internal static ConfigEntry<bool> MirrorFlippedControls;
        internal static ConfigEntry<float> SafeMargin;
        internal static ConfigEntry<string> CoopFolders;
        internal static ConfigEntry<string> PadBridgeFolder;
        internal static ConfigEntry<bool> LogDevices;
        internal static ConfigEntry<bool> DropSteamWrappedPads;

        /// <summary>Controller played by a single device (solo mode).</summary>
        internal static int SoloController;

        /// <summary>Controller that produced the latest direction input.</summary>
        internal static int ActiveController;

        /// <summary>Set by tools (LevelTools autoplay, by reflection) to drive one controller; -1 = read input.
        /// Stays -1 without LevelTools.</summary>
        internal static int ForcedController = -1;

        /// <summary>This frame's direction comes from the right stick of the single pad (solo mode).</summary>
        internal static bool RightStickDriving;

        internal static ConfigEntry<bool> HideMouths;

        private static readonly Dictionary<int, bool> stickWasActive = new Dictionary<int, bool>();
        private static GUIStyle hudStyle;

        private void Awake()
        {
            Enabled = Config.Bind("General", "Enabled", true, "Each controller moves only its own players");
            Controllers = Config.Bind("General", "Controllers", 2, "Number of controllers players are split between");
            ShowHud = Config.Bind("General", "ShowHud", true, "Show which controller steers which player");
            ShowOwnerMarkers = Config.Bind("General", "ShowOwnerMarkers", true,
                "Small badge on every player block with the number and colour of the controller that steers it");
            ShowMoves = Config.Bind("General", "ShowMoves", true,
                "Show your moves and your best at the bottom left in the levels of the pack, once you have solved the level");
            ShowPar = Config.Bind("General", "ShowPar", true,
                "Show par (the fewest moves we know) there as well");
            HideMouths = Config.Bind("General", "HideMouths", true, "Draw every player with the plain face (the game gives extra players mouths to tell them apart)");
            Language = Config.Bind("General", "Language", "auto", new ConfigDescription(
                "Language of the texts shown in game: auto = the language chosen in the game (English if none), " +
                "or en, de, fr, es, it, pt, ru, ja, zh, ko",
                new AcceptableValueList<string>("auto", "en", "de", "fr", "es", "it", "pt", "ru", "ja", "zh", "ko")));
            MirrorFlippedControls = Config.Bind("General", "MirrorFlippedControls", true,
                "Left and right follow the screen: a player inside a flipped (mirrored) box moves to the side that is " +
                "pressed, as seen on screen. false = the game's own directions (right always moves right inside the box)");
            SafeMargin = Config.Bind("General", "SafeMargin", 0.04f, new ConfigDescription(
                "Part of the screen width/height kept free at every edge for the texts of the mod (TVs cut the edges " +
                "off, \"overscan\"); 0 = up to the edge",
                new AcceptableValueRange<float>(0f, 0.2f)));
            CoopFolders = Config.Bind("General", "CoopFolders", DefaultCoopFolders,
                "Folders inside custom_levels whose levels are played in co-op (comma separated; * = every custom level " +
                "with two or more players). Elsewhere all players move together, as in the unmodded game.");
            PadBridgeFolder = Config.Bind("Advanced", "PadBridgeFolder", "",
                "Optional: folder where an external controller bridge writes names.tsv, live.tsv and press.tsv " +
                "(controller names in the HUD). Leave empty if you do not have one.");
            LogDevices = Config.Bind("Debug", "LogDevices", false,
                "Write every gamepad (name, layout, interface, id) and the controller it steers to BepInEx/LogOutput.log " +
                "when it connects or the controller split changes");
            DropSteamWrappedPads = Config.Bind("Advanced", "DropSteamWrappedPads", true,
                "With Steam Input on (Linux), Steam shows each wrapped pad twice (the real pad and a \"Steam Virtual Gamepad\"). " +
                "Hide the real ones while there are at least as many Steam virtual pads, so every person is one controller");
            CoopZoom.Init(Config, Logger);
            InputSystem.onDeviceChange += OnDeviceChange;
            new Harmony("parablox.couchcoop").PatchAll();
            Logger.LogInfo(PackName + " " + VersionFull + " loaded, controllers=" + Controllers.Value + ", language=" + Language.Value);
        }

        internal static bool Active
        {
            get { return Enabled.Value && Controllers.Value > 1 && IsCoopLevel() && World.FindPlayerBlocks().Count > 1; }
        }

        /// <summary>Only co-op levels (custom_levels/&lt;one of CoopFolders&gt;/) split the players. Elsewhere several
        /// players are meant to move together (main game, community levels like nested player chains).</summary>
        internal static bool IsCoopLevel()
        {
            if (World.currentLevelName != "custom_level") return false;
            // called for every drawn face: cache the answer per level path and setting
            string path = World.lastLoadedCustomLevelPath, folders = CoopFolders.Value;
            if (!ReferenceEquals(path, coopPath) || !ReferenceEquals(folders, coopFolders))
            {
                coopPath = path;
                coopFolders = folders;
                coopLevel = InCoopFolder(path, folders);
            }
            return coopLevel;
        }

        private static string coopPath, coopFolders;
        private static bool coopLevel;

        /// <summary>The level file lies in one of the folders (comma separated names, "*" = any custom level).</summary>
        internal static bool InCoopFolder(string path, string folders)
        {
            if (path == null) return false;
            string p = path.Replace('\\', '/');
            foreach (string f in (folders ?? "").Split(','))
            {
                string name = f.Trim().Trim('/', '\\');
                if (name.Length == 0) continue;
                if (name == "*") return true;
                if (p.IndexOf("/" + name + "/", System.StringComparison.OrdinalIgnoreCase) >= 0) return true;
            }
            return false;
        }

        /// <summary>Controller that owns a player block (-1 for a block that is no player).</summary>
        internal static int OwnerOf(Block block)
        {
            return Ownership.OwnerOf(block);
        }

        private const float SoloAfterSeconds = 10f;
        private static int soloFrame = -1;
        private static bool solo;
        private static int soloSlot = -1;   // bridge slot that plays alone (-1: one gamepad, no bridge slot)
        private static readonly Dictionary<int, float> silentSince = new Dictionary<int, float>();   // slot -> time
        private static readonly HashSet<int> everLive = new HashSet<int>();
        private static readonly Dictionary<int, float> lastInput = new Dictionary<int, float>();     // deviceId -> time
        private static readonly Dictionary<int, bool> anyStick = new Dictionary<int, bool>();

        /// <summary>One device plays both controllers (one gamepad, or one sending bridge slot with hysteresis).</summary>
        internal static bool Solo
        {
            get
            {
                if (soloFrame != Time.frameCount)
                {
                    soloFrame = Time.frameCount;
                    UpdateSolo();
                }
                return solo;
            }
        }

        private static void UpdateSolo()
        {
            float now = Time.unscaledTime;
            var pads = Gamepad.all;
            NoteInput(now);
            if (pads.Count <= 1) { SetSolo(true, -1); return; }
            var live = PadNames.Live();
            if (live == null) { SetSolo(false, -1); return; }   // pads without the bridge
            // the bridge always has its virtual pads 0..n-1; a slot not in live.tsv is silent
            int slots = Mathf.Max(pads.Count, 2);
            for (int s = 0; s < slots; s++)
            {
                if (live.Contains(s)) { everLive.Add(s); silentSince.Remove(s); }
                else if (!silentSince.ContainsKey(s)) silentSince[s] = now;
            }
            if (World.multiPlayerQueued) return;   // never switch in the middle of a turn
            if (solo && soloSlot >= 0)
            {
                // any input on another pad ends solo at once
                Gamepad mine = SoloPad();
                foreach (Gamepad g in pads)
                {
                    float t;
                    if (g != mine && lastInput.TryGetValue(g.deviceId, out t) && t >= soloSince) { SetSolo(false, -1); return; }
                }
                return;
            }
            // co-op, or solo of a single gamepad that has company now
            if (live.Count == 1 && OthersSilent(live[0], slots, now)) SetSolo(true, live[0]);
            else SetSolo(false, -1);
        }

        /// <summary>Every slot but the one playing has been silent long enough (or never sent anything since
        /// the game started), and at most one gamepad gave input meanwhile (no slot-to-pad mapping needed).</summary>
        private static bool OthersSilent(int alone, int slots, float now)
        {
            for (int s = 0; s < slots; s++)
            {
                if (s == alone || !everLive.Contains(s)) continue;
                float since;
                if (!silentSince.TryGetValue(s, out since) || now - since < SoloAfterSeconds) return false;
            }
            int active = 0;
            foreach (var kv in lastInput) if (now - kv.Value < SoloAfterSeconds && IsPad(kv.Key)) active++;
            return active <= 1;
        }

        private static bool IsPad(int deviceId)
        {
            foreach (Gamepad g in Gamepad.all) if (g.deviceId == deviceId) return true;
            return false;
        }

        private static float soloSince;
        private static int soloDevice = -1;

        private static void SetSolo(bool on, int slot)
        {
            if (on == solo && (!on || slot == soloSlot)) return;
            if (on != solo) UnityEngine.Debug.Log("CouchCoop: " + (on ? "solo (one device, slot " + slot + ")" : "co-op with several devices"));
            solo = on;
            soloSlot = on ? slot : -1;
            // the pad that plays alone: the one that gave input last (the silent ones gave none), else by slot
            soloDevice = -1;
            float best = float.MinValue;
            if (on && slot >= 0)
                foreach (var kv in lastInput)
                    if (kv.Value > best && IsPad(kv.Key)) { best = kv.Value; soloDevice = kv.Key; }
            soloSince = Time.unscaledTime;
            CoopInput.Reset();
        }

        /// <summary>Last time each gamepad gave input: a button press or a stick leaving its rest.</summary>
        private static void NoteInput(float now)
        {
            foreach (Gamepad g in Gamepad.all)
            {
                bool stick = g.leftStick.ReadValue().magnitude > 0.5f || g.rightStick.ReadValue().magnitude > 0.5f;
                bool before;
                anyStick.TryGetValue(g.deviceId, out before);
                anyStick[g.deviceId] = stick;
                bool input = stick && !before;
                if (!input)
                    foreach (var c in g.allControls)
                    {
                        var b = c as ButtonControl;
                        if (b != null && !b.synthetic && b.wasPressedThisFrame) { input = true; break; }
                    }
                if (input) lastInput[g.deviceId] = now;
            }
        }

        /// <summary>The one pad of solo play: the only gamepad, or the one of the bridge slot playing alone.</summary>
        internal static Gamepad SoloPad()
        {
            if (Gamepad.all.Count == 1) return Gamepad.all[0];
            if (!Solo || soloSlot < 0) return null;
            foreach (Gamepad g in Gamepad.all) if (g.deviceId == soloDevice) return g;
            return PadNames.PadOfSlot(soloSlot);
        }

        private static System.Reflection.FieldInfo overlayField;
        private static bool overlayLooked;

        /// <summary>LevelTools' achievement/medal overlay is open (it owns L/R and Tab then); found by reflection,
        /// always false when LevelTools is not installed.</summary>
        internal static bool OverlayOpen()
        {
            if (!overlayLooked)
            {
                overlayLooked = true;
                foreach (var a in System.AppDomain.CurrentDomain.GetAssemblies())
                {
                    var t = a.GetType("Parablox.Mods.Achievements");
                    if (t == null) continue;
                    overlayField = t.GetField("OverlayOpen", System.Reflection.BindingFlags.Static | System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Public);
                    break;
                }
            }
            return overlayField != null && (bool)overlayField.GetValue(null);
        }

        private float nextPadCheck;

        private static bool IsSteamVirtual(Gamepad g)
        {
            return g.description.product == "Steam Virtual Gamepad";
        }

        /// <summary>Steam Input (Linux) wraps a real pad in a "Steam Virtual Gamepad", but the game sees the real
        /// pad through SDL as well (seen with virtual Xbox pads: they appear twice). On Windows Steam Input
        /// hides the real pad itself and its pads show up as XInput controllers, so nothing is dropped there.
        /// Two devices per controller break the controller split: one controller steered both
        /// players. While Steam virtual pads exist, the other SDL pads are removed from the game.</summary>
        private static void DropWrappedPads()
        {
            if (!DropSteamWrappedPads.Value) return;
            int steam = 0;
            var drop = new List<Gamepad>();
            foreach (Gamepad g in Gamepad.all)
            {
                if (IsSteamVirtual(g)) steam++;
                else if (g.description.interfaceName == "SDL") drop.Add(g);
            }
            // only when every real pad can be one Steam wraps: a pad Steam Input does not handle
            // (more real pads than virtual ones) must stay, so nobody loses their controller
            if (steam == 0 || drop.Count > steam) return;
            foreach (Gamepad g in drop)
            {
                UnityEngine.Debug.Log("CouchCoop: removing pad wrapped by Steam Input: " + g.description.product + " " + g.path);
                InputSystem.RemoveDevice(g);
            }
        }

        private static void OnDeviceChange(InputDevice device, InputDeviceChange change)
        {
            if (!LogDevices.Value || !(device is Gamepad)) return;
            if (change != InputDeviceChange.Added && change != InputDeviceChange.Reconnected
                && change != InputDeviceChange.Removed && change != InputDeviceChange.Disconnected) return;
            UnityEngine.Debug.Log("CouchCoop: gamepad " + change + ": " + Describe((Gamepad)device));
            loggedSplit = null;   // the split may have changed: log it again
        }

        /// <summary>One line per gamepad for the device log.</summary>
        internal static string Describe(Gamepad g)
        {
            var d = g.description;
            int index = -1;
            for (int k = 0; k < Gamepad.all.Count; k++) if (Gamepad.all[k] == g) index = k;
            return "\"" + g.displayName + "\" layout=" + g.layout + " interface=" + d.interfaceName
                + " product=\"" + d.product + "\" manufacturer=\"" + d.manufacturer + "\" id=" + g.deviceId
                + " index=" + index + (IsSteamVirtual(g) ? " steam-virtual" : "")
                + (index >= 0 ? " controller=" + (PadNames.ControllerOf(g, index, Controllers.Value) + 1) : "");
        }

        private static string loggedSplit;

        /// <summary>LogDevices: the current pad -> controller split, whenever it changes.</summary>
        private static string lastSoloState;

        /// <summary>Device log (LogDevices): why solo is (not) on, logged when the state changes. live=null means the
        /// bridge folder is not readable by the game (e.g. Steam Linux Runtime hides /var/lib).</summary>
        private static void LogSoloState()
        {
            float now = Time.unscaledTime;
            var live = PadNames.Live();
            var sb = new System.Text.StringBuilder("CouchCoop: solo-check solo=" + solo + " slot=" + soloSlot);
            sb.Append(" pads=").Append(Gamepad.all.Count);
            sb.Append(" live=").Append(live == null ? "null" : "[" + string.Join(",", live.Select(x => x.ToString()).ToArray()) + "]");
            sb.Append(" everLive=[").Append(string.Join(",", everLive.Select(x => x.ToString()).ToArray())).Append(']');
            sb.Append(" silent>10s=[").Append(string.Join(",", silentSince.Where(kv => now - kv.Value >= SoloAfterSeconds).Select(kv => kv.Key.ToString()).ToArray())).Append(']');
            sb.Append(" input<10s=[").Append(string.Join(",", lastInput.Where(kv => now - kv.Value < SoloAfterSeconds).Select(kv => kv.Key.ToString()).ToArray())).Append(']');
            sb.Append(" queued=").Append(World.multiPlayerQueued);
            string st = sb.ToString();
            if (st == lastSoloState) return;
            lastSoloState = st;
            UnityEngine.Debug.Log(st);
        }

        private static void LogSplit()
        {
            var sb = new System.Text.StringBuilder();
            var pads = Gamepad.all;
            for (int k = 0; k < pads.Count; k++)
                sb.Append(" [").Append(pads[k].displayName).Append(" #").Append(pads[k].deviceId).Append(" -> controller ")
                  .Append(PadNames.ControllerOf(pads[k], k, Controllers.Value) + 1).Append(']');
            string split = pads.Count + " gamepad(s)" + sb + (Solo ? " solo" : "");
            if (split == loggedSplit) return;
            loggedSplit = split;
            UnityEngine.Debug.Log("CouchCoop: " + split);
            foreach (Gamepad g in pads) UnityEngine.Debug.Log("CouchCoop:   " + Describe(g));
        }

        private void Update()
        {
            Titles.Update();
            if (!Enabled.Value) return;
            Par.Update();
            CoopZoom.Update();
            if (Time.unscaledTime >= nextPadCheck)
            {
                nextPadCheck = Time.unscaledTime + 1f;
                DropWrappedPads();
                if (LogDevices.Value) { LogSplit(); LogSoloState(); }
            }
            PadNames.Update();
            bool toggle = Keyboard.current != null && Keyboard.current.tabKey.wasPressedThisFrame;
            foreach (Gamepad pad in Gamepad.all)
                if (pad.leftShoulder.wasPressedThisFrame) toggle = true;
            if (toggle && Solo && World.State == World.WS.Playing && Active && !OverlayOpen())
            {
                SoloController = (SoloController + 1) % Controllers.Value;
                ActiveController = SoloController;
            }
        }

        internal static void DetectActiveController()
        {
            // autoplay queues its moves directly (multiPlayerQueued is already set): its controller wins
            if (ForcedController >= 0)
            {
                ActiveController = ForcedController;
                return;
            }
            // a turn is being played out player by player: keep its controller until it is done
            if (World.multiPlayerQueued) return;
            // several devices: CoopInput picked the one source whose direction the game sees
            if (CoopInput.Engaged) return;
            if (Solo)
            {
                // one device: arrows/pad/touch pad play the selected controller, WASD still controller 2,
                // the right stick of a single pad the other controller
                Keyboard k = Keyboard.current;
                bool wasd = k != null && WasdDrives(k);
                if (RightStickDriving) ActiveController = (SoloController + 1) % Controllers.Value;
                else ActiveController = wasd ? 1 % Controllers.Value : SoloController;
                return;
            }
            Keyboard kb = Keyboard.current;
            if (kb != null)
            {
                if (Pressed(kb.upArrowKey) || Pressed(kb.downArrowKey) || Pressed(kb.leftArrowKey) || Pressed(kb.rightArrowKey))
                    ActiveController = 0;
                if (Pressed(kb.wKey) || Pressed(kb.aKey) || Pressed(kb.sKey) || Pressed(kb.dKey))
                    ActiveController = 1 % Controllers.Value;
            }
            var pads = Gamepad.all;
            for (int k = 0; k < pads.Count; k++)
            {
                Gamepad pad = pads[k];
                int controller = PadNames.ControllerOf(pad, k, Controllers.Value);
                bool dpad = Pressed(pad.dpad.up) || Pressed(pad.dpad.down) || Pressed(pad.dpad.left) || Pressed(pad.dpad.right);
                bool stick = pad.leftStick.ReadValue().magnitude > 0.5f;
                bool before;
                stickWasActive.TryGetValue(pad.deviceId, out before);
                stickWasActive[pad.deviceId] = stick;
                if (dpad || (stick && !before))
                    ActiveController = controller;
            }
        }

        /// <summary>Keyboard: the direction of this frame comes from WASD, not from the arrow keys. A held key
        /// repeats without a new press, so held keys count too (a held A moved player 2 once and then
        /// player 1).</summary>
        private static bool WasdDrives(Keyboard k)
        {
            if (Pressed(k.wKey) || Pressed(k.aKey) || Pressed(k.sKey) || Pressed(k.dKey)) return true;
            if (Pressed(k.upArrowKey) || Pressed(k.downArrowKey) || Pressed(k.leftArrowKey) || Pressed(k.rightArrowKey)) return false;
            return (k.wKey.isPressed || k.aKey.isPressed || k.sKey.isPressed || k.dKey.isPressed)
                && !(k.upArrowKey.isPressed || k.downArrowKey.isPressed || k.leftArrowKey.isPressed || k.rightArrowKey.isPressed);
        }

        private static bool Pressed(ButtonControl b)
        {
            return b != null && b.wasPressedThisFrame;
        }

        private void OnGUI()
        {
            CoopZoom.OnGUI();
            if (Enabled.Value) Par.OnGUI();
            if (!ShowHud.Value || World.State != World.WS.Playing || !Active) return;
            if (Event.current.type != EventType.Repaint) return;
            if (hudStyle == null)
            {
                hudStyle = new GUIStyle(GUI.skin.label) { font = Texts.GameFont(), fontSize = Mathf.Max(14, Screen.height / 40), wordWrap = false,
                    clipping = TextClipping.Overflow };   // the game font is taller than the line: "p" and "g" were cut off
                hudStyle.normal.textColor = new Color(1f, 1f, 1f, 0.85f);
            }
            Matrix4x4 old = BeginSafeArea();
            try { DrawHud(); }
            finally { GUI.matrix = old; }
        }

        /// <summary>Shrinks what OnGUI draws next into the TV-safe area (SafeMargin kept free at every edge,
        /// against overscan). Returns the matrix to restore afterwards. The owner markers on the blocks are
        /// drawn by the game's renderer, not by OnGUI, and stay where the blocks are.</summary>
        internal static Matrix4x4 BeginSafeArea()
        {
            Matrix4x4 old = GUI.matrix;
            float m = SafeMargin == null ? 0f : Mathf.Clamp(SafeMargin.Value, 0f, 0.2f);
            if (m > 0f)
                GUI.matrix = old * Matrix4x4.TRS(new Vector3(Screen.width * m, Screen.height * m, 0f), Quaternion.identity,
                    new Vector3(1f - 2f * m, 1f - 2f * m, 1f));
            return old;
        }

        /// <summary>The HUD line: mode, then per controller its badge and name. Too wide for the (safe)
        /// screen: first the hint in brackets goes, then the names get shorter.</summary>
        private static void DrawHud()
        {
            bool sticks = Solo && SoloPad() != null;   // one pad for both: names say Stick L/R
            string title = Solo ? Texts.Get(sticks ? "coop.onePad" : "coop.switch") : Texts.Get("coop");
            var shown = new List<int>();
            var names = new List<string>();
            var suffixes = new List<string>();
            for (int c = 0; c < Controllers.Value; c++)
            {
                if (Ownership.CountOf(c) == 0) continue;   // a controller without players in this level
                shown.Add(c);
                if (sticks)
                {
                    names.Add(soloSlot >= 0 ? PadNames.OfSlot(soloSlot) : PadNames.Of(0));
                    suffixes.Add(" · " + Texts.Get(c == SoloController ? "stick.left" : "stick.right"));
                }
                else
                {
                    names.Add(PadNames.Of(c));
                    // one device for everybody: the arrow shows whom it steers now
                    suffixes.Add(Solo && c == ActiveController ? " ◄" : "");
                }
            }

            float max = Screen.width - 24f;
            if (HudWidth(title, names, suffixes) > max) title = WithoutHint(title);
            int longest = 0;
            foreach (string n in names) longest = Mathf.Max(longest, n.Length);
            for (int len = longest - 1; len >= 3 && HudWidth(title, names, suffixes) > max; len--)
                for (int k = 0; k < names.Count; k++) names[k] = Shorten(names[k], len);

            float line = hudStyle.fontSize * 1.5f;
            float x = 12, y = 8;
            x = HudText(title, x, y, line);
            for (int k = 0; k < shown.Count; k++)
            {
                x += hudStyle.fontSize * 1.2f;
                if (ShowOwnerMarkers.Value)
                {
                    // legend: the badge the players of this controller carry, then the controller's name
                    float s = BadgeSize();
                    GUI.DrawTexture(new Rect(x, y + (line - s) / 2f, s, s), OwnerMarkers.Badge(shown[k]), ScaleMode.ScaleToFit);
                    x += s + 6;
                }
                x = HudText(names[k] + suffixes[k], x, y, line);
            }
        }

        private static float BadgeSize() { return hudStyle.fontSize * 1.15f; }

        /// <summary>Width DrawHud needs for these texts (same steps as the drawing).</summary>
        private static float HudWidth(string title, List<string> names, List<string> suffixes)
        {
            float w = TextWidth(title);
            for (int k = 0; k < names.Count; k++)
                w += hudStyle.fontSize * 1.2f + (ShowOwnerMarkers.Value ? BadgeSize() + 6 : 0) + TextWidth(names[k] + suffixes[k]);
            return w;
        }

        private static float TextWidth(string text)
        {
            return hudStyle.CalcSize(new GUIContent(text)).x;
        }

        /// <summary>The text without its hint in brackets: "Co-op (L/Tab switches)" -> "Co-op".</summary>
        internal static string WithoutHint(string text)
        {
            int i = text.IndexOfAny(new[] { '(', '（' });
            return i > 0 ? text.Substring(0, i).TrimEnd() : text;
        }

        /// <summary>At most len characters, the last one an ellipsis when cut.</summary>
        internal static string Shorten(string text, int len)
        {
            return text.Length <= len ? text : text.Substring(0, len - 1).TrimEnd() + "…";
        }

        /// <summary>One piece of the HUD line; returns the x after it.</summary>
        private static float HudText(string text, float x, float y, float line)
        {
            Vector2 size = hudStyle.CalcSize(new GUIContent(text));
            GUI.Label(new Rect(x, y, size.x + 2, line), text, hudStyle);
            return x + size.x;
        }
    }

    /// <summary>Solo mode on one pad: the right stick is a second direction input for the other controller.
    /// While only the right stick is held, its direction becomes the game's direction and
    /// RightStickDriving makes DetectActiveController pick the other controller.</summary>
    [HarmonyPatch(typeof(Controls), nameof(Controls.Update))]
    internal static class RightStickPatch
    {
        private static int lastDir = -1;

        private static void Postfix()
        {
            CouchCoop.RightStickDriving = false;
            Gamepad pad = CouchCoop.Enabled.Value && CouchCoop.Solo && !CouchCoop.OverlayOpen() ? CouchCoop.SoloPad() : null;
            if (pad == null) { lastDir = -1; return; }
            Vector2 r = pad.rightStick.ReadValue();
            bool leftSide = pad.leftStick.ReadValue().magnitude > 0.5f || pad.dpad.ReadValue().magnitude > 0.5f;
            if (r.magnitude < 0.5f || leftSide) { lastDir = -1; return; }
            // 0 right, 1 up, 2 left, 3 down
            int dir = Mathf.Abs(r.x) >= Mathf.Abs(r.y) ? (r.x > 0 ? 0 : 2) : (r.y > 0 ? 1 : 3);
            bool fresh = dir != lastDir;
            lastDir = dir;
            Controls.right = dir == 0; Controls.up = dir == 1; Controls.left = dir == 2; Controls.down = dir == 3;
            Controls.rightPressed = fresh && dir == 0; Controls.upPressed = fresh && dir == 1;
            Controls.leftPressed = fresh && dir == 2; Controls.downPressed = fresh && dir == 3;
            CouchCoop.RightStickDriving = true;
        }
    }

    [HarmonyPatch(typeof(Movement), nameof(Movement.PlayerMovementLogic))]
    internal static class InputPatch
    {
        private static void Prefix()
        {
            if (CouchCoop.Enabled.Value) CouchCoop.DetectActiveController();
        }
    }

    /// <summary>
    /// The game moves the players of one turn one by one, one per call.
    /// In co-op mode the players other controllers own are passed over.
    /// </summary>
    [HarmonyPatch(typeof(World), nameof(World.DoNextMultiPlayerImpulse))]
    internal static class QueuePatch
    {
        private static readonly HashSet<Block> moved = new HashSet<Block>();

        private static bool Prefix(bool __runOriginal)
        {
            // Harmony 2 runs every prefix even after one skipped the original: when LevelTools'
            // slide queue (ice, deflect, rotate tiles) has already handled this call, moving a
            // player here as well ended the turn and dropped the slide's further steps
            if (!__runOriginal) return false;
            if (!CouchCoop.Active) return true;

            // a new turn starts at index 0: forget the players moved in the last one
            if (World.multiPlayerQueueIndex == 0) moved.Clear();
            List<Block> players = World.FindPlayerBlocks();
            // copy it now: the game refills this same list during the impulse
            var before = new HashSet<Block>(players);
            int i = NextOwn(players, 0);   // the first own player that has not moved yet
            if (i < players.Count)
            {
                moved.Add(players[i]);
                if (Movement.Impulse(players[i], World.multiPlayerDX, World.multiPlayerDY))
                    World.multiPlayerAnyMoved = true;
            }

            World.multiPlayerQueueIndex = i + 1;
            // the impulse may have changed the players (possession), so count again. The list is in
            // board order: a player that moved can now stand further back in it, so players that
            // already moved this turn are skipped (else one press moved them twice)
            players = World.FindPlayerBlocks();
            // a block that became a player by this impulse (possession) has had its move. Mostly it
            // could not move on anyway (possession comes after a failed push), but out of a flipped
            // box the direction turns round and it took a second step
            foreach (Block b in players) if (!before.Contains(b)) moved.Add(b);
            if (NextOwn(players, 0) >= players.Count)
            {
                if (!World.multiPlayerAnyMoved) World.MoveCount--;
                World.ResetMultiplePlayersState();
                moved.Clear();
            }
            return false;
        }

        private static int NextOwn(List<Block> players, int from)
        {
            int i = from;
            while (i < players.Count && (Ownership.OwnerOf(players[i]) != CouchCoop.ActiveController || moved.Contains(players[i]))) i++;
            return i;
        }
    }

    /// <summary>The game marks players 2+ with different mouths; draw them all with the plain face.</summary>
    [HarmonyPatch(typeof(Draw), "DrawFace")]
    internal static class PlainFacePatch
    {
        private static void Prefix(Block block, out int __state)
        {
            __state = -1;
            if (block == null || !CouchCoop.HideMouths.Value || block.PlayerOrder <= 0) return;
            __state = block.PlayerOrder;
            block.PlayerOrder = 0;
        }

        private static void Postfix(Block block, int __state)
        {
            if (__state >= 0) block.PlayerOrder = __state;
        }
    }
}
