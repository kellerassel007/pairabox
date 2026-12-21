// Mirror parity of nested boxes, without any game types (so it can be tested on its own).
// A box is drawn mirrored when an odd number of flipped boxes lies between the view and it.
using System;
using System.Collections.Generic;

namespace Parablox.Mods
{
    internal static class FlipParity
    {
        /// <summary>A box and the boxes around it, innermost first; stops at the top or a cycle.
        /// outer(b) is the box b stands in (null at the top).</summary>
        internal static List<T> Chain<T>(T start, Func<T, T> outer) where T : class
        {
            var list = new List<T>();
            T b = start;
            while (b != null && list.Count < 64 && !list.Contains(b))
            {
                list.Add(b);
                b = outer(b);
            }
            return list;
        }

        /// <summary>Path between two boxes through their innermost common box: from goes out i boxes
        /// (up[0..i-1]), then in j boxes (down[0..j-1], down[0] = to). False without a common box.</summary>
        internal static bool Path<T>(T from, T to, Func<T, T> outer, out List<T> up, out List<T> down, out int i, out int j)
            where T : class
        {
            up = Chain(from, outer);
            down = Chain(to, outer);
            for (i = 0; i < up.Count; i++)
            {
                j = down.IndexOf(up[i]);
                if (j >= 0) return true;
            }
            j = -1;
            return false;
        }

        /// <summary>Whether the inside of box to is mirrored against the inside of box from: every flipped
        /// box left or entered on the way turns the view round once.</summary>
        internal static bool Parity<T>(T from, T to, Func<T, T> outer, Func<T, bool> flipped) where T : class
        {
            List<T> up, down;
            int i, j;
            if (from == null || to == null || !Path(from, to, outer, out up, out down, out i, out j)) return false;
            bool flip = false;
            for (int k = 0; k < i; k++) flip ^= flipped(up[k]);
            for (int k = 0; k < j; k++) flip ^= flipped(down[k]);
            return flip;
        }
    }
}
