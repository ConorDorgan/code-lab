using System.IO;
using System.Linq;
using FootRace.Core;
using UnityEditor;
using UnityEditor.Animations;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;

namespace FootRace.Editor
{
    /// <summary>Builds the scene with one runner on one platform. The light, fog and clouds copy editor/view.js.</summary>
    public static class RunnerScene
    {
        private const string ScenePath = "Assets/Scenes/Runner.unity";
        private const string ControllerPath = "Assets/Animations/Runner.controller";
        private const string PlatformModel = "Assets/models/platforms/grass_30x30.fbx";
        private const string CloudModel = "Assets/models/scenery/cloud.fbx";
        private const string Hair = "Hair_Spiky";
        private const float PlatformSize = 30;
        private const int IgnoreRaycast = 2; // the runner's ground check skips its own layer

        [MenuItem("Rigger Run/Rebuild Runner Scene")]
        public static void Build()
        {
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            Light();
            var platform = Platform();
            Clouds();
            Player(platform);
            EditorSceneManager.SaveScene(scene, ScenePath);
            EditorBuildSettings.scenes = new[] { new EditorBuildSettingsScene(ScenePath, true) };
        }

        private static Color Colour(string hex) => ColorUtility.TryParseHtmlString(hex, out var c) ? c : Color.magenta;

        private static void Light()
        {
            var sky = Colour("#9fd8ff");
            RenderSettings.skybox = null;
            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.Linear;
            RenderSettings.fogColor = sky;
            RenderSettings.fogStartDistance = 130;
            RenderSettings.fogEndDistance = 380;
            RenderSettings.ambientMode = AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = Colour("#e4f5ff") * 0.67f;
            RenderSettings.ambientEquatorColor = Colour("#bad2bd") * 0.67f;
            RenderSettings.ambientGroundColor = Colour("#8fae7a") * 0.67f;

            var sun = new GameObject("Sun").AddComponent<Light>();
            sun.type = LightType.Directional;
            sun.color = Colour("#fff2dc");
            sun.intensity = 0.83f; // three.js divides its lights by pi
            sun.shadows = LightShadows.Soft;
            sun.transform.rotation = Quaternion.LookRotation(-new Vector3(-56, 136, -64));
            RenderSettings.sun = sun;
        }

        private static Platform Platform()
        {
            var model = Put(PlatformModel, "Platform");
            var platform = model.AddComponent<Platform>();
            platform.Kind = PlatformKind.Solid;
            platform.Width = platform.Length = PlatformSize;
            var box = model.AddComponent<BoxCollider>();
            box.size = new Vector3(PlatformSize, 1.2f, PlatformSize);
            box.center = new Vector3(0, -0.6f, 0);
            return platform;
        }

        private static void Clouds()
        {
            var clouds = new GameObject("Clouds").transform;
            var random = new System.Random(77);
            float Next() => (float)random.NextDouble();
            for (int i = 0; i < 24; i++)
            {
                var cloud = Put(CloudModel, "Cloud");
                cloud.transform.SetParent(clouds);
                cloud.transform.position = new Vector3((i % 2 == 0 ? 1 : -1) * (60 + Next() * 110), -30 + Next() * 48, -300 + i * 26);
                cloud.transform.localScale *= 5 + Next() * 8;
                foreach (var part in cloud.GetComponentsInChildren<Renderer>()) part.shadowCastingMode = ShadowCastingMode.Off;
            }
        }

        private static void Player(Platform platform)
        {
            var root = new GameObject("Runner") { layer = IgnoreRaycast };
            root.AddComponent<CharacterController>();
            var controls = root.AddComponent<PlayerControls>();
            var runner = root.AddComponent<Runner>();

            var model = Put(RunnerImport.Model, "Runner Model");
            foreach (var part in model.GetComponentsInChildren<Transform>(true))
                if (part.name.StartsWith("Hair_")) part.gameObject.SetActive(part.name == Hair);
            var animator = model.GetComponent<Animator>();
            if (!animator) animator = model.AddComponent<Animator>();
            animator.runtimeAnimatorController = Controller();
            animator.applyRootMotion = false;

            runner.Controls = controls;
            runner.Animator = animator;
            runner.Spawn = platform;

            var eye = new GameObject("Camera") { tag = "MainCamera" };
            var camera = eye.AddComponent<Camera>();
            camera.clearFlags = CameraClearFlags.SolidColor;
            camera.backgroundColor = RenderSettings.fogColor;
            camera.fieldOfView = 60;
            camera.nearClipPlane = 0.1f;
            camera.farClipPlane = 1600;
            eye.AddComponent<AudioListener>();
            var follow = eye.AddComponent<FollowCamera>();
            follow.Runner = runner;
            follow.Controls = controls;
        }

        /// <summary>One state for each clip. Runner.cs chooses between them.</summary>
        private static AnimatorController Controller()
        {
            Directory.CreateDirectory(Path.GetDirectoryName(ControllerPath));
            AssetDatabase.DeleteAsset(ControllerPath);
            var controller = AnimatorController.CreateAnimatorControllerAtPath(ControllerPath);
            controller.AddParameter(new AnimatorControllerParameter { name = "RunSpeed", type = AnimatorControllerParameterType.Float, defaultFloat = 1 });
            var states = controller.layers[0].stateMachine;
            foreach (var clip in AssetDatabase.LoadAllAssetsAtPath(RunnerImport.Model).OfType<AnimationClip>().Where(c => !c.name.StartsWith("__preview__")).OrderBy(c => c.name))
            {
                var state = states.AddState(clip.name);
                state.motion = clip;
                state.writeDefaultValues = true;
                if (clip.name == "Idle") states.defaultState = state;
                if (clip.name != "Run") continue;
                state.speedParameter = "RunSpeed";
                state.speedParameterActive = true;
            }
            AssetDatabase.SaveAssets();
            return controller;
        }

        private static GameObject Put(string path, string name)
        {
            var asset = AssetDatabase.LoadAssetAtPath<GameObject>(path);
            if (!asset) throw new FileNotFoundException(path);
            var made = (GameObject)PrefabUtility.InstantiatePrefab(asset);
            made.name = name;
            return made;
        }
    }
}
