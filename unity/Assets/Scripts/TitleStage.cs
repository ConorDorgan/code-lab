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
        public Transform Hammer;
        public Transform[] Spinning = new Transform[0];
        public Shot[] Shots = new Shot[0];

        private const float Glide = 3.2f, Sway = 0.023f, Pop = 0.28f, TurnSpeed = 12, CheerEvery = 9, CheerFor = 2.4f;

        private Shot _goal;
        private Vector3 _eye, _look;
        private float _view, _cheer = 1.5f;
        private bool _cheering;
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
            if (pop) _popped = 0;
        }

        public bool IsOn => gameObject.activeSelf;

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

            _turned = Mathf.Lerp(_turned, _turn, 1 - Mathf.Exp(-dt * TurnSpeed));
            _stand.localRotation = _facing * Quaternion.Euler(0, _turned, 0);
            _popped = Mathf.Min(1, _popped + dt / Pop);
            float pop = Mathf.Sin(_popped * 2 * Mathf.PI) * (1 - _popped) * 0.09f;
            _stand.localScale = new Vector3(1 + pop, 1 - pop, 1 + pop);

            BodyMotion.On(Runner).Draw(_cheering ? "Victory" : "Idle", Vector3.zero, _stand.forward, true, Time.deltaTime);
            _cheer -= dt;
            if (_cheer > 0) return;
            _cheering = !_cheering;
            _cheer = _cheering ? CheerFor : CheerEvery;
        }
    }
}
