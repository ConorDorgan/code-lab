#if UNITY_EDITOR || DEVELOPMENT_BUILD
using System;
using System.Collections;
using System.IO;
using System.Linq;
using System.Reflection;
using UnityEngine;

namespace FootRace
{
    /// <summary>
    /// Tries every screen and picture choice in a built game by itself, about a minute and a half: start it with -screens and a folder.
    /// Writes what the screen really did to screens.txt, with a picture of each, then puts the player's settings back.
    /// </summary>
    public sealed class ScreenCheck : MonoBehaviour
    {
        private const string Saved = "Graphics";

        private string _folder;
        private Game _game;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void FromCommandLine()
        {
            var said = Environment.GetCommandLineArgs();
            int i = Array.IndexOf(said, "-screens");
            if (i >= 0 && i + 1 < said.Length) new GameObject("Screen Check").AddComponent<ScreenCheck>()._folder = said[i + 1];
        }

        private void Say(string line) => File.AppendAllText(Path.Combine(_folder, "screens.txt"), line + "\n");
        private static string Now => $"{Screen.width}x{Screen.height} {Screen.fullScreenMode} monitor {Screen.currentResolution.width}x{Screen.currentResolution.height} {Screen.currentResolution.refreshRateRatio.value:0.##} Hz";

        private IEnumerator Start()
        {
            _game = FindAnyObjectByType<Game>();
            Application.runInBackground = true;
            string before = PlayerPrefs.GetString(Saved, "");
            yield return new WaitForSecondsRealtime(4);
            Say("start: " + Now + ", has focus " + Application.isFocused);

            var parts = Environment.GetCommandLineArgs().Contains("-keeponly") ? new[] { Keeping() } : new[] { Choices(), Limits(), Sizes(), Keeping() };
            foreach (var part in parts)
            {
                while (true)
                {
                    object wait;
                    try { if (!part.MoveNext()) break; wait = part.Current; }
                    catch (Exception e) { Say("FAILED " + e); break; }
                    yield return wait;
                }
            }

            Picture.Change(p => p.Screen = new ScreenChoice());
            ScreenControl.Use(Picture.Now.Screen);
            yield return new WaitForSecondsRealtime(1.5f);
            Say("end: " + Now);
            if (before.Length > 0) PlayerPrefs.SetString(Saved, before); else PlayerPrefs.DeleteKey(Saved);
            PlayerPrefs.Save();
            Say("over");
            Application.Quit();
        }

        private void Shoot(string name) => ScreenCapture.CaptureScreenshot(Path.Combine(_folder, name + ".png"));

        private IEnumerator Choices()
        {
            _game.PlayAgain("crystal_cavern", 1);
            yield return new WaitForSecondsRealtime(2);
            foreach (Smoothing smoothing in Enum.GetValues(typeof(Smoothing)))
            {
                Picture.Change(p => { p.Use(Preset.High); p.Preset = Preset.Custom; p.Smoothing = smoothing; });
                yield return new WaitForSecondsRealtime(0.7f);
                Shoot("smoothing_" + smoothing);
                yield return new WaitForSecondsRealtime(0.4f);
            }
            foreach (Upscaler upscaler in Enum.GetValues(typeof(Upscaler)))
                foreach (int scale in new[] { 50, 100, 150 })
                {
                    Picture.Change(p => { p.Use(Preset.High); p.Preset = Preset.Custom; p.Upscaler = upscaler; p.Scale = scale; });
                    yield return new WaitForSecondsRealtime(0.7f);
                    Shoot($"upscaler_{upscaler}_{scale}");
                    yield return new WaitForSecondsRealtime(0.4f);
                }
        }

        private IEnumerator Limits()
        {
            foreach (var (sync, limit) in new[] { (false, 0), (true, 0), (false, 60), (false, 30) })
            {
                Picture.Change(p => { p.Use(Preset.Low); p.Scale = 50; p.VSync = sync; p.Limit = limit; });
                yield return new WaitForSecondsRealtime(0.5f);
                int from = Time.frameCount;
                float at = Time.realtimeSinceStartup, most = 0;
                while (Time.realtimeSinceStartup - at < 3) { yield return null; most = Mathf.Max(most, Time.unscaledDeltaTime); }
                Say($"vsync {sync} limit {limit}: {(Time.frameCount - from) / (Time.realtimeSinceStartup - at):0.0} fps, longest {most * 1000:0.0} ms");
            }
            Picture.Change(p => { p.Use(Preset.High); p.VSync = false; p.Limit = 0; });
        }

        private IEnumerator Sizes()
        {
            var all = ScreenControl.Sizes();
            Say("sizes: " + string.Join(", ", all.Select(s => $"{s.x}x{s.y} ({string.Join("/", ScreenControl.Rates(s).Select(r => r.value.ToString("0.##")))})")));
            var some = all.Where(s => s != ScreenControl.Own).ToList();
            if (some.Count > 3) some = new[] { some[0], some[some.Count / 2], some[some.Count - 1] }.ToList();
            some.Add(ScreenControl.Own);
            foreach (ScreenMode mode in Enum.GetValues(typeof(ScreenMode)))
                foreach (var size in some)
                {
                    var rates = ScreenControl.Rates(size);
                    foreach (var rate in mode == ScreenMode.FullScreen && rates.Count > 1 ? new[] { rates[0], rates[rates.Count - 1] } : new[] { rates[rates.Count - 1] })
                    {
                        ScreenControl.Use(new ScreenChoice { Mode = mode, Width = size.x, Height = size.y, HzTop = rate.numerator, HzBottom = rate.denominator });
                        yield return new WaitForSecondsRealtime(1.5f);
                        Say($"asked {mode} {size.x}x{size.y} {rate.value:0.##} Hz: {Now}");
                        Shoot($"screen_{mode}_{size.x}x{size.y}");
                        yield return new WaitForSecondsRealtime(0.3f);
                    }
                }
            ScreenControl.Use(new ScreenChoice());
            yield return new WaitForSecondsRealtime(1);
        }

        /// <summary>Presses the real buttons: leaves the question alone until it runs out, then again pressing Keep.</summary>
        private IEnumerator Keeping()
        {
            var menus = _game.Menus;
            var wanted = typeof(Menus).GetField("_wanted", BindingFlags.NonPublic | BindingFlags.Instance);
            foreach (bool keep in new[] { false, true })
            {
                menus.Settings.onClick.Invoke();
                yield return null;
                var size = ScreenControl.Sizes()[0];
                wanted.SetValue(menus, new ScreenChoice { Mode = ScreenMode.Windowed, Width = size.x, Height = size.y });
                Say("before Apply: " + Now);
                menus.SettingsApply.onClick.Invoke();
                yield return new WaitForSecondsRealtime(2);
                Say($"after Apply: {Now}, asking {menus.KeepScreen.activeInHierarchy}, \"{menus.KeepWords.text}\"");
                Shoot("keep");
                yield return new WaitForSecondsRealtime(0.5f); // the picture is only taken once the frame is over
                if (keep) menus.Keep.onClick.Invoke();
                else
                {
                    yield return new WaitForSecondsRealtime(11.5f);
                    Say($"at 13.5 s: {Now}, asking {menus.KeepScreen.activeInHierarchy}, \"{menus.KeepWords.text}\"");
                }
                yield return new WaitForSecondsRealtime(3.5f);
                Say($"{(keep ? "pressed Keep" : "ran out")}: {Now}, asking {menus.KeepScreen.activeInHierarchy}, saved {Picture.Now.Screen.Mode} {Picture.Now.Screen.Width}x{Picture.Now.Screen.Height}");
            }
        }
    }
}
#endif
