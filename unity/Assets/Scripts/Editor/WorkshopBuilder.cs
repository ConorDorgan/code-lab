using TMPro;
using UnityEngine;
using Button = UnityEngine.UI.Button;
using Image = UnityEngine.UI.Image;

namespace FootRace.Editor
{
    /// <summary>Lays out where models are put in. Menus.Workshop.cs makes it work.</summary>
    public static partial class HudBuilder
    {
        private static void ModelWorkshop(Menus menus, Transform root)
        {
            var screen = Fill("Workshop", root);
            menus.WorkshopScreen = screen.gameObject;

            var turn = Fill("Turn", screen).gameObject.AddComponent<Image>(); // under everything else
            turn.color = Clear;
            menus.ModelTurn = turn.gameObject.AddComponent<DragTurn>();

            Banner(screen, "MODEL WORKSHOP", out var bar);
            menus.ModelUpload = Button("Upload", bar, "Upload a model", Yellow, Ink, Right, new Vector2(-60, 0), new Vector2(380, 86), 34, "plus");

            var board = Board("Board", screen);
            board.anchorMin = Vector2.zero;
            board.anchorMax = TopLeft;
            board.pivot = Left;
            board.offsetMin = new Vector2(48, 152);
            board.offsetMax = new Vector2(48 + 850, -164);
            board.Comes(new Vector2(-900, 0), 0.03f);
            board.Find("Edge").GetComponent<Image>().raycastTarget = true; // so dragging on it doesn't turn the model
            var tray = Inset(Tray("Tray", board), 24, 26, 24, 26);
            menus.ModelRows = List(tray, 0, default, 8);
            var how = Text("How It Works", tray, "<color=#ffd11f>1.</color>  Upload a model: .glb is best, .fbx and .obj work too.\n\n<color=#ffd11f>2.</color>  Say what it's for, and make it the right size.\n\n<color=#ffd11f>3.</color>  Write what it should do, and send it.\n\n<color=#ffd11f>4.</color>  Tell Claude \"do my models\", and it gets built into the game.", 34, Cream, _body, TextAlignmentOptions.Left);
            how.textWrappingMode = TextWrappingModes.Normal;
            Inset(how.rectTransform, 48, 30, 48, 30);
            menus.ModelHow = how.gameObject;

            var card = Board("Notes", screen);
            Pin(card, BottomRight, new Vector2(-60, 152), new Vector2(880, 270));
            card.Comes(new Vector2(1000, 0), 0.06f);
            card.Find("Edge").GetComponent<Image>().raycastTarget = true;
            menus.ModelFacts = TextAt("Facts", card, "", 27, Cream, TopLeft, new Vector2(40, -18), new Vector2(620, 48), _body, TextAlignmentOptions.Left).Fit(17);
            menus.ModelState = TextAt("State", card, "", 28, Yellow, TopRight, new Vector2(-40, -18), new Vector2(170, 48), _heavy, TextAlignmentOptions.Right).Fit(18);
            var notes = Box("What To Do", card, "What should it do in the game? Anything Claude should know?", Bottom, new Vector2(0, 26), new Vector2(810, 168), 27, _body, TextAlignmentOptions.TopLeft);
            notes.lineType = TMP_InputField.LineType.MultiLineNewline;
            notes.characterLimit = 2000;
            notes.textComponent.textWrappingMode = TextWrappingModes.Normal;
            ((TMP_Text)notes.placeholder).textWrappingMode = TextWrappingModes.Normal;
            menus.ModelNotes = notes;

            var foot = Foot(screen);
            menus.ModelBack = Button("Back", foot, "Back", Cream, Ink, Left, new Vector2(60, 0), new Vector2(220, 86), 36, "back");
            menus.ModelRemove = Button("Remove", foot, "Remove", Red, Cream, Left, new Vector2(306, 0), new Vector2(290, 86), 32, "cross");
            menus.ModelSend = Button("Send", foot, "Send to Claude", Green, Ink, Left, new Vector2(622, 0), new Vector2(400, 94), 38, "tick");
            var help = Keys("Help", foot, 42, Cream, "@mouse_left", "Drag to turn", "#Esc", "Back");
            Pin(help, Right, new Vector2(-52, 0), new Vector2(560, 44));
            help.GetComponent<UnityEngine.UI.HorizontalLayoutGroup>().childAlignment = TextAnchor.MiddleRight;
        }
    }
}
