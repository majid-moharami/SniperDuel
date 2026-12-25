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
        const string HeroMeshes = Root + "/Baked/Heroes";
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
            if (HeroCatalog.All.Any(h => !File.Exists($"{Heroes}/{h.Name}.prefab") || !File.Exists($"{HeroMeshes}/{h.Name}_Outfit_LOD0.asset") || canMap && !File.Exists($"{OutfitMaps}/{h.Name}.bytes"))) BuildHeroes();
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

            // The game puts its own rifles in the hands; the pack's was only needed to measure.
            foreach (var group in go.GetComponentsInChildren<LODGroup>(true))
            {
                var lods = group.GetLODs();
                for (int i = 0; i < lods.Length; i++) lods[i].renderers = lods[i].renderers.Where(r => r != null && !model.rifle.Contains(r)).ToArray();
                group.SetLODs(lods);
            }
            foreach (var r in model.rifle) r.gameObject.SetActive(false);
            foreach (var r in model.rifle) { ((SkinnedMeshRenderer)r).sharedMesh = null; r.enabled = false; }
            model.renderers = model.renderers.Except(model.rifle).ToArray();
            model.rifle = new Renderer[0];
        }

        /// <summary>The pack's rifle on its hero in the rest pose, with the way from there to gun space.</summary>
        internal static GameObject PackRifle(out SkinnedMeshRenderer rifle, out Transform weapon, out Quaternion toGun)
        {
            var hero = HeroCatalog.Get(HeroCatalog.DefaultHeroId);
            var go = Object.Instantiate(Prefab("Characters/" + hero.Name));
            rifle = go.GetComponentsInChildren<SkinnedMeshRenderer>(true).First(r => r.name.EndsWith("_Rifle_LOD0"));
            weapon = go.GetComponentsInChildren<Transform>(true).First(t => t.name == "weapon_r");
            toGun = Quaternion.Inverse(HeroLibrary.Prefab(hero.Id).GetComponent<HeroModel>().muzzle.localRotation);
            return go;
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
            model.eyes = new Vector3(0f, bone("eye_r").position.y, eyeZ) - middle; // the mesh has teeth in it too

            var cloth = Points(Part("Outfit"));
            var spine = bone("spine_03");
            var back = cloth.Where(p => Mathf.Abs(p.x) < 0.11f && Mathf.Abs(p.y - spine.position.y - 0.06f) < 0.14f).Select(p => p.z).OrderBy(z => z).ToArray();
            float behind = back.Length > 0 ? back[back.Length / 50] : -0.12f;
            model.backAnchor = Anchor("Back", spine, new Vector3(0f, spine.position.y + 0.06f, behind + 0.01f));
            model.shoulderL = Anchor("ShoulderL", bone("upperarm_l"), Shoulder(cloth, bone("upperarm_l").position));
            model.shoulderR = Anchor("ShoulderR", bone("upperarm_r"), Shoulder(cloth, bone("upperarm_r").position));
            MeasureBody(model, name, bone, eyeY, Part);
            Debug.Log($"[SniperDuel] {name}: head {skull.size:F2} hat {model.hat} back {behind:F2} eyes {model.eyes:F2} shoulder {model.shoulderL.position:F2}");
            MapOutfit((SkinnedMeshRenderer)Part("Outfit"), name);
        }

        // ---- body measurements and meshes without the parts that new gear replaces

        sealed class Shape
        {
            public Vector3[] At;
            public int[] Tris;
            public string[] Bone;       // the bone each vertex follows most
            public int[] Part;          // connected piece each vertex belongs to
            public Dictionary<int, Bounds> Parts = new Dictionary<int, Bounds>();
        }

        static Shape Study(Renderer r)
        {
            var skin = (SkinnedMeshRenderer)r;
            var s = new Shape { At = Points(r), Tris = skin.sharedMesh.triangles };
            var names = skin.bones.Select(b => b.name).ToArray();
            s.Bone = skin.sharedMesh.boneWeights.Select(w => names[w.boneIndex0]).ToArray();
            var parent = Enumerable.Range(0, s.At.Length).ToArray();
            int Find(int i) { while (parent[i] != i) i = parent[i] = parent[parent[i]]; return i; }
            var at = new Dictionary<Vector3Int, int>();
            for (int i = 0; i < s.At.Length; i++) // seams split vertices that sit in the same place
            {
                var key = Vector3Int.RoundToInt(s.At[i] * 5000f);
                if (at.TryGetValue(key, out int j)) parent[Find(i)] = Find(j); else at[key] = i;
            }
            for (int i = 0; i < s.Tris.Length; i += 3) { parent[Find(s.Tris[i])] = Find(s.Tris[i + 1]); parent[Find(s.Tris[i + 1])] = Find(s.Tris[i + 2]); }
            s.Part = Enumerable.Range(0, s.At.Length).Select(Find).ToArray();
            for (int i = 0; i < s.At.Length; i++)
            {
                int p = s.Part[i];
                if (s.Parts.TryGetValue(p, out var b)) { b.Encapsulate(s.At[i]); s.Parts[p] = b; } else s.Parts[p] = new Bounds(s.At[i], Vector3.zero);
            }
            return s;
        }

        static bool IsBoot(Bounds b) => b.max.y < 0.4f;

        static void MeasureBody(HeroModel model, string name, System.Func<string, Transform> bone, float eyeY, System.Func<string, Renderer> part)
        {
            var cloth = Study(part("Outfit"));
            var skin = Study(part("Skin"));
            bool IsHat(Bounds b) => b.min.y > eyeY - 0.07f && b.center.y > eyeY;
            var f = model.fit = new BodyFit();
            Vector3 chest = f.chest = bone("spine_03").position, arm = bone("upperarm_r").position;
            var anchor = new GameObject("Anchor_Chest").transform;
            anchor.SetParent(bone("spine_03"), false);
            anchor.SetPositionAndRotation(chest, Quaternion.identity);
            model.chestAnchor = anchor;

            // Torso: how far the clothes reach in every direction.
            f.bottom = bone("spine_01").position.y - 0.03f - chest.y;
            f.top = bone("clavicle_r").position.y + 0.02f - chest.y;
            f.strapX = arm.x * 0.45f;
            var torso = new List<Vector3>();
            foreach (var s in new[] { cloth, skin })
                for (int i = 0; i < s.Tris.Length; i += 3)
                {
                    int a = s.Tris[i], b = s.Tris[i + 1], c = s.Tris[i + 2];
                    if (IsHat(s.Parts[s.Part[a]])) continue;
                    bool ok = true;
                    foreach (int k in new[] { a, b, c }) ok &= s.Bone[k].StartsWith("spine") || s.Bone[k].StartsWith("clavicle") || s.Bone[k] == "pelvis";
                    if (!ok) continue;
                    Vector3 p = s.At[a] - chest, q = s.At[b] - chest, r = s.At[c] - chest;
                    torso.AddRange(new[] { p, q, r, (p + q) / 2f, (q + r) / 2f, (p + r) / 2f, (p + q + r) / 3f });
                }
            var belt = torso.Where(p => p.y > f.bottom && p.y < f.top).ToArray();
            f.axis = (belt.Max(p => p.z) + belt.Min(p => p.z)) / 2f;
            const int R = BodyFit.Rows, C = BodyFit.Cols;
            var hull = new float[R * C];
            foreach (var p in torso)
            {
                float row = (p.y - f.bottom) / (f.top - f.bottom) * (R - 1), z = p.z - f.axis;
                float col = Mathf.Repeat(Mathf.Atan2(p.x, z) / (Mathf.PI * 2f), 1f) * C, d = new Vector2(p.x, z).magnitude;
                if (row < -0.6f || row > R - 0.4f) continue;
                for (int j = Mathf.CeilToInt(row - 0.75f); j <= row + 0.75f; j++)
                    for (int i = Mathf.CeilToInt(col - 0.75f); i <= col + 0.75f; i++)
                        if (j >= 0 && j < R) { int k = j * C + (i + C) % C; hull[k] = Mathf.Max(hull[k], d); }
            }
            for (int pass = 0; pass < 24 && hull.Any(v => v <= 0f); pass++)
            {
                var next = (float[])hull.Clone();
                for (int j = 0; j < R; j++) for (int i = 0; i < C; i++)
                {
                    if (hull[j * C + i] > 0f) continue;
                    float sum = 0f; int n = 0;
                    foreach (var (dj, di) in new[] { (0, 1), (0, -1), (1, 0), (-1, 0) })
                    {
                        int y = j + dj, x = (i + di + C) % C;
                        if (y >= 0 && y < R && hull[y * C + x] > 0f) { sum += hull[y * C + x]; n++; }
                    }
                    if (n > 0) next[j * C + i] = sum / n;
                }
                hull = next;
            }
            for (int pass = 0; pass < 2; pass++) // stiff gear bridges folds
            {
                var next = (float[])hull.Clone();
                for (int j = 0; j < R; j++) for (int i = 0; i < C; i++)
                {
                    float up = hull[Mathf.Min(R - 1, j + 1) * C + i], down = hull[Mathf.Max(0, j - 1) * C + i], l = hull[j * C + (i + C - 1) % C], r = hull[j * C + (i + 1) % C];
                    next[j * C + i] = Mathf.Max(hull[j * C + i] * 0.985f, (hull[j * C + i] * 2f + up + down + l + r) / 6f);
                }
                hull = next;
            }
            f.hull = hull;
            f.strap = new float[BodyFit.Straps];
            for (int i = 0; i < f.strap.Length; i++)
            {
                float z = -0.12f + 0.25f * i / (f.strap.Length - 1);
                f.strap[i] = torso.Where(p => Mathf.Abs(Mathf.Abs(p.x) - f.strapX) < 0.02f && Mathf.Abs(p.z - z) < 0.018f && p.y < arm.y - chest.y + 0.075f).Select(p => p.y).DefaultIfEmpty(float.MinValue).Max();
            }
            float known = f.strap.Where(v => v > float.MinValue).DefaultIfEmpty(f.top).Min();
            for (int i = 0; i < f.strap.Length; i++) if (f.strap[i] == float.MinValue) f.strap[i] = known;

            // Legs and the pack's boots.
            f.ankle = bone("foot_r").position;
            f.calf = bone("calf_r").position;
            model.footBones = new[] { bone("calf_l"), bone("foot_l"), bone("ball_l"), bone("calf_r"), bone("foot_r"), bone("ball_r") };
            f.footBinds = model.footBones.Select(b => b.worldToLocalMatrix * model.transform.localToWorldMatrix).ToArray();
            f.bareLegs = skin.At.Any(p => p.y < 0.5f && Mathf.Abs(p.x) < 0.3f);
            var boots = cloth.Parts.Where(p => IsBoot(p.Value) && p.Value.center.x > 0f).ToArray();
            f.sole = boots.OrderBy(p => p.Value.min.y).First().Value;
            var leg = (f.bareLegs ? skin : cloth).At.Where(p => p.x > 0f && p.y > (f.bareLegs ? 0.335f : 0.27f) && p.y < (f.bareLegs ? 0.375f : 0.31f) && p.x < 0.35f).ToArray();
            f.shaft = leg.Length > 4 ? (leg.Max(p => p.x) - leg.Min(p => p.x)) / 2f : 0.055f;
            f.shaftDeep = leg.Length > 4 ? (leg.Max(p => p.z) - leg.Min(p => p.z)) / 2f : 0.06f;
            f.leg = leg.Length > 4 ? new Vector2((leg.Max(p => p.x) + leg.Min(p => p.x)) / 2f, (leg.Max(p => p.z) + leg.Min(p => p.z)) / 2f) : new Vector2(f.ankle.x, f.ankle.z);

            // Colours of the boots, so the new ones suit the hero.
            var file = AssetDatabase.GetAssetPath(part("Outfit").sharedMaterial.GetTexture("_BaseMap"));
            var tex = new Texture2D(2, 2);
            tex.LoadImage(File.ReadAllBytes(file));
            var uv = ((SkinnedMeshRenderer)part("Outfit")).sharedMesh.uv;
            Color Average(System.Func<Bounds, bool> which)
            {
                Vector3 sum = Vector3.zero;
                int n = 0;
                for (int i = 0; i < uv.Length; i++)
                    if (which(cloth.Parts[cloth.Part[i]])) { var c = tex.GetPixelBilinear(uv[i].x, uv[i].y); sum += new Vector3(c.r, c.g, c.b); n++; }
                sum /= Mathf.Max(1, n);
                return new Color(sum.x, sum.y, sum.z);
            }
            f.boot = Average(b => IsBoot(b) && b.size.y > 0.12f && b.size.z > 0.2f && b.min.y > 0.02f);
            f.lace = Average(b => IsBoot(b) && b.size.y < 0.12f && b.size.z < 0.06f && b.min.z > 0.05f && b.min.y > 0.1f);
            Object.DestroyImmediate(tex);

            // New meshes: clothes without boots, with any hat as a second part; hair below a helmet's rim, then the rest.
            Directory.CreateDirectory(HeroMeshes);
            float rim = eyeY + 0.03f;
            model.ownMeshes = model.longMeshes = null;
            if (f.bareLegs) LongTrousers(model, name);
            foreach (var r in model.outfit)
            {
                var s = Study(r);
                Split((SkinnedMeshRenderer)r, $"{HeroMeshes}/{r.name}.asset", i => { var b = s.Parts[s.Part[s.Tris[i]]]; return IsBoot(b) ? -1 : IsHat(b) ? 1 : 0; }, f.bareLegs ? null : f);
            }
            if (model.longMeshes != null)
                foreach (var r in model.skins) Split(r, $"{HeroMeshes}/{r.name}.asset", i => 0, f);
            if (model.longMeshes != null) model.ownMeshes = model.outfit.Concat(model.skins).Select(r => ((SkinnedMeshRenderer)r).sharedMesh).ToArray();
            model.hat = cloth.Parts.Values.Any(IsHat);
            model.headSize.y = Mathf.Max(model.headSize.y, 0.155f); // under some hats the head has no top
            model.hairs = model.renderers.Where(r => r.name.Contains("_HairMesh")).ToArray();
            foreach (var r in model.hairs)
            {
                var s = Study(r);
                Split((SkinnedMeshRenderer)r, $"{HeroMeshes}/{r.name}.asset", i => Mathf.Max(s.At[s.Tris[i]].y, Mathf.Max(s.At[s.Tris[i + 1]].y, s.At[s.Tris[i + 2]].y)) > rim ? 1 : 0);
            }
            foreach (var r in model.outfit.Concat(model.hairs)) if (((SkinnedMeshRenderer)r).sharedMesh.subMeshCount > 1) r.sharedMaterials = new[] { r.sharedMaterial, r.sharedMaterial };
            Debug.Log($"[SniperDuel] {name}: torso {f.bottom:F2}..{f.top:F2} front {f.At(0f, 0.1f).z:F2} back {f.At(Mathf.PI, 0.1f).z:F2} side {f.At(Mathf.PI / 2f, 0.05f).x:F2} strap {f.strapX:F2} at {f.Shoulder(0f):F2} sole {f.sole.min:F3} {f.sole.max:F3} shaft {f.shaft:F3} bare {f.bareLegs} boot #{ColorUtility.ToHtmlStringRGB(f.boot)} lace #{ColorUtility.ToHtmlStringRGB(f.lace)}");
        }

        /// <summary>
        /// Combat trousers for the heroes in shorts, taken from a hero with the same skeleton, and their own clothes
        /// without the shorts.
        /// </summary>
        static void LongTrousers(HeroModel model, string name)
        {
            const string From = "Volt";
            bool Low(Bounds b) => b.max.y < 1.06f && b.center.y < 0.97f;
            var longs = new List<Mesh>();
            var skins = new List<SkinnedMeshRenderer>();
            foreach (var r in model.outfit.Cast<SkinnedMeshRenderer>())
            {
                var s = Study(r);
                var before = r.sharedMesh;
                float eye = model.headAnchor.position.y;
                bool Pocket(Bounds b) => b.max.y < 1.06f && b.center.y > 0.9f; // belt, buckle and belt pouches stay
                Split(r, $"{HeroMeshes}/{r.name}_long.asset", i => { var b = s.Parts[s.Part[s.Tris[i]]]; return Low(b) && !Pocket(b) ? -1 : b.min.y > eye - 0.08f && b.center.y > eye ? 1 : 0; });
                longs.Add(r.sharedMesh);
                r.sharedMesh = before;
            }
            foreach (var r in model.renderers.OfType<SkinnedMeshRenderer>().Where(r => r.name.Contains("_Skin_")))
            {
                var s = Study(r);
                var before = r.sharedMesh;
                Split(r, $"{HeroMeshes}/{r.name}_long.asset", i => { var b = s.Parts[s.Part[s.Tris[i]]]; return b.max.y < 0.96f && Mathf.Abs(b.center.x) < 0.26f ? -1 : 0; });
                skins.Add(r);
                longs.Add(r.sharedMesh);
                r.sharedMesh = before;
            }
            model.skins = skins.ToArray();
            model.longMeshes = longs.ToArray();
            var donor = (GameObject)PrefabUtility.InstantiatePrefab(Prefab("Characters/" + From));
            var source = donor.GetComponentsInChildren<SkinnedMeshRenderer>(true).First(r => r.name == From + "_Outfit_LOD0");
            var shape = Study(source);
            var names = source.bones.Select(b => b.name).ToArray();
            var material = source.sharedMaterial;
            Split(source, $"{HeroMeshes}/{name}_Trousers.asset", i => { var b = shape.Parts[shape.Part[shape.Tris[i]]]; return Low(b) && !IsBoot(b) ? 0 : -1; }, model.fit);
            var go = new GameObject("Trousers");
            go.transform.SetParent(model.outfit[0].transform.parent, false);
            var t = go.AddComponent<SkinnedMeshRenderer>();
            t.sharedMesh = source.sharedMesh;
            var bones = model.GetComponentsInChildren<Transform>(true);
            t.bones = names.Select(n => bones.First(b => b.name == n)).ToArray();
            t.rootBone = bones.First(b => b.name == "pelvis");
            t.sharedMaterial = material;
            t.enabled = false;
            model.trousers = t;
            model.trousersFrom = From.ToLowerInvariant();
            Object.DestroyImmediate(donor);
        }

        /// <summary>Closes openings in the trouser legs that the pack's boots used to hide.</summary>
        static void Close(SkinnedMeshRenderer r, Mesh mesh)
        {
            var rest = new Mesh();
            var before = r.sharedMesh;
            r.sharedMesh = mesh;
            r.BakeMesh(rest, true);
            r.sharedMesh = before;
            var at = rest.vertices.Select(v => r.transform.TransformPoint(v)).ToArray();
            Object.DestroyImmediate(rest);
            Vector3Int Spot(int v) => Vector3Int.RoundToInt(at[v] * 5000f);
            var tris = mesh.GetTriangles(0).ToList();
            var there = new HashSet<(Vector3Int, Vector3Int)>();
            for (int i = 0; i < tris.Count; i += 3)
                for (int e = 0; e < 3; e++) there.Add((Spot(tris[i + e]), Spot(tris[i + (e + 1) % 3])));
            var next = new Dictionary<Vector3Int, List<int>>(); // open edges by their first point
            var first = new Dictionary<Vector3Int, int>();
            for (int i = 0; i < tris.Count; i += 3)
                for (int e = 0; e < 3; e++)
                {
                    int a = tris[i + e], b = tris[i + (e + 1) % 3];
                    var (x, y) = (Spot(a), Spot(b));
                    if (x == y || at[a].y > 0.55f || at[b].y > 0.55f || there.Contains((y, x))) continue;
                    if (!next.TryGetValue(x, out var l)) next[x] = l = new List<int>();
                    l.Add(b);
                    first[x] = a;
                }
            var added = new List<int>();
            var twins = new List<(int like, int uv)>();
            foreach (var start in first.Keys.ToArray())
            {
                var loop = new List<int>();
                var p = start;
                while (next.TryGetValue(p, out var l) && l.Count > 0)
                {
                    int v = l[l.Count - 1];
                    l.RemoveAt(l.Count - 1);
                    loop.Add(v);
                    p = Spot(v);
                    if (p == start) break;
                }
                if (loop.Count < 3 || p != start) continue;
                Vector3 min = at[loop[0]], max = min;
                foreach (int v in loop) { min = Vector3.Min(min, at[v]); max = Vector3.Max(max, at[v]); }
                if (max.x - min.x > 0.07f && max.z - min.z > 0.07f) continue; // the hem itself
                if ((max - min).magnitude < 0.004f) continue;
                // From one side to the other, joining the upper edge with the lower one.
                int left = 0;
                for (int i = 1; i < loop.Count; i++) if (at[loop[i]].x < at[loop[left]].x) left = i;
                loop = loop.Skip(left).Concat(loop.Take(left)).ToList();
                for (int i = 0, j = loop.Count - 1; i + 1 < j; )
                {
                    int A = loop[i], B = loop[j], C;
                    bool up = i <= loop.Count - 1 - j;
                    C = up ? loop[i + 1] : loop[j - 1];
                    if (up) i++; else j--;
                    int at0 = mesh.vertexCount + twins.Count;
                    twins.Add((A, A)); twins.Add((B, A)); twins.Add((C, A));
                    added.Add(at0); added.Add(at0 + 1); added.Add(at0 + 2);
                }
            }
            if (added.Count == 0) return;
            List<T> Grow<T>(T[] a, System.Func<(int like, int uv), T> of) => a.Length == 0 ? new List<T>() : a.Concat(twins.Select(of)).ToList();
            var v3 = mesh.vertices; var n3 = mesh.normals; var t4 = mesh.tangents; var u2 = mesh.uv; var w4 = mesh.boneWeights;
            var hat = mesh.subMeshCount > 1 ? mesh.GetTriangles(1) : null;
            mesh.SetVertices(Grow(v3, t => v3[t.like]));
            mesh.SetNormals(Grow(n3, t => n3[t.like]));
            if (t4.Length > 0) mesh.SetTangents(Grow(t4, t => t4[t.like]));
            if (u2.Length > 0) mesh.SetUVs(0, Grow(u2, t => u2[t.uv]));
            mesh.boneWeights = Grow(w4, t => w4[t.like]).ToArray();
            tris.AddRange(added);
            mesh.SetTriangles(tris, 0);
            if (hat != null) mesh.SetTriangles(hat, 1);
        }

        /// <summary>
        /// Tucks trouser legs into the boots: slim below the collar, and hanging over it in a fold, the way uniforms
        /// are worn. Also hides the open hems of the pack's trousers.
        /// </summary>
        static void Tuck(SkinnedMeshRenderer r, Mesh mesh, BodyFit f)
        {
            bool skin = f.bareLegs && r.name.Contains("_Skin_"); // legs get thinner inside the socks
            float s = f.sole.size.z / 0.341f, collar = 0.300f * s;
            // The mesh is stored in its own space; both ways through the rest pose of the renderer.
            var rest = new Mesh();
            var before = r.sharedMesh;
            r.sharedMesh = mesh;
            r.BakeMesh(rest, true);
            r.sharedMesh = before;
            var at = rest.vertices.Select(v => r.transform.TransformPoint(v)).ToArray();
            Object.DestroyImmediate(rest);
            var raw = mesh.vertices;
            var weights = mesh.boneWeights;
            var binds = mesh.bindposes;
            var bones = r.bones;
            var normals = mesh.normals;
            float cx = f.sole.center.x, cz = f.sole.min.z + (0.104f - 0.005f) * s;
            var moved = new bool[at.Length];
            float top = collar + 0.085f, tail = collar - 0.055f;
            // Hems are cut higher at the back; stretch the cloth so it ends inside the boot all the way round.
            const int Slices = 20;
            int Slice(Vector3 p) => Mathf.FloorToInt((Mathf.Atan2(Mathf.Abs(p.x) - f.leg.x, p.z - f.leg.y) / (2f * Mathf.PI) + 0.5f) * Slices) % Slices + (p.x > 0f ? Slices : 0);
            var hem = Enumerable.Repeat(float.NaN, Slices * 2).ToArray();
            if (!skin)
            {
                Vector3Int Spot(int v) => Vector3Int.RoundToInt(at[v] * 5000f);
                var edges = new Dictionary<(Vector3Int, Vector3Int), (int n, int a, int b)>();
                var all = mesh.triangles;
                for (int i = 0; i < all.Length; i++)
                {
                    int a = all[i], b = all[i % 3 == 2 ? i - 2 : i + 1];
                    if (at[a].y > top || at[b].y > top) continue;
                    var (x, y) = (Spot(a), Spot(b));
                    var key = (x.x, x.y, x.z).CompareTo((y.x, y.y, y.z)) < 0 ? (x, y) : (y, x);
                    edges[key] = edges.TryGetValue(key, out var e) ? (e.n + 1, a, b) : (1, a, b);
                }
                foreach (var e in edges.Values.Where(e => e.n == 1))
                    for (int n = 0; n <= 6; n++)
                    {
                        var p = Vector3.Lerp(at[e.a], at[e.b], n / 6f);
                        int slice = Slice(p);
                        hem[slice] = float.IsNaN(hem[slice]) ? p.y : Mathf.Min(hem[slice], p.y);
                    }
            }
            for (int i = 0; i < at.Length; i++)
            {
                Vector3 p = at[i];
                if (p.y > top) continue;
                float end = hem[Slice(p)];
                if (end > tail) p.y = Mathf.LerpUnclamped(tail, top, (p.y - end) / (top - end));
                float side = Mathf.Sign(p.x), up = Mathf.Clamp01((p.y - 0.08f * s) / (0.212f * s));
                var c = new Vector2(side * Mathf.LerpUnclamped(cx, f.leg.x, (p.y - 0.08f * s) / (0.212f * s)), Mathf.LerpUnclamped(cz, f.leg.y, (p.y - 0.08f * s) / (0.212f * s)));
                var d = new Vector2(p.x, p.z) - c;
                float len = d.magnitude, slim = Mathf.Lerp(0.024f, 0.037f, up) * s;
                float fold = 0.076f * s; // how far the cloth hangs over the collar
                float want;
                float over = Mathf.Max(len * 0.97f, fold);
                if (skin) want = len * Mathf.Lerp(0.72f, 1f, Mathf.InverseLerp(0.336f * s, 0.346f * s, p.y));
                else if (p.y < collar - 0.040f) want = Mathf.Min(len, slim);
                else if (p.y < collar - 0.018f) want = Mathf.Lerp(slim, over, Mathf.Sin((p.y - collar + 0.040f) / 0.022f * Mathf.PI * 0.5f));
                else want = Mathf.Lerp(over, len, Mathf.SmoothStep(0f, 1f, (p.y - collar + 0.018f) / 0.10f));
                Vector2 q = c + (len > 1e-5f ? d / len : Vector2.up) * want;
                at[i] = new Vector3(q.x, p.y, q.y);
                moved[i] = true;
                // Back through the weighted bones to the mesh's own space.
                var w = weights[i];
                Matrix4x4 m = Matrix4x4.zero;
                foreach (var (b, k) in new[] { (w.boneIndex0, w.weight0), (w.boneIndex1, w.weight1), (w.boneIndex2, w.weight2), (w.boneIndex3, w.weight3) })
                {
                    if (k <= 0f) continue;
                    var t = bones[b].localToWorldMatrix * binds[b];
                    for (int e = 0; e < 16; e++) m[e] += t[e] * k;
                }
                raw[i] = m.inverse.MultiplyPoint3x4(at[i]);
            }
            mesh.vertices = raw;
            // New normals where the cloth moved, smooth over seams.
            var sum = new Dictionary<Vector3Int, Vector3>();
            Vector3Int Key(Vector3 v) => Vector3Int.RoundToInt(v * 5000f);
            for (int sub = 0; sub < mesh.subMeshCount; sub++)
            {
                var t = mesh.GetTriangles(sub);
                for (int i = 0; i < t.Length; i += 3)
                {
                    if (!moved[t[i]] && !moved[t[i + 1]] && !moved[t[i + 2]]) continue;
                    Vector3 a = raw[t[i]], b = raw[t[i + 1]], c = raw[t[i + 2]], n = Vector3.Cross(b - a, c - a) * 1e4f;
                    foreach (int v in new[] { t[i], t[i + 1], t[i + 2] }) { var key = Key(at[v]); sum.TryGetValue(key, out var old); sum[key] = old + n; }
                }
            }
            for (int i = 0; i < normals.Length; i++) if (moved[i] && sum.TryGetValue(Key(at[i]), out var n) && n.sqrMagnitude > 1e-12f) normals[i] = n.normalized;
            mesh.normals = normals;
        }

        /// <summary>Copy of a mesh with its triangles sorted into parts; part -1 is left out. Vertices nobody uses go too.</summary>
        static void Split(SkinnedMeshRenderer r, string path, System.Func<int, int> partOf, BodyFit tuck = null)
        {
            var src = r.sharedMesh;
            var tris = src.triangles;
            var lists = new[] { new List<int>(), new List<int>() };
            var map = Enumerable.Repeat(-1, src.vertexCount).ToArray();
            var keep = new List<int>();
            for (int i = 0; i < tris.Length; i += 3)
            {
                int p = partOf(i);
                if (p < 0) continue;
                for (int k = 0; k < 3; k++)
                {
                    int v = tris[i + k];
                    if (map[v] < 0) { map[v] = keep.Count; keep.Add(v); }
                    lists[p].Add(map[v]);
                }
            }
            T[] Take<T>(T[] all) => all == null || all.Length == 0 ? null : keep.Select(i => all[i]).ToArray();
            var mesh = new Mesh { name = src.name, indexFormat = keep.Count > 65000 ? IndexFormat.UInt32 : IndexFormat.UInt16 };
            mesh.vertices = Take(src.vertices);
            mesh.normals = Take(src.normals);
            mesh.tangents = Take(src.tangents);
            mesh.uv = Take(src.uv);
            if (src.colors32.Length > 0) mesh.colors32 = Take(src.colors32);
            mesh.boneWeights = Take(src.boneWeights);
            mesh.bindposes = src.bindposes;
            for (int b = 0; b < src.blendShapeCount; b++)
                for (int n = 0; n < src.GetBlendShapeFrameCount(b); n++)
                {
                    var dv = new Vector3[src.vertexCount];
                    src.GetBlendShapeFrameVertices(b, n, dv, null, null); // see BreaklineImport.TrimFaces
                    mesh.AddBlendShapeFrame(src.GetBlendShapeName(b), src.GetBlendShapeFrameWeight(b, n), Take(dv), null, null);
                }
            mesh.subMeshCount = lists[1].Count > 0 ? 2 : 1;
            mesh.SetTriangles(lists[0], 0);
            if (lists[1].Count > 0) mesh.SetTriangles(lists[1], 1);
            if (tuck != null && !tuck.bareLegs || tuck != null && !r.name.Contains("_Skin_")) Close(r, mesh);
            if (tuck != null) Tuck(r, mesh, tuck);
            mesh.RecalculateBounds();
            MeshUtility.SetMeshCompression(mesh, ModelImporterMeshCompression.Low);
            var old = Load<Mesh>(path);
            if (old != null) { EditorUtility.CopySerialized(mesh, old); Object.DestroyImmediate(mesh); mesh = old; }
            else AssetDatabase.CreateAsset(mesh, path);
            var so = new SerializedObject(mesh);
            so.FindProperty("m_IsReadable").boolValue = false;
            so.ApplyModifiedPropertiesWithoutUndo();
            r.sharedMesh = mesh;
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
            c.props = new List<PropArt>
            {
                Prop("crate", "Crate", Surface.Wood), Prop("sandbags", "Sandbags", Surface.Sand),
                Prop("barrier", "Barrier", Surface.Concrete), Prop("airunit", "AirUnit", Surface.Metal),
            };
            foreach (var kind in ArenaLayouts.PropKinds.Keys)
                if (c.props.All(p => p.kind != kind) && PropFactory.Model(kind) == null) Debug.LogWarning("[SniperDuel] No art for prop kind " + kind);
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
            c.bullet = Prefab("Ammo/Bullet");
            c.fragGrenade = Prefab("Ammo/FragGrenade");
            c.smokeGrenade = Prefab("Ammo/SmokeGrenade");

            var brick = Tiled("M_Brick", "brick", 0.1f);
            var concreteWall = Tiled("M_Concrete", "concrete", 0.15f);
            var plaster = Tiled("M_Plaster", "plaster", 0.08f);
            c.groundMaterial = Tiled("M_Roof", "roof", 0.1f);
            c.wallMaterial = c.chunkMaterial = c.debrisMaterial = brick;
            c.buildingMaterial = plaster;
            c.skylineMaterial = Shaded("M_Skyline", "SniperDuel/Skyline", m => { });
            c.kitMaterial = Shaded("M_Kit", "SniperDuel/Kit", m =>
            {
                var details = Load<Texture2DArray>($"{Root}/Textures/details.png");
                m.SetTexture("_Details", details);
                m.SetFloat("_DetailOn", details != null ? 1f : 0f);
            });
            c.coverShader = Shader.Find("SniperDuel/Cover");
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
            Material Puff(string name, float lumpy, float add, float power) => Shaded(name, "SniperDuel/Puff", m => { m.SetFloat("_Lumpy", lumpy); m.SetFloat("_Add", add); m.SetFloat("_Power", power); });
            c.puffMaterial = Puff("M_Puff", 1f, 0f, 1f);
            c.moteMaterial = Puff("M_Mote", 0f, 0f, 1.1f);
            c.sparkMaterial = Puff("M_Spark", 0f, 1f, 2.4f);
            c.lavaMaterial = Shaded("M_Lava", "SniperDuel/Lava", m => { });
            c.puddleMaterial = Floor("M_Puddles", "roof", 0.5f, 0.1f, puddles: 0.56f, size: 0.3f, overlay: true);
            var sandstone = Tiled("M_Sandstone", "sandstone", 0.08f, 0.5f, "E9DDD0");
            var cinder = Tiled("M_Cinder", "cinder", 0.2f, 0.5f);
            var moss = Tiled("M_Moss", "moss", 0.12f, 0.45f);
            var corrugated = Tiled("M_Corrugated", "corrugated", 0.35f, 0.5f);
            var barn = Tiled("M_Barn", "planks", 0.15f, 0.55f, "C46A50");
            var stripes = Tiled("M_FairBoards", "planks", 0.3f, 0.55f, "D9A24E");
            var ashlar = Tiled("M_Ashlar", "flag", 0.18f, 0.6f, "FFF6E8");
            var plates = Tiled("M_Plates", "plate", 0.45f, 0.6f, "D6BC9C", 0.35f);
            var hull = Tiled("M_Hull", "panel", 0.5f, 0.5f, "F4F6FA", 0.1f);
            c.looks = new List<ArenaLook>
            {
                new ArenaLook
                {
                    arenaId = "rooftop", wall = brick, ground = Floor("M_RoofDeck", "paver", 0.42f, 0.18f, puddles: 0.36f, size: 0.24f, gloss: 0.1f, tint: "F0E6D8"), building = plaster, wallSurface = Surface.Brick, sun = Hex("FFEACA"), sunIntensity = 1.9f, sunAngles = new Vector3(42f, -38f, 0f),
                    ambientSky = Hex("9DBEE6"), ambientEquator = Hex("A09E96"), ambientGround = Hex("5E574F"), haze = Hex("C4DDEE"), mirror = true,
                    sky = Sky("M_Sky_Day", "2368BE", "BBDDF2", "C4DDEE", "FFFFFF", "AFC8E2", 0.6f, "FFF3D0"),
                },
                new ArenaLook
                {
                    arenaId = "harbor", wall = corrugated, ground = Floor("M_Quay", "concrete", 0.35f, 0.2f, puddles: 0.42f, size: 0.26f, gloss: 0.12f, tint: "D8D0C6"), building = concreteWall, wallSurface = Surface.Metal,
                    sun = Hex("FFB878"), sunIntensity = 2f, sunAngles = new Vector3(22f, 48f, 0f), exposure = 0.15f, contrast = 12f, saturation = 14f, mirror = true,
                    ambientSky = Hex("9A94C0"), ambientEquator = Hex("B08F7E"), ambientGround = Hex("5E4C4A"), haze = Hex("F5C9A4"),
                    sky = Sky("M_Sky_Sunset", "3E63AC", "FFC188", "F5C9A4", "FFDDB4", "C9808E", 0.58f, "FFC070"),
                },
                new ArenaLook
                {
                    arenaId = "farm", wall = barn, ground = Floor("M_Earth", "earth", 0.42f, 0.1f, puddles: 0.2f, size: 0.22f, bump: 1.2f), outer = Floor("M_Meadow", "grass", 0.4f, 0.08f, bump: 1.2f), building = sandstone, wallSurface = Surface.Wood,
                    sun = Hex("FFD494"), sunIntensity = 2.1f, sunAngles = new Vector3(30f, -52f, 0f), exposure = 0.12f, contrast = 12f, saturation = 14f, mirror = true,
                    ambientSky = Hex("9CB8DC"), ambientEquator = Hex("B39A72"), ambientGround = Hex("6A5434"), haze = Hex("F2DDB0"),
                    sky = Sky("M_Sky_Farm", "2A78D0", "FAECD2", "EBD6A8", "FFF8E8", "F0D2B4", 0.46f, "FFE2A0"),
                },
                new ArenaLook
                {
                    arenaId = "desert", wall = sandstone, ground = Floor("M_Dunes", "sand", 0.4f, 0.08f, tint: "D9CDBE", bump: 1.3f), building = sandstone, wallSurface = Surface.Brick, sun = Hex("FFE6C4"), sunIntensity = 2.1f, sunAngles = new Vector3(44f, 40f, 0f),
                    ambientSky = Hex("93B4DC"), ambientEquator = Hex("C2946C"), ambientGround = Hex("84543A"), haze = Hex("EFCFA6"), contrast = 14f, saturation = 2f,
                    sky = Sky("M_Sky_Desert", "1F70C4", "F6E8D0", "EFCFA6", "FFF6E6", "E8C8A4", 0.3f, "FFF0C4"),
                },
                new ArenaLook
                {
                    arenaId = "castle", wall = ashlar, ground = Floor("M_Flagstones", "flag", 0.4f, 0.3f, puddles: 0.4f, size: 0.3f, gloss: 0.22f, tint: "BFC6DA"), building = Tiled("M_Rampart", "flag", 0.2f, 0.4f, "8D95AC"), wallSurface = Surface.Concrete,
                    sun = Hex("B8CBFF"), sunIntensity = 1.35f, sunAngles = new Vector3(38f, -40f, 0f), exposure = 0.35f, contrast = 12f, saturation = 12f, glow = 0.7f, mirror = true,
                    ambientSky = Hex("5568A4"), ambientEquator = Hex("5A5F86"), ambientGround = Hex("353650"), haze = Hex("33446E"),
                    sky = Sky("M_Sky_Castle", "0A1330", "3A5288", "24345C", "8294C4", "1E2A50", 0.42f, "DCE6FF", stars: 1f, body: 1f, at: new Vector4(-0.1f, 0.4f, 1f, 0.075f)),
                },
                new ArenaLook
                {
                    arenaId = "snow", wall = cinder, ground = Floor("M_IceSnow", "snow", 0.3f, 0.4f, puddles: 0.36f, size: 0.24f, gloss: 0.1f, wet: "8FB6D8", bump: 1.2f), outer = Tiled("M_Snow", "snow", 0.35f, 0.3f), building = cinder, wallSurface = Surface.Concrete,
                    sun = Hex("FFDCC0"), sunIntensity = 1.35f, sunAngles = new Vector3(20f, -52f, 0f), exposure = 0.2f, contrast = 10f, saturation = 12f, glow = 0.55f, mirror = true,
                    ambientSky = Hex("7F9CD4"), ambientEquator = Hex("8C9CC4"), ambientGround = Hex("7484AC"), haze = Hex("A9BCE0"),
                    sky = Sky("M_Sky_Snow", "16275C", "B8B4DC", "A9BCE0", "E6D4E4", "7C8CBC", 0.22f, "FFDCC0", stars: 0.7f, aurora: 0.85f),
                },
                new ArenaLook
                {
                    arenaId = "train", wall = brick, ground = Floor("M_Paving", "flag", 0.5f, 0.35f, puddles: 0.34f, size: 0.3f, gloss: 0.2f, tint: "E6DCCB"), building = brick, wallSurface = Surface.Brick,
                    sun = Hex("FFD0A0"), sunIntensity = 1.85f, sunAngles = new Vector3(28f, 42f, 0f), exposure = 0.15f, contrast = 12f, saturation = 10f, glow = 0.55f, mirror = true,
                    ambientSky = Hex("9AA6C8"), ambientEquator = Hex("A89484"), ambientGround = Hex("5C5048"), haze = Hex("E6CDB8"),
                    sky = Sky("M_Sky_Train", "5A7FB4", "F6D6B4", "E6CDB8", "FFF0DC", "B4A0A8", 0.66f, "FFD69A"),
                },
                new ArenaLook
                {
                    arenaId = "jungle", wall = moss, ground = Floor("M_TempleFloor", "moss", 0.4f, 0.15f, puddles: 0.4f, size: 0.3f, tint: "E2E6D0", bump: 1.2f), building = moss, wallSurface = Surface.Concrete, sun = Hex("FFECB0"), sunIntensity = 1.85f, sunAngles = new Vector3(46f, 30f, 0f),
                    ambientSky = Hex("96BEA6"), ambientEquator = Hex("80966C"), ambientGround = Hex("445236"), haze = Hex("BFDCC0"), contrast = 14f, saturation = 12f, mirror = true,
                    sky = Sky("M_Sky_Jungle", "3E93BC", "D6EBC8", "BFDCC0", "FFFFF0", "A9C8B4", 0.6f, "FFF6C8"),
                },
                new ArenaLook
                {
                    arenaId = "forge", wall = plates, ground = Floor("M_Deck", "plate", 0.6f, 0.5f, gloss: 0.42f, blur: 2.4f, puddles: 0.28f, size: 0.3f, tint: "A8ACB2", metal: 0.4f), building = Tiled("M_Ironworks", "plate", 0.35f, 0.4f, "6A5C58", 0.3f), wallSurface = Surface.Metal,
                    sun = Hex("FFD2AC"), sunIntensity = 1.6f, sunAngles = new Vector3(40f, -36f, 0f), exposure = 0.3f, contrast = 14f, saturation = 10f, glow = 0.85f, mirror = true,
                    ambientSky = Hex("7C88A6"), ambientEquator = Hex("8A7470"), ambientGround = Hex("8E4C2E"), haze = Hex("5C2E26"),
                    sky = Sky("M_Sky_Forge", "1E1420", "8A3A22", "5C2E26", "B4583A", "2C1A22", 0.85f, "FF9A5A"),
                },
                new ArenaLook
                {
                    arenaId = "neon", wall = concreteWall, ground = Floor("M_WetTiles", "tile", 0.5f, 0.75f, puddles: 0.5f, size: 0.3f, gloss: 0.5f, blur: 2f, rain: 1f, tint: "C2C6DC"), building = Tiled("M_Tile", "tile", 0.75f, 0.5f), wallSurface = Surface.Concrete,
                    sun = Hex("A9B4FF"), sunIntensity = 1.2f, sunAngles = new Vector3(42f, -58f, 0f), exposure = 0.3f, contrast = 14f, saturation = 16f, glow = 0.9f, mirror = true,
                    ambientSky = Hex("5A66B4"), ambientEquator = Hex("80568E"), ambientGround = Hex("382F5A"), haze = Hex("4A3A78"),
                    sky = Sky("M_Sky_Night", "0D1236", "5C3F8C", "4A3A78", "8E6BC0", "2C2A5E", 0.45f, "C9D4FF"),
                },
                new ArenaLook
                {
                    arenaId = "fair", wall = stripes, ground = Floor("M_Boardwalk", "planks", 0.4f, 0.4f, puddles: 0.4f, size: 0.28f, gloss: 0.3f, blur: 2.6f, tint: "A87C5C"), building = Tiled("M_FairPier", "planks", 0.2f, 0.4f, "5E4A5C"), wallSurface = Surface.Wood,
                    sun = Hex("BDB4FF"), sunIntensity = 1.15f, sunAngles = new Vector3(40f, 44f, 0f), exposure = 0.3f, contrast = 12f, saturation = 14f, glow = 0.9f, mirror = true,
                    ambientSky = Hex("5C5AA4"), ambientEquator = Hex("8C6480"), ambientGround = Hex("503A50"), haze = Hex("3E2E62"),
                    sky = Sky("M_Sky_Fair", "0C0E30", "6A3E78", "3E2E62", "9A6AA8", "221C48", 0.36f, "E4DCFF", stars: 0.9f, body: 1f, at: new Vector4(-0.13f, 0.38f, 1f, 0.045f)),
                },
                new ArenaLook
                {
                    arenaId = "luna", wall = hull, ground = Floor("M_LandingDeck", "panel", 0.4f, 0.6f, gloss: 0.4f, blur: 2.2f, tint: "8E949E", metal: 0.2f), outer = Floor("M_Regolith", "regolith", 0.3f, 0.05f, tint: "D2D2D8", bump: 1.4f), building = Tiled("M_MoonRock", "regolith", 0.05f, 0.3f), wallSurface = Surface.Metal,
                    sun = Hex("FFF8EC"), sunIntensity = 2.3f, sunAngles = new Vector3(32f, -46f, 0f), contrast = 16f, saturation = 8f, glow = 0.6f, mirror = true,
                    ambientSky = Hex("4C5876"), ambientEquator = Hex("565C6E"), ambientGround = Hex("4A4A52"), haze = Hex("1A1E2C"),
                    sky = Sky("M_Sky_Luna", "010207", "060A18", "10131E", "000000", "000000", 0f, "FFFFFF", stars: 1f, body: 2f, at: new Vector4(0.09f, 0.345f, 1f, 0.115f)),
                },
            };
            EditorUtility.SetDirty(c);
        }

        static PropArt Prop(string kind, string name, Surface surface) =>
            new PropArt { kind = kind, whole = Prefab("Props/" + name), broken = Prefab($"Props/{name}_Break"), surface = surface };

        static Color Hex(string hex) => ColorUtility.TryParseHtmlString("#" + hex, out var c) ? c : Color.magenta;

        /// <param name="scale">Repeats per metre.</param>
        static Material Tiled(string name, string texture, float smoothness, float scale = 1f, string tint = "FFFFFF", float metal = 0f) => Shaded(name, "Universal Render Pipeline/Lit", m =>
        {
            m.SetTexture("_BaseMap", Load<Texture2D>($"{Root}/Textures/{texture}_C.png"));
            var normal = Load<Texture2D>($"{Root}/Textures/{texture}_N.png");
            m.SetTexture("_BumpMap", normal);
            CoreUtils.SetKeyword(m, "_NORMALMAP", normal != null);
            m.SetTextureScale("_BaseMap", Vector2.one * scale);
            m.SetColor("_BaseColor", Hex(tint));
            m.SetFloat("_Smoothness", smoothness);
            m.SetFloat("_Metallic", metal);
            m.enableInstancing = true;
        });

        /// <summary>A floor that can be wet or polished (Ground.shader).</summary>
        static Material Floor(string name, string texture, float scale, float smooth, float puddles = 0f, float size = 0.33f, float gloss = 0f, float blur = 3f, float rain = 0f, string tint = "FFFFFF", string wet = "8C8F99", float metal = 0f, float bump = 1f, bool overlay = false) => Shaded(name, "SniperDuel/Ground", m =>
        {
            m.SetTexture("_BaseMap", Load<Texture2D>($"{Root}/Textures/{texture}_C.png"));
            m.SetTexture("_BumpMap", Load<Texture2D>($"{Root}/Textures/{texture}_N.png"));
            m.SetColor("_BaseColor", Hex(tint));
            m.SetColor("_WetTint", Hex(wet));
            m.SetFloat("_Scale", scale);
            m.SetFloat("_Smoothness", smooth);
            m.SetFloat("_Metallic", metal);
            m.SetFloat("_Bump", bump);
            m.SetFloat("_Gloss", gloss);
            m.SetFloat("_Blur", blur);
            m.SetFloat("_Puddles", puddles);
            m.SetFloat("_PuddleSize", size);
            m.SetFloat("_Rain", rain);
            m.SetFloat("_Overlay", overlay ? 1f : 0f);
            m.SetFloat("_Src", (float)UnityEngine.Rendering.BlendMode.One);
            m.SetFloat("_Dst", (float)(overlay ? UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha : UnityEngine.Rendering.BlendMode.Zero));
            m.SetFloat("_ZW", overlay ? 0f : 1f);
            m.renderQueue = overlay ? 2460 : -1;
        });

        static Material Sky(string name, string top, string horizon, string bottom, string cloud, string shade, float cover, string sun, float stars = 0f, float aurora = 0f, float body = 0f, Vector4 at = default) => Shaded(name, "SniperDuel/Sky", m =>
        {
            m.SetColor("_Top", Hex(top));
            m.SetColor("_Horizon", Hex(horizon));
            m.SetColor("_Bottom", Hex(bottom));
            m.SetColor("_Cloud", Hex(cloud));
            m.SetColor("_CloudShade", Hex(shade));
            m.SetFloat("_Cover", cover);
            m.SetColor("_Sun", Hex(sun));
            m.SetFloat("_Stars", stars);
            m.SetFloat("_Aurora", aurora);
            m.SetFloat("_Body", body);
            if (body > 0f) m.SetVector("_BodyDir", at);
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
        internal static void BuildScout()
        {
            var go = PackRifle(out var skin, out var weapon, out var toGun);
            try
            {
                var mesh = new Mesh { name = "Scout" };
                skin.BakeMesh(mesh, true);
                const float hand = -0.13f;
                var v = mesh.vertices;
                var n = mesh.normals;
                for (int i = 0; i < v.Length; i++) v[i] = toGun * weapon.InverseTransformPoint(skin.transform.TransformPoint(v[i]));
                float stretch = (hand - RifleFactory.Butt) / (hand - v.Min(p => p.z));
                for (int i = 0; i < v.Length; i++)
                {
                    n[i] = (toGun * weapon.InverseTransformDirection(skin.transform.TransformDirection(n[i]))).normalized;
                    if (v[i].z > -0.079f && v[i].z < -0.0365f && v[i].y < 0.03f)
                    {
                        // The pack's pistol grip is too short for the heroes' hands: two centimetres longer.
                        v[i].x *= Mathf.Lerp(1.07f, 1f, Mathf.InverseLerp(0f, 0.03f, v[i].y));
                        if (v[i].y < -0.006f) v[i].y = -0.006f + (v[i].y + 0.006f) * 1.55f;
                    }
                    // The trigger a finger's breadth closer.
                    if (Mathf.Abs(v[i].x) < 0.0047f && v[i].y > 0.011f && v[i].y < 0.0455f && v[i].z > -0.0075f && v[i].z < 0.0095f) v[i].z -= 0.011f;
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
        public override uint GetVersion() => 4;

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
                if (file == "stripes" || file == "marks") t.wrapMode = TextureWrapMode.Repeat;
                // Small and seen on every screen: block compression would show on the outlines.
                if (assetPath.Contains("/Resources/UI/")) t.textureCompression = TextureImporterCompression.Uncompressed;
            }
            else if (assetPath.Contains("/Textures/"))
            {
                if (assetPath.EndsWith("/details.png"))
                {
                    // 20 surface layers in one sheet, read by the Kit shader as an array.
                    t.textureShape = TextureImporterShape.Texture2DArray;
                    t.sRGBTexture = false;
                    t.maxTextureSize = 4096;
                    var s = new TextureImporterSettings();
                    t.ReadTextureSettings(s);
                    s.flipbookColumns = 4;
                    s.flipbookRows = 5;
                    t.SetTextureSettings(s);
                }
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
            a.forceToMono = !loop && !assetPath.Contains("/shot_") && !assetPath.Contains("/explosion") && !assetPath.EndsWith("/win.wav") && !assetPath.EndsWith("/lose.wav");
        }
    }
}
