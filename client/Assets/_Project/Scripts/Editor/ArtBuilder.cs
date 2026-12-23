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
        const string OutfitMaps = Root + "/Resources/OutfitMaps";
        const string Materials = Root + "/Materials/";

        [MenuItem("Sniper Duel/Build Hero && Prop Assets", priority = 1)]
        public static void BuildAll()
        {
            var content = AssetDatabase.LoadAssetAtPath<GameContent>(Root + "/Resources/GameContent.asset");
            if (content == null) { ProjectSetup.Setup(); return; }
            BuildHeroes();
            FillContent(content);
            BuildScout();
            BuildPortraits();
            if (EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) BuildMapPictures(content);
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
            bool canMap = SystemInfo.graphicsDeviceType != GraphicsDeviceType.Null;
            if (HeroCatalog.All.Any(h => !File.Exists($"{Heroes}/{h.Name}.prefab") || canMap && !File.Exists($"{OutfitMaps}/{h.Name}.bytes"))) BuildHeroes();
            FillContent(content);
            if (AssetDatabase.LoadAssetAtPath<Mesh>(ScoutMesh) == null) BuildScout();
            if (HeroCatalog.All.Any(h => !File.Exists($"{Portraits}/{h.Name}.png"))) BuildPortraits();
            if (Application.isBatchMode && ArenaLayouts.All.Any(id => !File.Exists($"{Maps}/{id}.jpg"))) BuildMapPictures(content);
        }

        static T Load<T>(string path) where T : Object => AssetDatabase.LoadAssetAtPath<T>(path);
        /// <summary>The strongest colour in a rifle skin texture.</summary>
        static Color Accent(string path)
        {
            if (!File.Exists(path)) return Color.white;
            var tex = new Texture2D(2, 2);
            tex.LoadImage(File.ReadAllBytes(path));
            var votes = new Dictionary<int, (Vector3 sum, float n)>();
            var px = tex.GetPixels32();
            for (int i = 0; i < px.Length; i += 97)
            {
                Color.RGBToHSV(px[i], out float h, out float s, out float v);
                if (v < 0.42f || s < 0.12f && v < 0.8f) continue; // black gun parts
                int key = s < 0.12f ? -1 : Mathf.FloorToInt(h * 18f);
                votes.TryGetValue(key, out var vote);
                votes[key] = (vote.sum + new Vector3(px[i].r, px[i].g, px[i].b) / 255f, vote.n + 1f);
            }
            Object.DestroyImmediate(tex);
            if (votes.Count == 0) return Color.white;
            var best = votes.Values.OrderByDescending(v => v.n).First();
            return new Color(best.sum.x / best.n, best.sum.y / best.n, best.sum.z / best.n);
        }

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
            AssetDatabase.Refresh();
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
            FitOutfit(go, model, name, Bone);
        }

        static Vector3[] Points(Renderer r)
        {
            var skin = (SkinnedMeshRenderer)r;
            var mesh = new Mesh();
            skin.BakeMesh(mesh, true);
            var points = mesh.vertices.Select(v => skin.transform.TransformPoint(v)).ToArray();
            Object.DestroyImmediate(mesh);
            return points;
        }

        /// <summary>Measures the body in the rest pose so gear made in code fits every hero, and maps the outfit.</summary>
        static void FitOutfit(GameObject go, HeroModel model, string name, System.Func<string, Transform> bone)
        {
            Renderer Part(string n) => model.renderers.FirstOrDefault(r => r.name == $"{name}_{n}_LOD0");
            model.outfit = model.renderers.Where(r => r.name.Contains("_Outfit")).ToArray();
            model.hair = Part("HairMesh");
            Transform Anchor(string id, Transform parent, Vector3 at)
            {
                var t = new GameObject("Anchor_" + id).transform;
                t.SetParent(parent, false);
                t.SetPositionAndRotation(at, Quaternion.identity);
                return t;
            }
            var head = bone("head");
            // The eyes sit halfway up a head, whatever the skeleton's head bone says.
            var eyes = Points(Part("Eyes"));
            float eyeY = eyes.Average(p => p.y), eyeZ = eyes.Average(p => p.z);
            var skull = new Bounds();
            bool any = false;
            foreach (var p in Points(Part("Skin")))
            {
                if (p.y < eyeY + 0.005f || Mathf.Abs(p.x) > 0.16f) continue;
                if (!any) { skull = new Bounds(p, Vector3.zero); any = true; }
                else skull.Encapsulate(p);
            }
            var middle = new Vector3(skull.center.x, eyeY + 0.012f, skull.center.z);
            model.headSize = new Vector3(skull.size.x, (skull.max.y - middle.y) * 2f, skull.size.z);
            model.headAnchor = Anchor("Head", head, middle);
            model.eyes = new Vector3(0f, eyeY, eyeZ) - middle;

            var cloth = Points(Part("Outfit"));
            model.hat = cloth.Count(p => p.y > middle.y + model.headSize.y * 0.3f && Mathf.Abs(p.x) < 0.2f) > 60;
            var spine = bone("spine_03");
            var back = cloth.Where(p => Mathf.Abs(p.x) < 0.11f && Mathf.Abs(p.y - spine.position.y - 0.06f) < 0.14f).Select(p => p.z).OrderBy(z => z).ToArray();
            float behind = back.Length > 0 ? back[back.Length / 50] : -0.12f;
            model.backAnchor = Anchor("Back", spine, new Vector3(0f, spine.position.y + 0.06f, behind + 0.01f));
            model.shoulderL = Anchor("ShoulderL", bone("upperarm_l"), Shoulder(cloth, bone("upperarm_l").position));
            model.shoulderR = Anchor("ShoulderR", bone("upperarm_r"), Shoulder(cloth, bone("upperarm_r").position));
            Debug.Log($"[SniperDuel] {name}: head {skull.size:F2} hat {model.hat} back {behind:F2} eyes {model.eyes:F2} shoulder {model.shoulderL.position:F2}");
            MapOutfit((SkinnedMeshRenderer)Part("Outfit"), name);
        }

        /// <summary>Middle of the sleeve just outside the joint, so a pad covers it evenly.</summary>
        static Vector3 Shoulder(Vector3[] cloth, Vector3 joint)
        {
            float side = Mathf.Sign(joint.x);
            Vector3 at = joint + new Vector3(side * 0.02f, 0f, 0f);
            float top = cloth.Where(p => Mathf.Abs(p.x - at.x) < 0.04f && Mathf.Abs(p.z - at.z) < 0.05f && p.y < joint.y + 0.16f).Select(p => p.y).DefaultIfEmpty(joint.y + 0.06f).Max();
            return new Vector3(at.x, top - 0.07f, at.z);
        }

        /// <summary>Texture that stores, for every texel of the outfit, where on the body it is.</summary>
        static void MapOutfit(SkinnedMeshRenderer skin, string name)
        {
            if (SystemInfo.graphicsDeviceType == GraphicsDeviceType.Null) return;
            const int size = 256;
            Directory.CreateDirectory(OutfitMaps);
            var mesh = new Mesh();
            skin.BakeMesh(mesh, true);
            var world = mesh.vertices.Select(v => skin.transform.TransformPoint(v)).ToArray();
            mesh.vertices = world;
            var mat = new Material(Shader.Find("Hidden/SniperDuel/PositionMap"));
            var rt = new RenderTexture(size, size, 0, RenderTextureFormat.ARGBFloat, RenderTextureReadWrite.Linear);
            var cmd = new CommandBuffer();
            cmd.SetRenderTarget(rt);
            cmd.ClearRenderTarget(true, true, Color.clear);
            for (int i = 0; i < mesh.subMeshCount; i++) cmd.DrawMesh(mesh, Matrix4x4.identity, mat, i, 0);
            Graphics.ExecuteCommandBuffer(cmd);
            RenderTexture.active = rt;
            var tex = new Texture2D(size, size, TextureFormat.RGBAFloat, false, true);
            tex.ReadPixels(new Rect(0, 0, size, size), 0, 0);
            RenderTexture.active = null;
            var px = tex.GetPixels();
            for (int pass = 0; pass < 6; pass++) // grow the islands so filtering never reads empty texels
            {
                var next = (Color[])px.Clone();
                for (int y = 0; y < size; y++)
                    for (int x = 0; x < size; x++)
                    {
                        if (px[y * size + x].a > 0f) continue;
                        Color sum = Color.clear;
                        int n = 0;
                        for (int j = -1; j <= 1; j++)
                            for (int i = -1; i <= 1; i++)
                            {
                                var c = px[(y + j + size) % size * size + (x + i + size) % size];
                                if (c.a > 0f) { sum += c; n++; }
                            }
                        if (n > 0) { sum /= n; sum.a = 1f; next[y * size + x] = sum; }
                    }
                px = next;
            }
            // Raw half floats: texture importers would compress or gamma-correct the positions.
            var raw = new Texture2D(size, size, TextureFormat.RGBAHalf, false, true);
            raw.SetPixels(px);
            File.WriteAllBytes($"{OutfitMaps}/{name}.bytes", raw.GetRawTextureData());
            Object.DestroyImmediate(raw);
            cmd.Release();
            rt.Release();
            foreach (var o in new Object[] { mesh, mat, rt, tex }) Object.DestroyImmediate(o);
        }

        // ------------------------------------------------------------------ content

        static void FillContent(GameContent c)
        {
            c.rifleSkins = HeroCatalog.All.Select(h => new RifleSkin { id = h.Id, material = Load<Material>($"{Pack}/Materials/Rifle_{h.Name}.mat"), color = Accent($"{Pack}/Weapons/Textures/SniperRifle_{h.Name}_C.png") }).ToList();
            c.riflePrefab = Prefab("Weapons/SniperRifle_Rook");
            c.props = new List<PropArt>
            {
                Prop("crate", "Crate", Surface.Wood), Prop("sandbags", "Sandbags", Surface.Sand),
                Prop("barrier", "Barrier", Surface.Concrete), Prop("airunit", "AirUnit", Surface.Metal),
            };
            foreach (var kind in ArenaLayouts.PropKinds.Keys)
                if (!ArenaLayouts.PropKinds[kind].Heavy && c.props.All(p => p.kind != kind)) Debug.LogWarning("[SniperDuel] No art for prop kind " + kind);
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
            c.kitMaterial = Shaded("M_Kit", "SniperDuel/Kit", m => { });
            c.outfitPaint = Shader.Find("Hidden/SniperDuel/OutfitPaint");
            var plain = Load<Material>(Pack + "/Materials/Rook_Outfit.mat");
            if (plain != null) c.outfitGlow = Shaded("M_OutfitGlow", plain.shader.name, m =>
            {
                m.CopyPropertiesFromMaterial(plain);
                foreach (string n in new[] { "_BaseMap", "_MainTex", "_BumpMap", "_MetallicGlossMap", "_OcclusionMap" }) m.SetTexture(n, null); // set per hero
                m.shaderKeywords = plain.shaderKeywords;
                m.EnableKeyword("_EMISSION");
                m.globalIlluminationFlags = MaterialGlobalIlluminationFlags.None;
                m.SetColor("_EmissionColor", Color.white);
            });
            c.waterMaterial = Shaded("M_Water", "SniperDuel/Water", m => { });
            var sand = Tiled("M_Sand", "sand", 0.08f, 0.4f);
            var sandstone = Tiled("M_Sandstone", "sandstone", 0.08f, 0.5f);
            var snow = Tiled("M_Snow", "snow", 0.35f, 0.3f);
            var cinder = Tiled("M_Cinder", "cinder", 0.2f, 0.5f);
            var moss = Tiled("M_Moss", "moss", 0.12f, 0.45f);
            var corrugated = Tiled("M_Corrugated", "corrugated", 0.35f, 0.5f);
            var tile = Tiled("M_Tile", "tile", 0.75f, 0.5f);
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
                    arenaId = "harbor", wall = corrugated, ground = concreteWall, building = concreteWall, wallSurface = Surface.Metal, sun = Hex("FFC38A"), sunIntensity = 1.8f, sunAngles = new Vector3(24f, 48f, 0f),
                    ambientSky = Hex("A79FC4"), ambientEquator = Hex("B99A86"), ambientGround = Hex("6A5650"), haze = Hex("F5C9A4"),
                    sky = Sky("M_Sky_Sunset", "4A6FB0", "FFC894", "F5C9A4", "FFE3C2", "D9909A", 0.5f, "FFC878"),
                },
                new ArenaLook
                {
                    arenaId = "desert", wall = sandstone, ground = sand, building = sandstone, wallSurface = Surface.Brick, sun = Hex("FFE3B0"), sunIntensity = 1.95f, sunAngles = new Vector3(52f, 34f, 0f),
                    ambientSky = Hex("9FBCDD"), ambientEquator = Hex("C79E78"), ambientGround = Hex("8A5E40"), haze = Hex("EFCFA6"),
                    sky = Sky("M_Sky_Desert", "2D7FCB", "F3D9B0", "EFCFA6", "FFF6E6", "E8C8A4", 0.3f, "FFF0C4"),
                },
                new ArenaLook
                {
                    arenaId = "snow", wall = cinder, ground = snow, building = cinder, wallSurface = Surface.Concrete, sun = Hex("FFF2E0"), sunIntensity = 1.35f, sunAngles = new Vector3(30f, -48f, 0f),
                    ambientSky = Hex("A9C2E6"), ambientEquator = Hex("A8B8CC"), ambientGround = Hex("8E9DB2"), haze = Hex("D5E3F0"),
                    sky = Sky("M_Sky_Snow", "6D9FD0", "DCE8F3", "D5E3F0", "FFFFFF", "C3D2E2", 0.72f, "FFF4DE"),
                },
                new ArenaLook
                {
                    arenaId = "jungle", wall = moss, ground = moss, building = moss, wallSurface = Surface.Concrete, sun = Hex("FFF0B8"), sunIntensity = 1.65f, sunAngles = new Vector3(50f, 28f, 0f),
                    ambientSky = Hex("A6C8B0"), ambientEquator = Hex("8FA47C"), ambientGround = Hex("4F5E40"), haze = Hex("BFDCC0"),
                    sky = Sky("M_Sky_Jungle", "4C9FC4", "D6EBC8", "BFDCC0", "FFFFF0", "B9D4BE", 0.55f, "FFF6C8"),
                },
                new ArenaLook
                {
                    arenaId = "neon", wall = concreteWall, ground = tile, building = tile, wallSurface = Surface.Concrete, sun = Hex("A9B4FF"), sunIntensity = 1.15f, sunAngles = new Vector3(42f, -58f, 0f),
                    ambientSky = Hex("6670B8"), ambientEquator = Hex("8A5F9E"), ambientGround = Hex("3E3560"), haze = Hex("4A3A78"),
                    sky = Sky("M_Sky_Night", "0D1236", "5C3F8C", "4A3A78", "8E6BC0", "2C2A5E", 0.45f, "C9D4FF"),
                },
            };
            EditorUtility.SetDirty(c);
        }

        static PropArt Prop(string kind, string name, Surface surface) =>
            new PropArt { kind = kind, whole = Prefab("Props/" + name), broken = Prefab($"Props/{name}_Break"), surface = surface };

        static Color Hex(string hex) => ColorUtility.TryParseHtmlString("#" + hex, out var c) ? c : Color.magenta;

        /// <param name="scale">Repeats per metre.</param>
        static Material Tiled(string name, string texture, float smoothness, float scale = 1f) => Shaded(name, "Universal Render Pipeline/Lit", m =>
        {
            m.SetTexture("_BaseMap", Load<Texture2D>($"{Root}/Textures/{texture}_C.png"));
            var normal = Load<Texture2D>($"{Root}/Textures/{texture}_N.png");
            m.SetTexture("_BumpMap", normal);
            CoreUtils.SetKeyword(m, "_NORMALMAP", normal != null);
            m.SetTextureScale("_BaseMap", Vector2.one * scale);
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

        /// <summary>The pack's rifle as one plain mesh in gun space, its stub of a stock drawn out to full length.</summary>
        static void BuildScout()
        {
            var go = Object.Instantiate(HeroLibrary.Prefab(HeroCatalog.DefaultHeroId));
            try
            {
                var m = go.GetComponent<HeroModel>();
                var skin = (SkinnedMeshRenderer)m.rifle.First(r => r.name.EndsWith("LOD0"));
                var mesh = new Mesh { name = "Scout" };
                skin.BakeMesh(mesh, true);
                Quaternion toGun = Quaternion.Inverse(m.muzzle.localRotation);
                Transform weapon = m.muzzle.parent;
                const float hand = -0.13f;
                var v = mesh.vertices;
                var n = mesh.normals;
                for (int i = 0; i < v.Length; i++) v[i] = toGun * weapon.InverseTransformPoint(skin.transform.TransformPoint(v[i]));
                float stretch = (hand - RifleFactory.Butt) / (hand - v.Min(p => p.z));
                for (int i = 0; i < v.Length; i++)
                {
                    n[i] = (toGun * weapon.InverseTransformDirection(skin.transform.TransformDirection(n[i]))).normalized;
                    if (v[i].z >= hand) continue;
                    v[i].z = hand + (v[i].z - hand) * stretch;
                    n[i] = new Vector3(n[i].x, n[i].y, n[i].z / stretch).normalized;
                }
                mesh.vertices = v;
                mesh.normals = n;
                mesh.boneWeights = null;
                mesh.bindposes = null;
                mesh.RecalculateBounds();
                mesh.RecalculateTangents();
                Directory.CreateDirectory("Assets/_Project/Resources/Weapons");
                AssetDatabase.Refresh();
                AssetDatabase.CreateAsset(mesh, ScoutMesh);
                Debug.Log($"[SniperDuel] Scout rifle: {v.Length} vertices, {mesh.triangles.Length / 3} triangles, {mesh.bounds}");
            }
            finally { Object.DestroyImmediate(go); }
        }

        const string ScoutMesh = "Assets/_Project/Resources/" + RifleFactory.PackMesh + ".asset";

        const string Maps = Root + "/Resources/Maps";

        /// <summary>One picture per map for the menus. Opens empty scenes, so only from the command line or the menu item.</summary>
        static void BuildMapPictures(GameContent content)
        {
            if (SystemInfo.graphicsDeviceType == GraphicsDeviceType.Null) { Debug.LogWarning("[SniperDuel] No graphics device, map pictures skipped."); return; }
            Directory.CreateDirectory(Maps);
            foreach (string id in ArenaLayouts.All)
            {
                EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
                var sun = new GameObject("Sun").AddComponent<Light>();
                sun.type = LightType.Directional;
                sun.shadows = LightShadows.Soft;
                var arena = ArenaView.Create(content);
                arena.Build(id, ArenaLayouts.Walls(id), ArenaLayouts.Barrels(id), ArenaLayouts.Props(id));
                foreach (var p in Object.FindObjectsByType<ParticleSystem>(FindObjectsSortMode.None)) p.Simulate(4f, true, true);
                var cam = new GameObject("Cam").AddComponent<Camera>();
                cam.farClipPlane = 320f;
                cam.fieldOfView = 44f;
                cam.transform.position = new Vector3(-3.4f, 4.4f, -20f);
                cam.transform.LookAt(new Vector3(1.2f, 1.7f, 6f));
                var rt = new RenderTexture(1024, 512, 24, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB) { antiAliasing = 8 };
                cam.targetTexture = rt;
                cam.Render();
                RenderTexture.active = rt;
                var tex = new Texture2D(rt.width, rt.height, TextureFormat.RGB24, false);
                tex.ReadPixels(new Rect(0, 0, rt.width, rt.height), 0, 0);
                RenderTexture.active = null;
                cam.targetTexture = null;
                File.WriteAllBytes($"{Maps}/{id}.jpg", tex.EncodeToJPG(90));
                Object.DestroyImmediate(tex);
                rt.Release();
            }
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            AssetDatabase.Refresh();
            Debug.Log("[SniperDuel] Map pictures built.");
        }

        static void BuildPortraits()
        {
            if (SystemInfo.graphicsDeviceType == GraphicsDeviceType.Null) { Debug.LogWarning("[SniperDuel] No graphics device, portraits skipped."); return; }
            Directory.CreateDirectory(Portraits);
            using (var studio = new Studio(384, 480))
            {
                foreach (var hero in HeroCatalog.All)
                {
                    var tex = studio.Shoot(hero.Name, "Idle_Ready", 0.5f, 24f, h => (h + new Vector3(0f, -0.13f, 1.35f), h + new Vector3(0f, -0.13f, 0f)), 30f);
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
        public override uint GetVersion() => 2;

        void OnPreprocessTexture()
        {
            if (!assetPath.StartsWith("Assets/_Project/")) return;
            var t = (TextureImporter)assetImporter;
            if (assetPath.Contains("/Resources/UI/") || assetPath.Contains("/Resources/Portraits/") || assetPath.Contains("/Resources/Maps/"))
            {
                t.textureType = TextureImporterType.Sprite;
                t.spriteImportMode = SpriteImportMode.Single;
                t.mipmapEnabled = false;
                t.alphaIsTransparency = true;
                var s = new TextureImporterSettings();
                t.ReadTextureSettings(s);
                s.spriteMeshType = SpriteMeshType.FullRect; // needed for slicing
                t.SetTextureSettings(s);
                string file = System.IO.Path.GetFileNameWithoutExtension(assetPath);
                switch (file)
                {
                    case "panel_round": case "shadow": t.spriteBorder = Vector4.one * 32f; break;
                    case "btn": case "card": case "frame": t.spriteBorder = Vector4.one * 40f; break;
                    case "ribbon": t.spriteBorder = new Vector4(44f, 22f, 44f, 22f); break;
                    case "pill": case "pill_shine": t.spriteBorder = new Vector4(32f, 0f, 32f, 0f); break;
                }
                if (file == "stripes") t.wrapMode = TextureWrapMode.Repeat;
                // Small and seen on every screen: block compression would show on the outlines.
                if (assetPath.Contains("/Resources/UI/")) t.textureCompression = TextureImporterCompression.Uncompressed;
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
