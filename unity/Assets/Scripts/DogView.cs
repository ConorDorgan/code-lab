using FootRace.Core;
using UnityEngine;

namespace FootRace
{
    /// <summary>Draws one dog, with the animation that goes with what it's doing.</summary>
    public sealed class DogView
    {
        private static readonly int RunSpeed = Animator.StringToHash("RunSpeed");

        private readonly Dog _dog;
        private readonly Transform _body;
        private readonly Animator _animator;
        private Vector3 _before;
        private readonly HitFlash _flash;
        private DogState _was;
        private string _playing;

        public DogView(Dog dog, ModelLibrary library, Transform parent)
        {
            _dog = dog;
            _before = CourseView.ToUnity(dog.Position);
            _body = library.Put("dog", parent, _before);
            _body.rotation = Quaternion.LookRotation(CourseView.ToUnity(dog.Facing));
            var model = _body.GetChild(0).gameObject;
            if (!model.TryGetComponent(out _animator)) _animator = model.AddComponent<Animator>();
            _animator.runtimeAnimatorController = library.Dog;
            _animator.applyRootMotion = false;
            _animator.cullingMode = AnimatorCullingMode.CullUpdateTransforms; // out of view they needn't move their bones
            _flash = new HitFlash(_body, library.HitRim, library.Dissolve);
        }

        public void Remember() => _before = CourseView.ToUnity(_dog.Position);

        public void Draw(float part, float dt)
        {
            if (_dog.State == DogState.Scared && _was != DogState.Scared) _flash.Start(); // any hit sends them running
            _was = _dog.State;
            _flash.Draw(dt);
            var now = CourseView.ToUnity(_dog.Position);
            float speed = new Vector2(now.x - _before.x, now.z - _before.z).magnitude / (float)CourseRun.Tick;
            _body.position = Vector3.Lerp(_before, now, part);
            _body.rotation = Quaternion.Slerp(_body.rotation, Quaternion.LookRotation(CourseView.ToUnity(_dog.Facing)), Mathf.Min(1, dt * 14));
            // Ducking down is the warning that a lunge is coming.
            float height = Mathf.Lerp(_body.localScale.y, _dog.State == DogState.Crouch ? 0.72f : 1, Mathf.Min(1, dt * 25));
            _body.localScale = new Vector3(1, height, 1);

            _animator.SetFloat(RunSpeed, Mathf.Max(0.5f, speed / (float)DogPack.RunSpeed));
            string clip = Clip(_dog.State);
            if (clip == "Idle" && speed > 1.5f) clip = "Run";
            if (clip == _playing) return;
            // They start at different points, so they don't all move together.
            if (_playing == null) _animator.Play(clip, 0, Mathf.Repeat(_before.x * 0.37f + _before.z * 0.61f, 1));
            else _animator.CrossFadeInFixedTime(clip, 0.1f, 0, 0);
            _playing = clip;
        }

        private static string Clip(DogState state)
        {
            switch (state)
            {
                case DogState.Bark: return "Bark";
                case DogState.Chase: case DogState.GoHome: return "Run";
                case DogState.Crouch: case DogState.Lunge: return "Lunge";
                case DogState.Scared: return "Scared";
                default: return "Idle";
            }
        }
    }
}
