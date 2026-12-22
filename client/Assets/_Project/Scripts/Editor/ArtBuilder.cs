using System.Collections.Generic;
using System.IO;
using System.Linq;
using SniperDuel.Arena;
using SniperDuel.Content;
using SniperDuel.Gameplay;
using SniperDuel.Meta;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;

namespace SniperDuel.EditorTools
{
    /// <summary>
    /// Turns the Breakline art pack into game content: hero prefabs in Resources/Heroes, portraits, prop and effect
    /// references in GameContent, wall and sky materials. Safe to re-run after the pack changes. The pack itself is
    /// never modified. Without the pack nothing happens and the game uses placeholders.
    /// </summary>
    public static class ArtBuilder
    {
        const string Pack = "Assets/BreaklineAssets";
        const string Prefabs = Pack + "/Prefabs/";
        const string Root = "Assets/_Project";
        const string Heroes = Root + "/Resources/Heroes";
        const string Portraits = Root + "/Resources/Portraits";
        const string Materials = Root + "/Materials/";

        [MenuItem("Sniper Duel/Build Hero && Prop Assets", priority = 1)]
        public static void BuildAll()
        {
            var content = AssetDatabase.LoadAssetAtPath<GameContent>(Root + "/Resources/GameContent.asset");
            if (content == null) { ProjectSetup.Setup(); return; }
            BuildHeroes();
            FillContent(content);
            BuildPortraits();
            AssetDatabase.SaveAssets();
        }

        /// <summary>Batch entry point. Portraits need a graphics device, so don't pass -nographics.</summary>
        public static void RunBatch()
        {
            ProjectSetup.Setup();
            BuildAll();
            EditorApplication.Exit(0);
        }

        /// <summary>Called by project setup: builds whatever is missing.</summary>
        public static void EnsureArt(GameContent content)
        {
            if (!AssetDatabase.IsValidFolder(Pack + "/Prefabs")) return;
            if (HeroCatalog.All.Any(h => !File.Exists($"{Heroes}/{h.Name}.prefab"))) BuildHeroes();
            FillContent(content);
            if (HeroCatalog.All.Any(h => !File.Exists($"{Portraits}/{h.Name}.png"))) BuildPortraits();
        }

        static T Load<T>(string path) where T : Object => AssetDatabase.LoadAssetAtPath<T>(path);
        static GameObject Prefab(string path) => Load<GameObject>(Prefabs + path + ".prefab");

        // ------------------------------------------------------------------ heroes

        static void BuildHeroes()
        {
            Directory.CreateDirectory(Heroes);
            foreach (var hero in HeroCatalog.All)
            {
                var source = Prefab("Characters/" + hero.Name);
                if (source == null) { Debug.LogWarning("[SniperDuel] Missing hero prefab " + hero.Name); continue; }
                var go = (GameObject)PrefabUtility.InstantiatePrefab(source);
                try
                {
                    BuildHero(go, hero.Name);
                    PrefabUtility.SaveAsPrefabAsset(go, $"{Heroes}/{hero.Name}.prefab");
                }
                finally { Object.DestroyImmediate(go); }
            }
            Debug.Log("[SniperDuel] Hero prefabs built.");
        }

        static void BuildHero(GameObject go, string name)
        {
            // The clips address bones as "Root/pelvis/...", but a hero's skeleton sits one level deeper, under the
            // armature object. The Animator therefore has to live on the armature or no clip binds.
            var all = go.GetComponentsInChildren<Transform>(true);
            var armature = all.First(t => t.name == "Root").parent;
            var old = go.GetComponent<Animator>();
            var controller = old.runtimeAnimatorController;
            Object.DestroyImmediate(old);
            var animator = armature.gameObject.AddComponent<Animator>();
            animator.runtimeAnimatorController = controller;
            animator.applyRootMotion = false;
            animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;
            armature.gameObject.AddComponent<AnimEventRelay>();

            Transform Bone(string n) => all.First(t => t.name == n);
            var renderers = go.GetComponentsInChildren<Renderer>(true);
            var model = go.AddComponent<HeroModel>();
            model.animator = animator;
            model.head = Bone("head");
            model.spine = Bone("spine_03");
            model.renderers = renderers;
            model.rifle = renderers.Where(r => r.name.Contains("_Rifle")).ToArray();
            model.faces = renderers.OfType<SkinnedMeshRenderer>().Where(r => r.sharedMesh != null && r.sharedMesh.blendShapeCount > 0).ToArray();

            // In the rest pose the rifle points along the model's +Z. Its front end becomes the muzzle.
            var gun = (SkinnedMeshRenderer)model.rifle.First(r => r.name.EndsWith("LOD0"));
            var baked = new Mesh();
            gun.BakeMesh(baked, true);
            var points = baked.vertices.Select(v => gun.transform.TransformPoint(v)).ToArray();
            float front = points.Max(p => p.z);
            var tip = points.Where(p => p.z > front - 0.03f).ToArray();
            var muzzle = new GameObject("Muzzle").transform;
            muzzle.SetParent(Bone("weapon_r"), false);
            muzzle.position = new Vector3(tip.Average(p => p.x), tip.Average(p => p.y), front);
            muzzle.rotation = Quaternion.LookRotation(Vector3.forward, Vector3.up);
            model.muzzle = muzzle;
            Object.DestroyImmediate(baked);
        }

        // ------------------------------------------------------------------ content

        static void FillContent(GameContent c)
        {
            c.rifleSkins = HeroCatalog.All.Select(h => new RifleSkin { id = h.Id, material = Load<Material>($"{Pack}/Materials/Rifle_{h.Name}.mat") }).ToList();
            c.riflePrefab = Prefab("Weapons/SniperRifle_Rook");
            c.props = new List<PropArt>
            {
                Prop("crate", "Crate", Surface.Wood), Prop("sandbags", "Sandbags", Surface.Sand),
                Prop("barrier", "Barrier", Surface.Concrete), Prop("airunit", "AirUnit", Surface.Metal),
            };
            foreach (var kind in ArenaLayouts.PropKinds.Keys)
                if (c.props.All(p => p.kind != kind)) Debug.LogWarning("[SniperDuel] No art for prop kind " + kind);
            c.barrelPrefab = Prefab("Props/FuelBarrel");
            c.barrelBroken = Prefab("Props/FuelBarrel_Break");
            c.roofTile = Prefab("Props/RoofTile");
            c.parapet = Prefab("Props/Parapet");
            c.railing = Prefab("Props/Railing");

            GameObject Effect(string n) => Prefab("Effects/FX_" + n);
            var concrete = new[] { Effect("Decal_Bullet_Concrete_1"), Effect("Decal_Bullet_Concrete_2"), Effect("Decal_Bullet_Concrete_3") };
            c.surfaces = new List<SurfaceArt>
            {
                new SurfaceArt { surface = Surface.Concrete, impact = Effect("Impact_Concrete"), decals = concrete },
                new SurfaceArt { surface = Surface.Brick, impact = Effect("Impact_Brick"), decals = concrete },
                new SurfaceArt { surface = Surface.Wood, impact = Effect("Impact_Wood"), decals = new[] { Effect("Decal_Bullet_Wood") } },
                new SurfaceArt { surface = Surface.Sand, impact = Effect("Impact_Sand"), decals = new GameObject[0] },
                new SurfaceArt { surface = Surface.Metal, impact = Effect("Impact_Metal"), decals = new[] { Effect("Decal_Bullet_Metal") } },
                new SurfaceArt { surface = Surface.Body, impact = Effect("Impact_Character"), decals = new GameObject[0] },
            };
            c.muzzleFlash = Effect("MuzzleFlash");
            c.tracer = Effect("BulletTracer");
            c.explosion = Effect("Explosion");
            c.scorch = Effect("Decal_Scorch");
            c.fireLoop = Effect("Fire_Loop");
            c.smokeCloud = Effect("SmokeGrenade");
            c.collapseDust = Effect("Collapse_Dust");
            c.footDust = Effect("Footstep_Dust");
            c.heal = Effect("Heal");
            c.hitMarker = Load<Texture2D>(Pack + "/Effects/Textures/HitMarker.png");
            c.hitMarkerHead = Load<Texture2D>(Pack + "/Effects/Textures/HitMarker_Head.png");
            c.casing = Prefab("Ammo/Casing");
            c.fragGrenade = Prefab("Ammo/FragGrenade");
            c.smokeGrenade = Prefab("Ammo/SmokeGrenade");

            var brick = Tiled("M_Brick", "brick", 0.1f);
            var concreteWall = Tiled("M_Concrete", "concrete", 0.15f);
            var plaster = Tiled("M_Plaster", "plaster", 0.08f);
            c.groundMaterial = Tiled("M_Roof", "roof", 0.1f);
            c.wallMaterial = c.chunkMaterial = c.debrisMaterial = brick;
            c.buildingMaterial = plaster;
            c.skylineMaterial = Shaded("M_Skyline", "SniperDuel/Skyline", m => { });
            c.looks = new List<ArenaLook>
            {
                new ArenaLook
                {
                    arenaId = "rooftop", wall = brick, building = plaster, wallSurface = Surface.Brick, sun = Hex("FFF1D8"), sunIntensity = 1.75f, sunAngles = new Vector3(46f, -38f, 0f),
                    ambientSky = Hex("A9C6E8"), ambientEquator = Hex("A8A79F"), ambientGround = Hex("6B645B"), haze = Hex("C4DDEE"),
                    sky = Sky("M_Sky_Day", "2F74C4", "BBDDF2", "C4DDEE", "FFFFFF", "BFD3E8", 0.55f, "FFF3D0"),
                },
                new ArenaLook
                {
                    arenaId = "sunset", wall = plaster, building = brick, wallSurface = Surface.Concrete, sun = Hex("FFC38A"), sunIntensity = 1.8f, sunAngles = new Vector3(24f, 48f, 0f),
                    ambientSky = Hex("A79FC4"), ambientEquator = Hex("B99A86"), ambientGround = Hex("6A5650"), haze = Hex("F5C9A4"),
                    sky = Sky("M_Sky_Sunset", "4A6FB0", "FFC894", "F5C9A4", "FFE3C2", "D9909A", 0.5f, "FFC878"),
                },
                new ArenaLook
                {
                    arenaId = "dusk", wall = concreteWall, building = brick, wallSurface = Surface.Concrete, sun = Hex("C9CCFF"), sunIntensity = 1.35f, sunAngles = new Vector3(38f, -60f, 0f),
                    ambientSky = Hex("7F8CC4"), ambientEquator = Hex("8C82A6"), ambientGround = Hex("4E4A63"), haze = Hex("A99CC8"),
                    sky = Sky("M_Sky_Dusk", "26356F", "D9A3B8", "A99CC8", "E9C6DA", "6E6A9E", 0.6f, "FFC0B0"),
                },
            };
            EditorUtility.SetDirty(c);
        }

        static PropArt Prop(string kind, string name, Surface surface) =>
            new PropArt { kind = kind, whole = Prefab("Props/" + name), broken = Prefab($"Props/{name}_Break"), surface = surface };

        static Color Hex(string hex) => ColorUtility.TryParseHtmlString("#" + hex, out var c) ? c : Color.magenta;

        static Material Tiled(string name, string texture, float smoothness) => Shaded(name, "Universal Render Pipeline/Lit", m =>
        {
            m.SetTexture("_BaseMap", Load<Texture2D>($"{Root}/Textures/{texture}_C.png"));
            var normal = Load<Texture2D>($"{Root}/Textures/{texture}_N.png");
            m.SetTexture("_BumpMap", normal);
            CoreUtils.SetKeyword(m, "_NORMALMAP", normal != null);
            m.SetFloat("_Smoothness", smoothness);
            m.enableInstancing = true;
        });

        static Material Sky(string name, string top, string horizon, string bottom, string cloud, string shade, float cover, string sun) => Shaded(name, "SniperDuel/Sky", m =>
        {
            m.SetColor("_Top", Hex(top));
            m.SetColor("_Horizon", Hex(horizon));
            m.SetColor("_Bottom", Hex(bottom));
            m.SetColor("_Cloud", Hex(cloud));
            m.SetColor("_CloudShade", Hex(shade));
            m.SetFloat("_Cover", cover);
            m.SetColor("_Sun", Hex(sun));
        });

        static Material Shaded(string name, string shader, System.Action<Material> set)
        {
            string path = Materials + name + ".mat";
            var m = Load<Material>(path);
            if (m == null)
            {
                m = new Material(Shader.Find(shader));
                AssetDatabase.CreateAsset(m, path);
            }
            else m.shader = Shader.Find(shader);
            set(m);
            EditorUtility.SetDirty(m);
            return m;
        }

        // ------------------------------------------------------------------ portraits

        static void BuildPortraits()
        {
            if (SystemInfo.graphicsDeviceType == GraphicsDeviceType.Null) { Debug.LogWarning("[SniperDuel] No graphics device, portraits skipped."); return; }
            Directory.CreateDirectory(Portraits);
            using (var studio = new Studio(384, 480))
            {
                foreach (var hero in HeroCatalog.All)
                {
                    var tex = studio.Shoot(hero.Name, "Lobby_Idle", 0.5f, 24f, h => (h + new Vector3(0f, -0.13f, 1.35f), h + new Vector3(0f, -0.13f, 0f)), 30f);
                    File.WriteAllBytes($"{Portraits}/{hero.Name}.png", tex.EncodeToPNG());
                    Object.DestroyImmediate(tex);
                }
            }
            AssetDatabase.Refresh();
            Debug.Log("[SniperDuel] Portraits built.");
        }

        /// <summary>A lit empty scene for rendering one hero at a time.</summary>
        public sealed class Studio : System.IDisposable
        {
            readonly Camera cam;
            readonly RenderTexture rt;
            readonly int width, height;

            public Studio(int w, int h)
            {
                width = w;
                height = h;
                EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
                RenderSettings.ambientMode = AmbientMode.Trilight;
                RenderSettings.ambientSkyColor = Hex("B9CCE6");
                RenderSettings.ambientEquatorColor = Hex("A39F9A");
                RenderSettings.ambientGroundColor = Hex("6E665E");
                Sun(new Vector3(35f, 205f, 0f), Hex("FFF0DC"), 1.6f);
                Sun(new Vector3(15f, 20f, 0f), Hex("9CC4FF"), 0.8f);
                cam = new GameObject("Cam").AddComponent<Camera>();
                cam.clearFlags = CameraClearFlags.SolidColor;
                cam.backgroundColor = new Color(0f, 0f, 0f, 0f);
                cam.nearClipPlane = 0.05f;
                rt = new RenderTexture(w, h, 24, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB) { antiAliasing = 8 };
                cam.targetTexture = rt;
            }

            static void Sun(Vector3 angles, Color color, float intensity)
            {
                var l = new GameObject("Light").AddComponent<Light>();
                l.type = LightType.Directional;
                l.color = color;
                l.intensity = intensity;
                l.transform.rotation = Quaternion.Euler(angles);
            }

            /// <param name="view">Head position to (camera position, look-at point).</param>
            public Texture2D Shoot(string hero, string clip, float time, float yaw, System.Func<Vector3, (Vector3 from, Vector3 to)> view, float fov)
            {
                var go = Object.Instantiate(Load<GameObject>($"{Heroes}/{hero}.prefab"));
                var model = go.GetComponent<HeroModel>();
                go.GetComponent<LODGroup>()?.ForceLOD(0);
                model.animator.runtimeAnimatorController.animationClips.First(k => k.name == clip).SampleAnimation(model.animator.gameObject, time);
                var (from, to) = view(model.head.position);
                go.transform.RotateAround(new Vector3(model.head.position.x, 0f, model.head.position.z), Vector3.up, yaw);
                cam.fieldOfView = fov;
                cam.transform.position = from;
                cam.transform.LookAt(to);
                cam.Render();
                RenderTexture.active = rt;
                var tex = new Texture2D(width, height, TextureFormat.RGBA32, false);
                tex.ReadPixels(new Rect(0, 0, width, height), 0, 0);
                tex.Apply();
                RenderTexture.active = null;
                Object.DestroyImmediate(go);
                return tex;
            }

            public void Dispose()
            {
                cam.targetTexture = null;
                rt.Release();
                Object.DestroyImmediate(rt);
            }
        }
    }

    /// <summary>Import settings for the project's own generated textures, icons, portraits and audio.</summary>
    sealed class ProjectImport : AssetPostprocessor
    {
        void OnPreprocessTexture()
        {
            if (!assetPath.StartsWith("Assets/_Project/")) return;
            var t = (TextureImporter)assetImporter;
            if (assetPath.Contains("/Resources/UI/") || assetPath.Contains("/Resources/Portraits/"))
            {
                t.textureType = TextureImporterType.Sprite;
                t.spriteImportMode = SpriteImportMode.Single;
                t.mipmapEnabled = false;
                t.alphaIsTransparency = true;
                var s = new TextureImporterSettings();
                t.ReadTextureSettings(s);
                s.spriteMeshType = SpriteMeshType.FullRect; // needed for slicing
                t.SetTextureSettings(s);
                if (assetPath.EndsWith("/panel_round.png")) t.spriteBorder = Vector4.one * 32f;
                if (assetPath.EndsWith("/panel_slant.png")) t.spriteBorder = new Vector4(40f, 16f, 40f, 16f);
                if (assetPath.Contains("panel_") || assetPath.Contains("gradient")) t.textureCompression = TextureImporterCompression.Uncompressed;
            }
            else if (assetPath.Contains("/Textures/"))
            {
                if (assetPath.EndsWith("_N.png")) t.textureType = TextureImporterType.NormalMap;
                t.anisoLevel = 4;
            }
        }

        void OnPreprocessAudio()
        {
            if (!assetPath.StartsWith("Assets/_Project/")) return;
            var a = (AudioImporter)assetImporter;
            bool loop = assetPath.Contains("music_") || assetPath.Contains("ambience_");
            var s = a.defaultSampleSettings;
            s.loadType = loop ? AudioClipLoadType.Streaming : AudioClipLoadType.DecompressOnLoad;
            s.compressionFormat = loop ? AudioCompressionFormat.Vorbis : AudioCompressionFormat.ADPCM;
            s.quality = 0.6f;
            a.defaultSampleSettings = s;
            a.forceToMono = true;
        }
    }
}
