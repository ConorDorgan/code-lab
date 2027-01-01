using System;
using System.Collections.Generic;

namespace FootRace
{
    /// <summary>Where one racer is, to be shown to the player.</summary>
    public struct Standing
    {
        public ushort Id;
        public string Name;
        public int Colour;
        /// <summary>How far along the course, in metres.</summary>
        public double Z;
        /// <summary>Their time, once they've finished.</summary>
        public float? Time;
        /// <summary>Knocked out, and waiting to come back.</summary>
        public bool Out;
        public bool IsYou;
    }

    /// <summary>Who is in front of whom during a race, and how to draw them in a line without hiding anyone.</summary>
    public sealed class Standings
    {
        /// <summary>Someone has to be this far past, in metres, to take a place, or two people side by side would keep swapping.</summary>
        public const double Clear = 0.5;

        /// <summary>First place first.</summary>
        public IReadOnlyList<Standing> Order => _order;
        private readonly List<Standing> _order = new List<Standing>();

        public void Forget() => _order.Clear();

        public void Update(IReadOnlyList<Standing> now)
        {
            for (int i = _order.Count - 1; i >= 0; i--)
            {
                int at = Find(now, _order[i].Id);
                if (at < 0) _order.RemoveAt(i); else _order[i] = now[at];
            }
            for (int i = 0; i < now.Count; i++)
                if (Find(_order, now[i].Id) < 0) _order.Add(now[i]);
            for (int i = 1; i < _order.Count; i++)
                for (int j = i; j > 0 && Passed(_order[j], _order[j - 1]); j--) (_order[j], _order[j - 1]) = (_order[j - 1], _order[j]);
        }

        private static int Find(IReadOnlyList<Standing> all, ushort id)
        {
            for (int i = 0; i < all.Count; i++) if (all[i].Id == id) return i;
            return -1;
        }

        private static bool Passed(Standing who, Standing other) =>
            who.Time is float mine ? !(other.Time is float theirs) || mine < theirs : other.Time == null && who.Z > other.Z + Clear;

        /// <summary>
        /// Moves places in a line apart until they're all at least gap from the next, each bunch staying centred on where it really is.
        /// They go from lowest to highest, and end up between 0 and length if they fit.
        /// </summary>
        public static void Spread(float[] places, int count, float gap, float length)
        {
            if (count == 0) return;
            if (count > 1) gap = Math.Min(gap, length / (count - 1));
            // With the gaps taken out, a bunch is a run that doesn't rise. Each of those becomes its average.
            for (int i = 0; i < count; i++) places[i] -= i * gap;
            for (int i = 1; i < count; i++)
            {
                int from = i;
                float sum = places[i];
                while (from > 0 && places[from - 1] > sum / (i - from + 1)) sum += places[--from];
                for (int k = from; k <= i; k++) places[k] = sum / (i - from + 1);
            }
            float most = length - (count - 1) * gap;
            for (int i = 0; i < count; i++) places[i] = Math.Max(0, Math.Min(most, places[i])) + i * gap;
        }
    }
}
