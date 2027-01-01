using System;
using System.Collections.Generic;
using System.Numerics;

namespace FootRace.Core
{
    /// <summary>
    /// What a map can add to a platform. The first seven change the platform itself, and the rest are things on it that hurt.
    /// </summary>
    public enum TrapKind { Lift, Wheel, Blink, Glass, Belt, Ice, Bounce, Sweeper, Stomper, Saw, Spikes, Flame, Cannon, Boulder, Geyser, Ram, Laser }

    /// <summary>One trap as the map file has it: "trap kind x y z a b c d period shift", after the piece it belongs to.</summary>
    public sealed class TrapDef
    {
        public TrapKind Kind;
        /// <summary>From the middle of the platform's top.</summary>
        public Vector3 At;
        /// <summary>What these mean depends on the kind: see Traps.</summary>
        public float A, B, C, D;
        /// <summary>Seconds to go round once. Negative turns the other way.</summary>
        public float Period = 1;
        /// <summary>Seconds ahead of the race clock, so a row of them takes turns.</summary>
        public float Shift;

        public bool IsPlatform => Kind <= TrapKind.Bounce;
        public bool Moves => Kind == TrapKind.Lift || Kind == TrapKind.Wheel;
    }

    /// <summary>What a trap does to whoever it touches.</summary>
    public struct TrapHit
    {
        public float Damage;
        public Vector3 Knockback;
    }

    /// <summary>
    /// Where every trap is and whom it touches, only from the race's time. So, as with hammers, everyone sees the same and nothing is sent.
    /// The one exception is glass, which stays broken once anyone has trodden on a false one.
    /// </summary>
    public static class Traps
    {
        public const float Warning = 0.5f;         // seconds something shakes, glows or hisses before it can hurt
        public const float Out = 0.1f;             // seconds spikes, flames and geysers take to come out
        public const float ArmRadius = 0.16f, ArmFrom = 0.45f;
        public const float StompUp = 3.4f, StompFalls = 0.1f, StompStays = 0.45f, StompRises = 0.9f;
        public const float SpikeHeight = 0.8f, FlameRadius = 0.5f, BeamRadius = 0.08f;
        public const float RamHeight = 1.5f, RamOut = 0.14f, RamStays = 0.35f, RamBack = 0.8f;
        public const float IceGrip = 0.1f;         // share of the usual traction
        private const float RunnerRadius = 0.3f;

        /// <summary>How far round it is, 0 to 1.</summary>
        public static float Phase(TrapDef t, double time)
        {
            double at = (time + t.Shift) / t.Period;
            return (float)(at - Math.Floor(at));
        }

        // ---------- Platforms ----------

        /// <summary>Lift: A is how far it travels, half above where the map has it and half below. Wheel: round the map's place at A metres, starting B turns on.</summary>
        public static Vector3 Offset(TrapDef t, double time)
        {
            double turn = 2 * Math.PI * (Phase(t, time) + (t.Kind == TrapKind.Wheel ? t.B : 0));
            return t.Kind == TrapKind.Lift ? new Vector3(0, t.A / 2 * (float)Math.Sin(turn), 0)
                : t.Kind == TrapKind.Wheel ? new Vector3(t.A * (float)Math.Cos(turn), t.A * (float)Math.Sin(turn), 0) : Vector3.Zero;
        }

        /// <summary>Blink: it's there for the first C of each turn.</summary>
        public static bool IsThere(TrapDef t, double time) => t.Kind != TrapKind.Blink || Phase(t, time) < t.C;

        /// <summary>Seconds until a blinking one goes, or 0 while it's away.</summary>
        public static float StaysFor(TrapDef t, double time) => Math.Max(0, (t.C - Phase(t, time)) * t.Period);

        /// <summary>Glass: A is the row, B the place in it and C how many there are. One in each row holds, never more than one place from the last, and the race's seed says which.</summary>
        public static bool Holds(TrapDef t, ulong seed)
        {
            var rng = new Rng(seed * 1000003 + 17);
            int most = (int)t.C, at = rng.NextInt(most);
            for (int row = 0; row < (int)t.A; row++)
            {
                int to = Math.Max(0, at - 1);
                at = to + rng.NextInt(Math.Min(most - 1, at + 1) - to + 1);
            }
            return at == (int)t.B;
        }

        /// <summary>Belt: it carries whoever stands on it A metres a second to the right and B forwards.</summary>
        public static Vector3 Carries(TrapDef t) => t.Kind == TrapKind.Belt ? new Vector3(t.A, 0, t.B) : Vector3.Zero;

        // ---------- Things that hurt ----------

        /// <summary>Share of the way out, for what comes out for the first C of each turn: spikes, flames and geysers.</summary>
        public static float Extent(TrapDef t, double time)
        {
            float at = Phase(t, time) * t.Period, on = t.C * t.Period;
            return at < on ? Math.Min(1, Math.Min(at, on - at) / Out) : 0;
        }

        /// <summary>From 0 to 1 over the moment before it strikes.</summary>
        public static float Warns(TrapDef t, double time)
        {
            float left = 0;
            switch (t.Kind)
            {
                case TrapKind.Spikes: case TrapKind.Flame: case TrapKind.Geyser: left = Extent(t, time) > 0 ? Warning : (1 - Phase(t, time)) * t.Period; break;
                case TrapKind.Stomper: case TrapKind.Ram: left = (1 - Phase(t, time)) * t.Period; break;
                case TrapKind.Blink: left = IsThere(t, time) ? StaysFor(t, time) : Warning; break;
                default: return 0;
            }
            return Math.Max(0, 1 - left / Warning);
        }

        /// <summary>How high a stomper's underside is above the platform. It falls at the start of each turn. A and B are its width and length.</summary>
        public static float StompAt(TrapDef t, double time)
        {
            float at = Phase(t, time) * t.Period;
            return at < StompFalls ? StompUp * (1 - at * at / (StompFalls * StompFalls)) : at < StompFalls + StompStays ? 0
                : Math.Min(1, (at - StompFalls - StompStays) / StompRises) * StompUp;
        }

        /// <summary>How far out a ram is, 0 to 1. It punches A metres along X at the start of each turn, and is B wide.</summary>
        public static float RamAt(TrapDef t, double time)
        {
            float at = Phase(t, time) * t.Period;
            return at < RamOut ? at / RamOut : at < RamOut + RamStays ? 1 : Math.Max(0, 1 - (at - RamOut - RamStays) / RamBack);
        }

        /// <summary>Which way an arm of a sweeper points, in radians from X towards Z. A is how long they are and B how many.</summary>
        public static double ArmAngle(TrapDef t, double time, int arm) => 2 * Math.PI * (Phase(t, time) + arm / Math.Max(1, (double)t.B));

        /// <summary>A saw goes A metres either way along X and B along Z, and C is its radius. A beam goes B along Z, and is A wide.</summary>
        public static Vector3 SlidesTo(TrapDef t, double time)
        {
            float wave = (float)Math.Sin(2 * Math.PI * Phase(t, time));
            return t.At + new Vector3(t.Kind == TrapKind.Saw ? t.A * wave : 0, 0, t.B * wave);
        }

        /// <summary>Cannon and boulder: one every Period, going A along X and B along Z at C metres a second. D is how big it is.</summary>
        public static IEnumerable<Vector3> Balls(TrapDef t, double time)
        {
            var path = new Vector3(t.A, 0, t.B);
            float length = path.Length();
            for (double gone = Phase(t, time) * t.Period * t.C; gone < length; gone += t.Period * t.C) yield return t.At + path * (float)(gone / length);
        }

        /// <summary>Whether it touches a runner standing here, from the middle of the platform's top, and this tall just now.</summary>
        public static bool Touches(TrapDef t, Vector3 feet, float tall, double time, out TrapHit hit)
        {
            hit = default;
            var from = feet - t.At;
            switch (t.Kind)
            {
                case TrapKind.Sweeper:
                    if (from.Y > ArmRadius || from.Y + tall < -ArmRadius) return false;
                    for (int i = 0; i < (int)t.B; i++)
                    {
                        double a = ArmAngle(t, time, i);
                        float c = (float)Math.Cos(a), s = (float)Math.Sin(a), along = from.X * c + from.Z * s, off = from.Z * c - from.X * s;
                        if (along < 0 || along > t.A + RunnerRadius || Math.Abs(off) > ArmRadius + RunnerRadius) continue;
                        float way = Math.Sign(t.Period);
                        hit = Hit(25, new Vector3(-s * way * 9, 4, c * way * 9));
                        return true;
                    }
                    return false;
                case TrapKind.Stomper:
                {
                    float low = StompAt(t, time), at = Phase(t, time) * t.Period;
                    if (at > StompFalls + StompStays || !In(from, t.A, t.B) || from.Y > low + 2 || from.Y + tall < low) return false;
                    hit = Hit(45, Away(from, 7, 4));
                    return true;
                }
                case TrapKind.Saw:
                {
                    from = feet - SlidesTo(t, time);
                    if (!InBall(from, tall, t.C)) return false;
                    hit = Hit(35, Away(from, 8, 5));
                    return true;
                }
                case TrapKind.Spikes:
                    if (Extent(t, time) < 0.5f || !In(from, t.A, t.B) || from.Y > SpikeHeight || from.Y < -0.5f) return false;
                    hit = Hit(30, new Vector3(0, 7, -5));
                    return true;
                case TrapKind.Flame:
                {
                    float share = Extent(t, time);
                    if (share <= 0) return false;
                    var jet = new Vector3(t.A, t.D, t.B) * share;
                    var middle = from + Vector3.UnitY * Math.Clamp(-from.Y, 0, tall);
                    float along = Math.Clamp(Vector3.Dot(middle, jet) / Math.Max(0.01f, jet.LengthSquared()), 0, 1);
                    var near = jet * along;
                    middle = from + Vector3.UnitY * Math.Clamp(near.Y - from.Y, 0, tall);
                    if ((middle - near).Length() > FlameRadius + RunnerRadius) return false;
                    var flat = new Vector3(jet.X, 0, jet.Z);
                    hit = Hit(30, flat.Length() > 0.1f ? Vector3.Normalize(flat) * 7 + Vector3.UnitY * 4 : Away(from, 7, 5));
                    return true;
                }
                case TrapKind.Cannon: case TrapKind.Boulder:
                    foreach (var ball in Balls(t, time))
                    {
                        if (!InBall(feet - ball, tall, t.D)) continue;
                        bool big = t.Kind == TrapKind.Boulder;
                        hit = Hit(big ? 45 : 25, Vector3.Normalize(new Vector3(t.A, 0, t.B)) * 12 + Vector3.UnitY * (big ? 6 : 4));
                        return true;
                    }
                    return false;
                case TrapKind.Geyser:
                {
                    float high = t.B * Extent(t, time);
                    if (high <= 0 || from.Y > high || from.Y < -12 || Flat(from) > t.A + RunnerRadius) return false;
                    hit = Hit(45, new Vector3(Math.Sign(from.X) * 3, 10, -7));
                    return true;
                }
                case TrapKind.Ram:
                {
                    float at = Phase(t, time) * t.Period, end = t.A * RamAt(t, time), side = Math.Sign(t.A);
                    if (at > RamOut + RamStays || from.X * side < -RunnerRadius || from.X * side > end * side + RunnerRadius || Math.Abs(from.Z) > t.B / 2 + RunnerRadius
                        || from.Y > RamHeight || from.Y + tall < 0) return false;
                    hit = Hit(15, new Vector3(side * 14, 4, 0));
                    return true;
                }
                case TrapKind.Laser:
                    from = feet - SlidesTo(t, time);
                    if (Math.Abs(from.X) > t.A / 2 || Math.Abs(from.Z) > BeamRadius + RunnerRadius || from.Y > BeamRadius || from.Y + tall < -BeamRadius) return false;
                    hit = Hit(30, new Vector3(0, 4, from.Z > 0 ? 6 : -6));
                    return true;
                default:
                    return false;
            }
        }

        private static TrapHit Hit(float damage, Vector3 push) => new TrapHit { Damage = damage, Knockback = push };
        private static float Flat(Vector3 v) => (float)Math.Sqrt(v.X * v.X + v.Z * v.Z);
        private static bool In(Vector3 from, float width, float length) => Math.Abs(from.X) < width / 2 + RunnerRadius && Math.Abs(from.Z) < length / 2 + RunnerRadius;

        private static bool InBall(Vector3 from, float tall, float radius)
        {
            float up = Math.Clamp(-from.Y, 0, tall) + from.Y, reach = radius + RunnerRadius * 0.7f; // the corners of a ball look fair to brush past
            return from.X * from.X + from.Z * from.Z + up * up < reach * reach;
        }

        private static Vector3 Away(Vector3 from, float push, float up)
        {
            float far = Flat(from);
            return far < 0.05f ? new Vector3(0, up, -push) : new Vector3(from.X / far * push, up, from.Z / far * push);
        }
    }
}
