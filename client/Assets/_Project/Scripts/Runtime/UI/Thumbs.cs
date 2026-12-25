using System;
using System.Collections;
using System.Collections.Generic;
using SniperDuel.Content;
using SniperDuel.Gameplay;
using SniperDuel.Meta;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.UI;

namespace SniperDuel.UI
{
    /// <summary>
    /// Pictures for the menus, photographed in the game itself: rifles in any paint, gear on its own, and a hero in every
    /// outfit. One is taken per frame, copied into a texture of its own and kept.
    /// </summary>
    public sealed class Thumbs : MonoBehaviour
    {
        const int Keep = 150;
        static readonly Vector3 Studio = new Vector3(0f, -300f, 0f);
        /// <summary>Gear is shown on the measurements of this hero.</summary>
        const string Doll = "rook";

        sealed class Job
        {
            public string Key;
            public int Width, Height;
            /// <summary>Puts the subject in front of the camera; false = not ready, try again later.</summary>
            public Func<bool> Setup;
            public Action Clean;
            public int Tries;
            public readonly List<RawImage> Waiting = new List<RawImage>();
        }

        readonly Dictionary<string, Texture> done = new Dictionary<string, Texture>();
        /// <summary>For tests: this many copies come back empty, as they did on a Galaxy A54.</summary>
        public static int Fail;
        /// <summary>Copying a picture off the graphics card doesn't work here: show the rendered one itself.</summary>
        public static bool Live { get; set; }
        readonly List<string> order = new List<string>();
        readonly List<Job> jobs = new List<Job>();
        GameContent content;
        Camera cam;
        GameObject subject;
        HeroModel model;
        string modelId;
        int modelFrame;

        public static Thumbs Create(Transform parent, GameContent content)
        {
            var t = new GameObject("Thumbs").AddComponent<Thumbs>();
            t.transform.SetParent(parent, false);
            t.content = content;
            var c = t.cam = new GameObject("Camera").AddComponent<Camera>();
            c.transform.SetParent(t.transform, false);
            c.enabled = false;
            c.nearClipPlane = 0.1f;
            c.farClipPlane = 8f;
            c.clearFlags = CameraClearFlags.SolidColor;
            c.backgroundColor = Color.clear;
            return t;
        }

        // ---- what can be photographed

        public void Rifle(RawImage at, string weapon, string skin, string hero) =>
            Show(at, "rifle/" + weapon + "/" + skin + "/" + hero, 384, 176, () =>
            {
                subject = RifleFactory.CreatePainted(weapon, transform, content, skin, hero);
                if (subject == null) return true;
                subject.transform.SetPositionAndRotation(Studio, Quaternion.identity);
                var b = subject.GetComponent<MeshFilter>().sharedMesh.bounds;
                cam.orthographic = true;
                cam.orthographicSize = Mathf.Max(0.5f * 1.16f / cam.aspect, b.extents.y * 1.1f); // same scale for all: a carbine is smaller
                cam.transform.SetPositionAndRotation(Studio + new Vector3(2f, b.center.y, b.center.z), Quaternion.Euler(0f, -90f, 0f));
                return true;
            }, Drop);

        /// <summary>A piece of gear, filling the picture from its best side.</summary>
        public void Gear(RawImage at, string id) =>
            Show(at, "gear/" + id, 288, 288, () =>
            {
                var doll = HeroLibrary.Prefab(Doll).GetComponent<HeroModel>();
                subject = GearModels.Build(id, doll, OutfitPainter.Tone(ToneFor(id)), false).ToObject(id, transform, content.Kit);
                subject.transform.SetPositionAndRotation(Studio, Quaternion.identity);
                Vector3 from = GearCatalog.Get(id).Slot switch
                {
                    GearSlot.Head => new Vector3(0.62f, 0.26f, 1f),
                    GearSlot.Vest => new Vector3(0.42f, 0.2f, 1f),
                    GearSlot.Pack => new Vector3(-0.62f, 0.28f, -1f),
                    _ => new Vector3(0.95f, 0.5f, 0.8f),
                };
                var turn = Quaternion.LookRotation(-from);
                // Fit the real points, not the box round them.
                Vector3 min = Vector3.one * 1e9f, max = -min;
                var back = Quaternion.Inverse(turn);
                foreach (var v in subject.GetComponent<MeshFilter>().sharedMesh.vertices)
                {
                    // Whip antennas would make everything else tiny.
                    if (id == "pack_radio" && v.y > 0.42f) continue;
                    var p = back * v;
                    min = Vector3.Min(min, p);
                    max = Vector3.Max(max, p);
                }
                cam.orthographic = true;
                cam.orthographicSize = Mathf.Max(max.y - min.y, (max.x - min.x) / cam.aspect) * 0.5f * 1.08f;
                cam.transform.SetPositionAndRotation(Studio + turn * new Vector3((min.x + max.x) * 0.5f, (min.y + max.y) * 0.5f, min.z - 1f), turn);
                return true;
            }, Drop);

        /// <summary>Colours the piece looks best in.</summary>
        static string ToneFor(string id) => id switch
        {
            "head_beanie" => "arctic", "head_ballistic" => "urban", "head_nvg" => "naval", "head_breacher" => "breacher", "vest_heavy" => "breacher",
            "head_ghillie" => "ghillie", "vest_ghillie" => "ghillie", "pack_drag" => "ghillie", "head_boonie" => "recon", "head_field" => "woodland",
            "head_cap" => "field", "vest_carrier" => "field", "pack_radio" => "field", "pack_assault" => "desert", "pack_hydration" => "naval", "vest_rig" => "woodland", "pack_ruck" => "woodland",
            _ => "airborne",
        };

        /// <summary>The hero dressed in an outfit with everything that comes with it, head to knees.</summary>
        public void Outfit(RawImage at, string hero, string style) =>
            Show(at, "outfit/" + hero + "/" + style, 256, 304, () =>
            {
                if (model == null || modelId != hero)
                {
                    if (model != null) Destroy(model.gameObject);
                    var prefab = HeroLibrary.Prefab(hero);
                    if (prefab == null) return true;
                    model = Instantiate(prefab, transform).GetComponent<HeroModel>();
                    model.transform.SetPositionAndRotation(Studio, Quaternion.identity);
                    model.SetWeapon(WeaponCatalogDefault, content.GetRifleSkin(HeroCatalog.OwnSkin, hero), content.GetRifleKit(HeroCatalog.OwnSkin, hero));
                    model.SetBase("Idle_Ready", 0f);
                    model.SetExpression("Smile", 45f);
                    model.GetComponent<LODGroup>()?.ForceLOD(1);
                    modelId = hero;
                    wearing = null;
                }
                if (!model.gameObject.activeSelf || wearing != style)
                {
                    model.gameObject.SetActive(true);
                    OutfitPainter.Dress(model, hero, style, null, content, true);
                    wearing = style;
                    modelFrame = Time.frameCount;
                }
                // Clothes are bent to the pose at the end of a frame; earlier the picture would show the old ones.
                if (Time.frameCount < modelFrame + 2 || model.dressing != null) return false;
                float eyes = model.headAnchor.position.y;
                cam.orthographic = false;
                cam.fieldOfView = 24f;
                Vector3 middle = new Vector3(Studio.x, eyes - 0.20f, Studio.z), from = middle + new Vector3(0.62f, 0.12f, 2.48f);
                cam.transform.SetPositionAndRotation(from, Quaternion.LookRotation(middle - from));
                return true;
            }, () => { });

        const string WeaponCatalogDefault = Rules.WeaponCatalog.DefaultWeaponId;
        string wearing;

        void Drop()
        {
            if (subject == null) return;
            subject.SetActive(false);
            Destroy(subject);
            subject = null;
        }

        // ---- the queue

        /// <summary>Fills the image now or in a moment.</summary>
        void Show(RawImage at, string key, int width, int height, Func<bool> setup, Action clean)
        {
            foreach (var j in jobs) j.Waiting.Remove(at);
            if (done.TryGetValue(key, out var tex) && tex != null && !(tex is RenderTexture kept && !kept.IsCreated()))
            {
                order.Remove(key);
                order.Add(key);
                Put(at, tex, false);
                return;
            }
            at.enabled = false;
            var job = jobs.Find(j => j.Key == key);
            if (job == null) jobs.Add(job = new Job { Key = key, Width = width, Height = height, Setup = setup, Clean = clean });
            job.Waiting.Add(at);
        }

        static void Put(RawImage at, Texture tex, bool fresh)
        {
            if (at == null) return;
            at.texture = tex;
            at.enabled = true;
            if (!fresh) return;
            at.canvasRenderer.SetAlpha(0f);
            at.CrossFadeAlpha(1f, 0.18f, true);
        }

        void OnEnable() => StartCoroutine(Work());

        IEnumerator Work()
        {
            while (true)
            {
                yield return null;
                // Nobody waits any more, or their page is closed: those come last.
                jobs.RemoveAll(j => { j.Waiting.RemoveAll(w => w == null); return j.Waiting.Count == 0; });
                var job = jobs.Find(j => j.Waiting.Exists(w => w.gameObject.activeInHierarchy));
                if (job == null)
                {
                    if (model != null) model.gameObject.SetActive(false);
                    continue;
                }
                Texture tex = null;
                try
                {
                    if (model != null && !job.Key.StartsWith("outfit/")) model.gameObject.SetActive(false);
                    cam.aspect = job.Width / (float)job.Height;
                    if (!job.Setup() && ++job.Tries < 120) continue;
                    tex = Photograph(job.Width, job.Height);
                    job.Clean();
                }
                catch (Exception e) { Debug.LogException(e); }
                jobs.Remove(job);
                if (tex == null) continue;
                if (done.TryGetValue(job.Key, out var lost)) Free(lost);
                done[job.Key] = tex;
                order.Remove(job.Key);
                order.Add(job.Key);
                foreach (var at in job.Waiting) Put(at, tex, true);
                if (order.Count > Keep)
                {
                    if (done.TryGetValue(order[0], out var old)) Free(old);
                    done.Remove(order[0]);
                    order.RemoveAt(0);
                }
            }
        }

        static void Free(Texture t)
        {
            if (t is RenderTexture rt) rt.Release();
            if (t != null) Destroy(t);
        }

        /// <summary>
        /// A picture of what stands in the studio, as an ordinary texture. Some phones hand back an empty copy, most of all
        /// from multisampled targets, so it is rendered twice as large without multisampling, scaled down and checked.
        /// If it is empty all the same, the rendered picture itself is shown.
        /// </summary>
        Texture Photograph(int width, int height)
        {
            if (!Live)
            {
                var big = RenderTexture.GetTemporary(width * 2, height * 2, 24, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB, 1);
                big.filterMode = FilterMode.Bilinear;
                Expose(big);
                var small = RenderTexture.GetTemporary(width, height, 0, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB, 1);
                var before = RenderTexture.active;
                Graphics.Blit(big, small);
                RenderTexture.active = small;
                var tex = new Texture2D(width, height, TextureFormat.RGBA32, false, false) { name = "Thumb", wrapMode = TextureWrapMode.Clamp };
                tex.ReadPixels(new Rect(0, 0, width, height), 0, 0, false);
                RenderTexture.active = before;
                RenderTexture.ReleaseTemporary(big);
                RenderTexture.ReleaseTemporary(small);
                if (Fail-- <= 0 && Shows(tex))
                {
                    Fail = 0;
                    tex.Apply(false, SystemInfo.graphicsDeviceType != GraphicsDeviceType.OpenGLES3);
                    return tex;
                }
                Destroy(tex);
                Live = true;
                Debug.Log("[SniperDuel] Pictures can't be copied on " + SystemInfo.graphicsDeviceName + " (" + SystemInfo.graphicsDeviceType + "), showing them directly");
            }
            var rt = new RenderTexture(width, height, 24, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB) { name = "Thumb", antiAliasing = 4, wrapMode = TextureWrapMode.Clamp };
            Expose(rt);
            return rt;
        }

        /// <summary>Something solid is in the picture, and not everywhere.</summary>
        static bool Shows(Texture2D tex)
        {
            var px = tex.GetRawTextureData<Color32>();
            int solid = 0, seen = 0;
            for (int i = 0; i < px.Length; i += 7) { seen++; if (px[i].a > 200) solid++; }
            return solid > seen * 0.02f;
        }

        void Expose(RenderTexture rt)
        {
            // Same studio light whatever map is behind the menu.
            var sun = RenderSettings.sun != null ? RenderSettings.sun : FindAnyObjectByType<Light>();
            var (angle, power, tint, shadows) = (sun.transform.rotation, sun.intensity, sun.color, sun.shadows);
            var (mode, sky, equator, ground, fog) = (RenderSettings.ambientMode, RenderSettings.ambientSkyColor, RenderSettings.ambientEquatorColor, RenderSettings.ambientGroundColor, RenderSettings.fog);
            // Over the photographer's left shoulder.
            sun.transform.rotation = Quaternion.Euler(38f, cam.transform.eulerAngles.y + 25f, 0f) ;
            sun.intensity = 1.7f;
            sun.color = Color.white;
            sun.shadows = LightShadows.None;
            RenderSettings.ambientMode = AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = new Color(0.8f, 0.86f, 0.95f);
            RenderSettings.ambientEquatorColor = new Color(0.68f, 0.7f, 0.74f);
            RenderSettings.ambientGroundColor = new Color(0.45f, 0.45f, 0.48f);
            RenderSettings.fog = false;
            cam.targetTexture = rt;
            cam.Render();
            cam.targetTexture = null;
            sun.transform.rotation = angle;
            sun.intensity = power;
            sun.color = tint;
            sun.shadows = shadows;
            RenderSettings.ambientMode = mode;
            RenderSettings.ambientSkyColor = sky;
            RenderSettings.ambientEquatorColor = equator;
            RenderSettings.ambientGroundColor = ground;
            RenderSettings.fog = fog;
        }

        void OnDestroy()
        {
            foreach (var t in done.Values) Free(t);
        }
    }
}
