using System;
using System.Collections.Generic;
using System.Globalization;
using FootRace.Core;
using UnityEngine;

namespace FootRace
{
    /// <summary>Draws a course and its moving parts.</summary>
    public sealed class CourseView : MonoBehaviour
    {
        private const float ArchScale = CourseBuilder.CheckpointWidth / 10; // the arch model is made for a 10 m platform
        private const float BladeSpeed = 14 * Mathf.Rad2Deg;
        private const float HideArch = 10; // so the start arch doesn't block the camera
        private const float BoxOutlined = 30; // further off, the outlines would be clutter
        internal const float BoxUp = 0.35f, BoxSpin = 1.5f * Mathf.Rad2Deg;
        private const float FallTime = 1.2f, Fall = 12, LastSlab = 0.15f; // seconds, half of gravity, and how long some slabs hang on
        private const int SlabsEachFrame = 3; // made while it shakes, so there's no stutter when it falls
        private const float TooFar = 420;     // the camera sees 400 metres
        private const float TrapsMove = 220;  // further off, nobody can tell
        private const float Squash = 0.45f;   // seconds a toadstool wobbles

        public ModelLibrary Library;

        private sealed class Piece
        {
            public Block Block;
            public Transform Body, Whole, Hammer, Blades, Box;
            public Transform[] Slabs; // from when someone first stands on it
            public ModelLibrary.Piece[] Shapes;
            public int Made;
            public bool Falling;
            public bool Outlined;
            public readonly List<TrapView> Traps = new List<TrapView>();
            public Transform[] Arrows; // along a belt
            public float Sprung = 9;   // seconds since someone bounced on it
        }

        private readonly List<Piece> _moving = new List<Piece>();
        private readonly List<DogView> _dogs = new List<DogView>();
        private Transform _root, _startArch;
        private CourseRun _run;

        /// <summary>What belongs to this course and goes when the next one is shown.</summary>
        public Transform Root => _root;

        public void Show(Course course, CourseRun run, DogYard yard)
        {
            if (_root) Destroy(_root.gameObject);
            _moving.Clear();
            _dogs.Clear();
            _run = run;
            _root = new GameObject("Course").transform;
            _root.SetParent(transform, false);
            var bottoms = new Dictionary<Block, float>();
            foreach (var block in run.Blocks)
            {
                Add(block);
                if ((block.Is == null || !block.Isnt(TrapKind.Belt) || !block.Isnt(TrapKind.Ice) || !block.Isnt(TrapKind.Bounce)) && block.Kind != PlatformKind.Wall && block.Kind != PlatformKind.Sliding && block.Kind != PlatformKind.Crumbling) bottoms[block] = Bottom(_root.GetChild(_root.childCount - 1).GetChild(0));
            }
            var cave = new GameObject("Cave").AddComponent<Cave>();
            cave.transform.SetParent(_root, false);
            cave.Build(run, Library, bottoms);
            foreach (var d in course.Decor) Library.Put(d.Model, _root, ToUnity(d.Position), d.Turn, d.Scale);
            _startArch = Library.Put("start_arch", _root, ToUnity(course.Platforms[0].Top), 0, ArchScale);
            Library.Put("finish_arch", _root, ToUnity(course.Platforms[course.Platforms.Count - 1].Top), 0, ArchScale);
            foreach (var pack in yard.Packs)
                foreach (var dog in pack.Dogs) _dogs.Add(new DogView(dog, Library, _root));
        }

        private void Add(Block block)
        {
            var plan = block.Plan;
            var body = new GameObject(plan.Kind.ToString()).transform;
            body.SetParent(_root, false);
            body.localPosition = ToUnity(plan.Top);
            var piece = new Piece { Block = block, Body = body, Whole = Library.Put(ModelName(block), body, Vector3.zero) };
            switch (plan.Kind)
            {
                case PlatformKind.Hammer:
                {
                    float size = Hazards.HammerScale(plan.Width);
                    Library.Put("hammer_frame", body, Vector3.zero, 0, size);
                    piece.Hammer = Library.Put("hammer", body, Vector3.up * (Hazards.HammerPivotHeight * size), 0, size);
                    break;
                }
                case PlatformKind.Fan:
                {
                    float size = Hazards.FanScale(plan.Length), x = -(plan.Width / 2 + 0.7f * size); // on the left, blowing right
                    Library.Put("fan_body", body, new Vector3(x, -0.2f, 0), 90, size);
                    piece.Blades = Library.Put("fan_blades", body, new Vector3(x, 1.25f * size - 0.2f, 0), 90, size);
                    break;
                }
                case PlatformKind.Dogs:
                    Kennels(body, plan.Width, plan.Length);
                    break;
            }
            if (plan.IsCheckpoint) Library.Put("checkpoint_flag", body, Vector3.left * (plan.Width / 2 - 1), 0, 2);
            if (plan.HasItem) piece.Box = Library.Put("item_box", body, Vector3.up * BoxUp);
            foreach (var t in block.Dangers) piece.Traps.Add(new TrapView(t, Library, body, block.Dangers.Find(o => o.Kind == t.Kind && o.At.X == t.At.X && o.At.Z == t.At.Z) == t));
            if (!block.Isnt(TrapKind.Belt)) Arrows(piece);
            if (block.Is != null && block.Is.Moves || !block.Isnt(TrapKind.Blink)) Path(block);
            if (piece.Traps.Count > 0 || block.Is != null || piece.Box || piece.Hammer || piece.Blades || plan.Kind == PlatformKind.Sliding || plan.Kind == PlatformKind.Crumbling) _moving.Add(piece);
        }

        private const float ArrowGap = 2.6f;

        /// <summary>Chevrons that ride along a belt the way it goes, as fast as it goes.</summary>
        private void Arrows(Piece piece)
        {
            var t = piece.Block.Is;
            bool across = Mathf.Abs(t.A) > Mathf.Abs(t.B);
            float wide = piece.Block.Plan.Width, longer = piece.Block.Plan.Length;
            int along = Mathf.Max(1, Mathf.FloorToInt((across ? wide : longer) / ArrowGap)), rows = Mathf.Max(1, Mathf.FloorToInt((across ? longer : wide) / 4));
            piece.Arrows = new Transform[along * rows];
            for (int i = 0; i < piece.Arrows.Length; i++) piece.Arrows[i] = Library.Put("belt_arrow", piece.Body, Vector3.zero, Mathf.Atan2(t.A, t.B) * Mathf.Rad2Deg);
        }

        private static void Ride(Piece piece, double now)
        {
            var t = piece.Block.Is;
            bool across = Mathf.Abs(t.A) > Mathf.Abs(t.B);
            float span = (across ? piece.Block.Plan.Width : piece.Block.Plan.Length) - 0.9f, side = across ? piece.Block.Plan.Length : piece.Block.Plan.Width, speed = across ? t.A : t.B;
            int rows = Mathf.Max(1, Mathf.FloorToInt(side / 4)), along = piece.Arrows.Length / rows;
            for (int i = 0; i < piece.Arrows.Length; i++)
            {
                float at = (float)(((i / rows / (double)along * span + now * speed) % span + span) % span), off = ((i % rows + 0.5f) / rows - 0.5f) * side;
                piece.Arrows[i].localPosition = across ? new Vector3(at - span / 2, 0, off) : new Vector3(off, 0, at - span / 2);
                piece.Arrows[i].localScale = Vector3.one * Mathf.Clamp01(Mathf.Min(at, span - at) / 0.5f); // they come up from under one end and go down at the other
            }
        }

        /// <summary>A faint line where a moving platform goes, or round where one comes and goes, so it can be read from afar.</summary>
        private void Path(Block block)
        {
            var t = block.Is;
            bool round = t.Kind == TrapKind.Wheel, blink = t.Kind == TrapKind.Blink;
            if (round && t.B != 0) return; // they share one
            var points = new List<Vector3>();
            float w = block.Plan.Width / 2, l = block.Plan.Length / 2;
            if (blink) points.AddRange(new[] { new Vector3(-w, 0, -l), new Vector3(-w, 0, l), new Vector3(w, 0, l), new Vector3(w, 0, -l) });
            else if (round) for (int i = 0; i < 40; i++) points.Add(new Vector3(Mathf.Cos(i * Mathf.PI / 20), Mathf.Sin(i * Mathf.PI / 20)) * t.A);
            else points.AddRange(new[] { new Vector3(w + 0.3f, -t.A / 2, 0), new Vector3(w + 0.3f, t.A / 2, 0), new Vector3(-w - 0.3f, t.A / 2, 0), new Vector3(-w - 0.3f, -t.A / 2, 0) });
            var line = Library.Line(ModelLibrary.Colour(blink ? "#8ff0ff" : "#ffd98a", 0.4f), 0.07f, _root, points.Count, true);
            line.transform.localPosition = ToUnity(block.Plan.Top) + Vector3.down * 0.15f;
            line.SetPositions(points.ToArray());
        }

        /// <summary>Someone was sprung off this one.</summary>
        public void Sprang(Block from)
        {
            foreach (var piece in _moving) if (piece.Block == from) piece.Sprung = 0;
        }

        private static float Bottom(Transform model)
        {
            float low = float.MaxValue;
            foreach (var part in model.GetComponentsInChildren<Renderer>()) low = Mathf.Min(low, part.bounds.min.y);
            return low;
        }

        private static string ModelName(Block block)
        {
            var p = block.Plan;
            string size = FormattableString.Invariant($"{p.Width}x{p.Length}");
            if (block.Is != null) return block.Is.Kind.ToString().ToLowerInvariant() + "_" + size;
            switch (p.Kind)
            {
                case PlatformKind.Wall: return $"wall_{size}x{p.Height.ToString(CultureInfo.InvariantCulture)}";
                case PlatformKind.Crumbling: return "crumbling_" + size;
                case PlatformKind.Sliding: return "sliding_" + size;
                case PlatformKind.Dogs: return (p.Cave ? "den_" : "dogs_") + size;
                default: return (p.Cave ? "rock_" : "grass_") + size;
            }
        }

        /// <summary>Kennels down both sides, with their doors facing in. They don't block runners.</summary>
        private void Kennels(Transform body, float width, float length)
        {
            if (width < 12 || length < 10) return;
            int count = Mathf.Max(1, Mathf.FloorToInt(length / 12));
            foreach (int side in new[] { -1, 1 })
                for (int i = 0; i < count; i++)
                    Library.Put("kennel", body, new Vector3(side * (width / 2 - 1.5f), 0, ((i + 0.5f) / count - 0.5f) * (length - 6) - side), -90 * side);
        }

        /// <summary>Call before each tick, so dogs can be drawn between where they were and where they are.</summary>
        public void Remember()
        {
            foreach (var dog in _dogs) dog.Remember();
        }

        /// <summary>part is how far it is from the last tick to the next, 0 to 1.</summary>
        public void Draw(float part, float dt, Vector3 camera)
        {
            double now = _run.Time - CourseRun.Tick * (1 - part);
            foreach (var piece in _moving)
            {
                var b = piece.Block;
                if (Mathf.Abs(b.Plan.Top.Z - camera.z) > TooFar) continue;
                if (piece.Box)
                {
                    piece.Box.gameObject.SetActive(b.HasBox);
                    piece.Box.Rotate(0, BoxSpin * dt, 0);
                    bool near = Vector3.Distance(piece.Box.position, camera) < BoxOutlined;
                    if (near != piece.Outlined) Outlines.Set(piece.Box, (piece.Outlined = near) ? Outlines.Pickup : null);
                }
                if (Mathf.Abs(b.Plan.Top.Z - camera.z) < TrapsMove)
                {
                    foreach (var t in piece.Traps) t.Draw(now, dt);
                    if (b.Is != null) Special(piece, now, part, dt);
                }
                switch (b.Kind)
                {
                    case PlatformKind.Sliding:
                        piece.Body.localPosition = new Vector3((float)(b.X - b.Moved * (1 - part)), b.Plan.Top.Y, b.Plan.Top.Z);
                        break;
                    case PlatformKind.Crumbling:
                        float shake = b.IsGone || b.Stood <= 0 ? 0 : Mathf.Sin((float)b.Stood * 70) * 0.03f;
                        piece.Body.localPosition = ToUnity(b.Plan.Top) + Vector3.up * shake;
                        piece.Whole.gameObject.SetActive(!b.IsGone);
                        if (b.Stood > 0) MakeSlabs(piece, b.IsGone);
                        if (b.IsGone || piece.Falling) Crumble(piece, (float)(b.Gone - CourseRun.Tick * (1 - part)));
                        break;
                    case PlatformKind.Hammer:
                        piece.Hammer.localRotation = Quaternion.Euler(0, 0, (float)Hazards.HammerSwing(now, b.Phase, b.Plan.Width) * Mathf.Rad2Deg);
                        break;
                    case PlatformKind.Fan:
                        piece.Blades.Rotate(0, 0, BladeSpeed * dt, Space.Self);
                        break;
                }
            }
            foreach (var dog in _dogs) dog.Draw(part, dt);
            _startArch.gameObject.SetActive(Mathf.Abs(camera.z - _startArch.position.z) > HideArch);
        }

        private void Special(Piece piece, double now, float part, float dt)
        {
            var b = piece.Block;
            switch (b.Is.Kind)
            {
                case TrapKind.Lift: case TrapKind.Wheel:
                    piece.Body.localPosition = ToUnity(b.Plan.Top + Traps.Offset(b.Is, now));
                    break;
                case TrapKind.Blink:
                    bool there = Traps.IsThere(b.Is, now);
                    float came = Traps.Phase(b.Is, now) * b.Is.Period, going = there ? Traps.Warns(b.Is, now) : 0;
                    if (piece.Whole.gameObject.activeSelf != there) piece.Whole.gameObject.SetActive(there);
                    // It pops in, and quivers and sinks a little before it goes.
                    float size = Mathf.Lerp(0.6f, 1, came / 0.12f) * (1 - 0.1f * going);
                    piece.Whole.localScale = new Vector3(size, 1, size);
                    piece.Whole.localPosition = new Vector3(0, going > 0 ? Mathf.Sin((float)(now % 100) * 80) * 0.05f * going : 0, 0);
                    break;
                case TrapKind.Glass:
                    piece.Whole.gameObject.SetActive(!b.IsGone);
                    if (b.IsGone) MakeSlabs(piece, true);
                    if (b.IsGone || piece.Falling) Crumble(piece, (float)(b.Gone - CourseRun.Tick * (1 - part)));
                    break;
                case TrapKind.Belt:
                    Ride(piece, now);
                    break;
                case TrapKind.Bounce:
                    if (piece.Sprung > Squash) break;
                    piece.Sprung += dt;
                    float press = piece.Sprung > Squash ? 0 : Mathf.Cos(piece.Sprung * 28) * Mathf.Exp(-7 * piece.Sprung) * 0.45f;
                    piece.Whole.localScale = new Vector3(1 + press * 0.3f, 1 - press, 1 + press * 0.3f);
                    break;
            }
        }

        private void MakeSlabs(Piece piece, bool all)
        {
            if (piece.Slabs == null)
            {
                piece.Shapes = Library.Pieces(ModelName(piece.Block));
                piece.Slabs = new Transform[piece.Shapes.Length];
            }
            for (int n = 0; piece.Made < piece.Slabs.Length && (all || n < SlabsEachFrame); n++, piece.Made++)
                piece.Slabs[piece.Made] = ModelLibrary.PutPiece(piece.Shapes[piece.Made], piece.Body);
        }

        /// <summary>Each slab lets go at its own moment, then drops, drifts outwards and turns. It only goes by the time, so everyone sees the same.</summary>
        private void Crumble(Piece piece, float time)
        {
            bool falling = piece.Block.IsGone && time < FallTime, changed = falling != piece.Falling;
            piece.Falling = falling;
            if (!falling && !changed) return;
            for (int i = 0; i < piece.Slabs.Length; i++)
            {
                var slab = piece.Slabs[i];
                if (changed) slab.gameObject.SetActive(falling);
                if (!falling) continue;
                float luck = Mathf.Repeat(i * 0.618f, 1), t = Mathf.Max(0, time - luck * LastSlab);
                var place = piece.Shapes[i].Middle;
                var away = new Vector3(place.x, 0, place.z).normalized;
                slab.localPosition = place + away * (t * (0.6f + luck)) + Vector3.down * (Fall * t * t);
                slab.localRotation = Quaternion.AngleAxis(t * (60 + 110 * luck), new Vector3(away.z, (luck - 0.5f) * 0.6f, -away.x));
            }
        }

        public static Vector3 ToUnity(System.Numerics.Vector3 v) => new Vector3(v.X, v.Y, v.Z);
    }
}
