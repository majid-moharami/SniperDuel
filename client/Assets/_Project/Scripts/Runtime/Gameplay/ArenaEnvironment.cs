using System.Collections.Generic;
using SniperDuel.App;
using SniperDuel.Content;
using UnityEngine;
using UnityEngine.Rendering;

namespace SniperDuel.Gameplay
{
    /// <summary>
    /// The scenery of a duel: two facing platforms with a gap between them, the arena's light and sky, and whatever
    /// belongs to the place (this file: rooftops by day and night; Scenery.cs: harbor, canyon, snow, temple).
    /// Decoration only; ArenaView adds the colliders, which are the same everywhere. Works without any art.
    /// </summary>
    public sealed partial class ArenaEnvironment : MonoBehaviour
    {
        public const float Front = 8.8f, Back = 20.8f, HalfWidth = 8f;
        const float Depth = 42f;

        GameContent content;
        ArenaLook look;
        Material near, far;     // scenery built with MeshKit: up close, and fading into the haze
        readonly List<Object> owned = new List<Object>();

        public static ArenaEnvironment Build(Transform parent, GameContent content, string arenaId)
        {
            var env = new GameObject("Environment").AddComponent<ArenaEnvironment>();
            env.transform.SetParent(parent, false);
            env.content = content;
            env.look = content.GetLook(arenaId);
            env.ApplyLight();
            env.near = new Material(content.Kit);
            env.far = new Material(content.Kit);
            env.owned.Add(env.near);
            env.owned.Add(env.far);
            if (env.look != null)
            {
                if (env.look.mirror) PlanarReflection.Add(env.transform, "Ground", 0f, 0.42f, false);
                Color haze = env.look.haze;
                env.far.SetColor("_Haze", new Color(haze.r, haze.g, haze.b, 0.92f));
            }
            switch (arenaId)
            {
                case "harbor": env.Harbor(); break;
                case "desert": env.Desert(); break;
                case "snow": env.Snow(); break;
                case "jungle": env.Jungle(); break;
                case "farm": env.Farm(); break;
                case "castle": env.Castle(); break;
                case "train": env.Train(); break;
                case "forge": env.Forge(); break;
                case "fair": env.Fair(); break;
                case "luna": env.Luna(); break;
                default:
                    for (int side = 0; side < 2; side++) { env.BuildRoof(side, arenaId == "neon"); env.Quarter(side, arenaId == "neon"); }
                    env.BuildSkyline(arenaId == "neon" ? 0.42f : 0.05f);
                    if (arenaId == "neon") env.Drift(new Color(0.6f, 0.75f, 1f, 0.35f), 0.02f, 260f, new Vector3(0.6f, -9f, 0.3f), 1.6f, 5f);
                    break;
            }
            env.Probe();
            return env;
        }

        void OnDestroy() { foreach (var o in owned) if (o != null) Destroy(o); }

        void ApplyLight()
        {
            if (look == null) return;
            if (look.sky != null)
            {
                var sky = new Material(look.sky);
                owned.Add(sky);
                sky.SetVector("_SunDir", Quaternion.Euler(look.sunAngles) * Vector3.back);
                RenderSettings.skybox = sky;
            }
            GraphicsQuality.Grade(look.exposure, look.contrast, look.saturation, look.glow);
            RenderSettings.ambientMode = AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = look.ambientSky;
            RenderSettings.ambientEquatorColor = look.ambientEquator;
            RenderSettings.ambientGroundColor = look.ambientGround;
            foreach (var light in FindObjectsByType<Light>(FindObjectsSortMode.None))
            {
                if (light.type != LightType.Directional) continue;
                light.color = look.sun;
                light.intensity = look.sunIntensity;
                light.transform.rotation = Quaternion.Euler(look.sunAngles);
                RenderSettings.sun = light;
            }
        }

        /// <summary>One picture of the surroundings for everything shiny: gun metal, glass, water without a mirror image.</summary>
        void Probe()
        {
            var probe = new GameObject("Probe").AddComponent<ReflectionProbe>();
            probe.transform.SetParent(transform, false);
            probe.transform.position = new Vector3(0f, 2.2f, 0f);
            probe.size = Vector3.one * 600f;
            probe.resolution = 128;
            probe.hdr = true;
            probe.nearClipPlane = 0.3f;
            probe.farClipPlane = 220f;
            probe.shadowDistance = 0f;
            probe.cullingMask = ~((1 << 1) | (1 << 5));
            probe.mode = ReflectionProbeMode.Realtime;
            probe.refreshMode = ReflectionProbeRefreshMode.ViaScripting;
            probe.timeSlicingMode = ReflectionProbeTimeSlicingMode.AllFacesAtOnce;
            probe.RenderProbe();
        }

        void BuildRoof(int side, bool night)
        {
            var root = new GameObject("Roof_" + side).transform;
            root.SetParent(transform, false);
            // Work in "side 0 mirrored" space: local +z points away from the street.
            root.rotation = Quaternion.Euler(0f, side == 0 ? 180f : 0f, 0f);

            float mid = (Front + Back) * 0.5f, len = Back - Front;
            Box(root, "Building", new Vector3(0f, -Depth * 0.5f - 0.06f, mid), new Vector3(HalfWidth * 2f, Depth, len), look != null && look.building != null ? look.building : content.buildingMaterial, new Color(0.55f, 0.5f, 0.46f));

            BuildFacade(root, night);

            if (night || look?.ground != null) Box(root, "RoofTop", new Vector3(0f, -0.03f, mid), new Vector3(HalfWidth * 2f, 0.06f, len), look != null ? look.ground : null, new Color(0.4f, 0.42f, 0.55f));
            else if (content.roofTile != null)
            {
                for (float x = -HalfWidth + 1f; x < HalfWidth; x += 2f)
                    for (float z = Front + 1f; z < Back; z += 2f)
                        Place(content.roofTile, root, new Vector3(x, 0f, z), 90f * Mathf.Abs(Mathf.RoundToInt(x * 3f + z * 5f) % 4), Vector3.one);
            }
            else Box(root, "RoofTop", new Vector3(0f, -0.03f, mid), new Vector3(HalfWidth * 2f, 0.06f, len), content.groundMaterial, new Color(0.6f, 0.6f, 0.58f));

            if (!night && look?.ground == null && content.puddleMaterial != null)
            {
                var wet = Box(root, "Puddles", new Vector3(0f, 0.004f, mid), new Vector3(HalfWidth * 2f, 0.02f, len), content.puddleMaterial, Color.gray);
                wet.GetComponent<Renderer>().shadowCastingMode = ShadowCastingMode.Off;
            }

            // Low kerb towards the street so it never hides a target, full parapet everywhere else.
            for (float x = -HalfWidth + 1f; x < HalfWidth; x += 2f)
            {
                Place(content.parapet, root, new Vector3(x, 0f, Front), 0f, new Vector3(1f, 0.32f, 0.8f));
                Place(content.parapet, root, new Vector3(x, 0f, Back), 180f, new Vector3(1f, 1.15f, 1f));
            }
            for (float z = Front + 1f; z < Back; z += 2f)
            {
                bool rail = z < Front + 4f;
                Place(rail ? content.railing : content.parapet, root, new Vector3(-HalfWidth, 0f, z), 90f, Vector3.one);
                Place(rail ? content.railing : content.parapet, root, new Vector3(HalfWidth, 0f, z), -90f, Vector3.one);
            }

            // Back-of-roof dressing, always outside the lane so it can't be mistaken for cover.
            // The stair house stays outside |x| < 5.5: the defender's camera travels along the back edge at 3 m.
            var stairs = Box(root, "StairHouse", new Vector3(6.8f, 1.35f, Back - 1.5f), new Vector3(2.3f, 2.7f, 2.4f), look != null && look.building != null ? look.building : content.wallMaterial, new Color(0.66f, 0.6f, 0.52f));
            stairs.transform.localRotation = Quaternion.identity;
            Box(root, "StairRoof", new Vector3(6.8f, 2.76f, Back - 1.5f), new Vector3(2.5f, 0.14f, 2.7f), content.groundMaterial, new Color(0.35f, 0.36f, 0.38f));
            Box(root, "Door", new Vector3(6.6f, 1.0f, Back - 2.71f), new Vector3(0.95f, 2.0f, 0.05f), null, new Color(0.16f, 0.27f, 0.38f));
            if (night) NeonSigns(root, side);
            var ac = content.GetProp("airunit");
            if (ac != null)
            {
                Place(ac.whole, root, new Vector3(-4.2f, 0f, Back - 1.1f), 0f, Vector3.one * 1.25f);
                Place(ac.whole, root, new Vector3(-6.2f, 0f, Back - 1.1f), 0f, Vector3.one * 1.25f);
            }
            var crate = content.GetProp("crate");
            if (crate != null)
            {
                Place(crate.whole, root, new Vector3(7.1f, 0f, 14.2f), 12f, Vector3.one);
                Place(crate.whole, root, new Vector3(7.2f, 0.95f, 14.2f), -9f, Vector3.one * 0.8f);
            }
        }

        /// <summary>The street side; it fills much of the shooter's view.</summary>
        void BuildFacade(Transform root, bool night)
        {
            var k = new MeshKit();
            var wall = new Paint(night ? "5A5674" : "B06A4C", 0f, 0.2f).With(Detail.Blocks, 0.75f);
            var trim = new Paint(night ? "77739A" : "E2D8C6", 0f, 0.25f).With(Detail.Concrete, 0.6f);
            k.Push(new Vector3(0f, 0f, Front));
            k.Use = wall;
            k.Box(new Vector3(0f, -12f, 0.02f), new Vector3(HalfWidth * 2f + 0.04f, 23.7f, 0.1f));
            Facade(k, HalfWidth * 2f, 24f, night, new System.Random(root.name.Length + (root.name.EndsWith("1") ? 40 : 11)), wall, trim, root.name.EndsWith("1") ? 1f : -1f);
            k.Pop();
            k.ToObject("Facade", root, near);
        }

        static void Place(GameObject prefab, Transform root, Vector3 at, float yaw, Vector3 scale)
        {
            if (prefab == null) return;
            var go = Instantiate(prefab, root);
            foreach (var c in go.GetComponentsInChildren<Collider>()) Destroy(c);
            go.transform.localPosition = at;
            go.transform.localRotation = Quaternion.Euler(0f, yaw, 0f);
            go.transform.localScale = scale;
        }

        GameObject Box(Transform root, string name, Vector3 at, Vector3 size, Material mat, Color fallback)
        {
            var go = new GameObject(name);
            go.transform.SetParent(root, false);
            go.transform.localPosition = at;
            var b = new MeshBuilder();
            b.AddBox(Vector3.zero, size, Color.white);
            var mesh = b.ToMesh(name);
            owned.Add(mesh);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            if (mat == null) owned.Add(mat = MaterialFactory.Lit(fallback, content.placeholderMaterial));
            go.AddComponent<MeshRenderer>().sharedMaterial = mat;
            return go;
        }

        void BuildSkyline(float lit = 0.05f, float nearest = 0f)
        {
            var b = new MeshBuilder();
            var rng = new System.Random(7);
            float R(float lo, float hi) => lo + (float)rng.NextDouble() * (hi - lo);
            for (int ring = 0; ring < 3; ring++)
            {
                int count = 22 + ring * 8;
                for (int i = 0; i < count; i++)
                {
                    float a = (i + R(-0.3f, 0.3f)) / count * Mathf.PI * 2f;
                    float d = 48f + ring * 34f + R(-8f, 8f) + nearest;
                    var p = new Vector3(Mathf.Sin(a) * d, 0f, Mathf.Cos(a) * d);
                    float w = R(10f, 20f), l = R(10f, 20f);
                    float top = R(-14f, 6f) + ring * 13f;
                    if (Mathf.Abs(p.x) < 22f && Mathf.Abs(p.z) < 34f) continue; // keep the street between the roofs open
                    float tone = R(0.75f, 1f);
                    var tint = new Color(tone, tone * R(0.95f, 1f), tone * R(0.9f, 1.02f), (float)rng.NextDouble());
                    b.AddBox(new Vector3(p.x, (top - Depth) * 0.5f, p.z), new Vector3(w, top + Depth, l), tint);
                    if (rng.NextDouble() < 0.5) b.AddBox(new Vector3(p.x, top + 1.4f, p.z), new Vector3(w * 0.4f, 3f, l * 0.4f), tint);
                }
            }
            if (nearest <= 0f) b.AddBox(new Vector3(0f, -Depth - 0.5f, 0f), new Vector3(400f, 1f, 400f), new Color(0.55f, 0.56f, 0.58f, 2f));
            var mesh = b.ToMesh("Skyline");
            owned.Add(mesh);
            var go = new GameObject("Skyline");
            go.transform.SetParent(transform, false);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var r = go.AddComponent<MeshRenderer>();
            r.shadowCastingMode = ShadowCastingMode.Off;
            r.receiveShadows = false;
            Material m;
            if (content.skylineMaterial != null)
            {
                m = new Material(content.skylineMaterial);
                if (look != null) m.SetColor("_Haze", look.haze);
                m.SetFloat("_LitAmount", lit);
                if (lit > 0.2f) m.SetColor("_BaseColor", new Color(0.34f, 0.36f, 0.5f));
                if (lit > 0.2f) m.SetColor("_Window", new Color(0.12f, 0.15f, 0.28f));
            }
            else m = MaterialFactory.Lit(new Color(0.7f, 0.75f, 0.8f), content.placeholderMaterial);
            owned.Add(m);
            r.sharedMaterial = m;
        }

        sealed class MeshBuilder
        {
            readonly List<Vector3> verts = new List<Vector3>(), normals = new List<Vector3>();
            readonly List<Vector2> uvs = new List<Vector2>();
            readonly List<Color> colors = new List<Color>();
            readonly List<int> tris = new List<int>();

            public void AddBox(Vector3 c, Vector3 size, Color tint)
            {
                Vector3 h = size * 0.5f;
                Face(c, Vector3.forward * h.z, Vector3.left * h.x, Vector3.up * h.y, tint);
                Face(c, Vector3.back * h.z, Vector3.right * h.x, Vector3.up * h.y, tint);
                Face(c, Vector3.right * h.x, Vector3.forward * h.z, Vector3.up * h.y, tint);
                Face(c, Vector3.left * h.x, Vector3.back * h.z, Vector3.up * h.y, tint);
                Face(c, Vector3.up * h.y, Vector3.right * h.x, Vector3.forward * h.z, tint);
            }

            /// <param name="n">Centre-to-face offset.</param>
            void Face(Vector3 c, Vector3 n, Vector3 u, Vector3 v, Color tint)
            {
                int i = verts.Count;
                Vector3 o = c + n;
                verts.Add(o - u - v); verts.Add(o + u - v); verts.Add(o + u + v); verts.Add(o - u + v);
                float ul = u.magnitude * 2f, vl = v.magnitude * 2f; // one UV unit per metre
                uvs.Add(Vector2.zero); uvs.Add(new Vector2(ul, 0f)); uvs.Add(new Vector2(ul, vl)); uvs.Add(new Vector2(0f, vl));
                for (int k = 0; k < 4; k++) { normals.Add(n.normalized); colors.Add(tint); }
                bool flip = Vector3.Dot(Vector3.Cross(v, u), n) < 0f;
                tris.Add(i); tris.Add(flip ? i + 1 : i + 2); tris.Add(flip ? i + 2 : i + 1);
                tris.Add(i); tris.Add(flip ? i + 2 : i + 3); tris.Add(flip ? i + 3 : i + 2);
            }

            public Mesh ToMesh(string name)
            {
                var m = new Mesh { name = name };
                m.SetVertices(verts);
                m.SetNormals(normals);
                m.SetUVs(0, uvs);
                m.SetColors(colors);
                m.SetTriangles(tris, 0);
                m.RecalculateTangents();
                m.RecalculateBounds();
                return m;
            }
        }
    }
}
