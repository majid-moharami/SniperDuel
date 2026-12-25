using System.Collections.Generic;
using System.IO;
using System.Linq;
using SniperDuel.App;
using SniperDuel.Arena;
using SniperDuel.Content;
using SniperDuel.Gameplay;
using SniperDuel.Meta;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace SniperDuel.EditorTools
{
    /// <summary>QA pictures of everything built in code: maps from both views, rifles, armoured cover, outfits. Set SD_OUT and SD_WHAT.</summary>
    public static class AssetStudy
    {
        static string dir;
        static GameContent content;

        /// <summary>Batch entry point; needs a graphics device.</summary>
        public static void Batch()
        {
            dir = System.Environment.GetEnvironmentVariable("SD_OUT") ?? "Logs/study";
            string what = System.Environment.GetEnvironmentVariable("SD_WHAT") ?? "maps,rifles,outfits";
            Directory.CreateDirectory(dir);
            ProjectSetup.Setup();
            content = AssetDatabase.LoadAssetAtPath<GameContent>("Assets/_Project/Resources/GameContent.asset");
            if (what.Contains("probe")) Probe();
            if (what.Contains("strips")) Strips((System.Environment.GetEnvironmentVariable("SD_CLIPS") ?? "CrouchWalk_L,CrouchWalk_R,Run_L,Run_R,Victory,Lobby_Idle,Lobby_Inspect,Idle_Ready").Split(','));
            if (what.Contains("scout")) ArtBuilder.BuildScout();
            if (what.Contains("grips")) Grips();
            if (what.Contains("strides")) Strides();
            if (what.Contains("hands")) HandSizes();
            if (what.Contains("measure")) Measure();
            if (what.Contains("held")) Held(Scene(false), new[] { "rifle_scout", "rifle_viper", "rifle_breaker", "rifle_hawk", "rifle_longbow", "rifle_arc" });
            if (what.Contains("scale")) Scale();
            if (what.Contains("maps")) Maps();
            if (what.Contains("rifles")) Rifles();
            if (what.Contains("outfits")) Dressed();
            if (what.Contains("bodies")) Bodies();
            if (what.Contains("kitted")) Kitted(what.Contains("reef") ? "reef" : what.Contains("onyx") ? "onyx" : "rook");
            if (what.Contains("heads")) Heads();
            if (what.Contains("shoes")) Shoes();
            EditorApplication.Exit(0);
        }

        static void Shot(Camera cam, int w, int h, string name)
        {
            var rt = new RenderTexture(w, h, 24, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB) { antiAliasing = 4 };
            cam.targetTexture = rt;
            GraphicsQuality.Use(cam);
            foreach (var mirror in Object.FindObjectsByType<PlanarReflection>(FindObjectsSortMode.None)) mirror.RenderFor(cam);
            cam.Render();
            RenderTexture.active = rt;
            var tex = new Texture2D(w, h, TextureFormat.RGB24, false);
            tex.ReadPixels(new Rect(0, 0, w, h), 0, 0);
            File.WriteAllBytes($"{dir}/{name}.png", tex.EncodeToPNG());
            RenderTexture.active = null;
            cam.targetTexture = null;
            Object.DestroyImmediate(tex);
            rt.Release();
        }

        static Camera Scene(bool sky)
        {
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            var sun = new GameObject("Sun").AddComponent<Light>();
            sun.type = LightType.Directional;
            sun.shadows = LightShadows.Soft;
            sun.transform.rotation = Quaternion.Euler(38f, 150f, 0f);
            sun.intensity = 1.6f;
            var cam = new GameObject("Cam").AddComponent<Camera>();
            cam.nearClipPlane = 0.05f;
            cam.farClipPlane = 320f;
            cam.clearFlags = sky ? CameraClearFlags.Skybox : CameraClearFlags.SolidColor;
            cam.backgroundColor = new Color(0.62f, 0.68f, 0.76f);
            RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = new Color(0.7f, 0.78f, 0.9f);
            RenderSettings.ambientEquatorColor = new Color(0.62f, 0.61f, 0.6f);
            RenderSettings.ambientGroundColor = new Color(0.42f, 0.4f, 0.37f);
            return cam;
        }

        static void Look(Camera cam, Vector3 from, Vector3 to, float fov)
        {
            cam.transform.position = from;
            cam.transform.LookAt(to);
            cam.fieldOfView = fov;
        }

        /// <summary>A hero standing, crouching and lying among the cover of every map, with sizes of all objects in the log.</summary>
        static void Scale()
        {
            foreach (var id in ArenaLayouts.All)
            {
                var cam = Scene(true);
                var arena = ArenaView.Create(content);
                arena.Build(id, ArenaLayouts.Walls(id), ArenaLayouts.Barrels(id), ArenaLayouts.Props(id));
                var props = ArenaLayouts.Props(id).Where(p => p.Z < 0f).ToList();
                var wall = ArenaLayouts.Walls(id).First(w => w.Z < 0f);
                void Place(string hero, string clip, float x, float z)
                {
                    var h = Hero(hero, Outfits.Original, "rifle_scout", clip, 0.3f);
                    h.transform.position = new Vector3(x, 0f, z);
                }
                Place("rook", "Aim_Idle", wall.X, wall.Z - 0.9f);
                Place("reef", "Crouch_Aim", props[0].X, props[0].Z - 0.9f);
                Place("volt", "Idle_Ready", props[props.Count - 1].X + 0.4f, props[props.Count - 1].Z - 1.1f);
                Look(cam, new Vector3(5.5f, 2.6f, -20.5f), new Vector3(-0.3f, 0.7f, -13f), 50f);
                Shot(cam, 900, 640, $"scale_{id}");
                var sb = new System.Text.StringBuilder("[Scale] " + id);
                foreach (var p in Object.FindObjectsByType<Gameplay.PropView>(FindObjectsSortMode.None))
                {
                    var rs = p.GetComponentsInChildren<Renderer>().Where(r => r.enabled).ToArray();
                    if (rs.Length == 0) continue;
                    var b = rs[0].bounds;
                    foreach (var r in rs) b.Encapsulate(r.bounds);
                    sb.Append($" {p.name}:{b.size:F2}");
                }
                Debug.Log(sb.ToString());
            }
        }

        static void Maps()
        {
            string only = System.Environment.GetEnvironmentVariable("SD_MAPS"); // comma list; empty = all
            foreach (var id in string.IsNullOrEmpty(only) ? ArenaLayouts.All : only.Split(','))
            {
                var cam = Scene(true);
                var arena = ArenaView.Create(content);
                arena.Build(id, ArenaLayouts.Walls(id), ArenaLayouts.Barrels(id), ArenaLayouts.Props(id));
                foreach (var p in Object.FindObjectsByType<ParticleSystem>(FindObjectsSortMode.None)) p.Simulate(4f, true, true);
                Look(cam, new Vector3(0f, 1.6f, -9.4f), new Vector3(0f, 0.9f, 14f), 42f);
                long tris = 0; int parts = 0;
                foreach (var f in Object.FindObjectsByType<MeshFilter>(FindObjectsSortMode.None)) if (f.sharedMesh != null) { parts++; for (int s = 0; s < f.sharedMesh.subMeshCount; s++) tris += f.sharedMesh.GetIndexCount(s) / 3; }
                Debug.Log($"[SniperDuel] {id}: {tris / 1000}k triangles in {parts} meshes");
                Shot(cam, 430, 900, $"map_{id}_shoot");
                Look(cam, new Vector3(0.5f, 3f, -19.8f), new Vector3(0.4f, 0.9f, -8f), 58f);
                Shot(cam, 430, 900, $"map_{id}_hide");
                Look(cam, new Vector3(-13f, 9f, -30f), new Vector3(3f, -1f, 8f), 60f);
                Shot(cam, 900, 560, $"map_{id}_wide");
            }
        }

        /// <summary>Sizes of every rifle in gun space next to the art pack's, and where the shoulder and hands are when aiming.</summary>
        static void Measure()
        {
            var go = Object.Instantiate(HeroLibrary.Prefab("rook"));
            var m = go.GetComponent<HeroModel>();
            Transform weapon = m.muzzle.parent;
            Quaternion gunRot = m.muzzle.localRotation;
            Vector3 Gun(Vector3 world) => Quaternion.Inverse(gunRot) * weapon.InverseTransformPoint(world);
            var skin = (SkinnedMeshRenderer)m.rifle.First(r => r.name.EndsWith("LOD0"));
            var mesh = new Mesh();
            skin.BakeMesh(mesh, true);
            var pts = mesh.vertices.Select(v => Gun(skin.transform.TransformPoint(v))).ToArray();
            void Slices(string name, Vector3[] p)
            {
                var b = new Bounds(p[0], Vector3.zero);
                foreach (var v in p) b.Encapsulate(v);
                string s = $"[Gun] {name} z {b.min.z:F2}..{b.max.z:F2} y {b.min.y:F2}..{b.max.y:F2} w {b.size.x:F3} |";
                for (float z = -0.5f; z < 0.95f; z += 0.1f)
                {
                    var q = p.Where(v => v.z >= z && v.z < z + 0.1f).ToArray();
                    if (q.Length > 0) s += $" {z:F1}:[{q.Min(v => v.y):F2},{q.Max(v => v.y):F2} w{q.Max(v => v.x) - q.Min(v => v.x):F2}]";
                }
                Debug.Log(s);
            }
            Slices("pack", pts);
            foreach (string id in new[] { "rifle_viper", "rifle_breaker", "rifle_hawk", "rifle_longbow", "rifle_arc" })
                Slices(id, RifleFactory.Create(id, null, null, null, out _).GetComponent<MeshFilter>().sharedMesh.vertices);
            foreach (string clip in new[] { "Aim_Idle", "Idle_Ready" })
            {
                m.animator.runtimeAnimatorController.animationClips.First(k => k.name == clip).SampleAnimation(m.animator.gameObject, 0.3f);
                var all = go.GetComponentsInChildren<Transform>();
                string s = "[Gun] " + clip;
                foreach (string bone in new[] { "upperarm_r", "clavicle_r", "hand_r", "hand_l", "middle_01_l", "index_01_r", "head" })
                    s += $" {bone} {Gun(all.First(k => k.name == bone).position):F2}";
                Debug.Log(s + $" eyes {Gun(m.headAnchor.TransformPoint(m.eyes)):F2}");
            }
        }

        /// <summary>Bone names, and the loose parts the art pack's rifle is made of, in gun space.</summary>
        static void Probe()
        {
            var go = Object.Instantiate(HeroLibrary.Prefab("rook"));
            Debug.Log("[Bones] " + string.Join(" ", go.GetComponentsInChildren<Transform>().Select(t => t.name)));
            // Every part in its own colour, exploded sideways, from the left and right.
            var cam = Scene(false);
            var root = new GameObject("R").transform;
            RifleFactory.Create(RifleFactory.PackRifle, root, content.GetRifleSkin("rook", "rook"), null, out _);
            Look(cam, new Vector3(2f, 0.05f, 0.2f), new Vector3(0f, 0.05f, 0.2f), 28f); Shot(cam, 1600, 700, "scout_right");
            Look(cam, new Vector3(-2f, 0.05f, 0.2f), new Vector3(0f, 0.05f, 0.2f), 28f); Shot(cam, 1600, 700, "scout_left");
            Look(cam, new Vector3(0f, 2f, 0.2f), new Vector3(0f, 0.05f, 0.2f), 28f); Shot(cam, 1600, 700, "scout_top");
            Object.DestroyImmediate(root.gameObject);
            Object.DestroyImmediate(go);
        }

        /// <summary>How the hands lie on every rifle, the low walk and the victory pose.</summary>
        static void Grips()
        {
            var cam = Scene(false);
            foreach (string gun in (System.Environment.GetEnvironmentVariable("SD_GUNS") ?? "rifle_scout").Split(','))
            {
                var go = Hero("rook", Outfits.Original, gun, "Idle_Ready", 0.4f);
                Look(cam, new Vector3(-0.5f, 1.3f, 3.4f), new Vector3(0f, 0.95f, 0f), 34f); Shot(cam, 420, 560, $"grip_{gun}_lobby");
                var all = go.GetComponentsInChildren<Transform>();
                Vector3 r = all.First(t => t.name == "middle_01_r").position, l = all.First(t => t.name == "middle_01_l").position;
                Look(cam, r + new Vector3(-0.5f, 0.05f, 0.35f), r, 30f); Shot(cam, 420, 420, $"grip_{gun}_ra");
                Look(cam, r + new Vector3(0.45f, 0.08f, 0.35f), r, 30f); Shot(cam, 420, 420, $"grip_{gun}_rb");
                Look(cam, l + new Vector3(-0.45f, 0.1f, 0.4f), l, 30f); Shot(cam, 420, 420, $"grip_{gun}_la");
                Look(cam, l + new Vector3(0.4f, 0.05f, 0.45f), l, 30f); Shot(cam, 420, 420, $"grip_{gun}_lb");
                Look(cam, l + new Vector3(0.2f, -0.4f, 0.4f), l, 30f); Shot(cam, 420, 420, $"grip_{gun}_lc");
                Look(cam, l + new Vector3(-0.2f, 0.5f, 0.4f), l, 30f); Shot(cam, 420, 420, $"grip_{gun}_ld");
                Transform rifle = go.GetComponentsInChildren<MeshFilter>().First(m => m.name.StartsWith("Rifle_")).transform;
                Vector3 G(float x, float y, float z) => rifle.TransformDirection(new Vector3(x, y, z));
                Look(cam, r + G(-0.42f, -0.02f, 0.06f), r, 30f); Shot(cam, 420, 420, $"grip_{gun}_rc");
                Look(cam, r + G(-0.28f, -0.12f, 0.3f), r, 30f); Shot(cam, 420, 420, $"grip_{gun}_rd");
                Look(cam, l + G(0.42f, 0.06f, 0f), l, 30f); Shot(cam, 420, 420, $"grip_{gun}_le");
                Buried(go, rifle, gun);
                Object.DestroyImmediate(go);
                go = Hero("rook", Outfits.Original, gun, "Aim_Idle", 0.4f);
                Look(cam, new Vector3(-2.4f, 1.6f, 1.6f), new Vector3(0f, 1.15f, 0.15f), 30f); Shot(cam, 420, 560, $"grip_{gun}_aim");
                Object.DestroyImmediate(go);
                go = Hero("rook", Outfits.Original, gun, "Victory", 1.2f, false, true);
                Debug.Log(go.GetComponent<HeroModel>().TraceHand());
                Look(cam, new Vector3(0.2f, 1.2f, 4.6f), new Vector3(0f, 1.15f, 0f), 38f); Shot(cam, 420, 560, $"grip_{gun}_win");
                Look(cam, new Vector3(2.6f, 1.6f, 3.2f), new Vector3(0f, 1.3f, 0f), 38f); Shot(cam, 420, 560, $"grip_{gun}_win2");
                r = go.GetComponentsInChildren<Transform>().First(t => t.name == "middle_01_r").position;
                Look(cam, r + new Vector3(0.1f, 0.05f, 1f), r, 24f); Shot(cam, 560, 640, $"grip_{gun}_win3");
                Look(cam, r + new Vector3(-0.75f, 0.05f, 0.65f), r, 24f); Shot(cam, 560, 640, $"grip_{gun}_win4");
                Look(cam, r + new Vector3(0.8f, 0.05f, 0.5f), r, 24f); Shot(cam, 560, 640, $"grip_{gun}_win5");
                r = go.GetComponentsInChildren<Transform>().First(t => t.name == "middle_01_l").position;
                Look(cam, r + new Vector3(0.1f, 0.05f, 1f), r, 24f); Shot(cam, 560, 640, $"grip_{gun}_fist");
                Object.DestroyImmediate(go);
            }
            if (System.Environment.GetEnvironmentVariable("SD_GUNS") != null) return;
            foreach (string clip in new[] { "Lobby_Inspect", "Idle_LookAround", "Fire_Stand", "Heal", "Crouch_Idle", "Prone_Idle" })
                for (int i = 0; i < 4; i++)
                {
                    var c = HeroLibrary.Prefab("rook").GetComponent<HeroModel>().animator.runtimeAnimatorController.animationClips.First(k => k.name == clip);
                    var go = Hero("rook", Outfits.Original, "rifle_scout", clip, c.length * (i + 0.5f) / 4f);
                    Look(cam, new Vector3(1.2f, 1.5f, 3.2f), new Vector3(0f, 0.95f, 0f), 36f); Shot(cam, 300, 420, $"use_{clip}_{i}");
                    Object.DestroyImmediate(go);
                }
            foreach (var (clip, way) in new[] { ("AimWalk_F", 0f), ("AimWalk_F", 90f), ("AimWalk_F", -90f), ("AimWalk_B", 0f), ("AimWalk_B", 45f) })
                for (int i = 0; i < 4; i++)
                {
                    var c = HeroLibrary.Prefab("rook").GetComponent<HeroModel>().animator.runtimeAnimatorController.animationClips.First(k => k.name == clip);
                    var go = Hero("rook", Outfits.Original, "rifle_scout", clip, c.length * i / 4f, true, false, way);
                    Look(cam, new Vector3(1.9f, 1.4f, 3.4f), new Vector3(0f, 0.7f, 0f), 36f); Shot(cam, 300, 420, $"low_{clip}_{way:0}_{i}");
                    Object.DestroyImmediate(go);
                }
        }

        /// <summary>How much of every finger is inside the rifle (per joint, in percent of its skin), and the shape of the fore-end there.</summary>
        static void Buried(GameObject hero, Transform rifle, string name)
        {
            var mesh = rifle.GetComponent<MeshFilter>().sharedMesh;
            Vector3[] v = mesh.vertices; int[] t = mesh.triangles;
            var dirs = new[] { new Vector3(0.531f, 0.803f, 0.271f), new Vector3(-0.62f, -0.31f, 0.72f), new Vector3(0.21f, -0.77f, -0.6f) };
            bool Inside(Vector3 p) => dirs.Count(d => Winds(p, d.normalized)) >= 2; // some shells of the model are open
            bool Winds(Vector3 p, Vector3 dir)
            {
                int wind = 0;
                for (int i = 0; i < t.Length; i += 3)
                {
                    Vector3 a = v[t[i]] - p, e1 = v[t[i + 1]] - v[t[i]], e2 = v[t[i + 2]] - v[t[i]], h = Vector3.Cross(dir, e2);
                    float det = Vector3.Dot(e1, h);
                    if (Mathf.Abs(det) < 1e-12f) continue;
                    float u = -Vector3.Dot(a, h) / det;
                    if (u < 0f || u > 1f) continue;
                    Vector3 q = Vector3.Cross(-a, e1);
                    float w = Vector3.Dot(dir, q) / det;
                    if (w < 0f || u + w > 1f || Vector3.Dot(e2, q) / det <= 0f) continue;
                    wind += det > 0f ? 1 : -1;
                }
                return wind != 0;
            }
            foreach (string s in new[] { "r", "l" })
            {
                string line = $"[SniperDuel] buried {name} {s}:";
                foreach (string f in new[] { "index", "middle", "ring", "pinky", "thumb" })
                {
                    line += " " + f;
                    for (int j = 1; j <= 3; j++)
                    {
                        int all = 0, bad = 0;
                        foreach (var smr in hero.GetComponentsInChildren<SkinnedMeshRenderer>().Where(r => r.name.EndsWith("LOD0")))
                        {
                            int b = System.Array.FindIndex(smr.bones, x => x != null && x.name == $"{f}_0{j}_{s}");
                            if (b < 0) continue;
                            var weights = smr.sharedMesh.boneWeights;
                            var baked = new Mesh();
                            smr.BakeMesh(baked, true);
                            var p = baked.vertices;
                            for (int i = 0; i < p.Length; i += 3)
                                if (weights[i].boneIndex0 == b && weights[i].weight0 > 0.5f) { all++; if (Inside(rifle.InverseTransformPoint(smr.transform.TransformPoint(p[i])))) bad++; }
                            Object.DestroyImmediate(baked);
                        }
                        line += $" {(all > 0 ? 100 * bad / all : 0)}";
                    }
                    line += ",";
                }
                Debug.Log(line);
            }
            string shape = $"[SniperDuel] fore {name}";
            for (float y = 0.03f; y < 0.13f; y += 0.01f)
            {
                float wide = 0f;
                for (float z = 0.2f; z < 0.295f; z += 0.01f)
                    for (float x = 0.045f; x > wide; x -= 0.001f) if (Inside(new Vector3(x, y, z))) { wide = x; break; }
                shape += $" {y * 1000f:F0}:{wide * 1000f:F0}";
            }
            Debug.Log(shape);
        }

        /// <summary>Hands of the bind pose: every finger joint seen from the hand (x to the palm, y to the thumb side, z along the fingers).</summary>
        static void HandSizes()
        {
            var go = Object.Instantiate(HeroLibrary.Prefab("rook"));
            var all = go.GetComponentsInChildren<Transform>();
            Transform B(string n) => all.First(t => t.name == n);
            foreach (string s in new[] { "r", "l" })
            {
                var hand = B("hand_" + s);
                Vector3 along = (B("middle_01_" + s).position - hand.position).normalized, up = B("index_01_" + s).position - B("pinky_01_" + s).position;
                var q = Quaternion.Inverse(Quaternion.LookRotation(along, up));
                foreach (string f in new[] { "index", "middle", "ring", "pinky", "thumb" })
                    Debug.Log($"[SniperDuel] hand {s} {f} " + string.Join(" ", Enumerable.Range(1, 3).Select(i => (q * (B($"{f}_0{i}_{s}").position - hand.position) * 1000f).ToString("F0"))) + " children " + string.Join(",", B($"{f}_03_{s}").Cast<Transform>().Select(t => t.name)));
            }
            // Skin around the last joints: how thick and long the fingers are.
            foreach (var smr in go.GetComponentsInChildren<SkinnedMeshRenderer>().Where(r => r.name.EndsWith("LOD0")))
            {
                var bones = smr.bones; var w = smr.sharedMesh.boneWeights; var v = smr.sharedMesh.vertices; var bind = smr.sharedMesh.bindposes;
                foreach (string n in new[] { "index_02_r", "index_03_r", "middle_01_r", "middle_03_r", "pinky_03_r", "thumb_02_r", "thumb_03_r" })
                {
                    int b = System.Array.FindIndex(bones, t => t != null && t.name == n);
                    if (b < 0) continue;
                    var pts = Enumerable.Range(0, v.Length).Where(i => w[i].boneIndex0 == b && w[i].weight0 > 0.6f).Select(i => bind[b].MultiplyPoint3x4(v[i])).ToArray();
                    if (pts.Length == 0) continue;
                    var box = new Bounds(pts[0], Vector3.zero); foreach (var p in pts) box.Encapsulate(p);
                    Debug.Log($"[SniperDuel] skin {smr.name} {n} {pts.Length} min {(box.min * 1000f):F0} max {(box.max * 1000f):F0}");
                }
            }
            // The Scout's grip, guard and trigger in slices along the height.
            var gv = Resources.Load<Mesh>(RifleFactory.PackMesh).vertices;
            for (float y = -0.045f; y < 0.05f; y += 0.01f)
            {
                var q = gv.Where(p => p.y >= y && p.y < y + 0.01f && p.z > -0.14f && p.z < 0.062f).ToArray();
                var g = q.Where(p => p.z < -0.022f).ToArray();
                var r = q.Where(p => p.z >= -0.022f).ToArray();
                Debug.Log($"[SniperDuel] slice {y * 1000f:F0} grip z {(g.Length > 0 ? $"{g.Min(p => p.z) * 1000f:F0}..{g.Max(p => p.z) * 1000f:F0} x {g.Max(p => p.x) * 1000f:F0}" : "-")} | front " + string.Join(" ", r.Select(p => $"{p.z * 1000f:F0}/{Mathf.Abs(p.x) * 1000f:F0}").Distinct().OrderBy(k => k).Take(24)));
            }
            Object.DestroyImmediate(go);
        }

        /// <summary>Speed every walking clip was made for: how fast the lowest foot slides under a hero that stands still.</summary>
        static void Strides()
        {
            var go = Object.Instantiate(HeroLibrary.Prefab("rook"));
            var m = go.GetComponent<HeroModel>();
            var feet = new[] { "ball_l", "ball_r" }.Select(n => go.GetComponentsInChildren<Transform>().First(t => t.name == n)).ToArray();
            foreach (var clip in m.animator.runtimeAnimatorController.animationClips.Where(c => c.name.StartsWith("AimWalk_") || c.name.StartsWith("Run_") || c.name.StartsWith("CrouchWalk_")))
            {
                var speeds = new List<float>();
                const float dt = 1f / 60f;
                for (float t = 0f; t + dt < clip.length; t += dt)
                {
                    clip.SampleAnimation(m.animator.gameObject, t);
                    var a = feet.Select(f => f.position).ToArray();
                    clip.SampleAnimation(m.animator.gameObject, t + dt);
                    int low = a[0].y < a[1].y ? 0 : 1;
                    Vector3 d = feet[low].position - a[low];
                    speeds.Add(new Vector2(d.x, d.z).magnitude / dt);
                }
                speeds.Sort();
                Debug.Log($"[SniperDuel] stride {clip.name} {speeds[speeds.Count / 2]:F2} m/s, {clip.length:F2} s");
            }
            Object.DestroyImmediate(go);
        }

        /// <summary>Frames of clips side by side with the hands close up. Files strip_CLIP_FRAME.</summary>
        static void Strips(string[] clips)
        {
            var cam = Scene(false);
            foreach (string clip in clips)
            {
                var c = HeroLibrary.Prefab("rook").GetComponent<HeroModel>().animator.runtimeAnimatorController.animationClips.FirstOrDefault(k => k.name == clip);
                if (c == null) { Debug.Log("[Strip] no clip " + clip); continue; }
                for (int i = 0; i < 5; i++)
                {
                    var go = Hero("rook", Outfits.Original, "rifle_scout", clip, c.length * i / 5f);
                    Look(cam, new Vector3(1.9f, 1.4f, 3.4f), new Vector3(0f, 0.95f, 0f), 36f);
                    Shot(cam, 300, 420, $"strip_{clip}_{i}");
                    if (i == 0)
                    {
                        var m = go.GetComponent<HeroModel>();
                        foreach (string hand in new[] { "hand_l", "hand_r" })
                        {
                            Vector3 h = go.GetComponentsInChildren<Transform>().First(k => k.name == hand).position;
                            Look(cam, h + new Vector3(hand == "hand_l" ? -0.45f : 0.45f, 0.12f, 0.35f), h, 34f); Shot(cam, 420, 420, $"hand_{clip}_{hand}_a");
                            Look(cam, h + new Vector3(hand == "hand_l" ? 0.45f : -0.45f, -0.1f, 0.35f), h, 34f); Shot(cam, 420, 420, $"hand_{clip}_{hand}_b");
                        }
                    }
                    Object.DestroyImmediate(go);
                }
            }
        }

        static void Rifles()
        {
            var cam = Scene(false);
            string[] ids = SniperDuel.Rules.WeaponCatalog.All.Keys.ToArray();
            string[] skins = { "rook", "reef", "fern", "volt", "echo", "reef", "volt", "rook", "marshal", "reef", "reef", "rook" };
            for (int i = 0; i < ids.Length; i++)
            {
                var root = new GameObject("R").transform;
                RifleFactory.Create(ids[i], root, content.GetRifleSkin(skins[i], "rook"), content.GetRifleKit(skins[i], "rook"), out _);
                Look(cam, new Vector3(2f, 0.1f, 0.2f), new Vector3(0f, 0.05f, 0.2f), 20f);
                Shot(cam, 1200, 520, ids[i]);
                Look(cam, new Vector3(1.25f, 0.45f, 1.35f), new Vector3(0f, 0.06f, 0.2f), 24f);
                Shot(cam, 1000, 620, ids[i] + "_b");
                var mesh = root.GetComponentInChildren<MeshFilter>().sharedMesh;
                Debug.Log($"[SniperDuel] {ids[i]} {mesh.vertexCount} vertices {mesh.triangles.Length / 3} triangles {mesh.bounds.min:F3} {mesh.bounds.max:F3}");
                Object.DestroyImmediate(root.gameObject);
            }
            foreach (string kind in SniperDuel.Arena.ArenaLayouts.PropKinds.Keys.Where(x => PropFactory.Model(x) != null))
            {
                var go = PropFactory.Model(kind).ToObject(kind, null, content.Kit);
                Look(cam, new Vector3(1.4f, 1.6f, 2.8f), new Vector3(0f, 0.6f, 0f), 34f);
                Shot(cam, 420, 420, "prop_" + kind);
                Object.DestroyImmediate(go);
            }
        }

        /// <summary>Every rifle in a big and a small hero's hands, aiming and at ease, the pack's rifle first.</summary>
        static void Held(Camera cam, string[] weapons)
        {
            var clips = HeroLibrary.Prefab("rook").GetComponent<HeroModel>().animator.runtimeAnimatorController.animationClips.Select(c => c.name).ToArray();
            Debug.Log("[Clips] " + string.Join(" ", clips));
            foreach (string w in weapons.Take(6))
                foreach (string id in new[] { "rook", "reef" })
                    foreach (string clip in new[] { "Aim_Idle", "Idle_Ready", "Crouch_Aim", "Prone_Aim", "Run_F", "Reload_Stand" }.Where(c => clips.Contains(c)))
                    {
                        var go = Hero(id, Outfits.Original, w, clip, 0.3f);
                        bool aim = clip != "Idle_Ready";
                        Look(cam, aim ? new Vector3(3.6f, 1.5f, 0.5f) : new Vector3(0.6f, 1.4f, 3.7f), new Vector3(0f, 1.0f, aim ? 0.2f : 0f), 32f);
                        Shot(cam, 460, 520, $"held_{System.Array.IndexOf(weapons, w)}_{id}_{clip}");
                        Object.DestroyImmediate(go);
                    }
        }

        static GameObject Hero(string id, string outfit, string weapon, string clip, float time, bool low = false, bool cheer = false, float way = 0f, string gear = null)
        {
            var go = Object.Instantiate(HeroLibrary.Prefab(id));
            var m = go.GetComponent<HeroModel>();
            go.GetComponent<LODGroup>()?.ForceLOD(0);
            m.SetWeapon(weapon, content.GetRifleSkin(id, id), content.GetRifleKit(id, id));
            OutfitPainter.Dress(m, id, outfit, gear, content);
            m.animator.runtimeAnimatorController.animationClips.First(k => k.name == clip).SampleAnimation(m.animator.gameObject, time);
            m.SetPose(low ? 1f : 0f, cheer, low ? 1.72f : 1f, way * 0.45f, -way * 0.44f);
            go.transform.rotation = Quaternion.Euler(0f, way * 0.55f, 0f);
            m.Finish();
            return go;
        }

        /// <summary>Every outfit with its gear on one hero, front and back.</summary>
        static void Kitted(string id)
        {
            var cam = Scene(false);
            foreach (var o in Outfits.All)
            {
                var go = Hero(id, o.Id, "rifle_scout", "Idle_Ready", 0.4f);
                Look(cam, new Vector3(1.0f, 1.35f, 3.5f), new Vector3(0f, 0.95f, 0f), 34f);
                Shot(cam, 420, 760, $"kit_{o.Id}_a");
                Look(cam, new Vector3(-1.5f, 1.5f, -3.3f), new Vector3(0f, 0.95f, 0f), 34f);
                Shot(cam, 420, 760, $"kit_{o.Id}_b");
                Object.DestroyImmediate(go);
            }
        }

        /// <summary>All head gear and vests from close by, on different heroes.</summary>
        static void Heads()
        {
            var cam = Scene(false);
            string[] who = { "rook", "reef", "onyx", "kestrel", "marshal", "volt", "sol", "frost", "echo", "ace", "mint", "bishop" };
            int i = 0;
            foreach (var g in GearCatalog.All.Where(g => g.Slot == GearSlot.Head || g.Slot == GearSlot.Vest))
            {
                bool head = g.Slot == GearSlot.Head;
                var go = Hero(who[i++ % who.Length], Outfits.Original, "rifle_scout", "Idle_Ready", 0.4f, false, false, 0f, head ? g.Id + ",none,none," : "none," + g.Id + ",none,");
                float y = go.GetComponent<HeroModel>().headAnchor.position.y - (head ? 0f : 0.36f);
                Look(cam, new Vector3(0.40f, y + 0.02f, head ? 0.97f : 1.5f), new Vector3(0f, y, 0.05f), 26f);
                Shot(cam, 460, 460, $"head_{g.Id}_a");
                Look(cam, new Vector3(-0.8f, y + 0.16f, head ? -0.65f : -1.2f), new Vector3(0f, y, 0f), 26f);
                Shot(cam, 460, 460, $"head_{g.Id}_b");
                Object.DestroyImmediate(go);
            }
        }

        static void Shoes()
        {
            var cam = Scene(false);
            string[] ids = GearCatalog.All.Where(g => g.Slot == GearSlot.Boots).Select(g => g.Id).Concat(new[] { "", "" }).ToArray();
            for (int i = 0; i < ids.Length; i++)
            {
                var go = Hero(i % 3 == 1 ? "ace" : i % 3 == 2 ? "reef" : "rook", Outfits.Original, "rifle_scout", "Idle_Ready", 0.4f, false, false, 0f, ",,," + ids[i]);
                Look(cam, new Vector3(0.75f, 0.42f, 1.05f), new Vector3(0f, 0.17f, 0.03f), 26f);
                Shot(cam, 640, 480, $"shoe_{i:00}_a");
                Look(cam, new Vector3(-0.95f, 0.36f, -0.75f), new Vector3(0f, 0.17f, 0f), 26f);
                Shot(cam, 640, 480, $"shoe_{i:00}_b");
                Object.DestroyImmediate(go);
            }
        }

        /// <summary>Heroes from close by, with the shape of their meshes in the log.</summary>
        static void Bodies()
        {
            var cam = Scene(false);
            foreach (var h in HeroCatalog.All)
            {
                var go = Hero(h.Id, Outfits.Original, "rifle_scout", "Idle_Ready", 0.4f);
                var sb = new System.Text.StringBuilder("[SniperDuel] body " + h.Name);
                foreach (var r in go.GetComponentsInChildren<SkinnedMeshRenderer>()) sb.Append($" | {r.name} v{r.sharedMesh.vertexCount} sub{r.sharedMesh.subMeshCount} read{r.sharedMesh.isReadable} {r.sharedMaterial.name}");
                Debug.Log(sb.ToString());
                Look(cam, new Vector3(0.9f, 0.55f, 1.5f), new Vector3(0f, 0.2f, 0f), 26f);
                Shot(cam, 420, 420, "boots_" + h.Id);
                Look(cam, new Vector3(0.9f, 1.4f, 3.4f), new Vector3(0f, 0.95f, 0f), 34f);
                Shot(cam, 420, 760, "body_" + h.Id);
                Object.DestroyImmediate(go);
            }
        }

        static void Dressed()
        {
            var cam = Scene(false);
            string[] weapons = { "rifle_scout", "rifle_viper", "rifle_breaker", "rifle_hawk", "rifle_longbow", "rifle_arc", "rifle_scout" };
            foreach (string id in new[] { "rook", "reef", "volt", "marshal" })
                for (int i = 0; i < Outfits.All.Length; i++)
                {
                    var go = Hero(id, Outfits.All[i].Id, weapons[i], "Idle_Ready", 0.4f);
                    Look(cam, new Vector3(1.3f, 1.35f, 3.5f), new Vector3(0f, 0.95f, 0f), 34f);
                    Shot(cam, 300, 560, $"fit_{id}_{i}a");
                    Look(cam, new Vector3(-1.8f, 1.6f, -3.2f), new Vector3(0f, 0.95f, 0f), 34f);
                    Shot(cam, 300, 560, $"fit_{id}_{i}b");
                    Object.DestroyImmediate(go);
                }
            Held(cam, weapons);
        }
    }
}
