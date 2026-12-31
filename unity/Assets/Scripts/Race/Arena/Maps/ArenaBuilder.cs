using System;
using System.Numerics;

namespace FootRace
{
    /// <summary>Short ways to write a map down. Places are x and z of the middle, and heights are of the top.</summary>
    public sealed class ArenaBuilder
    {
        public const float Riser = 0.28f; // runners step up less than 0.3
        public const float Tread = 0.55f;
        public const float Cover = 1.1f;  // high enough to hide behind, low enough to shoot over

        public readonly ArenaMap Map;
        public ArenaBuilder(ArenaMap map) { Map = map; }

        /// <summary>A solid thing standing on something at `from` metres.</summary>
        public ArenaBox Solid(string look, float x, float z, float width, float length, float top, float from = 0)
        {
            var box = new ArenaBox { Look = look, Top = new Vector3(x, top, z), Width = width, Length = length, Height = top - from };
            Map.Boxes.Add(box);
            return box;
        }

        /// <summary>The same from its corners, for floors and walls that have to meet.</summary>
        public ArenaBox Span(string look, float x0, float z0, float x1, float z1, float top, float from = 0) =>
            Solid(look, (x0 + x1) / 2, (z0 + z1) / 2, x1 - x0, z1 - z0, top, from);

        /// <summary>A deck or balcony with room underneath.</summary>
        public ArenaBox Slab(string look, float x0, float z0, float x1, float z1, float top, float thick = 0.4f) => Span(look, x0, z0, x1, z1, top, top - thick);

        /// <summary>A wall to run along. It's always the same orange, so it's known at a glance.</summary>
        public ArenaBox Run(float x0, float z0, float x1, float z1, float top, float from = 0)
        {
            var wall = Span("run", x0, z0, x1, z1, top, from);
            wall.WallRun = true;
            return wall;
        }

        /// <summary>
        /// Steps up from `from` to a floor at `to`, which is the last step and isn't made here. (x, z) is the middle of the edge where they meet that floor,
        /// and (wayX, wayZ) the way up, one of the four along the axes. `deep` is how far they go down below `from`, over a drop.
        /// </summary>
        public void Stairs(string look, float x, float z, int wayX, int wayZ, float width, float from, float to, float deep = 0)
        {
            int rises = (int)Math.Ceiling((to - from) / Riser - 0.001);
            for (int i = 1; i < rises; i++)
            {
                float back = (rises - i - 0.5f) * Tread, top = from + (to - from) * i / rises;
                Solid(look, x - wayX * back, z - wayZ * back, wayX != 0 ? Tread : width, wayZ != 0 ? Tread : width, top, from - deep);
            }
        }

        /// <summary>
        /// Something holding up a deck whose top is at `deck`. It goes up through it, to just under the top: a ledge with a floor right over it
        /// would catch whoever jumps up there and leave them hanging.
        /// </summary>
        public ArenaBox Post(string look, float x, float z, float width, float length, float deck, float from = 0) => Solid(look, x, z, width, length, deck - 0.02f, from);

        /// <summary>A low wall along an edge, to shoot over.</summary>
        public ArenaBox Rail(string look, float x0, float z0, float x1, float z1, float floor, float thick = 0.22f, float high = Cover)
        {
            bool alongX = Math.Abs(x1 - x0) > Math.Abs(z1 - z0);
            return Solid(look, (x0 + x1) / 2, (z0 + z1) / 2, alongX ? Math.Abs(x1 - x0) : thick, alongX ? thick : Math.Abs(z1 - z0), floor + high, floor);
        }

        /// <summary>Whatever `half` makes, and the same again turned half way round, for the other team.</summary>
        public void Twice(Action half)
        {
            int boxes = Map.Boxes.Count, spawns = Map.Spawns.Count, health = Map.HealthSpots.Count, guns = Map.GunSpots.Count;
            half();
            int end = Map.Boxes.Count;
            for (int i = boxes; i < end; i++)
            {
                var b = Map.Boxes[i];
                Map.Boxes.Add(new ArenaBox { Look = b.Look, Top = Round(b.Top), Width = b.Width, Length = b.Length, Height = b.Height, WallRun = b.WallRun });
            }
            end = Map.Spawns.Count;
            for (int i = spawns; i < end; i++)
            {
                var s = Map.Spawns[i];
                Map.Spawns.Add(new ArenaSpot { At = Round(s.At), Yaw = s.Yaw > 0 ? s.Yaw - MathF.PI : s.Yaw + MathF.PI, Team = s.Team == 0 ? 0 : 3 - s.Team });
            }
            end = Map.HealthSpots.Count;
            for (int i = health; i < end; i++) Map.HealthSpots.Add(Round(Map.HealthSpots[i]));
            end = Map.GunSpots.Count;
            for (int i = guns; i < end; i++) Map.GunSpots.Add(Round(Map.GunSpots[i]));
        }

        private static Vector3 Round(Vector3 v) => new Vector3(-v.X, v.Y, -v.Z);

        /// <summary>Somewhere to start, looking at (toX, toZ).</summary>
        public void Spawn(float x, float y, float z, float toX, float toZ, int team = 0) =>
            Map.Spawns.Add(new ArenaSpot { At = new Vector3(x, y, z), Yaw = MathF.Atan2(toX - x, toZ - z), Team = team });

        public void Health(float x, float y, float z) => Map.HealthSpots.Add(new Vector3(x, y, z));
        public void Gun(float x, float y, float z) => Map.GunSpots.Add(new Vector3(x, y, z));
    }
}
