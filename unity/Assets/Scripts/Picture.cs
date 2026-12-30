using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace FootRace
{
    /// <summary>
    /// Makes the picture the way the player has chosen. The screen and pipeline are set before the first frame, and the rest when the scene opens.
    /// It works on a copy of the pipeline asset, so playing in the editor never changes the project.
    /// </summary>
    [DefaultExecutionOrder(-100)]
    public sealed class Picture : MonoBehaviour
    {
        private static readonly (float From, float To)[] Fogs = { (75, 210), (100, 290), (130, 380) };
        private static readonly float[] Simpler = { 4, 1.5f, 0 }; // how many dots out a simpler version of a model may be
        private const float PastFog = 20; // everything further is the colour of the fog, so isn't drawn

        public Camera[] Cameras = new Camera[0];
        public Light Sun;

        /// <summary>What's being used now.</summary>
        public static PictureSettings Now { get; private set; } = new PictureSettings();
        /// <summary>A menu is open, so frames can be drawn less often.</summary>
        public static bool InMenu;
        /// <summary>Draws as fast as it can, whatever the settings say. Only for measuring.</summary>
        public static bool Unlimited;

        private static RenderPipelineAsset _usual;
        private static int _usualSync;
        private static float _usualLod;
        private static UniversalRenderPipelineAsset _pipeline;
        private static Picture _it;

        private ScreenSpaceAmbientOcclusionVolumeOverride _corners;
        private Bloom _bloom;
        private LiftGammaGain _gamma;
        private VolumeProfile _effects;
        private bool _away;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        private static void Begin()
        {
            InMenu = Unlimited = false;
            Now = PictureSettings.Load();
            _usual = QualitySettings.renderPipeline;
            _usualSync = QualitySettings.vSyncCount;
            _usualLod = QualitySettings.meshLodThreshold;
            _pipeline = Instantiate((UniversalRenderPipelineAsset)GraphicsSettings.currentRenderPipeline);
            _pipeline.name = "Player's Pipeline";
            QualitySettings.renderPipeline = _pipeline;
            RenderPipelineManager.activeRenderPipelineCreated += Upscale;
            Application.quitting += End;
            ScreenControl.Use(Now.Screen);
            Apply();
        }

        private static void End()
        {
            Application.quitting -= End;
            RenderPipelineManager.activeRenderPipelineCreated -= Upscale;
            if (!Application.isEditor) return;
            QualitySettings.renderPipeline = _usual;
            QualitySettings.vSyncCount = _usualSync;
            QualitySettings.meshLodThreshold = _usualLod;
        }

        /// <summary>Uses and keeps these settings.</summary>
        public static void Change(Action<PictureSettings> change)
        {
            change(Now);
            Now.Tidy();
            Now.Save();
            Apply();
        }

        private static void Apply()
        {
            var s = Now;
            _pipeline.renderScale = s.Scale / 100f;
            _pipeline.msaaSampleCount = Stp ? 1 : s.Smoothing == Smoothing.Msaa2 ? 2 : s.Smoothing == Smoothing.Msaa4 ? 4 : s.Smoothing == Smoothing.Msaa8 ? 8 : 1;
            _pipeline.fsrOverrideSharpness = true;
            _pipeline.fsrSharpness = s.Sharpness / 100f;
            _pipeline.shadowDistance = s.ShadowReach;
            _pipeline.shadowCascadeCount = s.ShadowReach > 50 ? 4 : 2;
            _pipeline.cascade2Split = 0.28f;
            _pipeline.cascade4Split = new Vector3(0.1f, 0.25f, 0.5f);
            if (s.Shadows > 0) _pipeline.mainLightShadowmapResolution = PictureSettings.ShadowMaps[s.Shadows];
            QualitySettings.meshLodThreshold = Simpler[s.Detail];
            Upscale();
            if (_it) _it.Look();
        }

        /// <summary>STP does its own smoothing, in place of the anti-aliasing setting.</summary>
        public static bool Stp => Now.Upscaler == Upscaler.Stp && Now.Scale <= 100;

        /// <summary>Is there anything for the sharpness setting to do?</summary>
        public static bool CanSharpen => Now.Upscaler == Upscaler.Fsr && Now.Scale < 100 || Now.Smoothing == Smoothing.Taa && !Stp;

        private static void Upscale()
        {
            if (!(RenderPipelineManager.currentPipeline is UniversalRenderPipeline drawing)) return; // it isn't made until the first frame
            string id = Stp ? "unity.stp" : Now.Upscaler == Upscaler.Fsr && Now.Scale < 100 ? "amd.fsr1" : "unity.auto";
            if (!drawing.SetUpscaler(id)) Debug.LogWarning($"This version of Unity has no upscaler called {id}.");
        }

        private void Awake()
        {
            _it = this;
            _effects = ScriptableObject.CreateInstance<VolumeProfile>();
            _corners = _effects.Add<ScreenSpaceAmbientOcclusionVolumeOverride>(true);
            _corners.mode = ScreenSpaceAmbientOcclusionMode.SSAO;
            _corners.method = ScreenSpaceAmbientOcclusionNoiseMethod.BlueNoise;
            _corners.radius = 0.3f;
            _corners.directLightingStrength = 0.25f;
            _corners.falloffDistance = 100;
            // Unity's own Medium works at half size, which looks rough, so these are set one by one.
            _corners.downsample = false;
            _corners.blurQuality = ScreenSpaceAmbientOcclusionBlurQuality.High;
            _corners.depthSource = ScreenSpaceAmbientOcclusionDepthSource.DepthNormals;
            _corners.normalQuality = ScreenSpaceAmbientOcclusionNormalQuality.Medium;
            _bloom = _effects.Add<Bloom>();
            _gamma = _effects.Add<LiftGammaGain>();
            var volume = gameObject.AddComponent<Volume>();
            volume.priority = 10;
            volume.sharedProfile = _effects;
            Look();
        }

        private void OnDestroy() => Destroy(_effects);

        /// <summary>The parts of the picture that belong to the scene.</summary>
        private void Look()
        {
            var s = Now;
            Sun.shadows = s.Shadows == 0 ? LightShadows.None : s.Softness == 0 ? LightShadows.Hard : LightShadows.Soft;
            Sun.GetUniversalAdditionalLightData().softShadowQuality = s.Softness <= 1 ? SoftShadowQuality.Low : s.Softness == 2 ? SoftShadowQuality.Medium : SoftShadowQuality.High;
            var (from, to) = Fogs[s.Distance];
            RenderSettings.fogStartDistance = from;
            RenderSettings.fogEndDistance = to;
            foreach (var eye in Cameras)
            {
                eye.farClipPlane = to + PastFog;
                var data = eye.GetUniversalAdditionalCameraData();
                data.antialiasing = Stp ? AntialiasingMode.TemporalAntiAliasing : s.Smoothing == Smoothing.Fxaa ? AntialiasingMode.FastApproximateAntialiasing
                    : s.Smoothing == Smoothing.Smaa ? AntialiasingMode.SubpixelMorphologicalAntiAliasing : s.Smoothing == Smoothing.Taa ? AntialiasingMode.TemporalAntiAliasing : AntialiasingMode.None;
                data.antialiasingQuality = AntialiasingQuality.High;
                data.taaSettings.quality = TemporalAAQuality.High;
                data.taaSettings.contrastAdaptiveSharpening = Stp ? 0 : s.Sharpness / 100f;
            }
            _corners.intensity = s.Occlusion == 0 ? 0 : 0.6f;
            _corners.quality = s.Occlusion <= 1 ? ScreenSpaceAmbientOcclusionQuality.Low : ScreenSpaceAmbientOcclusionQuality.Custom;
            _corners.sampleCount = s.Occlusion == 3 ? ScreenSpaceAmbientOcclusionSampleCount.High : ScreenSpaceAmbientOcclusionSampleCount.Medium;
            _bloom.threshold.Override(1);
            _bloom.scatter.Override(0.55f);
            _bloom.intensity.Override(s.Bloom ? 0.22f : 0);
            _gamma.gamma.Override(new Vector4(1, 1, 1, (s.Brightness - 100) / 100f));
        }

        // ---------- How often to draw ----------

        private void OnApplicationFocus(bool here) => _away = !here && !Application.isEditor;

        private void Update()
        {
            if (Unlimited)
            {
                QualitySettings.vSyncCount = 0;
                Application.targetFrameRate = -1;
                return;
            }
            var s = Now;
            int menus = InMenu ? s.MenuLimit : 0, limit = _away && s.AwayLimit > 0 ? s.AwayLimit : menus > 0 && (s.Limit == 0 || menus < s.Limit) ? menus : s.Limit;
            // Waiting for the screen ignores any limit, so a slower limit waits for every second, third or fourth picture, or if it won't divide, doesn't wait.
            float times = limit == 0 ? 1 : Mathf.Max(1, (float)Screen.currentResolution.refreshRateRatio.value / limit);
            int sync = s.VSync && times < 4.1f && Mathf.Abs(times - Mathf.Round(times)) < 0.05f ? Mathf.RoundToInt(times) : 0;
            if (QualitySettings.vSyncCount != sync) QualitySettings.vSyncCount = sync;
            int target = limit == 0 || sync > 0 ? -1 : limit;
            if (Application.targetFrameRate != target) Application.targetFrameRate = target;
        }
    }

    /// <summary>Moves, resizes and changes the kind of window. None of it does anything in the editor.</summary>
    public static class ScreenControl
    {
        /// <summary>The sizes this monitor can show, smallest first.</summary>
        public static List<Vector2Int> Sizes()
        {
            var own = Own;
            return Screen.resolutions.Select(r => new Vector2Int(r.width, r.height)).Append(own).Distinct()
                .Where(r => r.x >= 1024 && r.y >= 576).OrderBy(r => r.x).ThenBy(r => r.y).ToList();
        }

        /// <summary>The refresh rates at one size, slowest first.</summary>
        public static List<RefreshRate> Rates(Vector2Int size)
        {
            var all = Screen.resolutions.Where(r => r.width == size.x && r.height == size.y).Select(r => r.refreshRateRatio).Distinct().OrderBy(r => r.value).ToList();
            if (all.Count == 0) all.Add(Screen.currentResolution.refreshRateRatio);
            return all;
        }

        public static Vector2Int Own => new Vector2Int(Display.main.systemWidth, Display.main.systemHeight);

        public static List<DisplayInfo> Monitors()
        {
            var all = new List<DisplayInfo>();
            Screen.GetDisplayLayout(all);
            return all;
        }

        /// <summary>The size a choice comes to on this monitor. One it can't show becomes the monitor's own.</summary>
        public static Vector2Int Size(ScreenChoice choice)
        {
            var size = new Vector2Int(choice.Width, choice.Height);
            return Sizes().Contains(size) ? size : Own;
        }

        public static RefreshRate Rate(ScreenChoice choice)
        {
            var all = Rates(Size(choice));
            var same = all.Where(r => r.numerator == choice.HzTop && r.denominator == choice.HzBottom).ToList();
            return same.Count > 0 ? same[0] : all[all.Count - 1];
        }

        public static void Use(ScreenChoice choice)
        {
            if (Application.isEditor) return;
            var monitor = Monitors().FirstOrDefault(m => m.name == choice.Monitor);
            if (choice.Monitor.Length > 0 && !string.IsNullOrEmpty(monitor.name) && !monitor.Equals(Screen.mainWindowDisplayInfo))
                Screen.MoveMainWindowTo(monitor, Vector2Int.zero).completed += _ => Resize(choice);
            else Resize(choice);
        }

        private static void Resize(ScreenChoice choice)
        {
            var size = Size(choice);
            var mode = choice.Mode == ScreenMode.FullScreen ? FullScreenMode.ExclusiveFullScreen : choice.Mode == ScreenMode.Windowed ? FullScreenMode.Windowed : FullScreenMode.FullScreenWindow;
            if (mode == FullScreenMode.ExclusiveFullScreen) Screen.SetResolution(size.x, size.y, mode, Rate(choice));
            else if (Screen.fullScreenMode != mode || Screen.width != size.x || Screen.height != size.y) Screen.SetResolution(size.x, size.y, mode);
        }
    }
}
