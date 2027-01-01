using System;
using System.Collections.Generic;
using System.Numerics;
using FootRace.Core;
using Flat = System.Numerics.Vector2;

namespace FootRace
{
    /// <summary>Who's in a round, before it's made.</summary>
    public struct Part
    {
        public string Id, Name;
        public int Colour;
        public Style Style;
        public bool IsYou, IsBot;
        /// <summary>The cards they've won, or null.</summary>
        public IReadOnlyList<UpgradeDef> Powers;
        /// <summary>The guns they bring, or null for different ones each time.</summary>
        public Loadout Loadout;
    }

    /// <summary>One shot, with everything another computer needs to show the same one.</summary>
    public struct GunShot
    {
        /// <summary>On the clock of whoever's computer it was fired on.</summary>
        public uint Tick;
        public GunDef Gun;
        public float Power, Spread;
        public Vector3 Eye, Way; // where it was aimed from, which is behind them in third person
        public Vector3 Eyes;     // and the shooter's own
        /// <summary>Where each pellet goes comes from this.</summary>
        public ushort Seed;
    }

    /// <summary>How someone stands at a moment, as it's sent.</summary>
    public struct Pose
    {
        /// <summary>Their place in Arena.Fighters, and which life this is, so nothing from before they were out counts after.</summary>
        public byte Who, Life;
        public Vector3 At, Velocity;
        public float Yaw, Pitch;
        /// <summary>The way the body faces, a whole turn being 256.</summary>
        public byte Facing;
        public RunnerState State;
        public bool Grounded, Slides, Crouches, Aims, WallOnLeft;
        /// <summary>The gun in their hand, or null.</summary>
        public GunDef Gun;
    }

    /// <summary>
    /// Tells other computers what happens in a round. Everyone's own computer moves them and says what their shots hit. The host's decides everything
    /// that follows: health, who's out, scores, guns, bots and where people come back. Net/ArenaNet.cs has the real one.
    /// </summary>
    public abstract class ArenaLink
    {
        public abstract bool IsHost { get; }

        // From whoever runs someone.
        internal abstract void Fired(Fighter by, GunShot shot);
        // From guests to the host.
        internal abstract void Claimed(GunHit hit, Fighter by, Fighter to);
        internal abstract void Fell(Fighter who);
        internal abstract void Swapped(Fighter who);
        // From the host to everyone.
        internal abstract void Hurt(GunHit hit, Fighter by, Fighter to, float took, Vector3 push, bool lift);
        internal abstract void Out(Kill kill, Vector3 push);
        internal abstract void Back(Fighter who);
        internal abstract void Armed(Fighter who, GunDef first, GunDef second, bool take);
        internal abstract void Given(Fighter who);
        internal abstract void Moved(ArenaItem item, Fighter by);
        internal abstract void Told(Fighter who, string words, string text);
        internal abstract void Called(Fighter who, string words);
        /// <summary>At the end of every tick.</summary>
        internal abstract void Step();
    }

    /// <summary>Someone another computer runs: shows them where it says they were a moment ago, and what they fired on the way.</summary>
    internal sealed class Puppet
    {
        private readonly Track _track = new Track();
        private readonly Queue<GunShot> _shots = new Queue<GunShot>();
        private Pose _last;

        public bool Aims => _last.Aims;

        public void Hear(uint tick, Pose pose)
        {
            if (_track.Hear(tick, pose.At, pose.Velocity, pose.Yaw, pose.Pitch)) _last = pose;
        }

        /// <summary>They've started again somewhere else.</summary>
        public void Cut()
        {
            _track.Cut();
            _last = new Pose { Grounded = true };
        }

        /// <summary>Bullets wait until they're seen where they fired from. Things that fly are late enough already.</summary>
        public bool Waits(GunShot shot)
        {
            if (!_track.HasHeard || shot.Gun.Speed > 0) return false;
            _shots.Enqueue(shot);
            return true;
        }

        public bool Due(out GunShot shot)
        {
            shot = default;
            if (_shots.Count == 0 || _shots.Peek().Tick * CourseRun.Tick > _track.Showing + 0.5 * CourseRun.Tick) return false;
            shot = _shots.Dequeue();
            return true;
        }

        public void Step(Fighter who)
        {
            _track.Step();
            if (!(_track.At() is Track.Spot spot)) return; // nothing since they came back
            who.Yaw = (float)Math.IEEERemainder(spot.Facing, 2 * Math.PI);
            who.Pitch = spot.Pitch;
            float turn = _last.Facing * (float)Math.PI / 128;
            var facing = _last.State == RunnerState.Normal ? who.Ahead : new Flat((float)Math.Sin(turn), (float)Math.Cos(turn));
            var wall = new Flat(facing.Y, -facing.X) * (_last.WallOnLeft ? 1 : -1);
            who.Body.Pose(spot.At, spot.Velocity, facing, _last.State, _last.Grounded, _last.Slides, _last.Crouches, wall);
        }
    }
}
