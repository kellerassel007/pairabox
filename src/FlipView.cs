// Left and right as seen on screen, for players inside flipped boxes.
//
// In co-op levels the game keeps the camera on one block (Draw.MultiplePlayerFocusBlock) and
// draws everything inside it. A box with the flip attribute (Block.FlipH) is drawn mirrored,
// and so is everything inside it; a flipped box inside a flipped box is the right way round
// again. The game only turns left/right round for the view as a whole (Draw.FlipH, the
// camera's own mirroring, in the normal draw style), so a player inside a flipped box walked
// to the left on screen when right was pressed.
//
// MirrorFlippedControls: when a turn is queued, the direction is turned round if the box the
// active controller's (first) player stands in is mirrored against the camera's view: the
// parity of the flipped boxes on the way from the focus block to that box (Parity).
// Not twice: the game's own Draw.FlipH is already in its direction (and stays out of Parity),
// and a zoom view (ours or LevelTools') is measured from the same focus block, so its own "view
// is mirrored" correction is replaced by the player's parity instead of added to it.
// The turn's direction stays in the game's own terms afterwards, so recorded solutions and the
// autoplay (which queues its moves directly) are not affected.
using System;
using System.Collections.Generic;
using HarmonyLib;

namespace Parablox.Mods
{
    internal static class FlipView
    {
        // -- the game's blocks ------------------------------------------------------------

        /// <summary>The box whose inside is this level (its exit block), or null at the top.</summary>
        internal static Block BoxOf(Level level)
        {
            return level != null && level.BlocksWithThisAsTheirSubLevel != null && level.BlocksWithThisAsTheirSubLevel.Count > 0
                ? level.GetExitBlock() : null;
        }

        private static readonly Func<Block, Block> outerBox = b => BoxOf(b.OuterLevel);
        private static readonly Func<Block, bool> isFlipped = b => b.FlipH;

        internal static List<Block> Chain(Block b) { return FlipParity.Chain(b, outerBox); }

        internal static bool Path(Block from, Block to, out List<Block> up, out List<Block> down, out int i, out int j)
        {
            return FlipParity.Path(from, to, outerBox, out up, out down, out i, out j);
        }

        internal static bool Parity(Block from, Block to) { return FlipParity.Parity(from, to, outerBox, isFlipped); }

        /// <summary>The box the first player of a controller stands in is mirrored against the game's
        /// (unzoomed) view.</summary>
        internal static bool PlayerMirrored(int controller)
        {
            Block focus = Draw.MultiplePlayerFocusBlock;
            if (focus == null) return false;
            foreach (Block p in World.FindPlayerBlocks())
                if (p != null && Ownership.OwnerOf(p) == controller)
                    return Parity(focus, BoxOf(p.OuterLevel));
            return false;
        }

        /// <summary>Turn the queued direction round? Mirror applies: the active controller's player is
        /// mirrored on screen, minus what a LevelTools zoom turns round after us (its view is measured from the
        /// same focus). Otherwise only our own zoom's view correction.</summary>
        internal static bool TurnFlip()
        {
            bool mirror = CouchCoop.MirrorFlippedControls.Value && CouchCoop.Active && Draw.DrawStyle == Draw.DS.NORMAL;
            if (!mirror) return CoopZoom.ViewFlip;
            return PlayerMirrored(CouchCoop.ActiveController) ^ LevelToolsViewFlip();
        }

        private static bool levelToolsLooked;
        private static System.Reflection.PropertyInfo levelToolsViewFlip;

        /// <summary>LevelTools' zoom view is mirrored against the game's view (its move patch then turns
        /// left/right round); false without LevelTools.</summary>
        internal static bool LevelToolsViewFlip()
        {
            if (!levelToolsLooked)
            {
                levelToolsLooked = true;
                BepInEx.PluginInfo info;
                if (BepInEx.Bootstrap.Chainloader.PluginInfos.TryGetValue(CoopZoom.LevelToolsGuid, out info) && info.Instance != null)
                {
                    Type t = info.Instance.GetType().Assembly.GetType("Parablox.Mods.Zoom", false);
                    if (t != null) levelToolsViewFlip = t.GetProperty("ViewFlip", System.Reflection.BindingFlags.Static
                        | System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Public);
                }
            }
            if (levelToolsViewFlip == null) return false;
            try { return (bool)levelToolsViewFlip.GetValue(null, null); }
            catch (Exception) { return false; }
        }
    }

    /// <summary>Turns the direction of a new co-op turn round (FlipView.TurnFlip). Runs before
    /// LevelTools' patches of the same method (its zoom correction and move recorder).</summary>
    [HarmonyPatch(typeof(Movement), nameof(Movement.PlayerMovementLogic))]
    [HarmonyBefore("parablox.leveltools")]
    internal static class ScreenDirectionPatch
    {
        private static void Prefix(out int __state)
        {
            __state = World.MoveCount;
        }

        [HarmonyPriority(Priority.First)]
        private static void Postfix(int __state)
        {
            if (World.MoveCount > __state && World.multiPlayerQueued && World.multiPlayerQueueIndex == 0 && FlipView.TurnFlip())
                World.multiPlayerDX = -World.multiPlayerDX;
        }
    }
}
