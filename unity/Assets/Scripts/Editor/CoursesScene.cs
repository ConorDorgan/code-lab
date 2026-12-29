using System.IO;
using System.Linq;
using FootRace.Core;
using UnityEditor;
using UnityEditor.Animations;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace FootRace.Editor
{
    /// <summary>Builds the scene that every course is played in. The light, fog and clouds copy editor/view.js.</summary>
    public static class CoursesScene
    {
        private const string ScenePath = "Assets/Scenes/Courses.unity";
        private const string LibraryPath = "Assets/Settings/ModelLibrary.asset";
        private const string CloudModel = "Assets/models/scenery/cloud.fbx";
        private const string Hair = "Hair_Spiky";

        [MenuItem("Rigger Run/Rebuild Courses Scene")]
        public static void Build()
        {
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            Light();
            Clouds();
            Player();
            OutlineLook();
            Console();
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

        private static void Clouds()
        {
            var clouds = new GameObject("Clouds").transform;
            var random = new System.Random(77);
            float Next() => (float)random.NextDouble();
            for (int i = 0; i < 40; i++)
            {
                var cloud = Put(CloudModel, "Cloud");
                cloud.transform.SetParent(clouds);
                cloud.transform.position = new Vector3((i % 2 == 0 ? 1 : -1) * (60 + Next() * 110), -30 + Next() * 48, -300 + i * 26);
                cloud.transform.localScale *= 5 + Next() * 8;
                foreach (var part in cloud.GetComponentsInChildren<Renderer>()) part.shadowCastingMode = ShadowCastingMode.Off;
            }
        }

        private static void Player()
        {
            var controls = new GameObject("Controls").AddComponent<PlayerControls>();
            var runner = new GameObject("Runner").AddComponent<Runner>();

            var model = Put(CharacterImport.Runner, "Runner Model");
            foreach (var part in model.GetComponentsInChildren<Transform>(true))
                if (part.name.StartsWith("Hair_")) part.gameObject.SetActive(part.name == Hair);
            var animator = model.GetComponent<Animator>();
            if (!animator) animator = model.AddComponent<Animator>();
            var library = Library();
            animator.runtimeAnimatorController = library.Runner;
            animator.applyRootMotion = false;
            runner.Animator = animator;
            var hands = runner.gameObject.AddComponent<HandsView>();
            hands.Animator = animator;
            hands.Library = library;

            var eye = new GameObject("Camera") { tag = "MainCamera" };
            var camera = eye.AddComponent<Camera>();
            camera.clearFlags = CameraClearFlags.SolidColor;
            camera.backgroundColor = RenderSettings.fogColor;
            camera.fieldOfView = 60;
            camera.nearClipPlane = 0.1f;
            camera.GetUniversalAdditionalCameraData().renderPostProcessing = true; // the outlines need it
            camera.farClipPlane = 400; // the fog hides everything past 380
            eye.AddComponent<AudioListener>();

            var view = new GameObject("Course View").AddComponent<CourseView>();
            view.Library = library;
            var sounds = new GameObject("Sounds").AddComponent<Sounds>();
            sounds.Clips = All<AudioClip>("t:AudioClip", "Assets/sounds");
            var game = new GameObject("Game").AddComponent<Game>();
            game.Controls = controls;
            game.Runner = runner;
            game.View = view;
            game.Camera = camera;
            game.Hands = hands;
            game.Sounds = sounds;
            game.Hud = HudBuilder.Build();
            game.Menus = game.Hud.GetComponent<Menus>();
            game.Menus.Stage = StageBuilder.Build(library);
            game.Menus.Sounds = sounds;
            game.Hud.Icons = All<Texture2D>("t:Texture2D", "Assets/icons/items");
        }

        /// <summary>The outline package's part in each renderer, and the colours it uses.</summary>
        private static void OutlineLook()
        {
            foreach (var path in new[] { "Assets/Settings/PC_Renderer.asset", "Assets/Settings/Mobile_Renderer.asset" })
            {
                var renderer = AssetDatabase.LoadAssetAtPath<UniversalRendererData>(path);
                if (renderer.rendererFeatures.Any(f => f is OutlineRendererFeature)) continue;
                var feature = ScriptableObject.CreateInstance<OutlineRendererFeature>();
                feature.name = "Outline";
                AssetDatabase.AddObjectToAsset(feature, renderer);
                renderer.rendererFeatures.Add(feature);
                renderer.SetDirty();
                EditorUtility.SetDirty(renderer);
            }

            const string profilePath = "Assets/Settings/Outlines.asset";
            var profile = AssetDatabase.LoadAssetAtPath<VolumeProfile>(profilePath);
            if (!profile) AssetDatabase.CreateAsset(profile = ScriptableObject.CreateInstance<VolumeProfile>(), profilePath);
            if (!profile.TryGet(out OutlineVolumeComponent look))
            {
                look = profile.Add<OutlineVolumeComponent>();
                AssetDatabase.AddObjectToAsset(look, profile);
            }
            look.borderSize.Override(4);
            look.color1.Override(Colour("#ffc93c"));
            look.color2.Override(Colour("#e23b32"));
            // Unity's template comes with effects that would change every colour in the game.
            Without<Tonemapping>(profile).mode.Override(TonemappingMode.None);
            Without<Bloom>(profile).intensity.Override(0);
            Without<Vignette>(profile).intensity.Override(0);
            foreach (var part in profile.components) EditorUtility.SetDirty(part);
            EditorUtility.SetDirty(profile);
            AssetDatabase.SaveAssets();
            var volume = new GameObject("Outlines").AddComponent<Volume>();
            volume.sharedProfile = profile;
        }

        private static T Without<T>(VolumeProfile profile) where T : VolumeComponent
        {
            if (profile.TryGet(out T effect)) return effect;
            effect = profile.Add<T>();
            AssetDatabase.AddObjectToAsset(effect, profile);
            return effect;
        }

        /// <summary>The ` key shows what went wrong. A small button also appears after an error.</summary>
        private static void Console()
        {
            var console = Put("Packages/com.yasirkula.ingamedebugconsole/Plugins/IngameDebugConsole/IngameDebugConsole.prefab", "Debug Console");
            var settings = new SerializedObject(console.GetComponent<IngameDebugConsole.DebugLogManager>());
            settings.FindProperty("toggleWithKey").boolValue = true;
            settings.FindProperty("startMinimized").boolValue = true;
            settings.FindProperty("popupVisibility").enumValueIndex = (int)IngameDebugConsole.PopupVisibility.WhenLogReceived;
            settings.FindProperty("popupVisibilityLogFilter").intValue = (int)IngameDebugConsole.DebugLogFilter.Error;
            settings.FindProperty("copyAllLogsOnResizeButtonClick").boolValue = true;
            settings.ApplyModifiedPropertiesWithoutUndo();
        }

        private static T[] All<T>(string filter, string folder) where T : Object =>
            AssetDatabase.FindAssets(filter, new[] { folder }).Select(AssetDatabase.GUIDToAssetPath).OrderBy(p => p, System.StringComparer.Ordinal).Select(AssetDatabase.LoadAssetAtPath<T>).ToArray();

        /// <summary>A plain material that's coloured while the game runs.</summary>
        private static Material Paint(string name, string shader, bool clear, bool hides)
        {
            Directory.CreateDirectory("Assets/Materials");
            string path = $"Assets/Materials/{name}.mat";
            var material = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (!material) AssetDatabase.CreateAsset(material = new Material(Shader.Find(shader)), path);
            material.shader = Shader.Find(shader);
            if (clear)
            {
                material.SetFloat("_Surface", 1);
                material.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
                material.SetFloat("_DstBlend", (float)BlendMode.OneMinusSrcAlpha);
                material.SetFloat("_SrcBlendAlpha", (float)BlendMode.One);
                material.SetFloat("_DstBlendAlpha", (float)BlendMode.OneMinusSrcAlpha);
                material.SetFloat("_ZWrite", hides ? 1 : 0);
                material.SetFloat("_ZWriteControl", hides ? 1 : 2);
                material.SetFloat("_Smoothness", 0.3f);
                material.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
                material.SetOverrideTag("RenderType", "Transparent");
                material.renderQueue = (int)RenderQueue.Transparent;
            }
            EditorUtility.SetDirty(material);
            return material;
        }

        /// <summary>Every model a course can use, so they're in the built game too.</summary>
        private static ModelLibrary Library()
        {
            var library = AssetDatabase.LoadAssetAtPath<ModelLibrary>(LibraryPath);
            if (!library)
            {
                library = ScriptableObject.CreateInstance<ModelLibrary>();
                AssetDatabase.CreateAsset(library, LibraryPath);
            }
            library.Models = AssetDatabase.FindAssets("t:Model", new[] { "Assets/models/platforms", "Assets/models/scenery", "Assets/models/hazards", "Assets/models/items" })
                .Select(AssetDatabase.GUIDToAssetPath).Append(CharacterImport.Dog).Append(CharacterImport.Runner).OrderBy(p => p, System.StringComparer.Ordinal)
                .Select(AssetDatabase.LoadAssetAtPath<GameObject>).ToArray();
            library.Slabs = Slabs.Make(library.Models);
            library.Dog = Controller(CharacterImport.Dog, "Dog");
            library.Runner = Controller(CharacterImport.Runner, "Runner");
            library.Solid = Paint("Solid", "Universal Render Pipeline/Lit", false, false);
            library.Glow = Paint("Glow", "Universal Render Pipeline/Unlit", false, false);
            library.Clear = Paint("Clear", "Universal Render Pipeline/Lit", true, false);
            library.Faint = Paint("Faint", "Universal Render Pipeline/Unlit", true, false);
            library.Smoke = Paint("Smoke", "Universal Render Pipeline/Lit", true, true);
            EditorUtility.SetDirty(library);
            AssetDatabase.SaveAssets();
            return library;
        }

        /// <summary>One state for each clip. Runner.cs and DogView.cs choose between them.</summary>
        private static AnimatorController Controller(string model, string name)
        {
            Directory.CreateDirectory("Assets/Animations");
            string path = $"Assets/Animations/{name}.controller";
            AssetDatabase.DeleteAsset(path);
            var controller = AnimatorController.CreateAnimatorControllerAtPath(path);
            controller.AddParameter(new AnimatorControllerParameter { name = "RunSpeed", type = AnimatorControllerParameterType.Float, defaultFloat = 1 });
            var states = controller.layers[0].stateMachine;
            foreach (var clip in AssetDatabase.LoadAllAssetsAtPath(model).OfType<AnimationClip>().Where(c => !c.name.StartsWith("__preview__")).OrderBy(c => c.name))
            {
                var state = states.AddState(clip.name);
                state.motion = clip;
                state.writeDefaultValues = true;
                if (clip.name == "Idle") states.defaultState = state;
                if (clip.name == "Lunge") state.speed = clip.length / (float)(DogPack.CrouchTime + DogPack.LungeTime);
                if (clip.name != "Run") continue;
                state.speedParameter = "RunSpeed";
                state.speedParameterActive = true;
            }
            if (model == CharacterImport.Runner) Arms(controller);
            AssetDatabase.SaveAssets();
            return controller;
        }

        /// <summary>A second layer that only moves the upper body, for holding and shooting weapons.</summary>
        private static void Arms(AnimatorController controller)
        {
            var root = AssetDatabase.LoadAssetAtPath<GameObject>(CharacterImport.Runner).transform;
            var bones = root.GetComponentsInChildren<Transform>(true).Where(t => t != root).Select(t => AnimationUtility.CalculateTransformPath(t, root)).ToArray();
            var mask = new AvatarMask { name = HandsView.Layer, transformCount = bones.Length };
            for (int i = 0; i < bones.Length; i++)
            {
                mask.SetTransformPath(i, bones[i]);
                mask.SetTransformActive(i, bones[i].Contains("/Spine"));
            }
            AssetDatabase.AddObjectToAsset(mask, controller);
            var states = new AnimatorStateMachine { name = HandsView.Layer, hideFlags = HideFlags.HideInHierarchy };
            AssetDatabase.AddObjectToAsset(states, controller);
            controller.AddLayer(new AnimatorControllerLayer { name = HandsView.Layer, avatarMask = mask, stateMachine = states, defaultWeight = 0 });
            states.defaultState = states.AddState("Nothing");
            var clips = controller.layers[0].stateMachine.states.ToDictionary(s => s.state.name, s => s.state.motion);
            foreach (var name in WeaponCatalog.All.SelectMany(w => new[] { w.AimClip, w.ShootClip }).Distinct()) states.AddState(name).motion = clips[name];
            var drawn = states.AddState(HandsView.BowDrawn);
            drawn.motion = clips["BowShoot"];
            drawn.speed = 0;
            drawn.cycleOffset = 0;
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
