// Controller names for the co-op HUD from an optional external controller bridge (e.g. a phone
// app that emulates gamepads). The bridge writes slot<TAB>name lines to names.tsv in the folder
// of the config entry Advanced.PadBridgeFolder (empty = no bridge: everything here is inert and
// the HUD shows "Controller 1", "Controller 2").
// The bridge's slot order need not match the game's gamepad order, so bridge slot k
// is not always the game's controller k. The bridge also writes press.tsv (slot<TAB>epoch ms of
// the newest button press); a press seen on exactly one gamepad at that time ties the gamepad to
// the slot. Until a pad has pressed a button, slot = controller index. live.tsv lists the slots
// that sent input in the last seconds (solo mode hysteresis in CouchCoop.cs).
// The bridge slot is also the pad's controller (ControllerOf), so the HUD name and the players a
// pad steers always agree. Matching is strict: the bridge press must be within MatchMs of a press
// on exactly one gamepad and no other gamepad may have pressed within ExclusiveMs (two players
// pressing at once tell nothing); a match that contradicts the current mapping must be seen twice
// in a row before the mapping changes, so one unlucky coincidence cannot swap the controllers.
using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;
using UnityEngine.InputSystem;

namespace Parablox.Mods
{
    internal static class PadNames
    {
        /// <summary>File of the bridge folder, or null when no bridge is configured.</summary>
        private static string BridgeFile(string name)
        {
            string dir = CouchCoop.PadBridgeFolder == null ? null : CouchCoop.PadBridgeFolder.Value;
            if (string.IsNullOrEmpty(dir) || dir.Trim().Length == 0) return null;
            try { return Path.Combine(dir.Trim(), name); }
            catch (ArgumentException) { return null; }   // invalid characters in the configured path
        }

        private static readonly Dictionary<int, string> names = new Dictionary<int, string>();
        private static readonly Dictionary<int, long> pressedAt = new Dictionary<int, long>();   // deviceId -> epoch ms
        private static readonly Dictionary<int, int> slotOf = new Dictionary<int, int>();       // deviceId -> bridge slot
        private static float nextRead, nextPress;
        private const long MatchMs = 150, ExclusiveMs = 500;
        private static int pendingDevice = -1, pendingSlot = -1;   // a remap seen once
        private static DateTime pressStamp;

        private static long NowMs() { return (long)(DateTime.UtcNow - new DateTime(1970, 1, 1)).TotalMilliseconds; }

        /// <summary>Called every frame: notes button presses per gamepad and matches the bridge's.</summary>
        internal static void Update()
        {
            if (BridgeFile("press.tsv") == null) return;   // no bridge configured
            long now = NowMs();
            foreach (Gamepad g in Gamepad.all)
                foreach (var c in g.allControls)
                {
                    var b = c as UnityEngine.InputSystem.Controls.ButtonControl;
                    if (b != null && b.wasPressedThisFrame && !b.synthetic) { pressedAt[g.deviceId] = now; break; }
                }
            if (Time.unscaledTime < nextPress) return;
            nextPress = Time.unscaledTime + 0.2f;
            try
            {
                string f = BridgeFile("press.tsv");
                if (f == null || !File.Exists(f)) return;
                DateTime t = File.GetLastWriteTimeUtc(f);
                if (t == pressStamp) return;
                pressStamp = t;
                string[] a = File.ReadAllText(f).Trim().Split('\t');
                int slot; long at;
                if (a.Length < 2 || !int.TryParse(a[0], out slot) || !long.TryParse(a[1], out at)) return;
                int match = -1, hits = 0, near = 0;
                foreach (var kv in pressedAt)
                {
                    if (!IsCurrent(kv.Key)) continue;
                    long d = Math.Abs(kv.Value - at);
                    if (d < MatchMs) { match = kv.Key; hits++; }
                    if (d < ExclusiveMs) near++;
                }
                if (hits != 1 || near != 1) { pendingDevice = -1; return; }
                int old;
                if (slotOf.TryGetValue(match, out old) && old == slot) { pendingDevice = -1; return; }
                // a slot that already belongs to another current gamepad: only change after a second sighting
                bool contradicts = slotOf.ContainsKey(match);
                foreach (var kv in slotOf) if (kv.Value == slot && kv.Key != match && IsCurrent(kv.Key)) contradicts = true;
                if (contradicts && (pendingDevice != match || pendingSlot != slot))
                {
                    pendingDevice = match;
                    pendingSlot = slot;
                    Debug.Log("CouchCoop: gamepad " + match + " pressed as bridge slot " + slot + ", waiting for a second press to remap");
                    return;
                }
                pendingDevice = -1;
                // a slot belongs to one gamepad only
                var stale = new List<int>();
                foreach (var kv in slotOf) if (kv.Value == slot) stale.Add(kv.Key);
                foreach (int d in stale) slotOf.Remove(d);
                slotOf[match] = slot;
                Debug.Log("CouchCoop: gamepad " + match + " is bridge slot " + slot);
            }
            catch (IOException) { }
            catch (UnauthorizedAccessException) { }
        }

        private static readonly List<int> live = new List<int>();
        private static float nextLive;
        private static DateTime liveStamp;

        /// <summary>Bridge slots that sent input in the last seconds (live.tsv); null without a bridge.</summary>
        internal static List<int> Live()
        {
            if (Time.unscaledTime < nextLive) return liveStamp == default(DateTime) ? null : live;
            nextLive = Time.unscaledTime + 0.5f;
            try
            {
                string f = BridgeFile("live.tsv");
                if (f == null || !File.Exists(f)) { liveStamp = default(DateTime); return null; }
                DateTime t = File.GetLastWriteTimeUtc(f);
                if (t != liveStamp)
                {
                    liveStamp = t;
                    live.Clear();
                    int s;
                    foreach (string l in File.ReadAllLines(f)) if (int.TryParse(l.Trim(), out s)) live.Add(s);
                }
            }
            catch (IOException) { }
            catch (UnauthorizedAccessException) { }
            return liveStamp == default(DateTime) ? null : live;
        }

        /// <summary>Game gamepad of a bridge slot (by the press matching, else by index).</summary>
        internal static Gamepad PadOfSlot(int slot)
        {
            var pads = Gamepad.all;
            foreach (Gamepad g in pads) if (SlotOf(g) == slot) return g;
            return slot < pads.Count && SlotOf(pads[slot]) < 0 ? pads[slot] : null;
        }

        /// <summary>Name of a bridge slot as the players named it.</summary>
        internal static string OfSlot(int slot)
        {
            if (Time.unscaledTime >= nextRead) { nextRead = Time.unscaledTime + 2f; Read(); }
            string n;
            return names.TryGetValue(slot, out n) ? n : Texts.Get("controller", slot + 1);
        }

        /// <summary>HUD name of a controller. A pad's controller is its bridge slot (ControllerOf), so
        /// controller c is slot c.</summary>
        internal static string Of(int controller)
        {
            if (Time.unscaledTime >= nextRead) { nextRead = Time.unscaledTime + 2f; Read(); }
            string n;
            return names.TryGetValue(controller, out n) ? n : Texts.Get("controller", controller + 1);
        }

        private static bool IsCurrent(int deviceId)
        {
            foreach (Gamepad g in Gamepad.all) if (g.deviceId == deviceId) return true;
            return false;
        }

        /// <summary>Bridge slot of a gamepad: matched by a press, or, with two pads of which the other one
        /// is matched to slot 0 or 1, the other slot; -1 when unknown.</summary>
        internal static int SlotOf(Gamepad pad)
        {
            int s;
            if (slotOf.TryGetValue(pad.deviceId, out s)) return s;
            var pads = Gamepad.all;
            if (pads.Count != 2) return -1;
            Gamepad other = pads[0] == pad ? pads[1] : pads[0];
            if (slotOf.TryGetValue(other.deviceId, out s) && (s == 0 || s == 1)) return 1 - s;
            return -1;
        }

        /// <summary>Controller a gamepad steers: its bridge slot when known (the HUD names come from the
        /// slot too), else its index in Gamepad.all.</summary>
        internal static int ControllerOf(Gamepad pad, int index, int controllers)
        {
            int s = SlotOf(pad);
            return (s >= 0 ? s : index) % Math.Max(1, controllers);
        }

        private static void Read()
        {
            names.Clear();
            try
            {
                string f = BridgeFile("names.tsv");
                if (f == null || !File.Exists(f)) return;
                foreach (string line in File.ReadAllLines(f))
                {
                    int tab = line.IndexOf('\t');
                    int slot;
                    if (tab > 0 && int.TryParse(line.Substring(0, tab), out slot)) names[slot] = line.Substring(tab + 1);
                }
            }
            catch (IOException) { }
            catch (UnauthorizedAccessException) { }
        }
    }
}
