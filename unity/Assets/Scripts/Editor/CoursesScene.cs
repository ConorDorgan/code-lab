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
    /// <summary>Builds the scene that every course is played in. Cave.cs makes the cave round each course.</summary>
    public static class CoursesScene
    {
        private const string ScenePath = "Assets/Scenes/Courses.unity";
        private const string LibraryPath = "Assets/Settings/ModelLibrary.asset";

        [MenuItem("Rigger Run/Rebuild Courses Scene")]
        public static void Build()
        {
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            Light();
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
            // Daylight comes in through holes in the cave's roof, and the lava lights everything from below.
            Color haze = Colour("#6b3338"), day = Colour("#b9dcff");
            var sky = Paint("Sky", "Rigger Run/Sky", false, false);
            sky.SetColor("_Horizon", haze);
            sky.SetColor("_Top", day);
            sky.SetColor("_Below", haze);
            RenderSettings.skybox = sky;
            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.Linear;
            RenderSettings.fogColor = haze;
            RenderSettings.fogStartDistance = 130;
            RenderSettings.fogEndDistance = 380;
            RenderSettings.ambientMode = AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = Colour("#c9c6f0") * 0.62f;
            RenderSettings.ambientEquatorColor = Colour("#c9b3bd") * 0.64f;
            RenderSettings.ambientGroundColor = Cave.GroundLight(0);
            RenderSettings.defaultReflectionMode = DefaultReflectionMode.Custom;
            RenderSettings.customReflectionTexture = Reflection(haze, Colour("#6f6a94"), Colour("#ff8a2c"));
            RenderSettings.reflectionIntensity = 0.6f;

            var sun = new GameObject("Sun").AddComponent<Light>();
            sun.type = LightType.Directional;
            sun.color = Colour("#fff1dc");
            sun.intensity = 0.86f;
            sun.shadows = LightShadows.Soft;
            sun.shadowStrength = 0.9f;
            sun.transform.rotation = Quaternion.LookRotation(-SunWay);
            sun.gameObject.AddComponent<UniversalAdditionalLightData>();
            RenderSettings.sun = sun;
        }

        /// <summary>What shiny things reflect: the cave's roof above and lava below, already blurred.</summary>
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

        private static void Player()
        {
            var controls = new GameObject("Controls").AddComponent<PlayerControls>();
            var runner = new GameObject("Runner").AddComponent<Runner>();

            var model = Put(CharacterImport.Runner, "Runner Model");
            Dresser.Show(model.transform, default);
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
            sounds.Music = sounds.gameObject.AddComponent<Music>();
            sounds.Music.Tracks = CaveMusic.Select(Track).ToArray();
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
            game.Menus.ModelsHere = library;
            game.Menus.Sounds = sounds;
            game.Arena = Arena(game, library);
            game.Hud.Icons = All<Texture2D>("t:Texture2D", "Assets/icons/items");
            game.Menus.LookPictures = All<Texture2D>("t:Texture2D", "Assets/icons/looks");
            game.Hud.UpgradeIcons = All<Texture2D>("t:Texture2D", "Assets/icons/upgrades").Concat(All<Texture2D>("t:Texture2D", "Assets/icons/powers")).ToArray();
            game.Menus.GunPictures = All<Texture2D>("t:Texture2D", "Assets/icons/guns");

            var picture = new GameObject("Picture").AddComponent<Picture>();
            picture.Cameras = new[] { camera, game.Menus.Stage.Camera };
            picture.Sun = RenderSettings.sun;
        }

        /// <summary>What the shooter needs: its map, shots and the gun in view. Everyone in it is made when a round starts.</summary>
        private static ArenaPlay Arena(Game game, ModelLibrary library)
        {
            var play = new GameObject("Arena").AddComponent<ArenaPlay>();
            play.Controls = game.Controls;
            play.Library = library;
            play.Sounds = game.Sounds;
            play.Menus = game.Menus;
            play.CourseHud = game.Hud;
            play.Hud = game.Hud.GetComponentInChildren<ArenaHud>(true);
            play.Camera = game.Camera;
            play.Map = Part<ArenaMapView>("Arena Map", play.transform);
            play.Map.Library = library;
            play.Map.Surface = Paint("Arena", "Rigger Run/Arena", false, false);
            play.Map.Sky = Paint("Arena Sky", "Rigger Run/Arena Sky", false, false);
            play.Map.Water = Paint("Sea", "Rigger Run/Sea", false, false);
            play.Shots = Part<BulletsView>("Shots", play.transform);
            play.Shots.Library = library;
            play.Shots.Camera = game.Camera;
            play.Gun = Part<GunView>("Gun in View", game.Camera.transform);
            play.Gun.Library = library;
            return play;
        }

        private static T Part<T>(string name, Transform parent) where T : Component
        {
            var part = new GameObject(name).AddComponent<T>();
            part.transform.SetParent(parent, false);
            return part;
        }

        /// <summary>From calm to tense.</summary>
        private static readonly string[] CaveMusic = { "night_cave", "invariance_slow", "invariance_fast", "chee_zee_caves" };

        /// <summary>Minutes long, so it's read from disk as it plays rather than kept in memory.</summary>
        private static AudioClip Track(string name)
        {
            string path = $"Assets/music/{name}.ogg";
            var importer = (AudioImporter)AssetImporter.GetAtPath(path);
            var how = importer.defaultSampleSettings;
            if (how.loadType != AudioClipLoadType.Streaming || how.quality != 0.6f)
            {
                how.loadType = AudioClipLoadType.Streaming;
                how.compressionFormat = AudioCompressionFormat.Vorbis;
                how.quality = 0.6f;
                importer.defaultSampleSettings = how;
                importer.SaveAndReimport();
            }
            var track = AssetDatabase.LoadAssetAtPath<AudioClip>(path);
            return track ? track : throw new FileNotFoundException("Not imported as a sound. Cover art left in the file does that.", path);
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
            library.Models = AssetDatabase.FindAssets("t:Model", new[] { "Assets/models/platforms", "Assets/models/scenery", "Assets/models/hazards", "Assets/models/items", "Assets/models/guns", "Assets/models/arena" })
                .Select(AssetDatabase.GUIDToAssetPath).Append(CharacterImport.Dog).Append(CharacterImport.Runner).OrderBy(p => p, System.StringComparer.Ordinal)
                .Select(AssetDatabase.LoadAssetAtPath<GameObject>).ToArray();
            library.Folders = library.Models.Select(m => Path.GetFileName(Path.GetDirectoryName(AssetDatabase.GetAssetPath(m)))).ToArray();
            library.Slabs = Slabs.Make(library.Models);
            library.Solids = AssetDatabase.LoadAssetAtPath<TextAsset>("Assets/models/guns/solids.bytes");
            library.Dog = Controller(CharacterImport.Dog, "Dog");
            library.Runner = Controller(CharacterImport.Runner, "Runner");
            library.Solid = Paint("Solid", "Universal Render Pipeline/Lit", false, false);
            library.Close = Paint("Close", "Universal Render Pipeline/Lit", false, false);
            library.Close.SetFloat("_ReceiveShadows", 0);
            library.Close.EnableKeyword(GunModel.NoShadows); // a built game leaves out what no material asks for
            library.Glow = Paint("Glow", "Universal Render Pipeline/Unlit", false, false);
            library.Clear = Paint("Clear", "Universal Render Pipeline/Lit", true, false);
            library.Faint = Paint("Faint", "Universal Render Pipeline/Unlit", true, false);
            library.Smoke = Paint("Smoke", "Universal Render Pipeline/Lit", true, true);
            library.HitRim = Paint("HitRim", "Rigger Run/HitRim", false, false);
            library.Dissolve = Paint("Dissolve", "Rigger Run/Dissolve", false, false);
            library.Rock = Paint("Rock", "Rigger Run/Rock", false, false);
            library.Lava = Paint("Lava", "Rigger Run/Lava", false, false);
            library.Embers = Paint("Embers", "Rigger Run/Embers", false, false);
            library.Shaft = Paint("Shaft", "Rigger Run/Shaft", false, false);
            foreach (var patterned in new[] { library.Rock, library.Lava }) patterned.SetTexture("_Pattern", LavaPattern.Get());
            EditorUtility.SetDirty(library);
            AssetDatabase.SaveAssets();
            return library;
        }

        /// <summary>One state for each clip, except that the runner's ways of walking and running are blended by speed. BodyMotion.cs and DogView.cs choose between them.</summary>
        private static AnimatorController Controller(string model, string name)
        {
            Directory.CreateDirectory("Assets/Animations");
            string path = $"Assets/Animations/{name}.controller";
            AssetDatabase.DeleteAsset(path);
            var controller = AnimatorController.CreateAnimatorControllerAtPath(path);
            controller.AddParameter(new AnimatorControllerParameter { name = BodyMotion.Pace, type = AnimatorControllerParameterType.Float, defaultFloat = 1 });
            var states = controller.layers[0].stateMachine;
            var clips = AssetDatabase.LoadAllAssetsAtPath(model).OfType<AnimationClip>().Where(c => !c.name.StartsWith("__preview__")).OrderBy(c => c.name).ToList();
            bool runner = model == CharacterImport.Runner;
            if (runner)
            {
                controller.AddParameter(BodyMotion.Speed, AnimatorControllerParameterType.Float);
                controller.AddParameter(BodyMotion.Air, AnimatorControllerParameterType.Float);
                foreach (var gaits in new[] { BodyMotion.Ahead, BodyMotion.Behind })
                {
                    var tree = new BlendTree { name = gaits == BodyMotion.Ahead ? "Run" : "RunBack", blendParameter = BodyMotion.Speed, useAutomaticThresholds = false, hideFlags = HideFlags.HideInHierarchy };
                    AssetDatabase.AddObjectToAsset(tree, controller);
                    foreach (var (name_, speed, time) in gaits)
                    {
                        var clip = clips.First(c => c.name == name_);
                        if (Mathf.Abs(clip.length - time) > 0.01f) throw new System.InvalidOperationException($"{name_} is {clip.length} s long, not {time}");
                        tree.AddChild(clip, speed);
                        clips.Remove(clip);
                    }
                    var state = states.AddState(tree.name);
                    state.motion = tree;
                    state.writeDefaultValues = state.speedParameterActive = true;
                    state.speedParameter = BodyMotion.Pace;
                }
            }
            foreach (var clip in clips)
            {
                var state = states.AddState(clip.name);
                state.motion = clip;
                state.writeDefaultValues = true;
                if (clip.name == "Idle") states.defaultState = state;
                if (clip.name == "Lunge") state.speed = clip.length / (float)(DogPack.CrouchTime + DogPack.LungeTime);
                if (runner && clip.name.StartsWith("Jump"))
                {
                    state.timeParameter = BodyMotion.Air;
                    state.timeParameterActive = true;
                }
                if (clip.name != "Run" && clip.name != "CrouchWalk" && !clip.name.StartsWith("WallRun")) continue;
                state.speedParameter = BodyMotion.Pace;
                state.speedParameterActive = true;
            }
            if (runner) Arms(controller);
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
            // These stand still, at however far back it's being held.
            foreach (var (name, clip) in new[] { (WeaponArms.BowDrawn, "BowDraw"), (WeaponArms.SpearWound, "SpearDraw") })
            {
                var drawn = states.AddState(name);
                drawn.motion = clips[clip];
                drawn.speed = 0;
            }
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
