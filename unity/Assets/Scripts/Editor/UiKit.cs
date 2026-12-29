using System.IO;
using System.Linq;
using TMPro;
using UnityEditor;
using UnityEngine;
using Image = UnityEngine.UI.Image;
using RawImage = UnityEngine.UI.RawImage;
using Button = UnityEngine.UI.Button;

namespace FootRace.Editor
{
    /// <summary>
    /// The pieces every screen is built from. The look is a rigging crew's kit in toy plastic: bolted signboards, hazard tape, and thick leaning
    /// buttons with an edge they sink on to. The shapes come from art/scripts/ui.py.
    /// </summary>
    public static partial class HudBuilder
    {
        private const string Folder = "Assets/UI/";
        private const float Edge = 5, Lip = 9, Lean = 0.13f;

        private static readonly Color Ink = Colour("#14172e"), Plate = Colour("#2b3170"), Deep = Colour("#1d2150"), Cream = Colour("#fff3da"), Muted = Colour("#b9c0ea"),
            Yellow = Colour("#ffd11f"), Orange = Colour("#ff6b1a"), Cyan = Colour("#27bdf5"), Green = Colour("#3ecf5a"), Red = Colour("#f23d3d"), Clear = new Color(1, 1, 1, 0);

        private static readonly Vector2 Top = new Vector2(0.5f, 1), Bottom = new Vector2(0.5f, 0), TopLeft = new Vector2(0, 1), TopRight = Vector2.one, BottomLeft = Vector2.zero, BottomRight = new Vector2(1, 0),
            Middle = Vector2.one / 2, Left = new Vector2(0, 0.5f), Right = new Vector2(1, 0.5f);

        private static Color Colour(string hex) => ColorUtility.TryParseHtmlString(hex, out var c) ? c : Color.magenta;
        private static Color With(this Color c, float alpha) => new Color(c.r, c.g, c.b, alpha);
        private static Color Darker(Color c, float k) => new Color(c.r * k, c.g * k, c.b * k, c.a);

        // ---------- Lettering ----------

        private static TMP_FontAsset _body, _heavy, _sign;
        private static Material _signEdged, _heavyEdged;

        private static void Fonts()
        {
            _body = Font("Kanit-SemiBold", 72, 9);
            _heavy = Font("Kanit-ExtraBoldItalic", 80, 12);
            _sign = Font("Bungee-Regular", 88, 14);
            _signEdged = Edged("Bungee Edged", _sign);
            _heavyEdged = Edged("Kanit Edged", _heavy);
        }

        /// <summary>Kept between rebuilds, so the font files only change when the letters do.</summary>
        private static TMP_FontAsset Font(string name, int size, int padding)
        {
            string path = $"{Folder}Fonts/{name}.asset";
            var made = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(path);
            if (made) return made;
            var letters = new string(Enumerable.Range(32, 95).Concat(Enumerable.Range(0xA1, 95)).Select(c => (char)c).ToArray()) + "‘’“”–…•×";
            made = TMP_FontAsset.CreateFontAsset(AssetDatabase.LoadAssetAtPath<Font>($"{Folder}Fonts/{name}.ttf"), size, padding, UnityEngine.TextCore.LowLevel.GlyphRenderMode.SDFAA, 2048, 2048, AtlasPopulationMode.Dynamic, false);
            made.TryAddCharacters(letters, out string missing);
            if (!string.IsNullOrEmpty(missing)) Debug.Log($"{name} has no {missing}");
            made.atlasPopulationMode = AtlasPopulationMode.Static;
            made.name = name;
            made.fallbackFontAssetTable = new System.Collections.Generic.List<TMP_FontAsset> { TMP_Settings.defaultFontAsset }; // for names in other alphabets
            AssetDatabase.CreateAsset(made, path);
            made.atlasTexture.name = name + " Atlas";
            made.material.name = name + " Material";
            AssetDatabase.AddObjectToAsset(made.atlasTexture, made);
            AssetDatabase.AddObjectToAsset(made.material, made);
            EditorUtility.SetDirty(made);
            AssetDatabase.SaveAssets();
            return made;
        }

        /// <summary>The same letters with a thick dark edge and a hard shadow, to be read over anything.</summary>
        private static Material Edged(string name, TMP_FontAsset font)
        {
            string path = $"{Folder}Fonts/{name}.mat";
            var made = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (!made) AssetDatabase.CreateAsset(made = new Material(font.material), path);
            made.shader = font.material.shader;
            made.SetTexture("_MainTex", font.atlasTexture);
            made.SetFloat("_FaceDilate", 0.18f);
            made.SetFloat("_OutlineWidth", 0.22f);
            made.SetColor("_OutlineColor", Ink);
            made.EnableKeyword("OUTLINE_ON");
            made.EnableKeyword("UNDERLAY_ON");
            made.SetColor("_UnderlayColor", Ink);
            made.SetFloat("_UnderlayOffsetX", 0);
            made.SetFloat("_UnderlayOffsetY", -0.75f);
            made.SetFloat("_UnderlayDilate", 0.4f);
            made.SetFloat("_UnderlaySoftness", 0);
            EditorUtility.SetDirty(made);
            return made;
        }

        private static TextMeshProUGUI Text(string name, Transform parent, string words, float size, Color colour, TMP_FontAsset font = null, TextAlignmentOptions side = TextAlignmentOptions.Center, bool edged = false)
        {
            var text = Fill(name, parent).gameObject.AddComponent<TextMeshProUGUI>();
            text.font = font ? font : _body;
            if (edged) text.fontSharedMaterial = text.font == _sign ? _signEdged : _heavyEdged;
            text.text = words;
            text.fontSize = size;
            text.color = colour;
            text.alignment = side;
            text.textWrappingMode = TextWrappingModes.NoWrap;
            text.raycastTarget = false;
            return text;
        }

        private static TextMeshProUGUI TextAt(string name, Transform parent, string words, float size, Color colour, Vector2 corner, Vector2 at, Vector2 box, TMP_FontAsset font = null, TextAlignmentOptions side = TextAlignmentOptions.Center, bool edged = false)
        {
            var text = Text(name, parent, words, size, colour, font, side, edged);
            Pin(text.rectTransform, corner, at, box);
            return text;
        }

        /// <summary>Shrinks to fit its box rather than running over.</summary>
        private static T Fit<T>(this T text, float smallest) where T : TMP_Text
        {
            text.enableAutoSizing = true;
            text.fontSizeMax = text.fontSize;
            text.fontSizeMin = smallest;
            return text;
        }

        // ---------- Pictures ----------

        private static Sprite Picture(string name, float border = 0) => Imported<Sprite>(name, i =>
        {
            i.textureType = TextureImporterType.Sprite;
            i.spriteImportMode = SpriteImportMode.Single;
            i.spriteBorder = Vector4.one * border;
            var settings = new TextureImporterSettings();
            i.ReadTextureSettings(settings);
            settings.spriteMeshType = SpriteMeshType.FullRect;
            i.SetTextureSettings(settings);
        });

        private static Texture2D Texture(string name, bool repeats = false) => Imported<Texture2D>(name, i =>
        {
            i.textureType = TextureImporterType.Default;
            i.npotScale = TextureImporterNPOTScale.None;
            i.wrapMode = repeats ? TextureWrapMode.Repeat : TextureWrapMode.Clamp;
        });

        private static T Imported<T>(string name, System.Action<TextureImporter> setUp) where T : Object
        {
            string path = $"{Folder}{name}.png";
            var importer = (TextureImporter)AssetImporter.GetAtPath(path) ?? throw new FileNotFoundException(path);
            const string mark = "made for the menus";
            if (importer.userData != mark)
            {
                setUp(importer);
                importer.alphaIsTransparency = true;
                importer.mipmapEnabled = true; // drawn for 4K, so they're shrunk a lot at 720p
                importer.textureCompression = TextureImporterCompression.Uncompressed;
                importer.userData = mark;
                importer.SaveAndReimport();
            }
            return AssetDatabase.LoadAssetAtPath<T>(path);
        }

        private static RectTransform Child(string name, Transform parent)
        {
            var rect = (RectTransform)new GameObject(name, typeof(RectTransform)).transform;
            rect.SetParent(parent, false);
            return rect;
        }

        private static RectTransform Fill(string name, Transform parent, float inset = 0) => Inset(Child(name, parent), inset, inset, inset, inset);

        private static RectTransform Inset(RectTransform rect, float left, float bottom, float right, float top)
        {
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.offsetMin = new Vector2(left, bottom);
            rect.offsetMax = new Vector2(-right, -top);
            return rect;
        }

        private static RectTransform Pin(RectTransform rect, Vector2 corner, Vector2 at, Vector2 size)
        {
            rect.anchorMin = rect.anchorMax = rect.pivot = corner;
            rect.anchoredPosition = at;
            rect.sizeDelta = size;
            return rect;
        }

        private static void Tall(Component c, float height)
        {
            var element = c.gameObject.AddComponent<UnityEngine.UI.LayoutElement>();
            element.minHeight = element.preferredHeight = height;
        }

        /// <summary>A rounded block of one colour.</summary>
        private static RectTransform Slab(string name, Transform parent, Color colour, float round = 18, float lean = 0)
        {
            var rect = Fill(name, parent);
            var image = rect.gameObject.AddComponent<Image>();
            image.sprite = Picture("Slab", 44);
            image.type = Image.Type.Sliced;
            image.pixelsPerUnitMultiplier = 36 / round;
            image.color = colour;
            image.raycastTarget = false;
            if (lean != 0) rect.gameObject.AddComponent<Slant>().Lean = lean;
            return rect;
        }

        private static Image Icon(string name, Transform parent, Color colour, Vector2 corner, Vector2 at, float size)
        {
            var rect = Pin(Child(name, parent), corner, at, Vector2.one * size);
            var image = rect.gameObject.AddComponent<Image>();
            image.sprite = Picture("Icons/" + name);
            image.color = colour;
            image.raycastTarget = false;
            return image;
        }

        private static RawImage Tiled(string name, Transform parent, string picture, float size, float alpha)
        {
            var image = Fill(name, parent).gameObject.AddComponent<RawImage>();
            image.texture = Texture(picture, true);
            image.color = new Color(1, 1, 1, alpha);
            image.raycastTarget = false;
            image.gameObject.AddComponent<TapeStrip>().Size = size;
            return image;
        }

        private static RawImage Raw(string name, Transform parent, string picture, Color colour)
        {
            var image = Fill(name, parent).gameObject.AddComponent<RawImage>();
            image.texture = Texture(picture);
            image.color = colour;
            image.raycastTarget = false;
            return image;
        }

        /// <summary>A strip of hazard tape with dark edges.</summary>
        private static RectTransform Tape(string name, Transform parent, float thick, bool slides = false)
        {
            var strip = Child(name, parent);
            var back = strip.gameObject.AddComponent<Image>();
            back.color = Ink;
            back.raycastTarget = false;
            var tape = Tiled("Stripes", strip, "Tape", thick * 1.6f, 1);
            Inset((RectTransform)tape.transform, 0, 4, 0, 4);
            if (slides) tape.gameObject.AddComponent<Drift>().Slide = new Vector2(0.12f, 0);
            return strip;
        }

        // ---------- Boards ----------

        /// <summary>A board bolted up at the corners. Returns the board, for things to be put on.</summary>
        private static RectTransform Board(string name, Transform parent, bool bolts = true, float round = 24)
        {
            var board = Child(name, parent);
            Inset(Slab("Shadow", board, Color.black.With(0.35f), round), 0, -16, 0, 16);
            Slab("Edge", board, Ink, round);
            var plate = Slab("Plate", board, Plate, round - Edge);
            Inset(plate, Edge + 1, Edge + 1, Edge + 1, Edge + 1);
            Inset((RectTransform)Tiled("Grip", plate, "Weave", 46, 0.045f).transform, 8, 8, 8, 8);
            if (!bolts) return board;
            foreach (var corner in new[] { Vector2.zero, Vector2.one, TopLeft, BottomRight }) Bolt(board, corner, 20);
            return board;
        }

        private static void Bolt(Transform board, Vector2 corner, float size)
        {
            var bolt = Raw("Bolt", board, "Bolt", Muted);
            Pin(bolt.rectTransform, corner, new Vector2(corner.x > 0.5f ? -14 : 14, corner.y > 0.5f ? -14 : 14), Vector2.one * size);
            bolt.transform.localRotation = Quaternion.Euler(0, 0, corner.x * 70 + corner.y * 140);
        }

        /// <summary>A sunken part of a board, where lists go.</summary>
        private static RectTransform Tray(string name, Transform parent, float round = 18)
        {
            var tray = Slab(name, parent, Ink, round);
            Inset(Slab("Floor", tray, Deep, round - 3), 3, 3, 3, 8);
            return tray;
        }

        /// <summary>A leaning label, like tape stuck on with a word on it.</summary>
        private static RectTransform Tag(string name, Transform parent, string words, float letters, Color colour, Color ink, out TextMeshProUGUI text)
        {
            var tag = Slab(name, parent, Ink, 12, Lean);
            Inset(Slab("Face", tag, colour, 9, Lean), 4, 4, 4, 4);
            text = Text("Words", tag, words, letters, ink, _heavy);
            Inset(text.rectTransform, 18, 0, 18, 0);
            return tag;
        }

        private static RectTransform KeyCap(Transform parent, string words, float size = 46)
        {
            var key = Child("Key " + words, parent);
            float wide = words.Length <= 1 ? size : size * 0.62f + words.Length * size * 0.36f;
            Pin(key, Middle, Vector2.zero, new Vector2(wide, size));
            Slab("Edge", key, Ink, 11);
            Inset(Slab("Side", key, Colour("#c9b58c"), 9), 3, 3, 3, 3);
            var face = Inset(Slab("Face", key, Cream, 9), 3, 9, 3, 3);
            Text("Letter", face, words, size * 0.5f, Ink, _body);
            var element = key.gameObject.AddComponent<UnityEngine.UI.LayoutElement>();
            element.preferredWidth = wide;
            element.preferredHeight = size;
            return key;
        }

        /// <summary>A row of keys, pictures and words. Words starting with # are keys, and with @ are icons.</summary>
        private static RectTransform Keys(string name, Transform parent, float size, Color ink, params string[] parts)
        {
            var row = Child(name, parent);
            var layout = row.gameObject.AddComponent<UnityEngine.UI.HorizontalLayoutGroup>();
            layout.spacing = 7;
            layout.childAlignment = TextAnchor.MiddleCenter;
            layout.childControlWidth = layout.childControlHeight = true;
            layout.childForceExpandWidth = layout.childForceExpandHeight = false;
            foreach (var part in parts)
            {
                if (part[0] == '#') { KeyCap(row, part.Substring(1), size); continue; }
                if (part[0] == '@')
                {
                    var icon = Icon(part.Substring(1), row, ink, Middle, Vector2.zero, size);
                    var room = icon.gameObject.AddComponent<UnityEngine.UI.LayoutElement>();
                    room.preferredWidth = room.preferredHeight = size;
                    continue;
                }
                var words = Text(part, row, part, size * 0.56f, ink, _body);
                words.margin = new Vector4(3, 0, 16, 0);
            }
            return row;
        }

        // ---------- Things to press ----------

        private static Button Button(string name, Transform parent, string words, Color colour, Color ink, Vector2 corner, Vector2 at, Vector2 size, float letters, string icon = null, float lean = Lean, float round = 16)
        {
            var root = Slab(name, parent, Ink, round, lean);
            Pin(root, corner, at, size);
            root.GetComponent<Image>().raycastTarget = true;
            Inset(Slab("Edge", root, Darker(colour, 0.58f), round - 3, lean), Edge, Edge, Edge, Edge);
            var face = Inset(Slab("Face", root, colour, round - 3, lean), Edge, Edge + Lip, Edge, Edge);
            var shine = Slab("Shine", face, Color.white.With(colour.grayscale < 0.35f ? 0.07f : 0.17f), round - 6, lean);
            shine.anchorMin = new Vector2(0, 0.52f);
            Inset2(shine, 5, 0, 5, 5);

            if (icon != null)
            {
                float big = Mathf.Min(size.y * 0.52f, 60);
                Icon(icon, face, ink, words.Length == 0 ? Middle : Left, words.Length == 0 ? Vector2.zero : new Vector2(size.y * 0.32f, 0), big);
            }
            if (words.Length > 0)
            {
                var text = Text("Words", face, words, letters, ink, _heavy, icon == null ? TextAlignmentOptions.Center : TextAlignmentOptions.Left).Fit(18);
                Inset(text.rectTransform, icon == null ? Mathf.Min(14, size.x * 0.08f) : size.y * 0.32f + Mathf.Min(size.y * 0.52f, 60) + 18, 0, Mathf.Min(14, size.x * 0.08f), 0);
            }
            var button = root.gameObject.AddComponent<Button>();
            button.targetGraphic = face.GetComponent<Image>();
            button.transition = UnityEngine.UI.Selectable.Transition.None;
            Feel(root, face, Frame(root, round + 8, lean), 1.05f).Shade = root.gameObject.AddComponent<CanvasGroup>();
            return button;
        }

        private static void Inset2(RectTransform rect, float left, float bottom, float right, float top)
        {
            rect.offsetMin = new Vector2(left, bottom);
            rect.offsetMax = new Vector2(-right, -top);
        }

        /// <summary>What shows that something is selected.</summary>
        private static GameObject Frame(Transform parent, float round, float lean, float gap = 9)
        {
            var frame = Fill("Frame", parent, -gap);
            var image = frame.gameObject.AddComponent<Image>();
            image.sprite = Picture("Ring", 50);
            image.type = Image.Type.Sliced;
            image.pixelsPerUnitMultiplier = 44 / round;
            image.color = Color.white;
            image.raycastTarget = false;
            if (lean != 0) frame.gameObject.AddComponent<Slant>().Lean = lean;
            frame.gameObject.SetActive(false);
            return frame.gameObject;
        }

        private static MenuButton Feel(Component on, RectTransform face, GameObject frame, float grow, string sound = "menu_press")
        {
            var feel = on.gameObject.AddComponent<MenuButton>();
            feel.Face = face;
            feel.Frame = frame;
            feel.Grow = grow;
            feel.Depth = Lip - 1;
            feel.Pressed = sound;
            return feel;
        }

        private static UnityEngine.UI.Slider Slider(Transform parent, GameObject frame)
        {
            var rect = Child("Slider", parent);
            var catcher = rect.gameObject.AddComponent<Image>(); // so anywhere along it can be pressed
            catcher.color = Clear;
            var slider = rect.gameObject.AddComponent<UnityEngine.UI.Slider>();
            var track = Slab("Track", rect, Ink, 11);
            track.anchorMin = new Vector2(0, 0.5f);
            track.anchorMax = new Vector2(1, 0.5f);
            track.sizeDelta = new Vector2(0, 24);
            var inner = Fill("Inner", track, 5);
            var fill = Slab("Fill", inner, Yellow, 7);
            var run = Fill("Handle Area", rect);
            Inset(run, 16, 0, 16, 0);
            var handle = Slab("Handle", run, Ink, 11);
            handle.sizeDelta = new Vector2(34, -4);
            Inset(Slab("Side", handle, Colour("#c9b58c"), 8), 4, 4, 4, 4);
            Inset(Slab("Face", handle, Cream, 8), 4, 9, 4, 4);
            slider.fillRect = fill;
            slider.handleRect = handle;
            slider.targetGraphic = handle.GetComponent<Image>();
            slider.transition = UnityEngine.UI.Selectable.Transition.None;
            Feel(rect, null, frame, 1, "");
            return slider;
        }

        private static TMP_InputField Box(string name, Transform parent, string hint, Vector2 corner, Vector2 at, Vector2 size, float letters, TMP_FontAsset font, TextAlignmentOptions side)
        {
            var root = Slab(name, parent, Ink, 16);
            Pin(root, corner, at, size);
            root.GetComponent<Image>().raycastTarget = true;
            Inset(Slab("Paper", root, Cream, 12), 5, 5, 5, 9);
            var view = Fill("View", root);
            Inset(view, 24, 6, 24, 10);
            view.gameObject.AddComponent<UnityEngine.UI.RectMask2D>();
            var empty = Text("Hint", view, hint, letters, Ink.With(0.38f), font, side);
            var words = Text("Words", view, "", letters, Ink, font, side);
            var box = root.gameObject.AddComponent<TMP_InputField>();
            box.textViewport = view;
            box.textComponent = words;
            box.placeholder = empty;
            box.fontAsset = font;
            box.pointSize = letters;
            box.customCaretColor = true;
            box.caretColor = Orange;
            box.caretWidth = 4;
            box.selectionColor = Yellow;
            box.transition = UnityEngine.UI.Selectable.Transition.None;
            box.targetGraphic = root.GetComponent<Image>();
            Feel(root, null, Frame(root, 24, 0), 1, "menu_move").Shade = root.gameObject.AddComponent<CanvasGroup>();
            return box;
        }

        /// <summary>A list that scrolls when it's too long. Returns where its rows go.</summary>
        private static RectTransform List(RectTransform tray, int columns = 0, Vector2 cell = default, float gap = 10)
        {
            tray.GetComponent<Image>().raycastTarget = true; // for the wheel
            var view = Fill("View", tray);
            Inset(view, 14, 12, 36, 14);
            view.gameObject.AddComponent<UnityEngine.UI.RectMask2D>();
            var rows = Child("Rows", view);
            rows.anchorMin = TopLeft;
            rows.anchorMax = TopRight;
            rows.pivot = Top;
            rows.sizeDelta = Vector2.zero;
            if (columns > 0)
            {
                var grid = rows.gameObject.AddComponent<UnityEngine.UI.GridLayoutGroup>();
                grid.cellSize = cell;
                grid.spacing = Vector2.one * gap;
                grid.padding = new RectOffset(12, 12, 12, 14);
                grid.constraint = UnityEngine.UI.GridLayoutGroup.Constraint.FixedColumnCount;
                grid.constraintCount = columns;
            }
            else
            {
                var layout = rows.gameObject.AddComponent<UnityEngine.UI.VerticalLayoutGroup>();
                layout.spacing = gap;
                layout.padding = new RectOffset(10, 10, 10, 12);
                layout.childControlWidth = layout.childControlHeight = true;
                layout.childForceExpandHeight = false;
            }
            rows.gameObject.AddComponent<UnityEngine.UI.ContentSizeFitter>().verticalFit = UnityEngine.UI.ContentSizeFitter.FitMode.PreferredSize;

            var track = Child("Scrollbar", tray);
            track.anchorMin = BottomRight;
            track.anchorMax = Vector2.one;
            track.pivot = Right;
            track.sizeDelta = new Vector2(16, -32);
            track.anchoredPosition = new Vector2(-12, 0);
            Slab("Groove", track, Ink, 7);
            var handle = Slab("Handle", track, Muted, 7);
            handle.GetComponent<Image>().raycastTarget = true;
            var bar = track.gameObject.AddComponent<UnityEngine.UI.Scrollbar>();
            bar.handleRect = handle;
            bar.targetGraphic = handle.GetComponent<Image>();
            bar.direction = UnityEngine.UI.Scrollbar.Direction.BottomToTop;
            bar.navigation = new UnityEngine.UI.Navigation { mode = UnityEngine.UI.Navigation.Mode.None };

            var scroll = tray.gameObject.AddComponent<UnityEngine.UI.ScrollRect>();
            scroll.viewport = view;
            scroll.content = rows;
            scroll.horizontal = false;
            scroll.movementType = UnityEngine.UI.ScrollRect.MovementType.Clamped;
            scroll.scrollSensitivity = 46;
            scroll.verticalScrollbar = bar;
            scroll.verticalScrollbarVisibility = UnityEngine.UI.ScrollRect.ScrollbarVisibility.AutoHide;
            tray.gameObject.AddComponent<KeepInView>();
            return rows;
        }

        private static T Comes<T>(this T what, Vector2 from, float delay = 0, float size = 1, float turn = 0) where T : Component
        {
            var arrive = what.gameObject.AddComponent<Arrive>();
            arrive.From = from;
            arrive.Delay = delay;
            arrive.Size = size;
            arrive.Turn = turn;
            return what;
        }
    }
}
