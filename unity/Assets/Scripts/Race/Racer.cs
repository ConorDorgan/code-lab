using System;
using System.Numerics;
using FootRace.Core;

namespace FootRace
{
    /// <summary>Anyone a pick-up, weapon or shove can be used on. Body is what the rules in core work with.</summary>
    public abstract class Racer
    {
        public readonly ShoveBody Body;

        protected Racer(string id, CharacterStats stats) => Body = new ShoveBody { PlayerId = id, Stats = stats };

        public RunnerEffects Effects => Body.Effects;
        public Vector3 Position => Body.Position;
        /// <summary>Out of the race for the moment, not just safe from hits.</summary>
        public abstract bool Gone { get; }
        public virtual Vector3 Velocity => Vector3.Zero;
        /// <summary>Off their feet and tumbling.</summary>
        public virtual bool IsLimp => false;
        /// <summary>Hanging from an umbrella.</summary>
        public virtual bool IsGliding => false;
        /// <summary>Where their grappling hook is pulling them to, or null.</summary>
        public virtual Vector3? HookedTo => null;
        /// <summary>On a rocket.</summary>
        public virtual bool IsRiding => false;
        /// <summary>Carrying a magic mirror.</summary>
        public virtual bool HasMirror => false;
        /// <summary>Goes up by one at each hit, so it can be drawn.</summary>
        public int Hits { get; protected set; }

        /// <summary>The rules have already seen to shields and immunity.</summary>
        public abstract void Take(ShoveHit hit);
        /// <summary>Called every tick while a rope drags them.</summary>
        public virtual void Pull(Vector3 velocity) { }
        /// <summary>Caught by the freeze ray. The rules have already frozen them, unless their own computer has to.</summary>
        public virtual void Chill() { }
        /// <summary>For the swapper.</summary>
        public virtual void Place(Vector3 at, Vector3 velocity) { }
        /// <summary>Loses what's in hand.</summary>
        public virtual void Drop() { }
    }

    /// <summary>Someone to practise on: stands on an island, gets knocked away, then comes back. A port of editor/opponents.js.</summary>
    public sealed class Dummy : Racer
    {
        private const float Tick = (float)CourseRun.Tick, AwayTime = 3, LyingTime = 1.5f, LastPush = 8;

        public readonly Health Health = new Health();
        public bool IsDown => _time > 0;
        public override bool Gone => Health.IsGone;
        public override Vector3 Velocity => _velocity ?? Vector3.Zero;
        public override bool IsLimp => _velocity != null && _time > AwayTime - LyingTime;

        private readonly Block _island;
        private readonly Vector3 _home;
        private Vector3? _velocity;
        private float _time;
        private bool _pulled;

        public Dummy(string id, Block island) : base(id, CharacterStats.From(Array.Empty<UpgradeDef>()))
        {
            _island = island;
            // In the clear middle of the island (hills are at the sides), facing the runner.
            Body.Position = _home = island.Plan.Top - Vector3.UnitX * 3;
            Body.Facing = -Vector3.UnitZ;
        }

        public override void Take(ShoveHit hit)
        {
            Hits++;
            Health.Hurt(hit.Damage);
            var push = hit.Knockback;
            if (Health.IsGone) push.Y = Math.Max(LastPush, push.Y); // off they go
            if (push != Vector3.Zero) Tumble(push);
        }

        public override void Pull(Vector3 velocity)
        {
            Tumble(velocity);
            _pulled = true;
        }

        /// <summary>Stands where it's put for a while, then goes home.</summary>
        public override void Place(Vector3 at, Vector3 velocity)
        {
            Body.Position = at;
            _velocity = null;
            _time = AwayTime;
        }

        private void Tumble(Vector3 velocity)
        {
            _velocity = velocity;
            _time = AwayTime;
        }

        public void Step()
        {
            Health.Tick(Tick);
            if (_time <= 0 || Effects.Frozen > 0) return;
            _time = Math.Max(0, _time - Tick);
            if (_time <= 0)
            {
                if (Gone || Position.Y < _home.Y - 10) Health.Reset();
                Body.Position = _home;
                _velocity = null;
                return;
            }
            if (!(_velocity is Vector3 v)) return;
            var at = Position;
            bool over = Math.Abs(at.X - _island.X) < _island.Width / 2 && Math.Abs(at.Z - _island.Z) < _island.Length / 2;
            float was = at.Y;
            at += v * Tick;
            if (!_pulled) v.Y -= CharacterStats.Gravity * Tick;
            if (over && was >= _home.Y && at.Y <= _home.Y)
            {
                at.Y = _home.Y;
                v = LimpRules.OffGround(v);
                float speed = (float)Math.Sqrt(v.X * v.X + v.Z * v.Z), slower = Math.Max(0, speed - LimpRules.Drag * Tick);
                if (v.Y <= 0) v = speed <= 0 ? Vector3.Zero : v * (slower / speed);
            }
            _pulled = false;
            _velocity = v;
            Body.Position = at;
        }
    }

    /// <summary>A dog as something to hit. Any hit sends it running, and it can't be hit again until it's back.</summary>
    public sealed class DogBody : Racer
    {
        private readonly DogPack _pack;
        private readonly int _index;

        public DogBody(string id, DogPack pack, int index) : base(id, CharacterStats.From(Array.Empty<UpgradeDef>()))
        {
            _pack = pack;
            _index = index;
            Follow();
        }

        public override bool Gone => _pack.Dogs[_index].State == DogState.Scared;
        public override void Take(ShoveHit hit)
        {
            Hits++;
            _pack.Scare(_index, hit.Knockback);
        }

        public void Follow() => Body.Position = _pack.Dogs[_index].Position;
    }
}
