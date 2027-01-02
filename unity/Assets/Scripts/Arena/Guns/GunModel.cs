using System.Collections.Generic;
using UnityEngine;

namespace FootRace
{
    /// <summary>
    /// A gun as it's drawn, with its moving parts moving. The first person and third person guns both use it. The parts are the model's
    /// children, named in art/scripts/guns.py, and empties mark the Muzzle, the Sight and where the left hand goes (Hold).
    /// </summary>
    public sealed class GunModel
    {
        private const float FlashTime = 0.055f;

        private struct Part
        {
            public string Name;
            public Transform Moves;
            public Vector3 Rest;
            public Quaternion Turned;
        }

        public readonly GunDef Gun;
        public readonly Transform Root;
        /// <summary>From the grip, in metres. Back is how far the gun reaches behind it.</summary>
        public readonly Vector3 Sight, Hold, MuzzleAt;
        public readonly float Back;
        /// <summary>All of it, from the grip.</summary>
        public readonly Bounds Box;

        /// <summary>A part that hangs from the one before it and swings: the rubber chicken's body, neck and head.</summary>
        private struct Flop
        {
            public Transform Moves;
            public Quaternion Rest;
            public Vector3 Across, Up;   // the gun's own, seen from what it hangs from
            public Vector2 At, Speed;    // degrees up and round
        }

        private const float FlopQuick = 31, FlopCalm = 0.085f, FlopShare = 0.3f, MostFlop = 55;

        private readonly List<Part> _parts = new List<Part>();
        private readonly Flop[] _flops = System.Array.Empty<Flop>();
        private Quaternion _wasTurned;
        private readonly Transform _whole, _flash;
        private readonly Quaternion _into;
        private readonly float _perMetre;
        private HeldGun _held;
        private int _shots;
        private float _since = 99, _turned, _clock, _busy, _flashing, _reload;

        /// <summary>Seconds since its last shot.</summary>
        public float Since => _since;
        /// <summary>How far into a reload's pose it is, 0 to 1. Unlike HeldGun.Reloading it doesn't start again for every round.</summary>
        public float Busy => _busy;
        /// <summary>HeldGun.Reloading, moving every frame rather than once a tick.</summary>
        public float Reloading => _reload;
        /// <summary>Where the end of the barrel is drawn.</summary>
        public Vector3 Muzzle => Root.TransformPoint(MuzzleAt);

        public const string NoShadows = "_RECEIVE_SHADOWS_OFF";
        private static readonly Dictionary<Material, Material> Unshaded = new Dictionary<Material, Material>();

        /// <summary>The gun in view is inside the player's own shadow, so it would always be dark. This keeps that shadow off it.</summary>
        internal static void Unshade(Renderer part)
        {
            var colours = part.sharedMaterials;
            for (int i = 0; i < colours.Length; i++)
            {
                if (!Unshaded.TryGetValue(colours[i], out var made) || !made)
                {
                    Unshaded[colours[i]] = made = new Material(colours[i]);
                    made.SetFloat("_ReceiveShadows", 0);
                    made.EnableKeyword(NoShadows);
                }
                colours[i] = made;
            }
            part.sharedMaterials = colours;
        }

        public GunModel(ModelLibrary library, GunDef gun, Transform parent, bool close)
        {
            Gun = gun;
            Root = library.Put(gun.Model, parent, Vector3.zero);
            _whole = Root.GetChild(0);
            _into = Quaternion.Inverse(_whole.localRotation);
            _perMetre = 1 / Mathf.Max(1e-6f, Mathf.Abs(_whole.localScale.x));
            Vector3 muzzle = Vector3.forward * 0.3f + Vector3.up * 0.12f, sight = Vector3.up * 0.22f, hold = Vector3.forward * 0.2f;
            var flops = new List<Transform>();
            foreach (Transform t in _whole)
            {
                if (t.name.StartsWith("Flop", System.StringComparison.Ordinal)) { flops.Add(t); continue; }
                var at = _whole.localPosition + _whole.localRotation * Vector3.Scale(_whole.localScale, t.localPosition);
                if (t.name == "Muzzle") muzzle = at;
                else if (t.name == "Sight") sight = at;
                else if (t.name == "Hold") hold = at;
                else if (t.name != "Body") _parts.Add(new Part { Name = t.name, Moves = t, Rest = t.localPosition, Turned = t.localRotation });
            }
            (MuzzleAt, Sight, Hold) = (muzzle, sight, hold);
            if (flops.Count > 0)
            {
                flops.Sort((a, b) => string.CompareOrdinal(a.name, b.name));
                _flops = new Flop[flops.Count];
                for (int i = 0; i < flops.Count; i++)
                {
                    if (i > 0) flops[i].SetParent(flops[i - 1], true);
                    var from = flops[i].parent;
                    _flops[i] = new Flop { Moves = flops[i], Rest = flops[i].localRotation, Across = from.InverseTransformDirection(Root.right), Up = from.InverseTransformDirection(Root.up) };
                }
            }

            float back = 0;
            var all = new Bounds(Vector3.zero, Vector3.zero);
            foreach (var r in Root.GetComponentsInChildren<MeshRenderer>())
            {
                // Its box, in the gun's own space.
                var box = r.GetComponent<MeshFilter>().sharedMesh.bounds;
                for (int i = 0; i < 8; i++)
                {
                    var corner = box.center + Vector3.Scale(box.extents, new Vector3((i & 1) * 2 - 1, (i & 2) - 1, (i >> 1 & 2) - 1));
                    var at = Root.InverseTransformPoint(r.transform.TransformPoint(corner));
                    all.Encapsulate(at);
                    back = Mathf.Max(back, -at.z);
                }
                if (!close) continue;
                r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                Unshade(r);
                if (r.TryGetComponent<Insides>(out var insides)) Object.Destroy(insides); // the camera is never inside it
            }
            Back = back;
            Box = all;
            if (gun.Flash) _flash = MakeFlash(library, gun);
        }

        /// <summary>Call when it comes out, so it doesn't act out shots fired before.</summary>
        public void Show(HeldGun held)
        {
            _held = held;
            _shots = held.Shots;
            _since = 99;
            _busy = 0;
            _reload = held.Reloading;
            _flashing = 0;
            if (_flash) _flash.gameObject.SetActive(false);
            Root.gameObject.SetActive(true);
            Draw(0);
        }

        public void Hide() => Root.gameObject.SetActive(false);

        /// <summary>Whatever flops is left behind when the rest is swung, and wobbles its way back. Call it once the model is in place.</summary>
        public void Wobble(float dt, bool cut = false)
        {
            var turned = Root.rotation;
            if (cut) _wasTurned = turned;
            // How far it has been swung since the last time, up and round as it sees it.
            var was = Quaternion.Inverse(turned) * (_wasTurned * Vector3.forward);
            _wasTurned = turned;
            var left = new Vector2(Mathf.Atan2(was.y, was.z), Mathf.Atan2(was.x, was.z)) * (Mathf.Rad2Deg * FlopShare);
            for (int i = 0; i < _flops.Length; i++)
            {
                ref var f = ref _flops[i];
                if (cut) f.At = f.Speed = Vector2.zero;
                f.At = Vector2.ClampMagnitude(f.At + left, MostFlop);
                float quick = FlopQuick - i * 3;
                int steps = Mathf.Max(1, Mathf.CeilToInt(dt * 240));
                for (int s = 0; s < steps; s++)
                {
                    f.Speed -= (quick * quick * f.At + 2 * FlopCalm * quick * f.Speed) * (dt / steps);
                    f.At += f.Speed * (dt / steps);
                }
                f.Moves.localRotation = Quaternion.AngleAxis(f.At.y, f.Up) * Quaternion.AngleAxis(-f.At.x, f.Across) * f.Rest;
            }
        }

        /// <summary>It has hit something, so the end of it whips round. Degrees a second, up and round.</summary>
        public void Whip(Vector2 speed)
        {
            for (int i = 0; i < _flops.Length; i++) _flops[i].Speed += speed * (0.6f + 0.4f * i);
        }

        /// <summary>Moves the parts. Returns how many shots there have been since the last time.</summary>
        public int Draw(float dt)
        {
            int fired = Mathf.Max(0, _held.Shots - _shots);
            _shots = _held.Shots;
            _since = fired > 0 ? 0 : _since + dt;
            _clock += dt;
            _busy = Mathf.MoveTowards(_busy, _held.Reloading > 0 ? 1 : 0, dt / 0.16f);
            float real = _held.Reloading, next = _reload + dt / _held.Tuned.ReloadTime;
            _reload = real <= 0 || Mathf.Abs(real - next) > 0.3f ? real : Mathf.Min(1, Mathf.Lerp(next, real, 1 - Mathf.Exp(-10 * dt)));
            float rate = Gun.Mode == FireMode.Burst ? _held.Tuned.BurstRate : _held.Tuned.Rate;
            _turned += dt * (Gun.SpinUp > 0 ? _held.Spin * 1500 : Mathf.Clamp01(1 - _since * 2.5f) * 720);
            for (int i = 0; i < _parts.Count; i++) Move(_parts[i], rate);
            _plays.Clear();
            _hidden.Clear();

            if (_flash)
            {
                if (fired > 0)
                {
                    _flashing = FlashTime;
                    _flash.localRotation = Quaternion.Euler(0, 0, Random.value * 360);
                }
                bool on = _flashing > 0;
                if (_flash.gameObject.activeSelf != on) _flash.gameObject.SetActive(on);
                if (on) _flash.localScale = Vector3.one * (FlashSize * (0.55f + 0.45f * _flashing / FlashTime) * Random.Range(0.85f, 1.15f));
                _flashing -= dt;
            }
            return fired;
        }

        private float FlashSize => Mathf.Lerp(0.09f, 0.24f, Mathf.InverseLerp(0.3f, 2.2f, Gun.Shove));

        /// <summary>Out quickly and back more slowly, over `time` seconds after a shot.</summary>
        private float Jerk(float time) => _since >= time ? 0 : Mathf.Sin(Mathf.Sqrt(_since / time) * Mathf.PI);

        /// <summary>1 from `from` to `to`, going there and back in `edge`.</summary>
        private static float Between(float at, float from, float to, float edge) => Mathf.SmoothStep(0, 1, Mathf.Min((at - from) / edge, (to - at) / edge));

        private void Move(Part p, float rate)
        {
            float gap = 1 / rate, quick = Mathf.Min(gap * 0.9f, 0.14f);
            var by = Vector3.zero;
            var turn = Quaternion.identity;
            bool shown = true;
            switch (p.Name)
            {
                case "Slide":
                    if (Gun.Id == "stapler") turn = Quaternion.Euler(9 * Jerk(quick), 0, 0);
                    else by.z = Gun.Id == "jackhammer" ? 0.075f * Jerk(gap * 0.8f) : -0.045f * Jerk(quick) - (_held.Rounds == 0 ? 0.035f : 0);
                    break;
                case "Cylinder":
                    turn = Quaternion.Euler(0, 0, 60 * (_shots - 1 + Mathf.SmoothStep(0, 1, _since / 0.14f)));
                    break;
                case "Hammer":
                    turn = Quaternion.Euler(-28 * Mathf.SmoothStep(0, 1, (_since - 0.12f) / 0.15f) + 8 * Jerk(0.12f), 0, 0);
                    break;
                case "Jaw":
                    turn = Quaternion.Euler(14 * Jerk(gap), 0, 0);
                    break;
                case "Key":
                    turn = Quaternion.Euler(_turned, 0, 0);
                    break;
                case "Wheel":
                    turn = Quaternion.Euler(_turned, 0, 0);
                    break;
                case "Spool":
                    turn = Quaternion.Euler(0, _turned, 0);
                    break;
                case "Needle":
                    by.y = -0.045f * Jerk(gap * 0.9f);
                    break;
                case "Bolt":
                    float bolt = Gun.ReadySound != null ? Between(_since, gap * 0.38f, gap * 0.78f, gap * 0.13f) : Jerk(quick);
                    by.z = -0.075f * bolt;
                    turn = Quaternion.Euler(0, 0, Gun.ReadySound != null ? -50 * Between(_since, gap * 0.3f, gap * 0.86f, gap * 0.1f) : 0);
                    break;
                case "Pump":
                    by.z = -0.13f * Between(_since, gap * 0.36f, gap * 0.72f, gap * 0.14f);
                    break;
                case "Barrels":
                    if (Gun.SpinUp > 0) turn = Quaternion.Euler(0, 0, _turned);
                    break;
                case "Crank":
                    turn = Quaternion.Euler(0, _turned * 0.4f, 0);
                    break;
                case "Load": // the rocket or harpoon in the end of the barrel
                    bool more = Gun.ReloadEach && _held.Rounds > 0;
                    float back = _held.Rounds == 0 ? 0 : more && _held.Reloading <= 0 ? Mathf.SmoothStep(0, 1, (_since - gap * 0.35f) / (gap * 0.5f)) : 1;
                    by.z = Gun.Id == "captains_hook" ? 0.35f * (1 - back) : -0.16f * (1 - back);
                    shown = back > 0.02f;
                    break;
                case "Flag":
                    turn = Quaternion.Euler(-70 * Jerk(0.5f), 0, 0);
                    break;
                case "Plunger":
                    by.z = -0.045f * Mathf.Clamp01(1 - _since / (gap * 0.9f));
                    break;
                case "Globe":
                    by.y = 0.010f * Jerk(0.2f);
                    turn = Quaternion.Euler(0, 0, 7 * Mathf.Sin(_since * 40) * Mathf.Clamp01(1 - _since * 3));
                    break;
                case "Lid":
                    float boil = _held.Charge * _held.Charge;
                    by.y = boil * (0.010f + 0.010f * Mathf.Abs(Mathf.Sin(_clock * 31))) + 0.09f * Jerk(0.3f);
                    turn = Quaternion.Euler(boil * 9 * Mathf.Sin(_clock * 37), 0, boil * 9 * Mathf.Sin(_clock * 29));
                    break;
                case "Record":
                    turn = Quaternion.Euler(0, _clock * 200, 0);
                    // The next one drops on to the deck.
                    float landed = Mathf.Clamp01((_since - gap * 0.3f) / (gap * 0.4f));
                    shown = _held.Rounds > 0 && landed > 0;
                    by.y = 0.07f * (1 - landed * landed);
                    break;
                case "Fan":
                    turn = Quaternion.Euler(0, 0, _turned * 2);
                    break;
            }
            shown &= !_hidden.Contains(p.Name);
            foreach (var play in _plays) if (play.Part == p.Name) { by += play.By; turn *= play.Turn; }
            if (p.Moves.gameObject.activeSelf != shown) p.Moves.gameObject.SetActive(shown);
            if (!shown) return;
            p.Moves.localPosition = p.Rest + _into * by * _perMetre;
            p.Moves.localRotation = _into * turn * Quaternion.Inverse(_into) * p.Turned;
        }

        private readonly List<(string Part, Vector3 By, Quaternion Turn)> _plays = new List<(string, Vector3, Quaternion)>();

        /// <summary>Moves a part besides what it does by itself, until the next Draw is over.</summary>
        public void Play(string part, Vector3 by, Quaternion turn) => _plays.Add((part, by, turn));

        private readonly List<string> _hidden = new List<string>();

        /// <summary>Hides a part until the next Draw is over.</summary>
        public void Hide(string part) => _hidden.Add(part);

        /// <summary>Another of a part, in a holder that goes where Where says.</summary>
        public Transform Copy(string part, Transform parent)
        {
            var p = _parts.Find(x => x.Name == part);
            var holder = new GameObject(part).transform;
            holder.SetParent(parent, false);
            var made = Object.Instantiate(p.Moves.gameObject, holder, false).transform;
            made.gameObject.SetActive(true);
            made.localPosition = Vector3.zero;
            made.localRotation = _whole.localRotation * p.Turned;
            made.localScale = Vector3.Scale(_whole.localScale, p.Moves.localScale);
            return holder;
        }

        /// <summary>Where a part is now and how far it's turned from where it belongs, on the gun.</summary>
        public (Vector3 At, Quaternion Turn) Where(string part)
        {
            var p = _parts.Find(x => x.Name == part);
            return (PartAt(part, Vector3.zero), _whole.localRotation * p.Moves.localRotation * Quaternion.Inverse(p.Turned) * Quaternion.Inverse(_whole.localRotation));
        }

        /// <summary>The parts that move and are showing.</summary>
        public IEnumerable<string> Showing() { foreach (var p in _parts) if (p.Moves.gameObject.activeSelf) yield return p.Name; }

        /// <summary>The point a part turns about when it's where it belongs, from the grip.</summary>
        public Vector3 RestOf(string name)
        {
            foreach (var p in _parts) if (p.Name == name) return Vector3.Scale(_whole.localScale, _whole.localRotation * p.Rest) + _whole.localPosition;
            return Vector3.zero;
        }

        /// <summary>Where a part is now, from the grip, or `other` if there isn't one.</summary>
        public Vector3 PartAt(string name, Vector3 other)
        {
            for (int i = 0; i < _parts.Count; i++)
                if (_parts[i].Name == name) return Vector3.Scale(_whole.localScale, _whole.localRotation * _parts[i].Moves.localPosition) + _whole.localPosition;
            return other;
        }

        private Transform MakeFlash(ModelLibrary library, GunDef gun)
        {
            var flash = new GameObject("Flash").transform;
            flash.SetParent(Root, false);
            flash.localPosition = MuzzleAt;
            library.Shape(FlashShape, library.Glow, ModelLibrary.Colour(gun.Colour), flash, Vector3.zero, Vector3.one);
            library.Shape(FlashShape, library.Glow, ModelLibrary.Colour("#fffbe8"), flash, Vector3.forward * 0.05f, Vector3.one * 0.58f);
            foreach (var r in flash.GetComponentsInChildren<Renderer>()) r.receiveShadows = false;
            flash.gameObject.SetActive(false);
            return flash;
        }

        private static Mesh _star;

        /// <summary>A star facing both ways with a spike along the barrel, about 1 m across.</summary>
        private static Mesh FlashShape
        {
            get
            {
                if (_star) return _star;
                const int points = 6;
                var corners = new Vector3[points * 2 + 2];
                for (int i = 0; i < points * 2; i++)
                {
                    float a = i * Mathf.PI / points, r = i % 2 == 1 ? 0.24f : i % 4 == 0 ? 1 : 0.7f;
                    corners[i] = new Vector3(Mathf.Cos(a) * r, Mathf.Sin(a) * r, 0);
                }
                corners[points * 2] = Vector3.forward * 1.5f;
                corners[points * 2 + 1] = Vector3.back * 0.25f;
                var faces = new int[points * 2 * 6];
                for (int i = 0; i < points * 2; i++)
                {
                    int next = (i + 1) % (points * 2);
                    (faces[i * 6], faces[i * 6 + 1], faces[i * 6 + 2]) = (i, next, points * 2);
                    (faces[i * 6 + 3], faces[i * 6 + 4], faces[i * 6 + 5]) = (next, i, points * 2 + 1);
                }
                _star = new Mesh { name = "Flash", vertices = corners, triangles = faces };
                _star.RecalculateNormals();
                _star.RecalculateBounds();
                return _star;
            }
        }
    }
}
