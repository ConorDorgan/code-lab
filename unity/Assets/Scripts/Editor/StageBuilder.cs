using System.Linq;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering.Universal;

namespace FootRace.Editor
{
    /// <summary>Sets the 3D scene behind the menus: the runner on a rigging platform just before the start, with the course stretching away behind.</summary>
    public static class StageBuilder
    {
        private static readonly Vector3 Place = new Vector3(0, 2.2f, -46); // clear of the start island

        public static TitleStage Build(ModelLibrary library)
        {
            var stage = new GameObject("Title Stage").AddComponent<TitleStage>();
            stage.transform.position = Place;
            Transform Put(string model, Vector3 at, float turn = 0, float size = 1)
            {
                var made = library.Put(model, stage.transform, at, turn, size);
                return made;
            }

            Put("crumbling_8x8", Vector3.zero);
            Put("grass_8x10", new Vector3(9.5f, -1.6f, 7), 0);
            Put("tree_round", new Vector3(11.5f, -1.6f, 9), 40, 1.5f);
            Put("tree_pine", new Vector3(7.6f, -1.6f, 10), 10, 1.3f);
            Put("rocks", new Vector3(8.2f, -1.6f, 4), 60);
            stage.Spinning = new[] { Put("item_box", new Vector3(1.75f, 0.35f, 1.5f), 20, 1) };
            Put("checkpoint_flag", new Vector3(3.3f, 0, 3.4f), 0, 1.6f);
            Put("banana", new Vector3(-0.85f, 0, -0.5f), 30, 0.6f);

            var runner = Put("runner", new Vector3(0.1f, 0, -0.4f), 196);
            var model = runner.GetChild(0).gameObject;
            Dresser.Show(model.transform, default);
            if (!model.TryGetComponent(out Animator animator)) animator = model.AddComponent<Animator>();
            animator.runtimeAnimatorController = library.Runner;
            animator.applyRootMotion = false;
            animator.updateMode = AnimatorUpdateMode.UnscaledTime;
            stage.Runner = animator;
            stage.Library = library;

            var eye = new GameObject("Title Camera");
            eye.transform.SetParent(stage.transform, false);
            var camera = eye.AddComponent<Camera>();
            camera.clearFlags = CameraClearFlags.Skybox;
            camera.nearClipPlane = 0.1f;
            camera.farClipPlane = 400;
            camera.GetUniversalAdditionalCameraData().renderPostProcessing = true; // it doesn't look at the outlines' layer, so has none
            stage.Camera = camera;
            stage.Shots = new[]
            {
                new TitleStage.Shot { Name = "Title", Eye = new Vector3(-0.9f, 1.15f, -5.2f), LookAt = new Vector3(-1.25f, 1.05f, 0), View = 38 },
                new TitleStage.Shot { Name = "Aside", Eye = new Vector3(3.4f, 2.4f, -6.4f), LookAt = new Vector3(0, 1.2f, 2), View = 46 },
                new TitleStage.Shot { Name = "Friends", Eye = new Vector3(-3.2f, 1.6f, -4.6f), LookAt = new Vector3(0.6f, 1.1f, 0.4f), View = 42 },
                // Straight ahead and off to one side, so the runner stands in the gap beside the board.
                new TitleStage.Shot { Name = "Look", Eye = new Vector3(-1.4f, 1.05f, -5.4f), LookAt = new Vector3(-1.4f, 0.93f, -0.4f), View = 30 },
                new TitleStage.Shot { Name = "Look Close", Eye = new Vector3(-0.92f, 1.38f, -4.1f), LookAt = new Vector3(-0.92f, 1.3f, -0.4f), View = 26 },
                new TitleStage.Shot { Name = "Look Hat", Eye = new Vector3(-1.1f, 1.5f, -4.8f), LookAt = new Vector3(-1.1f, 1.48f, -0.4f), View = 27 },
                new TitleStage.Shot { Name = "Look Melee", Eye = new Vector3(-1.5f, 1.3f, -5.2f), LookAt = new Vector3(-1.5f, 1.12f, -0.4f), View = 30 },
                // A gun on its own, over its numbers.
                new TitleStage.Shot { Name = "Look Guns", Eye = new Vector3(-1.1f, 0.57f, -5.4f), LookAt = new Vector3(-1.1f, 0.57f, -0.4f), View = 23 },
                // Level with the gap above the notes, and further back for seeing something beside the runner.
                new TitleStage.Shot { Name = "Workshop", Eye = new Vector3(-0.98f, 0.62f, -5.4f), LookAt = new Vector3(-0.98f, 0.62f, -0.4f), View = 30 },
                new TitleStage.Shot { Name = "Workshop Far", Eye = new Vector3(-1.75f, 0.42f, -9f), LookAt = new Vector3(-1.75f, 0.42f, -0.4f), View = 30 },
            };
            stage.gameObject.SetActive(false);
            return stage;
        }
    }
}
