// Per-controller direction input for co-op with several devices (see the CouchCoop.cs header).
//
// The game merges the directions of all devices into one (Controls.Update: every pad's d-pad and
// stick feed the same Up/Down/Left/Right actions) and moves while a direction is held: a new turn
// starts as soon as the direction changes, else Prefs.MoveDelay (70 ms) after the last animation.
// Its *Pressed flags are not used for moving. CouchCoop used to pick the owner of a turn on a fresh
// press only, so one pad's held direction moved the players of the pad that pressed last.
//
// In co-op (several devices, not solo) this postfix replaces the merged direction: every source
// (each gamepad, the arrow keys, WASD) has its own held direction (d-pad before left stick; the
// stick with a 0.5/0.3 hysteresis). Exactly one source is selected at a time and only its
// direction reaches the game, and ActiveController is that source's controller:
//  - a new press (or direction change) is queued; when no turn is being played out, the oldest
//    queued press is served next, even if it was a tap that is already released;
//  - when nobody pressed anything new, the sources that hold a direction take turns (round robin)
//    once the animation of the last turn has finished, like the game's own auto-repeat;
//  - the selection never changes while a turn is queued (World.multiPlayerQueued), so every
//    impulse of a turn goes to the players of the controller that made it.
// Undo/redo/restart/menu input is not touched.
using System.Collections.Generic;
using HarmonyLib;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.Controls;

namespace Parablox.Mods
{
    internal static class CoopInput
    {
        private const int None = -1, Right = 0, Up = 1, Left = 2, Down = 3;
        private const int Arrows = -1, Wasd = -2;   // source keys of the keyboard; pads use their deviceId
        private const float StickOn = 0.5f, StickOff = 0.3f, TapLatchSeconds = 1f, PendingSeconds = 2f;

        private class Source
        {
            internal int Key;
            internal int Controller;
            internal int Dir = None;
            internal bool StickHeld;
            internal int StickDir = None;
            internal readonly List<int> Order = new List<int>();   // held buttons, latest last
            internal int Seen;
        }

        private struct Press
        {
            internal int Key;
            internal int Dir;
            internal float At;
        }

        private static readonly Dictionary<int, Source> sources = new Dictionary<int, Source>();
        private static readonly List<int> sourceOrder = new List<int>();   // round robin order
        private static readonly List<Press> pending = new List<Press>();
        private static int frame;

        private static int selected = int.MinValue;   // source key, MinValue = none
        private static int latchedDir = None;          // direction of the selected press (kept after release)
        private static float latchedAt;
        private static bool served = true;             // the selected source has had its turn
        private static int emitted = None;

        /// <summary>The per-source direction is in charge this frame.</summary>
        internal static bool Engaged { get; private set; }

        private static bool ShouldEngage()
        {
            return CouchCoop.Enabled.Value && CouchCoop.ForcedController < 0 && World.State == World.WS.Playing
                && !CouchCoop.Solo && !CouchCoop.OverlayOpen() && CouchCoop.Active;
        }

        /// <summary>Controls.Update postfix: replace the merged direction by the selected source's.</summary>
        internal static void AfterControls()
        {
            frame++;
            ReadSources();
            bool engage = ShouldEngage();
            if (!engage)
            {
                if (Engaged) Reset();
                Engaged = false;
                return;
            }
            Engaged = true;
            if (!World.multiPlayerQueued) Select();

            int dir = None;
            Source sel;
            if (selected != int.MinValue && sources.TryGetValue(selected, out sel))
            {
                if (sel.Dir != None) dir = sel.Dir;
                else if (!served && latchedDir != None && Time.unscaledTime - latchedAt < TapLatchSeconds) dir = latchedDir;
                if (!World.multiPlayerQueued) CouchCoop.ActiveController = sel.Controller;
            }
            Controls.right = dir == Right; Controls.up = dir == Up; Controls.left = dir == Left; Controls.down = dir == Down;
            bool fresh = dir != None && dir != emitted;
            Controls.rightPressed = fresh && dir == Right; Controls.upPressed = fresh && dir == Up;
            Controls.leftPressed = fresh && dir == Left; Controls.downPressed = fresh && dir == Down;
            emitted = dir;
        }

        /// <summary>A turn was queued (PlayerMovementLogic raised MoveCount): the selected source had its turn.</summary>
        internal static void TurnQueued()
        {
            if (Engaged) served = true;
        }

        internal static void Reset()
        {
            pending.Clear();
            selected = int.MinValue;
            latchedDir = None;
            served = true;
            emitted = None;
        }

        private static void Select()
        {
            float now = Time.unscaledTime;
            // drop presses of controllers without players in this level and stale ones
            pending.RemoveAll(p => !sources.ContainsKey(p.Key) || Ownership.CountOf(sources[p.Key].Controller) == 0
                || now - p.At > PendingSeconds && sources[p.Key].Dir == None);
            bool hasSel = selected != int.MinValue && sources.ContainsKey(selected);
            bool selWaiting = hasSel && !served && (sources[selected].Dir != None || now - latchedAt < TapLatchSeconds);
            if (pending.Count > 0 && !selWaiting)
            {
                Press p = pending[0];
                pending.RemoveAt(0);
                selected = p.Key;
                latchedDir = p.Dir;
                latchedAt = now;   // a released tap still gets its turn for TapLatchSeconds
                served = false;
                return;
            }
            if (selWaiting) return;
            // nobody new: the sources holding a direction take turns, each after the last animation
            int start = hasSel ? sourceOrder.IndexOf(selected) : -1;
            for (int i = 1; i <= sourceOrder.Count; i++)
            {
                Source s = sources[sourceOrder[(start + i + sourceOrder.Count) % sourceOrder.Count]];
                if (s.Dir == None || Ownership.CountOf(s.Controller) == 0) continue;
                if (s.Key != selected && World.AnyBlockMoving) return;   // switch only between turns
                if (s.Key != selected) { selected = s.Key; latchedDir = s.Dir; latchedAt = now; served = false; }
                return;
            }
            selected = int.MinValue;
        }

        private static void ReadSources()
        {
            int controllers = System.Math.Max(1, CouchCoop.Controllers.Value);
            Keyboard kb = Keyboard.current;
            if (kb != null)
            {
                Update(Get(Arrows), 0, kb.rightArrowKey, kb.upArrowKey, kb.leftArrowKey, kb.downArrowKey, null);
                Update(Get(Wasd), 1 % controllers, kb.dKey, kb.wKey, kb.aKey, kb.sKey, null);
            }
            var pads = Gamepad.all;
            for (int k = 0; k < pads.Count; k++)
            {
                Gamepad pad = pads[k];
                Update(Get(pad.deviceId), PadNames.ControllerOf(pad, k, controllers),
                    pad.dpad.right, pad.dpad.up, pad.dpad.left, pad.dpad.down, pad.leftStick);
            }
            // forget pads that are gone
            var gone = new List<int>();
            foreach (var kv in sources) if (kv.Value.Seen != frame) gone.Add(kv.Key);
            foreach (int key in gone)
            {
                sources.Remove(key);
                sourceOrder.Remove(key);
                pending.RemoveAll(p => p.Key == key);
                if (selected == key) selected = int.MinValue;
            }
        }

        private static Source Get(int key)
        {
            Source s;
            if (!sources.TryGetValue(key, out s))
            {
                s = new Source { Key = key };
                sources[key] = s;
                sourceOrder.Add(key);
            }
            s.Seen = frame;
            return s;
        }

        private static void Update(Source s, int controller, ButtonControl right, ButtonControl up, ButtonControl left,
            ButtonControl down, StickControl stick)
        {
            s.Controller = controller;
            ButtonControl[] buttons = { right, up, left, down };
            for (int d = 0; d < 4; d++)
            {
                bool held = buttons[d] != null && buttons[d].isPressed;
                if (held && !s.Order.Contains(d)) s.Order.Add(d);
                if (!held) s.Order.Remove(d);
            }
            int dir = s.Order.Count > 0 ? s.Order[s.Order.Count - 1] : None;
            if (stick != null)
            {
                Vector2 v = stick.ReadValue();
                float m = v.magnitude;
                s.StickHeld = s.StickHeld ? m >= StickOff : m >= StickOn;
                if (!s.StickHeld) s.StickDir = None;
                else
                {
                    int cand = Mathf.Abs(v.x) >= Mathf.Abs(v.y) ? (v.x > 0 ? Right : Left) : (v.y > 0 ? Up : Down);
                    // on a diagonal keep the current direction until the new axis clearly leads
                    if (s.StickDir == None || cand != s.StickDir && Along(v, cand) > Along(v, s.StickDir) * 1.25f + 0.05f)
                        s.StickDir = cand;
                }
                if (dir == None) dir = s.StickDir;
            }
            if (dir != None && dir != s.Dir && Engaged)
            {
                if (s.Key == selected && !served) { latchedDir = dir; latchedAt = Time.unscaledTime; }
                else
                {
                    int i = pending.FindIndex(p => p.Key == s.Key);
                    var press = new Press { Key = s.Key, Dir = dir, At = Time.unscaledTime };
                    if (i >= 0) pending[i] = press; else pending.Add(press);
                }
            }
            s.Dir = dir;
        }

        private static float Along(Vector2 v, int dir)
        {
            switch (dir)
            {
                case Right: return v.x;
                case Up: return v.y;
                case Left: return -v.x;
                default: return -v.y;
            }
        }
    }

    /// <summary>Runs after the other Controls.Update postfixes (zoom, pad undo, ...), which do not touch directions.</summary>
    [HarmonyPatch(typeof(Controls), nameof(Controls.Update))]
    internal static class CoopInputPatch
    {
        [HarmonyPriority(Priority.Last)]
        private static void Postfix()
        {
            CoopInput.AfterControls();
        }
    }

    /// <summary>Notes when the game queued a turn, so the next source may be served. A new turn leaves
    /// multiPlayerQueued set with queue index 0 and a changed MoveCount (or a queue that was empty).</summary>
    [HarmonyPatch(typeof(Movement), nameof(Movement.PlayerMovementLogic))]
    internal static class CoopTurnPatch
    {
        private static void Prefix(out long __state)
        {
            __state = ((long)World.MoveCount << 2) | (World.multiPlayerQueued ? 1L : 0L) | (World.multiPlayerQueueIndex == 0 ? 2L : 0L);
        }

        private static void Postfix(long __state)
        {
            if (!World.multiPlayerQueued || World.multiPlayerQueueIndex != 0) return;
            bool wasQueuedAtStart = (__state & 3L) == 3L;
            if (!wasQueuedAtStart || (__state >> 2) != World.MoveCount) CoopInput.TurnQueued();
        }
    }

    [HarmonyPatch(typeof(LoadLevel), nameof(LoadLevel.Load))]
    internal static class CoopInputLoadPatch
    {
        private static void Postfix() { CoopInput.Reset(); }
    }
}
