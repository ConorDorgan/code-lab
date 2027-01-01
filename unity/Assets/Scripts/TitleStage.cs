using System;
using UnityEngine;

namespace FootRace
{
    /// <summary>The little 3D set behind the menus: the runner on a platform with a course behind, and a camera that moves between screens.</summary>
    public sealed class TitleStage : MonoBehaviour
    {
        [Serializable]
        public struct Shot
        {
            public string Name;
            public Vector3 Eye, LookAt;
            public float View;
        }

        public Camera Camera;
        public Animator Runner;
        public ModelLibrary Library;
        public Transform Hammer;
        public Transform[] Spinning = new Transform[0];
        public Shot[] Shots = new Shot[0];

        private const float Glide = 3.2f, Sway = 0.023f, Pop = 0.28f, TurnSpeed = 12, CheerEvery = 9, CheerFor = 2.4f;

        private Shot _goal;
        private Vector3 _eye, _look;
        private float _view, _cheer = 1.5f;
        private bool _cheering, _armed;
        private ClubInHand _club;
        private Transform _stand;
        private Quaternion _facing;
        private float _turn, _turned, _popped = 1;

        /// <summary>How far round the runner has been turned, in degrees.</summary>
        public float Turn { get => _turn; set => _turn = value; }

        private void Awake()
        {
            _stand = Runner.transform.parent;
            _facing = _stand.localRotation;
        }

        public void Wear(Style style, bool pop = false)
        {
            Dresser.Dress(Runner.transform, style);
            _club?.Take(style);
            if (pop) _popped = 0;
        }

        /// <summary>They hold up what they hit people with.</summary>
        public bool Armed
        {
            set
            {
                if (value) _club ??= new ClubInHand(Runner, Library, Comfort.Style);
                if (_club == null) return;
                _club.End();
                _club.Kept = value;
                if (value) _cheering = false;
                _armed = value;
            }
        }

        /// <summary>They try it out.</summary>
        public void Swing() => _club?.Swing();

        public bool IsOn => gameObject.activeSelf;

        // ---------- The model workshop ----------

        private const float ShownSize = 1.05f, ShownUp = 1.0f, ShownSpin = 24, Apart = 1.35f, PictureView = 24;
        private readonly System.Collections.Generic.List<Transform> _shown = new System.Collections.Generic.List<Transform>();
        private float _shownTurn = 200;

        /// <summary>Puts models where the runner stands, all made the same number of times bigger, or at their real size next to them. Null takes them away.
        /// None is drawn taller than tallest, in metres, or 0 for any height.</summary>
        public void ShowModels(System.Collections.Generic.List<(Transform Model, Bounds Box)> models, bool besideRunner = false, float tallest = 0)
        {
            foreach (var old in _shown) if (old) Destroy(old.gameObject);
            _shown.Clear();
            _stand.gameObject.SetActive(models == null || besideRunner);
            foreach (var s in Spinning) s.gameObject.SetActive(models == null); // it'd be right behind them
            if (models == null) return;
            float most = 0.001f;
            foreach (var (_, box) in models) most = Mathf.Max(most, Workshop.Longest(box));
            float size = besideRunner ? 1 : (models.Count > 1 ? 0.95f : 1) * ShownSize / most;
            if (tallest > 0) foreach (var (_, box) in models) size = Mathf.Min(size, tallest / Mathf.Max(0.001f, box.size.y));
            for (int i = 0; i < models.Count; i++)
            {
                var (model, box) = models[i];
                var middle = new GameObject("Shown").transform; // turns about the model's middle
                middle.SetParent(transform, false);
                var at = _stand.localPosition;
                if (besideRunner) at += new Vector3(1.1f + Mathf.Max(box.extents.x, box.extents.z), Mathf.Max(box.center.y, box.extents.y), Mathf.Max(0, box.extents.magnitude - 1));
                else at += new Vector3((i - (models.Count - 1) / 2f) * Apart, ShownUp, 0);
                middle.localPosition = at;
                middle.localScale = Vector3.one * size;
                var into = model.localPosition - box.center;
                model.SetParent(middle, false);
                model.localPosition = into;
                _shown.Add(middle);
            }
            TurnShown(0);
        }

        public void TurnShown(float degrees)
        {
            _shownTurn += degrees;
            foreach (var one in _shown) one.localRotation = Quaternion.Euler(0, _shownTurn, 0);
        }

        /// <summary>A PNG of what's shown, for whoever builds it into the game.</summary>
        public byte[] PictureOfShown()
        {
            const int wide = 1280, high = 720;
            var middle = Vector3.zero;
            foreach (var one in _shown) middle += one.position / _shown.Count;
            var eye = Camera.transform;
            var (at, turned, view, target, live) = (eye.position, eye.rotation, Camera.fieldOfView, Camera.targetTexture, RenderTexture.active);
            var to = RenderTexture.GetTemporary(wide, high, 24);
            var made = new Texture2D(wide, high, TextureFormat.RGB24, false);
            try
            {
                eye.position = middle + new Vector3(0, 0.5f, -5.2f);
                eye.LookAt(middle);
                Camera.fieldOfView = PictureView;
                Camera.targetTexture = to;
                Camera.Render();
                RenderTexture.active = to;
                made.ReadPixels(new Rect(0, 0, wide, high), 0, 0);
                return made.EncodeToPNG();
            }
            finally
            {
                (Camera.targetTexture, RenderTexture.active, Camera.fieldOfView) = (target, live, view);
                eye.SetPositionAndRotation(at, turned);
                RenderTexture.ReleaseTemporary(to);
                Destroy(made);
            }
        }

        public void Show(string shot)
        {
            _goal = Array.Find(Shots, s => s.Name == shot);
            if (!IsOn)
            {
                (_eye, _look, _view) = (_goal.Eye, _goal.LookAt, _goal.View);
                gameObject.SetActive(true);
            }
        }

        public void Hide() => gameObject.SetActive(false);

        /// <summary>The runner celebrates, for a moment like pressing Play.</summary>
        public void Cheer()
        {
            if (!IsOn) return;
            _cheering = true;
            _cheer = CheerFor;
        }

        private void OnEnable()
        {
            _cheering = false;
            BodyMotion.On(Runner).Clear();
            Wear(Comfort.Style);
        }

        private void LateUpdate() => _club?.Late(Time.unscaledDeltaTime);

        private void Update()
        {
            float dt = Time.unscaledDeltaTime, now = Time.unscaledTime, k = 1 - Mathf.Exp(-dt * Glide);
            _eye = Vector3.Lerp(_eye, _goal.Eye, k);
            _look = Vector3.Lerp(_look, _goal.LookAt, k);
            _view = Mathf.Lerp(_view, _goal.View, k);
            var drift = new Vector3(Mathf.Sin(now * 0.37f), Mathf.Sin(now * 0.51f) * 0.6f, 0) * (Sway * Vector3.Distance(_eye, _look));
            Camera.transform.localPosition = _eye + drift;
            Camera.transform.localRotation = Quaternion.LookRotation(_look - Camera.transform.localPosition);
            Camera.fieldOfView = Mathf.Max(_view, Camera.VerticalToHorizontalFieldOfView(_view, 1) / Mathf.Max(0.1f, Camera.aspect) * 1.2f);
            if (Hammer) Hammer.localRotation = Quaternion.Euler(0, 0, Mathf.Sin(now * 1.7f) * 52);
            foreach (var s in Spinning) s.Rotate(0, 70 * dt, 0, Space.World);
            if (_shown.Count > 0) TurnShown(ShownSpin * dt);

            _turned = Mathf.Lerp(_turned, _turn, 1 - Mathf.Exp(-dt * TurnSpeed));
            _stand.localRotation = _facing * Quaternion.Euler(0, _turned, 0);
            _popped = Mathf.Min(1, _popped + dt / Pop);
            float pop = Mathf.Sin(_popped * 2 * Mathf.PI) * (1 - _popped) * 0.09f;
            _stand.localScale = new Vector3(1 + pop, 1 - pop, 1 + pop);

            if (_stand.gameObject.activeSelf) BodyMotion.On(Runner).Draw(_cheering ? "Victory" : "Idle", Vector3.zero, _stand.forward, true, Time.deltaTime);
            _club?.Step(dt);
            _cheer -= dt;
            if (_cheer > 0 || _armed) return;
            _cheering = !_cheering;
            _cheer = _cheering ? CheerFor : CheerEvery;
        }
    }
}
