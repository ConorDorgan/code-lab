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

            Aiming(hud, race);

            var item = Panel("Item", race, Color.white);
            Pin(item, Vector2.one, new Vector2(-32, -128), new Vector2(560, 100));
            hud.Item = item.gameObject;
            var icon = Child("Icon", item);
            Pin(icon, new Vector2(0, 0.5f), new Vector2(14, 0), new Vector2(76, 76));
            hud.ItemIcon = icon.gameObject.AddComponent<UnityEngine.UI.RawImage>();
            hud.ItemIcon.raycastTarget = false;
            hud.ItemText = Text("Text", item, "", 23, Ink);
            hud.ItemText.alignment = TextAlignmentOptions.Left;
            hud.ItemText.rectTransform.offsetMin = new Vector2(104, 0);

            var note = Panel("Note", race, Color.white);
            Pin(note, new Vector2(0.5f, 1), new Vector2(0, -32), new Vector2(720, 116));
            hud.NotePanel = note.gameObject;
            hud.NoteText = Text("Text", note, "", 25, Ink);

            var health = Panel("Health", race, Ink);
            Pin(health, Vector2.zero, new Vector2(32, 32), new Vector2(340, 52));
            var track = Fill("Track", health);
            track.offsetMin = Vector2.one * 6;
            track.offsetMax = Vector2.one * -6;
            hud.HealthBar = Panel("Bar", track, Green);
            Stretch(hud.HealthBar);
            hud.Health = Text("Text", health, "Health 100", 28, Color.white);

            var hint = Panel("Hint", race, Color.white);
            Pin(hint, new Vector2(0.5f, 0), new Vector2(0, 32), new Vector2(1120, 116));
            Text("Text", hint, "WASD to run, Space to jump, E to dive, F to shove. R starts again, Esc shows the courses.\nJump at an orange wall and run along it, then jump again to push off.\nPurple boxes hold pick-ups: left click uses one, hold right click to aim a weapon.", 23, Ink);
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
            hud.Mute = MakeButton("Mute", panel, "Sound on", Soft, Ink);
            Pin((RectTransform)hud.Mute.transform, new Vector2(1, 0), new Vector2(-32, 32), new Vector2(220, 80));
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

        private static void Aiming(Hud hud, Transform race)
        {
            var hurt = Picture("Hurt", race, Drawn("Edges", 128, (x, y) =>
            {
                float edge = Mathf.Max(Mathf.Abs(x), Mathf.Abs(y));
                return Fade("#d3221a", Mathf.InverseLerp(0.6f, 1, edge));
            }));
            Stretch(hurt);
            hud.Hurt = hurt.gameObject.AddComponent<CanvasGroup>();
            hud.Hurt.alpha = 0;

            // Seen from the middle, in halves of the screen's height.
            var scope = Fill("Scope", race);
            hud.Scope = scope.gameObject;
            var glass = Picture("Glass", scope, Drawn("Scope", 1024, (x, y) =>
            {
                float away = Mathf.Sqrt(x * x + y * y);
                if (away > 0.885f) return Fade("#0b1e30", 1);
                if (away > 0.835f) return Fade("#14304a", Mathf.InverseLerp(0.835f, 0.84f, away));
                return Fade("#14304a", Mathf.Min(Mathf.Abs(x), Mathf.Abs(y)) < 0.0025f ? 1 : 0);
            }));
            glass.anchorMin = new Vector2(0.5f, 0);
            glass.anchorMax = new Vector2(0.5f, 1);
            glass.offsetMin = glass.offsetMax = Vector2.zero;
            var square = glass.gameObject.AddComponent<UnityEngine.UI.AspectRatioFitter>();
            square.aspectMode = UnityEngine.UI.AspectRatioFitter.AspectMode.HeightControlsWidth;
            square.aspectRatio = 1;
            hud.ScopeLeft = Side("Left", scope, 0);
            hud.ScopeRight = Side("Right", scope, 1);

            hud.Cross = Child("Crosshair", race);
            Pin(hud.Cross, Vector2.one / 2, Vector2.zero, Vector2.zero);
            Bar("Dot", hud.Cross, 8, 8, 0);
            hud.Ticks = new[] { Bar("Up", hud.Cross, 6, 22, 0), Bar("Down", hud.Cross, 6, 22, 0), Bar("Left", hud.Cross, 22, 6, 0), Bar("Right", hud.Cross, 22, 6, 0) };

            var mark = Child("Hit Mark", race);
            Pin(mark, Vector2.one / 2, Vector2.zero, Vector2.zero);
            for (int i = 0; i < 4; i++)
            {
                float turn = 45 + 90 * i;
                Bar("Stroke", mark, 6, 24, turn).anchoredPosition = Quaternion.Euler(0, 0, turn) * Vector2.up * 30;
            }
            hud.HitMark = mark.gameObject.AddComponent<CanvasGroup>();
            hud.HitMark.alpha = 0;

            hud.Lock = Picture("Lock", race, Drawn("Lock", 128, (x, y) =>
            {
                float across = Mathf.Abs(x), up = Mathf.Abs(y), outer = Mathf.Max(across, up), inner = Mathf.Min(across, up);
                if (inner < 0.36f || outer < 0.76f) return Fade("#ffffff", 0);
                return outer > 0.95f || outer < 0.8f || inner < 0.41f ? Fade("#ffffff", 1) : Fade("#ff5a36", 1);
            }));
            Pin(hud.Lock, Vector2.one / 2, Vector2.zero, new Vector2(80, 80));
        }

        private static RectTransform Side(string name, Transform parent, float x)
        {
            var side = Child(name, parent);
            side.gameObject.AddComponent<Image>().color = Colour("#0b1e30");
            side.GetComponent<Image>().raycastTarget = false;
            side.anchorMin = new Vector2(x, 0);
            side.anchorMax = new Vector2(x, 1);
            side.pivot = new Vector2(x, 0.5f);
            side.anchoredPosition = Vector2.zero;
            return side;
        }

        /// <summary>A white bar with a dark edge, so it shows on anything.</summary>
        private static RectTransform Bar(string name, Transform parent, float wide, float tall, float turn)
        {
            var back = Child(name, parent);
            back.gameObject.AddComponent<Image>().color = Ink;
            back.GetComponent<Image>().raycastTarget = false;
            Pin(back, Vector2.one / 2, Vector2.zero, new Vector2(wide + 5, tall + 5));
            back.localRotation = Quaternion.Euler(0, 0, turn);
            var front = Child("White", back);
            front.gameObject.AddComponent<Image>().raycastTarget = false;
            Pin(front, Vector2.one / 2, Vector2.zero, new Vector2(wide, tall));
            return back;
        }

        // ---------- Pieces ----------

        private static RectTransform Picture(string name, Transform parent, Texture2D texture)
        {
            var rect = Child(name, parent);
            var image = rect.gameObject.AddComponent<UnityEngine.UI.RawImage>();
            image.texture = texture;
            image.raycastTarget = false;
            return rect;
        }

        private static Color Fade(string hex, float alpha)
        {
            var c = Colour(hex);
            c.a = alpha;
            return c;
        }

        /// <summary>Makes a picture from a function of x and y, which go from -1 to 1.</summary>
        private static Texture2D Drawn(string name, int size, System.Func<float, float, Color> colour)
        {
            string path = $"Assets/UI/{name}.png";
            var picture = new Texture2D(size, size, TextureFormat.RGBA32, false);
            for (int y = 0; y < size; y++)
                for (int x = 0; x < size; x++) picture.SetPixel(x, y, colour((x + 0.5f) / size * 2 - 1, (y + 0.5f) / size * 2 - 1));
            Directory.CreateDirectory("Assets/UI");
            File.WriteAllBytes(path, picture.EncodeToPNG());
            Object.DestroyImmediate(picture);
            AssetDatabase.ImportAsset(path);
            var importer = (TextureImporter)AssetImporter.GetAtPath(path);
            importer.alphaIsTransparency = true;
            importer.mipmapEnabled = false;
            importer.wrapMode = TextureWrapMode.Clamp;
            importer.textureCompression = TextureImporterCompression.Uncompressed;
            importer.SaveAndReimport();
            return AssetDatabase.LoadAssetAtPath<Texture2D>(path);
        }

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
