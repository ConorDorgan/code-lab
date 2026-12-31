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
    /// <summary>Builds the scene that every course is played in. The clouds copy editor/view.js.</summary>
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

        private static readonly Vector3 SunWay = new Vector3(-56, 136, -64).normalized;

        private static void Light()
        {
            Color horizon = Colour("#c9ecff"), top = Colour("#2f9df2");
            var sky = Paint("Sky", "Rigger Run/Sky", false, false);
            sky.SetColor("_Horizon", horizon);
            sky.SetColor("_Top", top);
            sky.SetColor("_Below", Colour("#8fd2fb"));
            sky.SetColor("_Sun", Colour("#fff0c4"));
            sky.SetVector("_SunWay", SunWay);
            sky.SetFloat("_Fall", 2.6f);
            RenderSettings.skybox = sky;
            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.Linear;
            RenderSettings.fogColor = horizon;
            RenderSettings.fogStartDistance = 130;
            RenderSettings.fogEndDistance = 380;
            RenderSettings.ambientMode = AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = Colour("#dcefff") * 0.74f;
            RenderSettings.ambientEquatorColor = Colour("#c6d6d8") * 0.7f;
            RenderSettings.ambientGroundColor = Colour("#a9b890") * 0.66f;
            RenderSettings.defaultReflectionMode = DefaultReflectionMode.Custom;
            RenderSettings.customReflectionTexture = Reflection(horizon, top, Colour("#7fae5e"));
            RenderSettings.reflectionIntensity = 0.6f;

            var sun = new GameObject("Sun").AddComponent<Light>();
            sun.type = LightType.Directional;
            sun.color = Colour("#fff0d2");
            sun.intensity = 0.94f;
            sun.shadows = LightShadows.Soft;
            sun.shadowStrength = 0.9f;
            sun.transform.rotation = Quaternion.LookRotation(-SunWay);
            sun.gameObject.AddComponent<UniversalAdditionalLightData>();
            RenderSettings.sun = sun;
        }

        /// <summary>What shiny things reflect: the sky above and grass below, already blurred.</summary>
        private static Cubemap Reflection(Color horizon, Color top, Color ground)
        {
            const string path = "Assets/Settings/SkyReflection.asset";
            const int size = 16;
            var made = AssetDatabase.LoadAssetAtPath<Cubemap>(path);
            if (!made) AssetDatabase.CreateAsset(made = new Cubemap(size, TextureFormat.RGBA32, true), path);
            foreach (var (face, forward, up) in new[] { (CubemapFace.PositiveX, Vector3.right, Vector3.up), (CubemapFace.NegativeX, Vector3.left, Vector3.up), (CubemapFace.PositiveY, Vector3.up, Vector3.back),
                (CubemapFace.NegativeY, Vector3.down, Vector3.forward), (CubemapFace.PositiveZ, Vector3.forward, Vector3.up), (CubemapFace.NegativeZ, Vector3.back, Vector3.up) })
            {
                var across = Vector3.Cross(up, forward);
                for (int y = 0; y < size; y++)
                    for (int x = 0; x < size; x++)
                    {
                        float high = (forward + across * ((x + 0.5f) / size * 2 - 1) - up * ((y + 0.5f) / size * 2 - 1)).normalized.y;
                        made.SetPixel(face, x, y, high > 0 ? Color.Lerp(horizon, top, Mathf.Sqrt(high)) : Color.Lerp(horizon, ground, Mathf.Clamp01(-high * 3)));
                    }
            }
            made.Apply(true);
            EditorUtility.SetDirty(made);
            return made;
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
            camera.clearFlags = CameraClearFlags.Skybox;
            camera.fieldOfView = 60;
            camera.nearClipPlane = 0.1f;
            var data = camera.GetUniversalAdditionalCameraData();
            data.renderPostProcessing = true; // the outlines need it
            data.volumeLayerMask = 1 | 1 << OutlineLayer;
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
            game.Hud.UpgradeIcons = All<Texture2D>("t:Texture2D", "Assets/icons/upgrades");

            var picture = new GameObject("Picture").AddComponent<Picture>();
            picture.Cameras = new[] { camera, game.Menus.Stage.Camera };
            picture.Sun = RenderSettings.sun;
        }

        /// <summary>The title camera doesn't look at this layer, or the outlines round distant boxes would show through its runner.</summary>
        private const int OutlineLayer = 4;

        /// <summary>The outline package's part in each renderer with the colours it uses, and the grading of the whole picture.</summary>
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

            var lines = Effects("Outlines", OutlineLayer);
            var look = Part<OutlineVolumeComponent>(lines);
            look.borderSize.Override(4);
            look.color1.Override(Colour("#ffc93c"));
            look.color2.Override(Colour("#e23b32"));
            Finished(lines);

            // Unity's template comes with effects that would dull every colour in the game. Picture.cs adds what the player asks for on top.
            var grade = Effects("Look", 0);
            Part<Tonemapping>(grade).mode.Override(TonemappingMode.None);
            Part<Bloom>(grade).intensity.Override(0);
            Part<Vignette>(grade).intensity.Override(0);
            var colours = Part<ColorAdjustments>(grade);
            colours.saturation.Override(2); // any more and the grass turns neon
            colours.contrast.Override(5);
            Finished(grade);
        }

        private static VolumeProfile Effects(string name, int layer)
        {
            string path = $"Assets/Settings/{name}.asset";
            var profile = AssetDatabase.LoadAssetAtPath<VolumeProfile>(path);
            if (!profile) AssetDatabase.CreateAsset(profile = ScriptableObject.CreateInstance<VolumeProfile>(), path);
            var volume = new GameObject(name) { layer = layer }.AddComponent<Volume>();
            volume.sharedProfile = profile;
            return profile;
        }

        private static T Part<T>(VolumeProfile profile) where T : VolumeComponent
        {
            if (profile.TryGet(out T effect)) return effect;
            effect = profile.Add<T>();
            AssetDatabase.AddObjectToAsset(effect, profile);
            return effect;
        }

        private static void Finished(VolumeProfile profile)
        {
            foreach (var part in profile.components) EditorUtility.SetDirty(part);
            EditorUtility.SetDirty(profile);
            AssetDatabase.SaveAssets();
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
            library.HitRim = Paint("HitRim", "Rigger Run/HitRim", false, false);
            library.Dissolve = Paint("Dissolve", "Rigger Run/Dissolve", false, false);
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
