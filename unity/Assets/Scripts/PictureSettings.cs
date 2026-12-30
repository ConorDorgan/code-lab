using System;
using System.Collections.Generic;
using UnityEngine;

namespace FootRace
{
    public enum Preset { Auto, Low, Medium, High, Ultra, Custom }
    public enum Smoothing { Off, Fxaa, Smaa, Taa, Msaa2, Msaa4, Msaa8 }
    public enum Upscaler { Simple, Fsr, Stp }
    public enum ScreenMode { Borderless, FullScreen, Windowed }

    /// <summary>Where and how big the picture is. It's only used once the player has said it looks right.</summary>
    [Serializable]
    public sealed class ScreenChoice
    {
        public ScreenMode Mode;
        public int Width, Height; // 0 is the monitor's own size
        public uint HzTop, HzBottom; // as a fraction, because 59.94 isn't 60. 0 is the monitor's own
        public string Monitor = ""; // empty is wherever the game opens

        public ScreenChoice Copy() => (ScreenChoice)MemberwiseClone();
        public bool Same(ScreenChoice o) => Mode == o.Mode && Width == o.Width && Height == o.Height && HzTop == o.HzTop && HzBottom == o.HzBottom && Monitor == o.Monitor;
    }

    /// <summary>Everything the player has chosen about the picture, kept on this computer. Picture.cs makes it so.</summary>
    [Serializable]
    public sealed class PictureSettings
    {
        private const string Saved = "Graphics";

        public static readonly int[] Limits = { 30, 60, 90, 120, 144, 0 }; // 0 is no limit
        public static readonly int[] MenuLimits = { 0, 60, 30 }, AwayLimits = { 0, 30, 10 }; // 0 is the same as the race
        public static readonly int[] ShadowMaps = { 0, 1024, 2048, 4096 };
        public static readonly int[] ShadowReaches = { 30, 50, 80, 120 };

        public const int LeastScale = 50, MostScale = 150, LeastView = 50, MostView = 80, LeastBright = 60, MostBright = 140;

        public ScreenChoice Screen = new ScreenChoice();
        public bool VSync = true, ShowRate;
        public int Limit = 0, MenuLimit = 60, AwayLimit = 30;
        public int View = 60, Brightness = 100;

        // What a preset decides
        public Preset Preset = Preset.Auto;
        public int Scale = 100;
        public Upscaler Upscaler = Upscaler.Fsr;
        public int Sharpness = 60;
        public Smoothing Smoothing = Smoothing.Msaa4;
        public int Shadows = 2, Softness = 2, ShadowReach = 80; // softness is 0 for hard edges to 3
        public int Occlusion;                                   // 0 to 3
        public bool Bloom;
        public int Distance = 2, Detail = 2;                    // 0 to 2

        /// <summary>The preset really being used.</summary>
        public Preset Working => Preset == Preset.Auto ? Suits() : Preset;

        public PictureSettings Copy()
        {
            var copy = (PictureSettings)MemberwiseClone();
            copy.Screen = Screen.Copy();
            return copy;
        }

        public void Use(Preset preset)
        {
            Preset = preset;
            if (preset == Preset.Custom) return;
            // What each part costs was measured on a laptop's Intel UHD at 1920 x 1080: see "The picture" in docs/HANDOVER.md.
            // FSR 1 takes longer there than it saves, so the lighter presets stretch the picture the simple way.
            switch (Working)
            {
                case Preset.Low: Set(80, Upscaler.Simple, Smoothing.Fxaa, 1, 0, 30, 0, false, 1, 0); break;
                case Preset.Medium: Set(100, Upscaler.Simple, Smoothing.Fxaa, 2, 1, 50, 0, false, 2, 1); break;
                case Preset.High: Set(100, Upscaler.Fsr, Smoothing.Msaa4, 2, 2, 80, 2, true, 2, 2); break;
                default: Set(100, Upscaler.Fsr, Smoothing.Msaa8, 3, 3, 120, 3, true, 2, 2); break;
            }
            if (preset == Preset.Auto) Scale = Mathf.Clamp(Mathf.RoundToInt(Scale * Fewer(Working) / 10) * 10, LeastScale, 100);
        }

        private void Set(int scale, Upscaler upscaler, Smoothing smoothing, int shadows, int softness, int reach, int occlusion, bool bloom, int distance, int detail)
        {
            (Scale, Upscaler, Smoothing, Shadows, Softness, ShadowReach, Occlusion, Bloom, Distance, Detail) = (scale, upscaler, smoothing, shadows, softness, reach, occlusion, bloom, distance, detail);
            Sharpness = 60;
        }

        // ---------- Finding what suits this computer ----------

        /// <summary>Chosen from the graphics chip. One built into the processor borrows the computer's memory, so its size says nothing.</summary>
        public static Preset Suits() => Suits(SystemInfo.graphicsDeviceName, SystemInfo.graphicsDeviceVendorID, SystemInfo.graphicsMemorySize);

        public static Preset Suits(string chip, int maker, int memory)
        {
            const int intel = 0x8086, amd = 0x1002, nvidia = 0x10de;
            bool Has(string word) => chip.IndexOf(word, StringComparison.OrdinalIgnoreCase) >= 0;
            if (maker == intel && !Has("Arc")) return Has("HD Graphics") && !Has("UHD") ? Preset.Low : Preset.Medium; // the older ones are plain HD
            if (maker == amd && !Has("RX") && !Has("Pro W")) return Preset.Medium; // Radeon Graphics, Vega and 780M
            if (maker != intel && maker != amd && maker != nvidia) return Preset.Low;
            return memory < 2500 ? Preset.Medium : memory < 7500 ? Preset.High : Preset.Ultra;
        }

        /// <summary>On a screen with more dots than the preset is meant for, draws a smaller share of them.</summary>
        private static float Fewer(Preset preset)
        {
            float dots = (float)Display.main.systemWidth * Display.main.systemHeight;
            float meant = preset <= Preset.Medium ? 1920 * 1080 : preset == Preset.High ? 2560 * 1440 : 3840 * 2160;
            return dots <= 0 ? 1 : Mathf.Min(1, Mathf.Sqrt(meant / dots));
        }

        // ---------- Saving ----------

        public static PictureSettings Load()
        {
            PictureSettings made = null;
            try { made = JsonUtility.FromJson<PictureSettings>(PlayerPrefs.GetString(Saved, "")); }
            catch (ArgumentException e) { Debug.LogWarning($"The saved graphics settings couldn't be read, so the usual ones are used. {e.Message}"); }
            made ??= new PictureSettings();
            made.Tidy();
            made.Use(made.Preset); // so a better preset in a new version, or a new graphics card, is picked up
            return made;
        }

        public void Save()
        {
            PlayerPrefs.SetString(Saved, JsonUtility.ToJson(this));
            PlayerPrefs.Save();
        }

        /// <summary>Makes everything something this computer can do.</summary>
        public void Tidy()
        {
            Screen ??= new ScreenChoice();
            Screen.Monitor ??= "";
            T Known<T>(T value, T usual) where T : Enum => Enum.IsDefined(typeof(T), value) ? value : usual;
            int OneOf(int value, int[] all, int usual) => Array.IndexOf(all, value) >= 0 ? value : usual;
            Screen.Mode = Known(Screen.Mode, ScreenMode.Borderless);
            Preset = Known(Preset, Preset.Auto);
            Smoothing = Known(Smoothing, Smoothing.Fxaa);
            Upscaler = Known(Upscaler, Upscaler.Fsr);
            if (!Smoothings().Contains(Smoothing)) Smoothing = Smoothing.Fxaa;
            if (!Upscalers().Contains(Upscaler)) Upscaler = Upscaler.Simple;
            Limit = OneOf(Limit, Limits, 0);
            MenuLimit = OneOf(MenuLimit, MenuLimits, 60);
            AwayLimit = OneOf(AwayLimit, AwayLimits, 30);
            ShadowReach = OneOf(ShadowReach, ShadowReaches, 50);
            Scale = Mathf.Clamp(Mathf.RoundToInt(Scale / 10f) * 10, LeastScale, MostScale);
            Sharpness = Mathf.Clamp(Sharpness, 0, 100);
            View = Mathf.Clamp(View, LeastView, MostView);
            Brightness = Mathf.Clamp(Brightness, LeastBright, MostBright);
            Shadows = Mathf.Clamp(Shadows, 0, 3);
            Softness = Mathf.Clamp(Softness, 0, 3);
            Occlusion = Mathf.Clamp(Occlusion, 0, 3);
            Distance = Mathf.Clamp(Distance, 0, 2);
            Detail = Mathf.Clamp(Detail, 0, 2);
        }

        /// <summary>The kinds of anti-aliasing this computer can do.</summary>
        public static List<Smoothing> Smoothings()
        {
            var all = new List<Smoothing> { Smoothing.Off, Smoothing.Fxaa, Smoothing.Smaa };
            if (SystemInfo.supportsMotionVectors) all.Add(Smoothing.Taa);
            foreach (var (kind, samples) in new[] { (Smoothing.Msaa2, 2), (Smoothing.Msaa4, 4), (Smoothing.Msaa8, 8) })
            {
                var picture = new RenderTextureDescriptor(256, 256, RenderTextureFormat.DefaultHDR, 24) { msaaSamples = samples };
                if (SystemInfo.GetRenderTextureSupportedMSAASampleCount(picture) == samples) all.Add(kind);
            }
            return all;
        }

        public static List<Upscaler> Upscalers()
        {
            var all = new List<Upscaler> { Upscaler.Simple };
            if (SystemInfo.graphicsShaderLevel >= 45) all.Add(Upscaler.Fsr);
            if (SystemInfo.supportsComputeShaders && SystemInfo.supportsMotionVectors) all.Add(Upscaler.Stp);
            return all;
        }
    }
}
