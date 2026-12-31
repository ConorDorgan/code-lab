using System;
using System.Numerics;

namespace FootRace
{
    /// <summary>The player's view in an arena: through their own eyes, or over their shoulder. Where they look is in their Fighter; this is where from.</summary>
    public sealed class ArenaAim
    {
        private const float Catch = 16, Changing = 16, SlideDip = 0.42f, CrouchDip = 0.3f, HighestDown = 1.2f;

        /// <summary>The head whose eyes they see through in first person.</summary>
        public readonly Head Head = new Head();
        public bool FirstPerson
        {
            get => _firstPerson;
            set
            {
                _firstPerson = value;
                if (!value) _you.Pitch = Math.Max(_you.Pitch, -HighestDown);
            }
        }

        /// <summary>How far up the sights are drawn, 0 to 1, and how many times bigger things look. The match moves them once a tick; these move every frame.</summary>
        public float Aimed { get; private set; }
        public float Zoom { get; private set; } = 1;

        private readonly CourseRun _run;
        private readonly Fighter _you;
        private bool _firstPerson = true;
        private Vector3 _focus;
        private float _low, _part = 1, _zoomed; // the last is what's left of the zoom of a gun they've put away, as a power of e
        private int _changes;

        internal ArenaAim(Arena arena)
        {
            _run = arena.Run;
            _you = arena.You;
            _focus = _you.Position;
        }

        /// <summary>right and down in radians on the screen, before the sights slow it.</summary>
        public void Turn(float right, float down)
        {
            _you.Turn(right, down, Zoom);
            if (!FirstPerson) _you.Pitch = Math.Max(_you.Pitch, -HighestDown);
        }

        /// <summary>
        /// The camera catches up with the player. Call every frame with where they're drawn, which is this part of the way from the last tick to this one, and
        /// cut after they come back.
        /// </summary>
        public void Follow(Vector3 drawn, float dt, bool cut, float part = 1)
        {
            _part = part;
            Aimed = _you.AimedAt(part);
            float zoom = _you.ZoomAt(Aimed);
            if (cut) _zoomed = 0;
            else if (_changes != _you.Changes) _zoomed = (float)Math.Log(Zoom / zoom);
            _changes = _you.Changes;
            _zoomed *= (float)Math.Exp(-dt * Changing);
            Zoom = zoom * (float)Math.Exp(_zoomed);
            Head.Follow(_you.Body, drawn, _you.Yaw, dt, cut);
            _you.EyeUp = Head.Up;
            _focus = cut ? drawn : Vector3.Lerp(_focus, drawn, 1 - (float)Math.Exp(-dt * Catch));
            _low += ((_you.Body.Motor.IsSliding ? SlideDip : _you.Body.Motor.IsCrouching ? CrouchDip : 0) - _low) * (1 - (float)Math.Exp(-dt * 11));
        }

        /// <summary>The camera's place and direction, with recoil, for the player drawn at `drawn`.</summary>
        public (Vector3 Eye, Vector3 Way) View(Vector3 drawn) => View(drawn, Aimed, Eyes.Way(_you.Yaw, _you.Pitch, _you.Held?.KickAt(_part) ?? Vector2.Zero));

        private (Vector3 Eye, Vector3 Way) View(Vector3 drawn, float aimed, Vector3 way)
        {
            if (FirstPerson) return (Eyes.At(_run, drawn, _you.EyeUp), way);
            float k = aimed * aimed * (3 - 2 * aimed);
            var body = Vector3.Distance(_focus, drawn) > 4 ? drawn : Vector3.Lerp(_focus, drawn, k); // or it's still catching up
            var eye = Aim.Behind(_run, body, _you.Yaw, -_you.Pitch, _low);
            if (k <= 0) return (eye, way);
            var near = _you.Held != null && _you.Held.Gun.Scope ? Eyes.At(_run, body, _you.EyeUp) : Aim.Shoulder(_run, body, _you.Yaw, way);
            return (Vector3.Lerp(eye, near, k), way);
        }

        /// <summary>The line under the crosshair, which is where shots go: as of this tick.</summary>
        public (Vector3 Eye, Vector3 Way) Ray() => View(_you.Position, _you.Aimed, _you.Way);
    }
}
