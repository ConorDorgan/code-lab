using System.IO;
using TMPro;
using UnityEditor;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.UI;
using Image = UnityEngine.UI.Image;
using Button = UnityEngine.UI.Button;

namespace FootRace.Editor
{
    /// <summary>Makes the clock, health bar, course list and finish, in the browser version's colours.</summary>
    public static class HudBuilder
    {
        private const string RoundedPath = "Assets/UI/Rounded.png";
        private static readonly Color Ink = Colour("#14304a"), Gold = Colour("#ffc93c"), GoldInk = Colour("#3b2a00"), Green = Colour("#4fbf5b"), Soft = Colour("#e8f3fb");

        private static Color Colour(string hex) => ColorUtility.TryParseHtmlString(hex, out var c) ? c : Color.magenta;

        public static Hud Build()
        {
            var events = new GameObject("Event System");
            events.AddComponent<EventSystem>();
            events.AddComponent<InputSystemUIInputModule>();

            var root = new GameObject("HUD", typeof(RectTransform));
            var canvas = root.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            var scaler = root.AddComponent<UnityEngine.UI.CanvasScaler>();
            scaler.uiScaleMode = UnityEngine.UI.CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920, 1080);
            scaler.matchWidthOrHeight = 0.5f;
            root.AddComponent<UnityEngine.UI.GraphicRaycaster>();
            var hud = root.AddComponent<Hud>();

            Race(hud, root.transform);
            Menu(hud, root.transform);
            Finish(hud, root.transform);
            hud.Race.SetActive(false);
            hud.Finish.SetActive(false);
            return hud;
        }

        private static void Race(Hud hud, Transform root)
        {
            var race = Fill("Race", root);
            hud.Race = race.gameObject;

            var name = Panel("Course", race, Color.white);
            Pin(name, new Vector2(0, 1), new Vector2(32, -32), new Vector2(380, 68));
            hud.Course = Text("Text", name, "", 34, Ink);

            var clock = Panel("Clock", race, Color.white);
            Pin(clock, Vector2.one, new Vector2(-32, -32), new Vector2(180, 80));
            hud.Clock = Text("Text", clock, "0.0", 48, Ink);

            var health = Panel("Health", race, Ink);
            Pin(health, Vector2.zero, new Vector2(32, 32), new Vector2(340, 52));
            var track = Fill("Track", health);
            track.offsetMin = Vector2.one * 6;
            track.offsetMax = Vector2.one * -6;
            hud.HealthBar = Panel("Bar", track, Green);
            Stretch(hud.HealthBar);
            hud.Health = Text("Text", health, "Health 100", 28, Color.white);

            var hint = Panel("Hint", race, Color.white);
            Pin(hint, new Vector2(0.5f, 0), new Vector2(0, 32), new Vector2(1120, 92));
            Text("Text", hint, "WASD to run, Space to jump, E to dive, F to shove. R starts again, Esc shows the courses.\nJump at an orange wall and run along it, then jump again to push off.", 23, Ink);
            hud.Hint = hint.gameObject;
        }

        private static void Menu(Hud hud, Transform root)
        {
            var menu = Fill("Menu", root);
            hud.Menu = menu.gameObject;
            var panel = Panel("Panel", menu, Color.white);
            Pin(panel, Vector2.one / 2, Vector2.zero, new Vector2(1240, 800));
            Pin(Text("Title", panel, "Rigger Run", 72, Ink).rectTransform, new Vector2(0.5f, 1), new Vector2(0, -36), new Vector2(1100, 90));
            Pin(Text("Subtitle", panel, "Pick a course", 34, Ink).rectTransform, new Vector2(0.5f, 1), new Vector2(0, -124), new Vector2(1100, 46));

            string[] names = { "Easy", "Medium", "Hard" };
            hud.Columns = new Transform[names.Length];
            for (int i = 0; i < names.Length; i++)
            {
                var column = Child(names[i], panel);
                Pin(column, new Vector2(0.5f, 1), new Vector2((i - 1) * 390, -190), new Vector2(360, 480));
                var layout = column.gameObject.AddComponent<UnityEngine.UI.VerticalLayoutGroup>();
                layout.spacing = 12;
                layout.childControlWidth = layout.childControlHeight = true;
                layout.childForceExpandHeight = false;
                Tall(Text("Heading", column, names[i], 34, Ink), 48);
                hud.Columns[i] = column;
            }
            hud.CourseButton = MakeButton("Course Button", panel, "Course", Soft, Ink);
            Tall(hud.CourseButton, 72);
            hud.CourseButton.gameObject.SetActive(false);
            hud.Resume = MakeButton("Resume", panel, "Carry on", Gold, GoldInk);
            Pin((RectTransform)hud.Resume.transform, new Vector2(0.5f, 0), new Vector2(0, 32), new Vector2(360, 80));
        }

        private static void Finish(Hud hud, Transform root)
        {
            var finish = Fill("Finish", root);
            hud.Finish = finish.gameObject;
            var panel = Panel("Panel", finish, Color.white);
            Pin(panel, new Vector2(0.5f, 1), new Vector2(0, -80), new Vector2(1000, 230)); // clear of the runner's victory dance
            hud.Result = Text("Result", panel, "", 52, Ink);
            Pin(hud.Result.rectTransform, new Vector2(0.5f, 1), new Vector2(0, -24), new Vector2(940, 76));
            hud.Again = MakeButton("Again", panel, "Run it again", Soft, Ink);
            hud.Next = MakeButton("Next", panel, "Next course", Gold, GoldInk);
            hud.Back = MakeButton("Back", panel, "All courses", Soft, Ink);
            var row = new[] { hud.Again, hud.Next, hud.Back };
            for (int i = 0; i < row.Length; i++) Pin((RectTransform)row[i].transform, new Vector2(0.5f, 0), new Vector2((i - 1) * 316, 28), new Vector2(296, 80));
        }

        // ---------- Pieces ----------

        private static RectTransform Child(string name, Transform parent)
        {
            var rect = (RectTransform)new GameObject(name, typeof(RectTransform)).transform;
            rect.SetParent(parent, false);
            return rect;
        }

        private static RectTransform Fill(string name, Transform parent)
        {
            var rect = Child(name, parent);
            Stretch(rect);
            return rect;
        }

        private static void Stretch(RectTransform rect)
        {
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.offsetMin = rect.offsetMax = Vector2.zero;
        }

        private static void Pin(RectTransform rect, Vector2 corner, Vector2 at, Vector2 size)
        {
            rect.anchorMin = rect.anchorMax = rect.pivot = corner;
            rect.anchoredPosition = at;
            rect.sizeDelta = size;
        }

        private static void Tall(Component c, float height)
        {
            var element = c.gameObject.AddComponent<UnityEngine.UI.LayoutElement>();
            element.minHeight = element.preferredHeight = height;
        }

        private static RectTransform Panel(string name, Transform parent, Color colour)
        {
            var rect = Child(name, parent);
            var image = rect.gameObject.AddComponent<Image>();
            image.sprite = Rounded();
            image.type = Image.Type.Sliced;
            image.pixelsPerUnitMultiplier = 2;
            image.color = colour;
            image.raycastTarget = false;
            return rect;
        }

        private static TextMeshProUGUI Text(string name, Transform parent, string words, float size, Color colour)
        {
            var text = Fill(name, parent).gameObject.AddComponent<TextMeshProUGUI>();
            text.text = words;
            text.fontSize = size;
            text.fontStyle = FontStyles.Bold;
            text.color = colour;
            text.alignment = TextAlignmentOptions.Center;
            text.raycastTarget = false;
            return text;
        }

        private static Button MakeButton(string name, Transform parent, string words, Color colour, Color ink)
        {
            var rect = Panel(name, parent, colour);
            var image = rect.GetComponent<Image>();
            image.raycastTarget = true;
            var button = rect.gameObject.AddComponent<Button>();
            button.targetGraphic = image;
            var colours = button.colors;
            colours.highlightedColor = colours.selectedColor = new Color(0.88f, 0.88f, 0.88f);
            colours.pressedColor = new Color(0.75f, 0.75f, 0.75f);
            button.colors = colours;
            Text("Text", rect, words, 32, ink);
            return button;
        }

        /// <summary>A white rounded square that stretches to any size.</summary>
        private static Sprite Rounded()
        {
            var made = AssetDatabase.LoadAssetAtPath<Sprite>(RoundedPath);
            if (made) return made;
            const int size = 96, radius = 40;
            var picture = new Texture2D(size, size, TextureFormat.RGBA32, false);
            for (int y = 0; y < size; y++)
                for (int x = 0; x < size; x++)
                {
                    float dx = Mathf.Max(0, Mathf.Abs(x + 0.5f - size / 2f) - (size / 2f - radius)), dy = Mathf.Max(0, Mathf.Abs(y + 0.5f - size / 2f) - (size / 2f - radius));
                    picture.SetPixel(x, y, new Color(1, 1, 1, Mathf.Clamp01(radius + 0.5f - Mathf.Sqrt(dx * dx + dy * dy))));
                }
            Directory.CreateDirectory(Path.GetDirectoryName(RoundedPath));
            File.WriteAllBytes(RoundedPath, picture.EncodeToPNG());
            Object.DestroyImmediate(picture);
            AssetDatabase.ImportAsset(RoundedPath);
            var importer = (TextureImporter)AssetImporter.GetAtPath(RoundedPath);
            importer.textureType = TextureImporterType.Sprite;
            importer.spriteImportMode = SpriteImportMode.Single;
            importer.spriteBorder = Vector4.one * 44;
            importer.mipmapEnabled = false;
            importer.SaveAndReimport();
            return AssetDatabase.LoadAssetAtPath<Sprite>(RoundedPath);
        }
    }
}
