using UnityEngine;
using UnityEngine.Rendering;

namespace FootRace
{
    /// <summary>
    /// Draws an arena and lights it. ArenaMapView.Show replaces whatever arena was there. The meshes are made when it's shown, by an ArenaDress,
    /// and the whole arena is a handful of them with the same few materials.
    /// </summary>
    public sealed class ArenaMapView : MonoBehaviour
    {
        public ModelLibrary Library;
        [Tooltip("Rigger Run/Arena, Rigger Run/Arena Sky and Rigger Run/Sea. Filled in when the scene is built, so they're in the built game.")]
        public Material Surface, Sky, Water;

        private const int Motes = 170;

        /// <summary>How the courses have the light, to put back.</summary>
        private struct Before
        {
            public bool Fog;
            public FogMode Mode;
            public Color Haze, Above, Around, Below, Sun;
            public float From, To, Power, Shade, Shine;
            public AmbientMode Ambient;
            public Material Sky;
            public Quaternion Turn;
            public Texture Mirror;
        }

        private readonly System.Collections.Generic.List<Object> _made = new System.Collections.Generic.List<Object>();
        private Transform _root;
        private Transform[] _moving;
        private Quaternion[] _turns;
        private ArenaDress _dress;
        private Before _before;
        private float _time, _from, _to;
        private Light _sun;

        public bool Shown => _root;
        /// <summary>How much there is to draw, for whoever's measuring.</summary>
        public int Triangles { get; private set; }

        public void Show(ArenaMap map, CourseRun run)
        {
            if (!_root) Remember();
            else
            {
                Empty();
                (RenderSettings.fogStartDistance, RenderSettings.fogEndDistance) = (_before.From, _before.To);
            }
            _from = _to = -1;
            _root = new GameObject("Arena " + map.Id).transform;
            _root.SetParent(transform, false);
            _dress = ArenaDress.For(map);
            _dress.Build();

            var light = _dress.Light;
            var pattern = Library && Library.Rock ? Library.Rock.GetTexture("_Pattern") : null;
            var solid = Copy(Surface, "Rigger Run/Arena");
            solid.SetTexture("_Pattern", pattern);
            solid.SetVector("_Mist", Colour(light.Mist).linear);
            solid.SetVector("_MistFrom", new Vector4(light.MistFrom, light.MistDeep));
            solid.SetVector("_Under", Colour(light.Under_, light.UnderPower).linear);
            solid.SetVector("_UnderFrom", new Vector4(light.UnderFrom, light.UnderReach));

            Triangles = 0;
            Put("Arena", _dress.Solid, solid, true);
            Put("Surroundings", _dress.Far, solid, false);
            if (_dress.Melt.Triangles > 0 && Library && Library.Lava) Put("Lava", _dress.Melt, Library.Lava, false);
            if (_dress.Sea.Triangles > 0) Put("Water", _dress.Sea, WaterFor(light, pattern), false);
            if (_dress.Beams.Triangles > 0 && Library && Library.Shaft)
            {
                var beams = Copy(Library.Shaft, null);
                beams.SetVector("_Colour", Colour(light.Beams, light.BeamsPower).linear);
                Put("Beams", _dress.Beams, beams, false);
            }
            if (light.Motes != null && Library && Library.Embers) Drifting(light);
            _moving = new Transform[_dress.Parts.Count];
            _turns = new Quaternion[_moving.Length];
            for (int i = 0; i < _moving.Length; i++)
            {
                var part = _dress.Parts[i];
                _moving[i] = Put("Moving", part.Shape, solid, part.Shadow).transform;
                _moving[i].localPosition = part.At;
            }
            LightUp(light, pattern);
            _time = 0;
            Draw(0, Vector3.zero);
        }

        /// <summary>Call every frame. The camera isn't needed yet, but would be for anything that only shows close by.</summary>
        public void Draw(float dt, Vector3 camera)
        {
            if (!_root) return;
            _time += dt;
            for (int i = 0; i < _moving.Length; i++)
            {
                var part = _dress.Parts[i];
                float swing = part.Every > 0 ? Mathf.Sin((_time / part.Every + part.Phase) * Mathf.PI * 2) : 0;
                float turn = part.Spin * _time + (part.Every > 0 ? part.Swing * swing : part.Phase * 360);
                _moving[i].localRotation = Quaternion.AngleAxis(turn, part.Axis);
                if (part.Goes != Vector3.zero) _moving[i].localPosition = part.At + part.Goes * swing;
            }
            Air();
        }

        /// <summary>Takes the arena away and puts the light back as the courses have it.</summary>
        public void Clear()
        {
            if (!_root) return;
            Empty();
            _root = null;
            RenderSettings.fog = _before.Fog;
            RenderSettings.fogMode = _before.Mode;
            RenderSettings.fogColor = _before.Haze;
            RenderSettings.fogStartDistance = _before.From;
            RenderSettings.fogEndDistance = _before.To;
            RenderSettings.ambientMode = _before.Ambient;
            RenderSettings.ambientSkyColor = _before.Above;
            RenderSettings.ambientEquatorColor = _before.Around;
            RenderSettings.ambientGroundColor = _before.Below;
            RenderSettings.skybox = _before.Sky;
            RenderSettings.customReflectionTexture = _before.Mirror;
            RenderSettings.reflectionIntensity = _before.Shine;
            if (!_sun) return;
            _sun.color = _before.Sun;
            _sun.intensity = _before.Power;
            _sun.shadowStrength = _before.Shade;
            _sun.transform.rotation = _before.Turn;
        }

        private void OnDestroy() => Clear();

        private void Remember()
        {
            _sun = RenderSettings.sun;
            _before = new Before
            {
                Fog = RenderSettings.fog, Mode = RenderSettings.fogMode, Haze = RenderSettings.fogColor, From = RenderSettings.fogStartDistance, To = RenderSettings.fogEndDistance,
                Ambient = RenderSettings.ambientMode, Above = RenderSettings.ambientSkyColor, Around = RenderSettings.ambientEquatorColor, Below = RenderSettings.ambientGroundColor,
                Sky = RenderSettings.skybox, Mirror = RenderSettings.customReflectionTexture, Shine = RenderSettings.reflectionIntensity,
            };
            if (!_sun) return;
            (_before.Sun, _before.Power, _before.Shade, _before.Turn) = (_sun.color, _sun.intensity, _sun.shadowStrength, _sun.transform.rotation);
        }

        private void Empty()
        {
            _root.gameObject.SetActive(false); // Destroy waits until the end of the frame
            Destroy(_root.gameObject);
            foreach (var thing in _made) Destroy(thing);
            _made.Clear();
        }

        // ---------- Light ----------

        private static Color Colour(string hex, float k = 1)
        {
            var c = new Coat(hex).Colour;
            return new Color(c.r / 255f * k, c.g / 255f * k, c.b / 255f * k);
        }

        private void LightUp(ArenaLight light, Texture pattern)
        {
            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.Linear;
            RenderSettings.fogColor = Colour(light.Haze);
            RenderSettings.ambientMode = AmbientMode.Trilight;
            // Colours go in as vectors, which are left alone, so they're the same whether the shader calls them HDR or not.
            var sky = Copy(Sky, "Rigger Run/Arena Sky");
            sky.SetTexture("_Pattern", pattern);
            sky.SetVector("_Horizon", Colour(light.Haze).linear);
            sky.SetVector("_Top", Colour(light.Top).linear);
            sky.SetVector("_Below", Colour(light.Under).linear);
            sky.SetVector("_Sun", Colour(light.Disc, light.DiscPower).linear);
            var way = (light.DiscWay ?? light.SunWay).normalized;
            sky.SetVector("_SunWay", new Vector4(way.x, way.y, way.z, light.DiscSize));
            var cloud = Colour(light.Cloud).linear;
            cloud.a = light.Clouds;
            sky.SetVector("_Cloud", cloud);
            sky.SetFloat("_Stars", light.Stars);
            if (sky.HasProperty("_Horizon")) RenderSettings.skybox = sky;
            RenderSettings.customReflectionTexture = Mirror(Colour(light.Haze), Colour(light.Top), Colour(light.Below));
            if (_sun)
            {
                _sun.color = Colour(light.Sun);
                _sun.intensity = light.SunPower;
                _sun.shadowStrength = 0.9f;
                _sun.transform.rotation = Quaternion.LookRotation(-light.SunWay);
            }
            Air();
        }

        /// <summary>
        /// Settings put the courses' haze back when they change, and a course's cave keeps setting the light from its lava, so the arena has the last word each frame.
        /// </summary>
        private void Air()
        {
            var light = _dress.Light;
            if (RenderSettings.fogStartDistance != _from || RenderSettings.fogEndDistance != _to)
            {
                // Chosen in the settings since, so that's what to put back. The camera sees no further than that either, so the arena's haze has to be done by then.
                (_before.From, _before.To) = (RenderSettings.fogStartDistance, RenderSettings.fogEndDistance);
                float share = Mathf.Min(1, _before.To / light.HazeTo);
                RenderSettings.fogStartDistance = _from = light.HazeFrom * share;
                RenderSettings.fogEndDistance = _to = light.HazeTo * share;
            }
            RenderSettings.ambientSkyColor = Colour(light.Above, light.Bright);
            RenderSettings.ambientEquatorColor = Colour(light.Around, light.Bright);
            RenderSettings.ambientGroundColor = Colour(light.Below, light.Bright);
        }

        /// <summary>What shiny guns and visors reflect here.</summary>
        private Cubemap Mirror(Color horizon, Color top, Color ground)
        {
            const int size = 16;
            var made = new Cubemap(size, TextureFormat.RGBA32, true);
            _made.Add(made);
            for (int face = 0; face < 6; face++)
                for (int y = 0; y < size; y++)
                    for (int x = 0; x < size; x++)
                    {
                        float u = (x + 0.5f) / size * 2 - 1, v = 1 - (y + 0.5f) / size * 2, up = (face == 2 ? 1 : face == 3 ? -1 : v) / Mathf.Sqrt(1 + u * u + v * v);
                        made.SetPixel((CubemapFace)face, x, y, up > 0 ? Color.Lerp(horizon, top, Mathf.Sqrt(up)) : Color.Lerp(horizon, ground, Mathf.Clamp01(-up * 3)));
                    }
            made.Apply(true);
            return made;
        }

        // ---------- Parts ----------

        /// <summary>A material to change for this arena. A built game only has the shaders something refers to, so without one it's plain rather than broken.</summary>
        private Material Copy(Material material, string shader)
        {
            var found = material || shader == null ? null : Shader.Find(shader);
            var made = material ? new Material(material) : found ? new Material(found) : new Material(Library.Solid);
            _made.Add(made);
            return made;
        }

        private Material WaterFor(ArenaLight light, Texture pattern)
        {
            var water = Copy(Water, "Rigger Run/Sea");
            water.SetTexture("_Pattern", pattern);
            water.SetVector("_Deep", Colour(light.SeaDeep).linear);
            water.SetVector("_Shallow", Colour(light.SeaCrest).linear);
            water.SetVector("_Sky", Colour(light.SeaSky).linear);
            water.SetVector("_Glitter", Colour(light.Sun, light.Glitter).linear);
            var foam = Colour(light.SeaFoam).linear;
            foam.a = light.SeaGlow;
            water.SetVector("_Foam", foam);
            return water;
        }

        private GameObject Put(string what, ArenaShape shape, Material material, bool shadows)
        {
            var mesh = shape.Make(what);
            Triangles += shape.Triangles;
            _made.Add(mesh);
            var made = new GameObject(what);
            made.transform.SetParent(_root, false);
            made.AddComponent<MeshFilter>().sharedMesh = mesh;
            var renderer = made.AddComponent<MeshRenderer>();
            renderer.sharedMaterial = material;
            renderer.shadowCastingMode = shadows ? ShadowCastingMode.On : ShadowCastingMode.Off;
            renderer.receiveShadows = shadows;
            renderer.lightProbeUsage = LightProbeUsage.Off;
            renderer.reflectionProbeUsage = ReflectionProbeUsage.Off;
            return made;
        }

        /// <summary>Embers, dust or glowing specks: the cave's embers in another colour.</summary>
        private void Drifting(ArenaLight light)
        {
            var random = new System.Random(3);
            float Luck() => (float)random.NextDouble();
            var points = new Vector3[Motes * 4];
            var corners = new Vector4[Motes * 4];
            var order = new int[Motes * 6];
            for (int i = 0; i < Motes; i++)
            {
                var at = new Vector3(Luck(), Luck(), Luck());
                float luck = Luck();
                for (int k = 0; k < 4; k++)
                {
                    points[i * 4 + k] = at;
                    corners[i * 4 + k] = new Vector4(k < 2 ? -1 : 1, k == 1 || k == 2 ? 1 : -1, luck);
                }
                int n = i * 4, o = i * 6;
                (order[o], order[o + 1], order[o + 2], order[o + 3], order[o + 4], order[o + 5]) = (n, n + 1, n + 2, n, n + 2, n + 3);
            }
            var mesh = new Mesh { name = "Motes", vertices = points, triangles = order };
            mesh.SetUVs(0, corners);
            mesh.bounds = new Bounds(Vector3.zero, Vector3.one * 5000); // they go with the camera
            mesh.UploadMeshData(true);
            _made.Add(mesh);
            var material = Copy(Library.Embers, null);
            material.SetVector("_Colour", Colour(light.Motes, light.MotesPower * 1.6f).linear);
            var made = new GameObject("Motes");
            made.transform.SetParent(_root, false);
            made.AddComponent<MeshFilter>().sharedMesh = mesh;
            var renderer = made.AddComponent<MeshRenderer>();
            renderer.sharedMaterial = material;
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            renderer.receiveShadows = false;
        }
    }
}
