// Fixed ownership: which controller steers which player block.
//
// When a level is loaded every player block gets a controller once, alternating in the
// game's starting player order (player 1 -> controller 1, player 2 -> controller 2,
// player 3 -> controller 1, ...). A player block that shows the same box as an earlier
// one (a clone of it) gets that player's controller. The owner belongs to the block
// object and never changes by moving, entering, exiting or overtaking.
//
// Possession: when a player takes over another block (the game registers a
// PlayerSwitch from -> to), the new body inherits the controller of the block that
// possessed it; the abandoned body is no player any more and so steers nothing.
//
// Undo, redo and restart: every turn the game pushes on its undo stack gets two
// snapshots of the owner table, before and after the turn. Undoing a turn restores
// its "before" snapshot, redoing it the "after" one; a restart turn sets the owners of
// the level start. The snapshots hang on the Turn objects (ConditionalWeakTable), so
// they disappear together with the turns the game drops.
//
// tools/ and parabox_solver model exactly this rule (World._initial_owners, Impulse.run).
using System.Collections.Generic;
using System.Runtime.CompilerServices;
using HarmonyLib;

namespace Parablox.Mods
{
    internal static class Ownership
    {
        private sealed class Snapshots
        {
            internal Dictionary<Block, int> Before;
            internal Dictionary<Block, int> After;
        }

        private static Dictionary<Block, int> owners = new Dictionary<Block, int>();
        private static Dictionary<Block, int> start = new Dictionary<Block, int>();
        private static readonly ConditionalWeakTable<UndoManager.Turn, Snapshots> turns =
            new ConditionalWeakTable<UndoManager.Turn, Snapshots>();

        /// <summary>Controller of a player block; -1 for a block that is no player.</summary>
        internal static int OwnerOf(Block block)
        {
            if (block == null || !block.IsPlayer) return -1;
            int c;
            if (owners.TryGetValue(block, out c)) return c;
            // a player the table does not know yet (should not happen): same box as a known
            // player -> that controller, otherwise the next controller in line
            c = SameBoxOwner(owners, block);
            if (c < 0) c = CountDistinct(owners) % CouchCoop.Controllers.Value;
            owners[block] = c;
            return c;
        }

        /// <summary>Number of player blocks a controller steers right now.</summary>
        internal static int CountOf(int controller)
        {
            int n = 0;
            foreach (Block b in World.FindPlayerBlocks())
                if (OwnerOf(b) == controller) n++;
            return n;
        }

        /// <summary>Level loaded: assign the owners once from the starting player order.</summary>
        internal static void AssignStart()
        {
            owners = new Dictionary<Block, int>();
            int n = 0;
            int controllers = System.Math.Max(1, CouchCoop.Controllers.Value);
            foreach (Block b in World.FindPlayerBlocks())
            {
                int c = SameBoxOwner(owners, b);
                if (c < 0) c = n++ % controllers;
                owners[b] = c;
            }
            start = new Dictionary<Block, int>(owners);
        }

        private static int SameBoxOwner(Dictionary<Block, int> table, Block b)
        {
            if (b.SubLevel == null) return -1;
            foreach (var kv in table)
                if (kv.Key != b && kv.Key.SubLevel == b.SubLevel) return kv.Value;
            return -1;
        }

        private static int CountDistinct(Dictionary<Block, int> table)
        {
            var seen = new HashSet<Level>();
            int n = 0;
            foreach (var kv in table)
                if (kv.Key.SubLevel == null || seen.Add(kv.Key.SubLevel)) n++;
            return n;
        }

        // -- undo stack --------------------------------------------------------------

        /// <summary>A turn is about to be performed: remember the owners before it.</summary>
        internal static Dictionary<Block, int> Copy()
        {
            return new Dictionary<Block, int>(owners);
        }

        /// <summary>The turn's possessions were performed: hand the owners on and store the snapshots.</summary>
        internal static void Completed(UndoManager.Turn turn, Dictionary<Block, int> before)
        {
            if (turn == null) return;
            if (turn.playerSwitches != null)
            {
                foreach (UndoManager.PlayerSwitch s in turn.playerSwitches)
                {
                    if (s.from == null || s.to == null) continue;
                    int c;
                    if (!owners.TryGetValue(s.from, out c)) continue;
                    owners[s.to] = c;
                }
            }
            Store(turn, before, Copy());
        }

        /// <summary>A restart turn was pushed: the owners of the level start come back.</summary>
        internal static void Restarted(UndoManager.Turn turn, Dictionary<Block, int> before)
        {
            owners = new Dictionary<Block, int>(start);
            Store(turn, before, Copy());
        }

        private static void Store(UndoManager.Turn turn, Dictionary<Block, int> before, Dictionary<Block, int> after)
        {
            turns.Remove(turn);
            turns.Add(turn, new Snapshots { Before = before, After = after });
        }

        internal static bool Known(UndoManager.Turn turn)
        {
            Snapshots s;
            return turn != null && turns.TryGetValue(turn, out s);
        }

        internal static void Undone(UndoManager.Turn turn)
        {
            Snapshots s;
            if (turn != null && turns.TryGetValue(turn, out s)) owners = new Dictionary<Block, int>(s.Before);
        }

        internal static void Redone(UndoManager.Turn turn)
        {
            Snapshots s;
            if (turn != null && turns.TryGetValue(turn, out s)) owners = new Dictionary<Block, int>(s.After);
        }
    }

    [HarmonyPatch(typeof(LoadLevel), nameof(LoadLevel.Load))]
    internal static class OwnershipLoadPatch
    {
        private static void Postfix()
        {
            Ownership.AssignStart();
        }
    }

    /// <summary>Every impulse ends in TurnCompleted, which performs the turn (possession included).</summary>
    [HarmonyPatch(typeof(UndoManager), nameof(UndoManager.TurnCompleted))]
    internal static class OwnershipTurnPatch
    {
        private static void Prefix(out KeyValuePair<UndoManager.Turn, Dictionary<Block, int>> __state)
        {
            __state = new KeyValuePair<UndoManager.Turn, Dictionary<Block, int>>(UndoManager.CurrentTurn, Ownership.Copy());
        }

        private static void Postfix(KeyValuePair<UndoManager.Turn, Dictionary<Block, int>> __state)
        {
            Ownership.Completed(__state.Key, __state.Value);
        }
    }

    [HarmonyPatch(typeof(UndoManager), nameof(UndoManager.TurnCompletedDontPerform))]
    internal static class OwnershipTurnDontPerformPatch
    {
        private static void Prefix(out KeyValuePair<UndoManager.Turn, Dictionary<Block, int>> __state)
        {
            __state = new KeyValuePair<UndoManager.Turn, Dictionary<Block, int>>(UndoManager.CurrentTurn, Ownership.Copy());
        }

        private static void Postfix(KeyValuePair<UndoManager.Turn, Dictionary<Block, int>> __state)
        {
            Ownership.Completed(__state.Key, __state.Value);
        }
    }

    [HarmonyPatch(typeof(UndoManager), nameof(UndoManager.RestartLevel))]
    internal static class OwnershipRestartPatch
    {
        private static void Postfix()
        {
            // RestartLevel first finishes a running turn (TurnCompleted, handled above) and
            // returns early when there is nothing to restart; a new restart turn on top of the
            // undo stack has no snapshots yet. The owners are still those before the restart:
            // the game's DoRedo of the restart turn found no snapshot to apply.
            if (UndoManager.past.Count == 0) return;
            UndoManager.Turn top = UndoManager.past.Peek();
            if (top.IsRestart && !Ownership.Known(top)) Ownership.Restarted(top, Ownership.Copy());
        }
    }

    /// <summary>Undo walks the turns of one move backwards: the last one restores the owners before the move.</summary>
    [HarmonyPatch(typeof(UndoManager), "DoUndo")]
    internal static class OwnershipUndoPatch
    {
        private static void Postfix(UndoManager.Turn t)
        {
            Ownership.Undone(t);
        }
    }

    /// <summary>Redo replays the turns forwards. Inside TurnCompleted/RestartLevel the turn has no
    /// snapshots yet, so this does nothing there.</summary>
    [HarmonyPatch(typeof(UndoManager), "DoRedo")]
    internal static class OwnershipRedoPatch
    {
        private static void Postfix(UndoManager.Turn t)
        {
            Ownership.Redone(t);
        }
    }
}
