using System.Collections.Generic;
using UnityEngine;

namespace FootRace
{
    /// <summary>The player's own settings, kept on this computer. They aren't match rules, so a host can't change them.</summary>
    public static class Comfort
    {
        private static readonly string[] Shakes = { "Off", "Low", "Full" };

        /// <summary>0 to 1.</summary>
        public static float Shake => ShakeStep / 2f;
        /// <summary>0, 1 or 2.</summary>
        public static int ShakeStep { get => PlayerPrefs.GetInt("Screen Shake", 2); set => PlayerPrefs.SetInt("Screen Shake", value); }
        public static string ShakeWords => Shakes[ShakeStep];
        public static bool Flashes { get => PlayerPrefs.GetInt("Flashes", 1) > 0; set => PlayerPrefs.SetInt("Flashes", value ? 1 : 0); }
        public const float UsualVolume = 0.8f;
        /// <summary>Whether sounds carry on while another program is being used.</summary>
        public static bool SoundAway { get => PlayerPrefs.GetInt("Sound Away", 0) > 0; set => PlayerPrefs.SetInt("Sound Away", value ? 1 : 0); }
        /// <summary>0 to 1.</summary>
        public static float Volume { get => PlayerPrefs.GetInt("Volume", (int)(UsualVolume * 100)) / 100f; set => PlayerPrefs.SetInt("Volume", Mathf.RoundToInt(value * 100)); }
        public const float UsualMusic = 0.6f;
        /// <summary>0 to 1. None at all at 0.</summary>
        public static float Music { get => PlayerPrefs.GetInt("Music", (int)(UsualMusic * 100)) / 100f; set => PlayerPrefs.SetInt("Music", Mathf.RoundToInt(value * 100)); }
        /// <summary>Talking to friends, and hearing them.</summary>
        public static bool VoiceOn { get => PlayerPrefs.GetInt("Voice", 1) > 0; set => PlayerPrefs.SetInt("Voice", value ? 1 : 0); }
        /// <summary>Heard whenever they talk, rather than while a key is held.</summary>
        public static bool VoiceOpen { get => PlayerPrefs.GetInt("Voice Open", 0) > 0; set => PlayerPrefs.SetInt("Voice Open", value ? 1 : 0); }
        /// <summary>The microphone's name, or empty for the one Windows uses.</summary>
        public static string VoiceMic { get => PlayerPrefs.GetString("Microphone", ""); set => PlayerPrefs.SetString("Microphone", value); }
        /// <summary>1 is the usual.</summary>
        public static float VoiceVolume { get => PlayerPrefs.GetInt("Voice Volume", 100) / 100f; set => PlayerPrefs.SetInt("Voice Volume", Mathf.RoundToInt(value * 100)); }
        public static Voices.Effects VoiceEffects { get => (Voices.Effects)PlayerPrefs.GetInt("Voice Effects", (int)Voices.Effects.All); set => PlayerPrefs.SetInt("Voice Effects", (int)value); }
        /// <summary>1 is the usual speed.</summary>
        public static float MouseSpeed { get => PlayerPrefs.GetInt("Mouse Speed", 100) / 100f; set => PlayerPrefs.SetInt("Mouse Speed", Mathf.RoundToInt(value * 100)); }
        public static MouseSteady.How MouseSteady { get => (MouseSteady.How)PlayerPrefs.GetInt("Mouse Smoothing", (int)FootRace.MouseSteady.How.Auto); set => PlayerPrefs.SetInt("Mouse Smoothing", (int)value); }
        public static string PlayerName { get => PlayerPrefs.GetString("Player Name", ""); set => PlayerPrefs.SetString("Player Name", value); }

        /// <summary>The room of a match they dropped out of, or empty. Saved at once, in case the game is what stops.</summary>
        public static string LastRoom
        {
            get => PlayerPrefs.GetString("Last Room", "");
            set
            {
                if (LastRoom == value) return;
                PlayerPrefs.SetString("Last Room", value);
                PlayerPrefs.Save();
            }
        }

        /// <summary>A number made up on this computer, so a host can tell it's the same player coming back. It says nothing about them.</summary>
        public static ulong RoomKey
        {
            get
            {
                if (ulong.TryParse(PlayerPrefs.GetString("Room Key", ""), out ulong key) && key != 0) return key;
                key = Room.NewKey();
                PlayerPrefs.SetString("Room Key", key.ToString());
                PlayerPrefs.Save();
                return key;
            }
        }

        /// <summary>What their runner wears.</summary>
        public static Style Style
        {
            get => ulong.TryParse(PlayerPrefs.GetString("Style", ""), out ulong number) && Style.TryRead(number, out var style) ? style : default;
            set => PlayerPrefs.SetString("Style", value.Number.ToString());
        }

        /// <summary>The player's fastest time on a course with the usual rules, or null.</summary>
        public static float? Best(string course) => PlayerPrefs.HasKey(BestKey(course)) ? PlayerPrefs.GetFloat(BestKey(course)) : (float?)null;
        public static void KeepBest(string course, float seconds) => PlayerPrefs.SetFloat(BestKey(course), seconds);
        private static string BestKey(string course) => $"Best {MatchSetup.MapsNow} {course}"; // remade courses start afresh
    }

    /// <summary>Shakes the picture after a knock. It only turns the camera, so aiming isn't affected.</summary>
    public sealed class Shake
    {
        private const float Fade = 1.6f;                    // a full shake is over in 1 / this seconds
        private const float Nod = 1.8f, Swing = 1.4f, Roll = 2.2f; // most degrees each way

        /// <summary>How shaken it is, 0 to 1. The turning goes by its square, so small knocks hardly show.</summary>
        public float Amount { get; private set; }

        private float _time;

        public void Add(float amount) => Amount = Mathf.Min(1, Amount + amount);
        /// <summary>At least this shaken. Unlike Add, many small knocks in a row don't build up.</summary>
        public void Raise(float amount) => Amount = Mathf.Max(Amount, amount);
        public void Clear() => Amount = 0;

        public Quaternion Turn(float dt, float strength)
        {
            Amount = Mathf.Max(0, Amount - Fade * dt);
            _time += dt;
            float size = Amount * Amount * strength * Comfort.Shake;
            return size <= 0 ? Quaternion.identity : Quaternion.Euler(Nod * size * Wave(0), Swing * size * Wave(2), Roll * size * Wave(4));
        }

        // Smooth waves rather than a new random place each frame, which would buzz.
        private float Wave(float start) => 0.6f * Mathf.Sin(_time * 47 + start) + 0.4f * Mathf.Sin(_time * 79 + start * 2);
    }

    /// <summary>
    /// Handles smooth hit-flash + Fresnel rim and 3D procedural dissolve on a character's skinned meshes.
    /// Keeps the original URP Lit materials while idle, so normal frames pay zero extra shader or clip cost.
    /// </summary>
    public sealed class HitFlash
    {
        private const float HitLife = 0.22f, Gap = 0.34f;
        private const float DissolveEdge = 0.06f, NoiseScale = 5.4f, VerticalBias = 0.22f;

        private static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");
        private static readonly int SmoothnessId = Shader.PropertyToID("_Smoothness");
        private static readonly int HitAmountId = Shader.PropertyToID("_HitAmount");
        private static readonly int HitColorId = Shader.PropertyToID("_HitColor");
        private static readonly int RimAmountId = Shader.PropertyToID("_RimAmount");
        private static readonly int RimPowerId = Shader.PropertyToID("_RimPower");
        private static readonly int RimColorId = Shader.PropertyToID("_RimColor");
        private static readonly int DissolveId = Shader.PropertyToID("_Dissolve");
        private static readonly int DissolveEdgeId = Shader.PropertyToID("_DissolveEdge");
        private static readonly int DissolveColorId = Shader.PropertyToID("_DissolveColor");
        private static readonly int EdgeGlowId = Shader.PropertyToID("_EdgeGlow");
        private static readonly int NoiseScaleId = Shader.PropertyToID("_NoiseScale");
        private static readonly int VerticalBiasId = Shader.PropertyToID("_VerticalBias");
        private static readonly int HeightMinId = Shader.PropertyToID("_HeightMin");
        private static readonly int HeightMaxId = Shader.PropertyToID("_HeightMax");
        private static readonly int SweepAxisId = Shader.PropertyToID("_SweepAxis");

        private static readonly Color WarmFlash = new Color(1f, 0.96f, 0.88f, 1f);
        private static readonly Color WarmRim = new Color(1f, 0.9f, 0.45f, 1f);
        private static readonly Color SoftRim = new Color(1f, 0.82f, 0.42f, 1f);
        public static readonly Color SpawnEdge = new Color(0.42f, 0.88f, 1f, 1f);
        public static readonly Color KoEdge = new Color(1f, 0.72f, 0.22f, 1f);

        private enum Mode { Idle, Hit, DissolveOut, DissolveIn }

        public bool IsOn => _mode != Mode.Idle;
        public bool IsDissolving => _mode == Mode.DissolveOut || _mode == Mode.DissolveIn;
        public float DissolveAmount => _dissolve;

        private sealed class Part
        {
            public SkinnedMeshRenderer Renderer;
            public Material[] Usual;
            public Material[] HitMats;
            public Material[] DissolveMats;
            public Color[] Colours;
            public float[] Smoothness;
        }

        private readonly List<Part> _parts = new List<Part>();
        private readonly MaterialPropertyBlock _block = new MaterialPropertyBlock();
        private readonly float _heightMin, _heightMax;
        private readonly Vector4 _sweepAxis;
        private Mode _mode = Mode.Idle;
        private float _hitAge = Gap;
        private float _dissolve;
        private float _dissolveTime = 0.4f;
        private Color _edgeColor = SpawnEdge;
        private bool _hasDissolve;

        public HitFlash(Transform body, Material hitRim, Material dissolve = null)
        {
            _hasDissolve = dissolve != null;
            float minH = float.MaxValue, maxH = float.MinValue;
            // Blender FBX characters have local Z as height in bind/skinned object space.
            _sweepAxis = new Vector4(0, 0, 1, 0);

            foreach (var part in body.GetComponentsInChildren<SkinnedMeshRenderer>(true))
            {
                var usual = part.sharedMaterials;
                var hitMats = new Material[usual.Length];
                var dissolveMats = dissolve ? new Material[usual.Length] : null;
                for (int i = 0; i < usual.Length; i++)
                {
                    hitMats[i] = hitRim;
                    if (dissolveMats != null) dissolveMats[i] = dissolve;
                }
                _parts.Add(new Part
                {
                    Renderer = part,
                    Usual = usual,
                    HitMats = hitMats,
                    DissolveMats = dissolveMats,
                    Colours = new Color[usual.Length],
                    Smoothness = new float[usual.Length]
                });
                if (part.sharedMesh && part.name == "Body") // a tall hat would stretch it
                {
                    var b = part.sharedMesh.bounds;
                    minH = Mathf.Min(minH, b.min.z);
                    maxH = Mathf.Max(maxH, b.max.z);
                }
            }
            if (minH < maxH) { _heightMin = minH; _heightMax = maxH; }
            else { _heightMin = 0f; _heightMax = 1.55f; }
            CaptureColours();
        }

        private void CaptureColours()
        {
            foreach (var part in _parts)
            {
                if (!part.Renderer) continue;
                if (_mode == Mode.Idle) part.Usual = part.Renderer.sharedMaterials;
                var mats = part.Usual;
                int count = Mathf.Min(mats.Length, part.Colours.Length);
                for (int i = 0; i < count; i++)
                {
                    var m = mats[i];
                    part.Colours[i] = m && m.HasProperty(BaseColorId) ? m.GetColor(BaseColorId) : Color.white;
                    part.Smoothness[i] = m && m.HasProperty(SmoothnessId) ? m.GetFloat(SmoothnessId) : 0.35f;
                }
            }
        }

        public void Start()
        {
            if (_hitAge < Gap || IsDissolving) return;
            if (_mode == Mode.Idle) CaptureColours();
            _hitAge = 0;
            _mode = Mode.Hit;
            SwapMaterials(hit: true);
            ApplyHit(0f);
        }

        /// <summary>Dissolves the character out from 0 to 1, staying hidden when complete.</summary>
        public void DissolveOut(float duration, Color edgeColor)
        {
            if (!_hasDissolve) return;
            if (_mode == Mode.Idle) CaptureColours();
            _edgeColor = edgeColor;
            _dissolveTime = Mathf.Max(0.05f, duration);
            if (_mode != Mode.DissolveOut) _dissolve = 0f;
            _mode = Mode.DissolveOut;
            SwapMaterials(hit: false);
            ApplyDissolve(_dissolve);
        }

        /// <summary>Materializes the character in from 1 to 0, restoring normal URP Lit materials when done.</summary>
        public void DissolveIn(float duration, Color edgeColor)
        {
            if (!_hasDissolve) return;
            if (_mode == Mode.Idle) CaptureColours();
            _edgeColor = edgeColor;
            _dissolveTime = Mathf.Max(0.05f, duration);
            _dissolve = 1f;
            _mode = Mode.DissolveIn;
            SwapMaterials(hit: false);
            ApplyDissolve(_dissolve);
        }

        /// <summary>Directly previews a dissolve value (0..1) for debugging and screenshot verification.</summary>
        public void SetDissolvePreview(float amount, Color edgeColor)
        {
            if (!_hasDissolve) return;
            if (_mode == Mode.Idle) CaptureColours();
            _edgeColor = edgeColor;
            _dissolve = Mathf.Clamp01(amount);
            _mode = Mode.DissolveOut;
            SwapMaterials(hit: false);
            ApplyDissolve(_dissolve);
        }

        public void Draw(float dt)
        {
            _hitAge += dt;
            switch (_mode)
            {
                case Mode.Hit:
                    if (_hitAge >= HitLife) Restore();
                    else ApplyHit(_hitAge / HitLife);
                    break;
                case Mode.DissolveOut:
                    _dissolve = Mathf.Min(1f, _dissolve + dt / _dissolveTime);
                    ApplyDissolve(_dissolve);
                    break;
                case Mode.DissolveIn:
                    _dissolve = Mathf.Max(0f, _dissolve - dt / _dissolveTime);
                    if (_dissolve <= 0f) Restore();
                    else ApplyDissolve(_dissolve);
                    break;
            }
        }

        public void Stop()
        {
            if (_mode != Mode.Idle) Restore();
            _hitAge = Gap;
            _dissolve = 0f;
        }

        private void SwapMaterials(bool hit)
        {
            foreach (var part in _parts)
            {
                if (!part.Renderer) continue;
                part.Renderer.sharedMaterials = hit ? part.HitMats : part.DissolveMats;
            }
        }

        private void ApplyHit(float t)
        {
            float left = 1f - Mathf.Clamp01(t);
            // When flashes are turned off, skip the white fill flash and show only a gentle rim pulse.
            float hitAmount = Comfort.Flashes ? left * left * left * 0.78f : 0f;
            float rimAmount = Comfort.Flashes ? Mathf.Pow(left, 1.4f) * 1.15f : Mathf.Pow(left, 1.4f) * 0.45f;
            Color rimCol = Comfort.Flashes ? WarmRim : SoftRim;

            foreach (var part in _parts)
            {
                if (!part.Renderer) continue;
                for (int i = 0; i < part.Colours.Length; i++)
                {
                    _block.Clear();
                    _block.SetColor(BaseColorId, part.Colours[i]);
                    _block.SetFloat(SmoothnessId, part.Smoothness[i]);
                    _block.SetFloat(HitAmountId, hitAmount);
                    _block.SetColor(HitColorId, WarmFlash);
                    _block.SetFloat(RimAmountId, rimAmount);
                    _block.SetFloat(RimPowerId, 2.2f);
                    _block.SetColor(RimColorId, rimCol);
                    part.Renderer.SetPropertyBlock(_block, i);
                }
            }
        }

        private void ApplyDissolve(float amount)
        {
            float a = Mathf.Clamp01(amount);
            foreach (var part in _parts)
            {
                if (!part.Renderer) continue;
                for (int i = 0; i < part.Colours.Length; i++)
                {
                    _block.Clear();
                    _block.SetColor(BaseColorId, part.Colours[i]);
                    _block.SetFloat(SmoothnessId, part.Smoothness[i]);
                    _block.SetFloat(DissolveId, a);
                    _block.SetFloat(DissolveEdgeId, DissolveEdge);
                    _block.SetColor(DissolveColorId, _edgeColor);
                    _block.SetFloat(EdgeGlowId, 1.45f);
                    _block.SetFloat(NoiseScaleId, NoiseScale);
                    _block.SetFloat(VerticalBiasId, VerticalBias);
                    _block.SetFloat(HeightMinId, _heightMin);
                    _block.SetFloat(HeightMaxId, _heightMax);
                    _block.SetVector(SweepAxisId, _sweepAxis);
                    part.Renderer.SetPropertyBlock(_block, i);
                }
            }
        }

        private void Restore()
        {
            _mode = Mode.Idle;
            _dissolve = 0f;
            foreach (var part in _parts)
            {
                if (!part.Renderer) continue;
                part.Renderer.sharedMaterials = part.Usual;
                for (int i = 0; i < part.Usual.Length; i++) part.Renderer.SetPropertyBlock(null, i);
            }
        }
    }
}
