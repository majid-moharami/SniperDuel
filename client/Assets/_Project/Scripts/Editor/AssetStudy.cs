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
            if (what.Contains("measure")) Measure();
            if (what.Contains("held")) Held(Scene(false), new[] { "rifle_scout", "rifle_viper", "rifle_breaker", "rifle_hawk", "rifle_longbow", "rifle_arc" });
            if (what.Contains("scale")) Scale();
            if (what.Contains("maps")) Maps();
            if (what.Contains("rifles")) Rifles();
            if (what.Contains("outfits")) Dressed();
            EditorApplication.Exit(0);
        }

        static void Shot(Camera cam, int w, int h, string name)
        {
            var rt = new RenderTexture(w, h, 24, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB) { antiAliasing = 4 };
            cam.targetTexture = rt;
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
            foreach (var id in ArenaLayouts.All)
            {
                var cam = Scene(true);
                var arena = ArenaView.Create(content);
                arena.Build(id, ArenaLayouts.Walls(id), ArenaLayouts.Barrels(id), ArenaLayouts.Props(id));
                foreach (var p in Object.FindObjectsByType<ParticleSystem>(FindObjectsSortMode.None)) p.Simulate(4f, true, true);
                Look(cam, new Vector3(0f, 1.6f, -9.4f), new Vector3(0f, 0.9f, 14f), 42f);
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
                Slices(id, RifleFactory.Create(id, null, null, out _).GetComponent<MeshFilter>().sharedMesh.vertices);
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

        static void Rifles()
        {
            var cam = Scene(false);
            string[] ids = { "rifle_scout", "rifle_viper", "rifle_breaker", "rifle_hawk", "rifle_longbow", "rifle_arc" };
            string[] skins = { "rook", "fern", "volt", "reef", "rook", "echo" };
            for (int i = 0; i < ids.Length; i++)
            {
                var root = new GameObject("R").transform;
                RifleFactory.Create(ids[i], root, i == 0 ? content.GetRifleSkin(skins[i], "rook") : content.GetRifleKit(skins[i], "rook"), out _);
                Look(cam, new Vector3(2f, 0.1f, 0.2f), new Vector3(0f, 0.05f, 0.2f), 20f);
                Shot(cam, 900, 420, ids[i]);
                Object.DestroyImmediate(root.gameObject);
            }
            foreach (string kind in new[] { "plate", "bunker" })
            {
                var go = PropFactory.Create(kind, null, content.Kit);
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

        static GameObject Hero(string id, string outfit, string weapon, string clip, float time)
        {
            var go = Object.Instantiate(HeroLibrary.Prefab(id));
            var m = go.GetComponent<HeroModel>();
            go.GetComponent<LODGroup>()?.ForceLOD(0);
            m.SetWeapon(weapon, content.GetRifleSkin(id, id), content.GetRifleKit(id, id));
            OutfitPainter.Dress(m, id, outfit, content);
            m.animator.runtimeAnimatorController.animationClips.First(k => k.name == clip).SampleAnimation(m.animator.gameObject, time);
            m.FitArms();
            return go;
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
