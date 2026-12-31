using System;
using System.Collections.Generic;
using System.Numerics;
using FootRace.Core;

namespace FootRace
{
    /// <summary>
    /// How to get about a map on foot, for the bots. It works itself out from the boxes: places to stand about a metre apart, and links between them
    /// for walking (steps too), dropping, jumping gaps and climbing. Only places that can be both reached and left are kept, so a bot is never sent into a trap.
    /// Finding a way makes nothing new, so many bots can share one of these.
    /// </summary>
    public sealed class ArenaPaths
    {
        /// <summary>One place to head for. Jump means the way there needs one, from the place before.</summary>
        public struct Step { public Vector3 At; public bool Jump; }

        // What a runner can do, with room to spare. docs/ARENA_MAPS.md has what was measured.
        private const float Space = 1, Tall = 1.5f, Wide = 0.36f, Head = Tall + 0.3f;
        private const float StepUp = 0.295f, Climb = 3.1f, HopUp = 1.45f;
        private const float FarFlat = 4.4f, FarUp = 3.7f, FarClimb = 2.3f, FarDrop = 3.2f, MostDrop = 9;
        private const float Rise = 1.85f;     // how high a jump goes
        private const float Lane = 0.42f;     // solid ground wanted to each side when cutting a corner

        private enum Way : byte { Walk, Drop, Jump }

        private sealed class Node
        {
            public Vector3 At;
            public bool Edge; // near a drop
            public List<(int To, float Cost, Way Way)> Out = new List<(int, float, Way)>();
        }

        /// <summary>A box as its six sides, which is all the checks need.</summary>
        private struct Sides { public float X0, X1, Z0, Z1, Low, Top; }

        private readonly Sides[] _boxes;
        private readonly int[][] _near;       // the boxes in and close to each square metre
        private readonly int _wide, _long;
        private readonly float _x, _z, _lava;

        // The finished graph, flat. Links from i are _first[i] up to _first[i + 1].
        private readonly Vector3[] _at;
        private readonly int[] _first, _to;
        private readonly float[] _cost;
        private readonly Way[] _way;
        private readonly int[][] _here;       // places in each square metre

        // For the search. A place's numbers only count when its stamp is this search's.
        private readonly float[] _sofar, _guess;
        private readonly int[] _from, _stamp, _heap, _slot;
        private readonly Way[] _by;
        private readonly int[] _trail;
        private int _search, _size;

        /// <summary>Everywhere a runner can stand, reach and leave again.</summary>
        public IReadOnlyList<Vector3> Places => _at;

        public ArenaPaths(ArenaMap map, CourseRun run)
        {
            _boxes = new Sides[map.Boxes.Count];
            _lava = map.LavaLevel;
            float x0 = float.MaxValue, z0 = float.MaxValue, x1 = float.MinValue, z1 = float.MinValue;
            for (int i = 0; i < _boxes.Length; i++)
            {
                Vector3 low = map.Boxes[i].Low, high = map.Boxes[i].High;
                _boxes[i] = new Sides { X0 = low.X, X1 = high.X, Z0 = low.Z, Z1 = high.Z, Low = low.Y, Top = high.Y };
                (x0, z0) = (Math.Min(x0, low.X), Math.Min(z0, low.Z));
                (x1, z1) = (Math.Max(x1, high.X), Math.Max(z1, high.Z));
            }
            _x = MathF.Floor(x0) - 1;
            _z = MathF.Floor(z0) - 1;
            _wide = (int)MathF.Ceiling(x1 - _x) + 2;
            _long = (int)MathF.Ceiling(z1 - _z) + 2;
            _near = Sort();

            var nodes = Stand(out var cells);
            Link(nodes, cells);
            var keep = Keep(nodes, map);

            // Into flat lists, without the places nobody could get back from.
            int count = 0, links = 0;
            var now = new int[nodes.Count];
            for (int i = 0; i < nodes.Count; i++) now[i] = keep[i] ? count++ : -1;
            foreach (var n in nodes) links += n.Out.Count;
            _at = new Vector3[count];
            _first = new int[count + 1];
            var to = new List<int>(links);
            var cost = new List<float>(links);
            var way = new List<Way>(links);
            var here = new List<int>[_wide * _long];
            for (int i = 0; i < nodes.Count; i++)
            {
                if (now[i] < 0) continue;
                _at[now[i]] = nodes[i].At;
                _first[now[i]] = to.Count;
                int cell = Cell(nodes[i].At.X, nodes[i].At.Z);
                (here[cell] ??= new List<int>(3)).Add(now[i]);
                foreach (var link in nodes[i].Out)
                {
                    if (now[link.To] < 0) continue;
                    to.Add(now[link.To]);
                    cost.Add(link.Cost);
                    way.Add(link.Way);
                }
            }
            _first[count] = to.Count;
            (_to, _cost, _way) = (to.ToArray(), cost.ToArray(), way.ToArray());
            _here = new int[here.Length][];
            for (int i = 0; i < here.Length; i++) _here[i] = here[i]?.ToArray() ?? Array.Empty<int>();
            _sofar = new float[count];
            _guess = new float[count];
            _from = new int[count];
            _stamp = new int[count];
            _heap = new int[count + 1];
            _slot = new int[count];
            _by = new Way[count];
            _trail = new int[count];
        }

        // ---------- Asking ----------

        /// <summary>The way between two places, ending there. Empty if there's none. Reuses `into`, so nothing is made each time.</summary>
        public void Find(Vector3 from, Vector3 to, List<Step> into)
        {
            into.Clear();
            int start = Closest(from), end = Closest(to);
            if (start < 0 || end < 0 || !Search(start, end)) return;
            int count = 0;
            for (int i = end; i != start; i = _from[i]) _trail[count++] = i;
            _trail[count] = start;

            // Straight lines where the ground allows it, rather than from place to place.
            var here = from;
            bool stands = MathF.Abs(_at[start].Y - from.Y) < 0.5f;
            if (!stands || !Straight(from, _at[start])) into.Add(new Step { At = here = _at[start] });
            int at = count;
            while (at > 0)
            {
                int next = at - 1;
                if (_by[_trail[next]] != Way.Walk)
                {
                    // Jumps and drops start from exactly where they were worked out.
                    if (Flat(here, _at[_trail[at]]) > 0.1f) into.Add(new Step { At = _at[_trail[at]] });
                    into.Add(new Step { At = here = _at[_trail[next]], Jump = _by[_trail[next]] == Way.Jump });
                    at = next;
                    continue;
                }
                int far = next;
                while (far > 0 && at - far < 14 && _by[_trail[far - 1]] == Way.Walk && Straight(here, _at[_trail[far - 1]])) far--;
                into.Add(new Step { At = here = _at[_trail[far]] });
                at = far;
            }
            var last = _at[end];
            if (Flat(last, to) < 1.6f && MathF.Abs(last.Y - to.Y) < 0.6f)
            {
                if (into.Count > 0 && !into[into.Count - 1].Jump && Flat(last, to) < 0.75f) into[into.Count - 1] = new Step { At = to };
                else into.Add(new Step { At = to });
            }
        }

        /// <summary>Somewhere to wander to.</summary>
        public Vector3 Anywhere(Rng rng) => _at.Length == 0 ? Vector3.Zero : _at[rng.NextInt(_at.Length)];

        /// <summary>The closest place to stand, for someone in the air or up on something.</summary>
        public Vector3 Nearest(Vector3 to)
        {
            int at = Closest(to);
            return at < 0 ? to : _at[at];
        }

        /// <summary>Is there solid ground all along a straight line between two places, with nothing in the way and no drop beside it?</summary>
        public bool Straight(Vector3 from, Vector3 to)
        {
            if (!Walk(from, to, out _)) return false;
            var way = new Vector2(to.X - from.X, to.Z - from.Z);
            float far = way.Length();
            if (far < 0.01f) return true;
            var side = new Vector3(-way.Y, 0, way.X) * (Lane / far);
            return Walk(from + side, to + side, out _) && Walk(from - side, to - side, out _);
        }

        /// <summary>Solid ground within a step or so below here? For bots to look before they sidestep.</summary>
        public bool Ground(Vector3 at, float below = 1) => Floor(at.X, at.Z, at.Y + StepUp, 0.05f) is float y && y > at.Y - below;

        private static float Flat(Vector3 a, Vector3 b) => MathF.Sqrt((a.X - b.X) * (a.X - b.X) + (a.Z - b.Z) * (a.Z - b.Z));

        private int Closest(Vector3 to)
        {
            int cx = Math.Clamp((int)(to.X - _x), 0, _wide - 1), cz = Math.Clamp((int)(to.Z - _z), 0, _long - 1), best = -1, most = Math.Max(_wide, _long);
            float least = float.MaxValue;
            for (int ring = 0; ring < most; ring++)
            {
                if (best >= 0 && ring > 3 && (ring - 1) * (ring - 1) > least) break;
                for (int z = cz - ring; z <= cz + ring; z++)
                    for (int x = cx - ring; x <= cx + ring; x += Math.Abs(z - cz) == ring || ring == 0 ? 1 : ring * 2)
                    {
                        if (x < 0 || z < 0 || x >= _wide || z >= _long) continue;
                        foreach (int i in _here[x + z * _wide])
                        {
                            var p = _at[i];
                            float up = p.Y - to.Y, away = (p.X - to.X) * (p.X - to.X) + (p.Z - to.Z) * (p.Z - to.Z) + (up > 0.4f ? 9 * up * up + 4 : up < -0.4f ? up * up : 0);
                            if (away >= least || away > 9 && best >= 0 && away >= least) continue;
                            if (away < 6 && MathF.Abs(up) < 0.4f && !Walk(to, p, out _)) away += 6; // the other side of a wall
                            if (away >= least) continue;
                            least = away;
                            best = i;
                        }
                    }
            }
            return best;
        }

        // ---------- A* ----------

        private bool Search(int start, int end)
        {
            _search++;
            _size = 0;
            _stamp[start] = _search;
            _sofar[start] = 0;
            _guess[start] = Vector3.Distance(_at[start], _at[end]);
            Push(start);
            while (_size > 0)
            {
                int i = Pop();
                if (i == end) return true;
                for (int k = _first[i]; k < _first[i + 1]; k++)
                {
                    int j = _to[k];
                    float cost = _sofar[i] + _cost[k];
                    bool seen = _stamp[j] == _search;
                    if (seen && cost >= _sofar[j]) continue;
                    _stamp[j] = _search;
                    _sofar[j] = cost;
                    _from[j] = i;
                    _by[j] = _way[k];
                    _guess[j] = cost + Vector3.Distance(_at[j], _at[end]);
                    if (seen && _slot[j] > 0) Up(_slot[j]);
                    else Push(j);
                }
            }
            return false;
        }

        private void Push(int i)
        {
            _heap[++_size] = i;
            _slot[i] = _size;
            Up(_size);
        }

        private int Pop()
        {
            int top = _heap[1], last = _heap[_size--];
            _slot[top] = 0;
            if (_size == 0) return top;
            int at = 1;
            while (at * 2 <= _size)
            {
                int child = at * 2;
                if (child < _size && _guess[_heap[child + 1]] < _guess[_heap[child]]) child++;
                if (_guess[_heap[child]] >= _guess[last]) break;
                _slot[_heap[at] = _heap[child]] = at;
                at = child;
            }
            _slot[_heap[at] = last] = at;
            return top;
        }

        private void Up(int at)
        {
            int i = _heap[at];
            while (at > 1 && _guess[_heap[at / 2]] > _guess[i])
            {
                _slot[_heap[at] = _heap[at / 2]] = at;
                at /= 2;
            }
            _slot[_heap[at] = i] = at;
        }

        // ---------- Working it out ----------

        private int Cell(float x, float z) => Math.Clamp((int)(x - _x), 0, _wide - 1) + Math.Clamp((int)(z - _z), 0, _long - 1) * _wide;

        private int[][] Sort()
        {
            var near = new List<int>[_wide * _long];
            for (int i = 0; i < _boxes.Length; i++)
            {
                var b = _boxes[i];
                const float more = 0.5f;
                int x1 = Math.Min(_wide - 1, (int)(b.X1 + more - _x)), z1 = Math.Min(_long - 1, (int)(b.Z1 + more - _z));
                for (int z = Math.Max(0, (int)(b.Z0 - more - _z)); z <= z1; z++)
                    for (int x = Math.Max(0, (int)(b.X0 - more - _x)); x <= x1; x++) (near[x + z * _wide] ??= new List<int>(6)).Add(i);
            }
            var all = new int[near.Length][];
            for (int i = 0; i < all.Length; i++) all[i] = near[i]?.ToArray() ?? Array.Empty<int>();
            return all;
        }

        /// <summary>The highest top under a place that's no higher than `under`, or null over nothing.</summary>
        private float? Floor(float x, float z, float under, float grow = 0)
        {
            float best = _lava;
            foreach (int i in _near[Cell(x, z)])
            {
                ref readonly var b = ref _boxes[i];
                if (b.Top > under || b.Top <= best || x < b.X0 - grow || x > b.X1 + grow || z < b.Z0 - grow || z > b.Z1 + grow) continue;
                best = b.Top;
            }
            return best > _lava ? best : (float?)null;
        }

        /// <summary>Nothing solid between these heights, with room for a runner's shoulders?</summary>
        private bool Free(float x, float z, float low, float high, float wide = Wide)
        {
            foreach (int i in _near[Cell(x, z)])
            {
                ref readonly var b = ref _boxes[i];
                if (b.Top > low && b.Low < high && x > b.X0 - wide && x < b.X1 + wide && z > b.Z0 - wide && z < b.Z1 + wide) return false;
            }
            return true;
        }

        /// <summary>Walks a straight line the way RunnerBody does, up and down steps. edge says whether there's a drop close by.</summary>
        private bool Walk(Vector3 from, Vector3 to, out bool edge)
        {
            edge = false;
            float far = Flat(from, to), y = from.Y;
            int parts = Math.Max(1, (int)MathF.Ceiling(far / 0.18f));
            for (int i = 0; i <= parts; i++)
            {
                float t = (float)i / parts, x = from.X + (to.X - from.X) * t, z = from.Z + (to.Z - from.Z) * t;
                if (!(Floor(x, z, y + StepUp, i == 0 ? 0.1f : 0) is float ground) || ground < y - StepUp && i > 0) return false;
                y = ground;
                if (!Free(x, z, y + StepUp, y + Tall, 0.3f)) return false;
            }
            return MathF.Abs(y - to.Y) < 0.1f;
        }

        /// <summary>Every place to stand, one or more to a square metre.</summary>
        private List<Node> Stand(out List<int>[] cells)
        {
            var nodes = new List<Node>(2048);
            cells = new List<int>[_wide * _long];
            var tops = new List<float>(8);
            for (int cz = 0; cz < _long; cz++)
                for (int cx = 0; cx < _wide; cx++)
                {
                    int cell = cx + cz * _wide;
                    float x = _x + (cx + 0.5f) * Space, z = _z + (cz + 0.5f) * Space;
                    tops.Clear();
                    foreach (int i in _near[cell])
                    {
                        var b = _boxes[i];
                        if (b.Top <= _lava || x < b.X0 || x > b.X1 || z < b.Z0 || z > b.Z1 || tops.Contains(b.Top)) continue;
                        tops.Add(b.Top);
                    }
                    foreach (float y in tops)
                    {
                        if (!Free(x, z, y + StepUp, y + Tall)) continue;
                        // Feet on something all round, and no deep drop just past them.
                        bool stands = true, edge = false;
                        for (int k = 0; k < 8 && stands; k++)
                        {
                            float a = k * MathF.PI / 4, dx = MathF.Cos(a), dz = MathF.Sin(a);
                            float? close = Floor(x + dx * 0.3f, z + dz * 0.3f, y + 0.6f), further = Floor(x + dx * 0.95f, z + dz * 0.95f, y + 0.6f);
                            stands = close > y - 0.6f;
                            edge |= !(further > y - 3.5f);
                        }
                        if (!stands) continue;
                        (cells[cell] ??= new List<int>(3)).Add(nodes.Count);
                        nodes.Add(new Node { At = new Vector3(x, y, z), Edge = edge });
                    }
                }
            return nodes;
        }

        private static readonly (int X, int Z)[] Ways = MakeWays();

        private static (int, int)[] MakeWays()
        {
            var ways = new List<(int, int)>();
            for (int z = -5; z <= 5; z++)
                for (int x = -5; x <= 5; x++)
                    if (x * x + z * z <= 25 && (x != 0 || z != 0)) ways.Add((x, z));
            ways.Sort((a, b) => (a.Item1 * a.Item1 + a.Item2 * a.Item2).CompareTo(b.Item1 * b.Item1 + b.Item2 * b.Item2));
            return ways.ToArray();
        }

        private void Link(List<Node> nodes, List<int>[] cells)
        {
            for (int i = 0; i < nodes.Count; i++)
            {
                var a = nodes[i];
                int cx = (int)(a.At.X - _x), cz = (int)(a.At.Z - _z), open = 0;
                foreach (var (dx, dz) in Ways)
                {
                    int x = cx + dx, z = cz + dz;
                    bool next = Math.Abs(dx) <= 1 && Math.Abs(dz) <= 1;
                    if (!next && open == 0) break; // walkable all round, so there's nothing to jump
                    if (x < 0 || z < 0 || x >= _wide || z >= _long || cells[x + z * _wide] == null)
                    {
                        if (next) open++;
                        continue;
                    }
                    bool walks = false;
                    foreach (int j in cells[x + z * _wide])
                    {
                        var b = nodes[j];
                        float up = b.At.Y - a.At.Y, far = Flat(a.At, b.At);
                        if (next && MathF.Abs(up) < 1 && Walk(a.At, b.At, out _))
                        {
                            walks = true;
                            a.Out.Add((j, far * (b.Edge ? 1.7f : 1) + MathF.Abs(up) * 0.4f, Way.Walk));
                        }
                    }
                    if (walks) continue;
                    if (next) open++;
                    foreach (int j in cells[x + z * _wide])
                    {
                        var b = nodes[j];
                        float up = b.At.Y - a.At.Y, far = Flat(a.At, b.At);
                        if (up < -0.5f && up > -MostDrop && far <= FarDrop && Drops(a.At, b.At)) a.Out.Add((j, far * 1.1f + 1.5f, Way.Drop));
                        else if (up > -3 && up <= Climb && far <= (up > HopUp ? FarClimb : up > 0.4f ? FarUp : FarFlat) && Jumps(a.At, b.At) && !(far < 3 && MathF.Abs(up) < 0.3f && Walk(a.At, b.At, out _)))
                            a.Out.Add((j, far + (up > HopUp ? 6 : 3) + (b.Edge ? 1.5f : 0), Way.Jump));
                    }
                }
            }
        }

        /// <summary>Off the edge and down with nothing in the way, and no thin ledge to land on first.</summary>
        private bool Drops(Vector3 from, Vector3 to)
        {
            float far = Flat(from, to), left = -1;
            int parts = (int)MathF.Ceiling(far / 0.2f);
            for (int i = 1; i <= parts; i++)
            {
                float t = (float)i / parts, x = from.X + (to.X - from.X) * t, z = from.Z + (to.Z - from.Z) * t;
                if (left < 0)
                {
                    if (!Free(x, z, from.Y + StepUp, from.Y + Head)) return false;
                    if (Floor(x, z, from.Y + StepUp) is float ground && ground > from.Y - StepUp) continue;
                    left = far * t;
                }
                if (!Free(x, z, far * t < left + Wide ? from.Y + StepUp : to.Y + StepUp, from.Y + Head, 0.2f)) return false;
            }
            // Falling takes time, and they shouldn't fly past.
            return left >= 0 && far - left >= 0.4f;
        }

        /// <summary>Over a gap, or up onto something.</summary>
        private bool Jumps(Vector3 from, Vector3 to)
        {
            float up = to.Y - from.Y, far = Flat(from, to), over = MathF.Max(from.Y, to.Y) + StepUp, head = MathF.Min(from.Y + Rise, MathF.Max(from.Y, to.Y) + 0.9f) + Tall;
            if (!Free(from.X, from.Z, from.Y + StepUp, head)) return false;
            int parts = (int)MathF.Ceiling(far / 0.2f);
            bool gap = false;
            float edge = -1, left = -1;
            for (int i = 1; i <= parts; i++)
            {
                float t = (float)i / parts, x = from.X + (to.X - from.X) * t, z = from.Z + (to.Z - from.Z) * t;
                float? ground = Floor(x, z, over);
                bool there = ground > to.Y - StepUp;
                if (there && edge < 0 && MathF.Abs(up) > 0.3f) edge = far * t;
                gap |= !(ground > from.Y - StepUp);
                if (!Free(x, z, over, head)) return false;
                // Going down or across, the whole way under the jump has to be open too: no floor to land on instead.
                if (gap && left < 0) left = far * t;
                if (gap && up < StepUp && far * t > left + Wide && !Free(x, z, to.Y + StepUp, over, 0.25f)) return false;
                // Anything between that's higher than the feet will be is in the way.
                if (!there && !Free(x, z, from.Y + MathF.Min(1.1f, t * 5), over, 0.3f) && up < 1) return false;
            }
            if (up < StepUp && !Free(to.X, to.Z, to.Y + StepUp, over)) return false; // that's under a floor
            if (up > HopUp) return edge > 0 && Face(from, to);
            return gap || up > StepUp || up < -StepUp;
        }

        /// <summary>To climb, they have to meet the ledge fairly square on.</summary>
        private static bool Face(Vector3 from, Vector3 to) => MathF.Min(MathF.Abs(from.X - to.X), MathF.Abs(from.Z - to.Z)) < 0.6f;

        /// <summary>Only what can be reached from a spawn and left again.</summary>
        private bool[] Keep(List<Node> nodes, ArenaMap map)
        {
            var back = new List<int>[nodes.Count];
            for (int i = 0; i < nodes.Count; i++)
                foreach (var link in nodes[i].Out) (back[link.To] ??= new List<int>(8)).Add(i);
            var best = new bool[nodes.Count];
            int most = 0;
            foreach (var spawn in map.Spawns)
            {
                int start = -1;
                float least = 4;
                for (int i = 0; i < nodes.Count; i++)
                {
                    float away = Vector3.DistanceSquared(nodes[i].At, spawn.At);
                    if (away < least) (least, start) = (away, i);
                }
                if (start < 0 || best[start]) continue;
                var there = Flood(nodes.Count, start, (i, add) => { foreach (var link in nodes[i].Out) add(link.To); });
                var home = Flood(nodes.Count, start, (i, add) => { if (back[i] != null) foreach (int j in back[i]) add(j); });
                int count = 0;
                for (int i = 0; i < there.Length; i++) if (there[i] &= home[i]) count++;
                if (count > most) (most, best) = (count, there);
            }
            return best;
        }

        private static bool[] Flood(int count, int start, Action<int, Action<int>> each)
        {
            var seen = new bool[count];
            var left = new Stack<int>();
            void Add(int i)
            {
                if (seen[i]) return;
                seen[i] = true;
                left.Push(i);
            }
            Add(start);
            Action<int> add = Add;
            while (left.Count > 0) each(left.Pop(), add);
            return seen;
        }
    }
}
