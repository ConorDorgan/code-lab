using System;
using System.Collections.Generic;
using System.Linq;
using TMPro;
using UnityEngine;
using UnityEngine.SceneManagement;
using Button = UnityEngine.UI.Button;

namespace FootRace
{
    // Where the owner puts in models of their own, says what each is for, and sends them to be built into the game. Workshop.cs keeps them.
    public sealed partial class Menus
    {
        [Header("Model workshop")]
        public GameObject WorkshopScreen;
        public Button ModelWorkshop; // on the title
        public Button ModelUpload, ModelSend, ModelRemove, ModelBack;
        public RectTransform ModelRows;
        public TMP_Text ModelFacts, ModelState;
        public TMP_InputField ModelNotes;
        public DragTurn ModelTurn;
        public GameObject ModelHow;
        public ModelLibrary ModelsHere;

        private enum View { New, Old, Both, Runner }

        private static readonly string[] ViewWords = { "New one", "Old one", "Side by side", "By the runner" };
        private static readonly string[] Kinds = { "Pick-up", "Gun", "Hat", "Clothes", "Scenery", "Obstacle", "Platform", "Character", "Something else" };
        private const string NewThing = "Something new";
        private const int ManyTriangles = 50000;
        private const float SaveAfter = 0.6f;

        private readonly List<(SettingRow Row, Action Show, Func<bool> There)> _modelRows = new List<(SettingRow, Action, Func<bool>)>();
        private List<ModelRequest> _requests = new List<ModelRequest>();
        private ModelRequest _model;
        private GameObject _loaded;
        private Bounds _raw;
        private View _view;
        private string _problem;
        private float _saveIn = -1;
        private bool _surelyRemove, _loading;

        // ---------- Setting it up ----------

        private void FillWorkshop()
        {
            WorkshopModels.Begin(ModelsHere);
            ModelWorkshop.onClick.AddListener(OpenWorkshop);
            ModelBack.onClick.AddListener(GoBack);
            ModelUpload.onClick.AddListener(Upload);
            ModelSend.onClick.AddListener(SendModel);
            ModelRemove.onClick.AddListener(RemoveModel);
            ModelTurn.Turned = by => Stage.TurnShown(-by * DragSpeed);
            ModelNotes.onValueChanged.AddListener(words => { if (_model != null && words != _model.Notes) Edit(() => _model.Notes = words); });

            bool any() => _model != null;
            bool old() => any() && !_model.IsNew;
            ModelChoice("Model", "box", () => _requests, () => _model, r => r.Name, Pick, any);
            ModelChoice("What it's for", "flag", () => Groups().Append(NewThing).ToList(), () => _model.IsNew ? NewThing : GroupOf(_model.Replaces), g => g == NewThing ? g : $"Replace: {g}", g => Edit(() =>
            {
                _model.Replaces = g == NewThing ? "" : In(g)[0];
                _model.Kind = g == NewThing ? Kinds[0] : "";
                (_model.Size, _model.Move) = (1, Vector3.zero);
                if (_model.IsNew) (_model.Try, _view) = (false, _view == View.Runner ? View.Runner : View.New);
            }), any);
            ModelChoice("Which one", "copy", () => In(GroupOf(_model.Replaces)), () => _model.Replaces, Said, m => Edit(() => _model.Replaces = m), old);
            ModelChoice("What kind", "star", () => Kinds, () => _model.Kind, k => k, k => Edit(() => _model.Kind = k), () => any() && _model.IsNew);
            ModelChoice("Show", "screen", () => _model.IsNew ? new[] { View.New, View.Runner } : (View[])Enum.GetValues(typeof(View)), () => _view, v => ViewWords[(int)v], v => { _view = v; ShowModel(); }, any);
            ModelSlide("Size", "sliders", 10, 300, 5, () => _model.Size * 100, v => $"{v:0}%", v => _model.Size = v / 100, old);
            ModelSlide("How big", "sliders", 0.1f, 10, 0.1f, () => _model.Size, v => $"{v:0.0} m", v => _model.Size = v, () => any() && _model.IsNew);
            Way("Turn round", "dice", 1);
            Way("Tip forward", "dice", 0);
            Way("Lean over", "dice", 2);
            Shift("Move across", 0);
            Shift("Move up", 1);
            Shift("Move forward", 2);
            SettingRow tries = null;
            tries = ModelRow(() => tries.Show(_model.Try ? 1 : 0, _model.Try ? "On" : "Off", false), old);
            tries.Set("Try it in my game", 0, 1, 1, true, IconCalled("play"), v => { Edit(() => _model.Try = v > 0); TryModel(); });

            void Way(string name, string icon, int axis) => ModelSlide(name, icon, -180, 180, 5, () => _model.Turn[axis], v => $"{v:0}\u00b0", v => _model.Turn[axis] = v, any);
            void Shift(string name, int axis) => ModelSlide(name, "pointer", -100, 100, 1, () => _model.Move[axis] * 100, v => $"{v:0}%", v => _model.Move[axis] = v / 100, any);
        }

        private SettingRow ModelRow(Action show, Func<bool> there)
        {
            var row = Instantiate(SettingOriginal, ModelRows);
            _modelRows.Add((row, show, there));
            return row;
        }

        private void ModelSlide(string name, string icon, float low, float high, float step, Func<float> value, Func<float, string> words, Action<float> change, Func<bool> there)
        {
            SettingRow row = null;
            row = ModelRow(() => row.Show(value(), words(value()), false), there);
            row.Set(name, low, high, step, false, IconCalled(icon), v => Edit(() => change(v)));
        }

        private void ModelChoice<T>(string name, string icon, Func<IReadOnlyList<T>> all, Func<T> value, Func<T, string> words, Action<T> change, Func<bool> there)
        {
            SettingRow row = null;
            row = ModelRow(() => row.ShowChoice(words(value()), false), there);
            row.gameObject.SetActive(true);
            row.SetChoice(name, IconCalled(icon), way =>
            {
                var choices = all();
                int at = 0;
                for (int i = 0; i < choices.Count; i++) if (EqualityComparer<T>.Default.Equals(choices[i], value())) at = i;
                change(choices[(at + way + choices.Count) % choices.Count]);
            });
        }

        // ---------- The game's own models ----------

        private static readonly string[] NotOffered = { "arm_", "hand_", "hold_", "mitten_" }; // the hands that hold things

        private List<string> Groups() => ModelsHere.Folders.Distinct().Where(f => f != "platforms" && f != "characters" && In(f).Count > 0).ToList();
        private List<string> In(string group) => ModelsHere.Models.Where((m, i) => ModelsHere.Folders[i] == group && !NotOffered.Any(n => m.name.StartsWith(n, StringComparison.Ordinal))).Select(m => m.name).ToList();
        private string GroupOf(string model) => ModelsHere.Folders[Array.FindIndex(ModelsHere.Models, m => m.name == model)];
        private static string Said(string model) => char.ToUpperInvariant(model[0]) + model.Substring(1).Replace('_', ' ');

        // ---------- What the buttons do ----------

        private void OpenWorkshop()
        {
            _requests = Workshop.All();
            _requests.RemoveAll(r => !r.IsNew && !ModelsHere.Models.Any(m => m.name == r.Replaces));
            _problem = null;
            Open(WorkshopScreen);
            Pick(_requests.LastOrDefault());
        }

        private void Upload()
        {
            if (_loading) return;
            string path = FilePicker.Choose("Choose a model", "3D models", Application.isEditor ? Workshop.Endings : new[] { "glb" });
            if (path != null) TakeModel(path);
        }

        internal void TakeModel(string path)
        {
            try
            {
                SaveModel();
                var made = Workshop.Take(path);
                made.Kind = Kinds[0];
                _requests.Add(made);
                Pick(made);
            }
            catch (Exception e) when (e is WorkshopException || e is System.IO.IOException || e is UnauthorizedAccessException)
            {
                _problem = e.Message;
                ShowModelWords();
            }
        }

        private async void Pick(ModelRequest r)
        {
            SaveModel();
            _model = r;
            _loaded = null;
            _problem = null;
            _surelyRemove = false;
            _view = r != null && !r.IsNew ? View.Both : View.New;
            ModelNotes.SetTextWithoutNotify(r?.Notes ?? "");
            _loading = r != null;
            ShowModel();
            if (r == null) return;
            GameObject model = null;
            string problem = null;
            try { model = await WorkshopModels.Load(r, ModelsHere); }
            catch (Exception e)
            {
                problem = e is WorkshopException ? e.Message : "That model can't be opened. Export it again as .glb.";
                if (!(e is WorkshopException)) Debug.LogWarning($"{r.Name}: {e}");
            }
            if (!this || _model != r) return; // they've moved on
            (_loading, _loaded, _problem) = (false, model, problem);
            if (model)
            {
                _raw = WorkshopModels.Box(model);
                r.Triangles = WorkshopModels.Triangles(model);
            }
            bool isNew = r.Whole == Vector3.zero;
            ShowModel();
            if (model && isNew) Workshop.Save(r); // with its size, now that's known
        }

        /// <summary>A change to a model that was sent makes it a draft again, so nothing is built from half an idea.</summary>
        private void Edit(Action change)
        {
            change();
            _model.State = ModelRequest.Draft;
            _surelyRemove = false;
            _saveIn = SaveAfter;
            ShowModel();
        }

        private void SaveModel()
        {
            if (_saveIn < 0 || _model == null) return;
            _saveIn = -1;
            Workshop.Save(_model);
            if (_model.Try && _loaded) WorkshopModels.Changed = true; // it may have been moved since
        }

        private async void TryModel()
        {
            SaveModel();
            if (!_loaded) return;
            var r = _model;
            // Only one can stand in for each of the game's models.
            foreach (var other in _requests.Where(o => o != r && r.Try && o.Try && o.Replaces == r.Replaces)) { other.Try = false; Workshop.Save(other); }
            await WorkshopModels.Try(r, ModelsHere);
        }

        private void SendModel()
        {
            if (!_loaded) return;
            _model.State = ModelRequest.Sent;
            _model.Reply = "";
            _saveIn = 0;
            SaveModel();
            System.IO.File.WriteAllBytes(System.IO.Path.Combine(Workshop.FolderOf(_model), "picture.png"), Stage.PictureOfShown());
            Sounds.Play("menu_tally");
            ShowModelWords();
        }

        private void RemoveModel()
        {
            if (_model == null || _loading) return;
            if (!_surelyRemove) { _surelyRemove = true; ShowModelWords(); return; }
            var gone = _model;
            _saveIn = -1;
            _requests.Remove(gone);
            _model = null;
            Stage.ShowModels(null);
            Workshop.Remove(gone);
            Pick(_requests.LastOrDefault());
        }

        private void LeaveWorkshop()
        {
            SaveModel();
            _model = null;
            _loaded = null;
            Stage.ShowModels(null);
        }

        private void UpdateWorkshop(float dt)
        {
            if (_saveIn >= 0 && (_saveIn -= dt) < 0) { _saveIn = 0; SaveModel(); }
        }

        /// <summary>The scene has to be made again for models being tried, as most things look for theirs when it starts.</summary>
        private void UpdateTried()
        {
            if (!WorkshopModels.Changed || Top != Front || IsOnline) return;
            WorkshopModels.Changed = false;
            SceneManager.LoadScene(SceneManager.GetActiveScene().buildIndex < 0 ? SceneManager.GetActiveScene().name : SceneManager.GetActiveScene().path);
        }

        // ---------- What it shows ----------

        private void ShowModel()
        {
            foreach (var (row, show, there) in _modelRows)
            {
                bool shown = there();
                row.gameObject.SetActive(shown);
                if (shown) show();
            }
            Transform made = null;
            if (_model != null && _loaded)
            {
                var old = _model.IsNew ? null : ModelsHere.Real(_model.Replaces);
                Bounds? box = old ? WorkshopModels.Box(old) : (Bounds?)null;
                Workshop.Place(_model, _raw, box);
                var shown = new List<(Transform, Bounds)>();
                if (_view != View.Old) shown.Add((WorkshopModels.Put(_model, _loaded, null), new Bounds(_model.Middle, _model.Whole)));
                if (old && _view != View.New && _view != View.Runner)
                {
                    made = new GameObject(old.name).transform;
                    Instantiate(old, made, false);
                    shown.Insert(0, (made, box.Value));
                }
                Stage.ShowModels(shown, _view == View.Runner);
            }
            else Stage.ShowModels(null);
            if (Top == WorkshopScreen) Stage.Show(_view == View.Runner && _loaded ? "Workshop Far" : "Workshop");
            ShowModelWords();
        }

        private void ShowModelWords()
        {
            bool any = _model != null;
            ModelHow.SetActive(!any);
            ModelNotes.interactable = any;
            ModelSend.interactable = _loaded && _model.State == ModelRequest.Draft;
            ModelRemove.interactable = any && !_loading;
            Words(ModelRemove, _surelyRemove ? "Really remove?" : "Remove");
            Words(ModelSend, any && _model.State == ModelRequest.Sent ? "Sent" : "Send to Claude");
            ModelState.text = !any ? "" : _model.State == ModelRequest.Done ? "In the game" : _model.State == ModelRequest.Sent ? "Sent" : "Not sent yet";
            string facts = _problem != null ? _problem : _loading ? "Opening it..." : !any ? "Upload a .glb or .fbx model to begin." : _model.State == ModelRequest.Sent ? "Now tell Claude: \"do my models\"." :
                _model.State == ModelRequest.Done && _model.Reply.Length > 0 ? _model.Reply :
                FormattableString.Invariant($"{_model.Whole.x:0.00} x {_model.Whole.y:0.00} x {_model.Whole.z:0.00} m, {_model.Triangles:n0} triangles") + (_model.Triangles > ManyTriangles ? ". That's a lot: it'll be made simpler." : "");
            ModelFacts.text = facts;
            ModelFacts.color = _problem != null ? TabOn : TabInkOff;
        }
    }
}
