using System.Collections;
using System.Collections.Generic;
using SniperDuel.App;
using SniperDuel.Content;
using SniperDuel.Gameplay;
using UnityEngine;
using UnityEngine.UI;

namespace SniperDuel.UI
{
    /// <summary>Small pictures of rifles in any paint, photographed in the game a few per second and kept until the menu closes.</summary>
    public sealed class RifleThumbs : MonoBehaviour
    {
        const int Width = 384, Height = 176;
        static readonly Vector3 Studio = new Vector3(0f, -300f, 0f);

        readonly Dictionary<string, RenderTexture> done = new Dictionary<string, RenderTexture>();
        readonly Queue<(string key, string weapon, string skin, string hero)> queue = new Queue<(string, string, string, string)>();
        readonly Dictionary<string, List<RawImage>> waiting = new Dictionary<string, List<RawImage>>();
        GameContent content;
        Camera cam;

        public static RifleThumbs Create(Transform parent, GameContent content)
        {
            var t = new GameObject("RifleThumbs").AddComponent<RifleThumbs>();
            t.transform.SetParent(parent, false);
            t.content = content;
            var c = t.cam = new GameObject("Camera").AddComponent<Camera>();
            c.transform.SetParent(t.transform, false);
            c.enabled = false;
            c.orthographic = true;
            c.aspect = Width / (float)Height;
            c.nearClipPlane = 0.1f;
            c.farClipPlane = 4f;
            c.clearFlags = CameraClearFlags.SolidColor;
            c.backgroundColor = Color.clear;
            return t;
        }

        /// <summary>Fills the image now or in a moment.</summary>
        public void Show(RawImage at, string weapon, string skin, string hero)
        {
            string key = weapon + "/" + skin + "/" + hero;
            foreach (var list in waiting.Values) list.Remove(at);
            if (done.TryGetValue(key, out var tex) && tex.IsCreated()) { Put(at, tex); return; }
            at.enabled = false;
            if (!waiting.TryGetValue(key, out var l)) { waiting[key] = l = new List<RawImage>(); queue.Enqueue((key, weapon, skin, hero)); }
            l.Add(at);
        }

        static void Put(RawImage at, Texture tex)
        {
            if (at == null) return;
            at.texture = tex;
            at.enabled = true;
        }

        void OnEnable() => StartCoroutine(Work());

        IEnumerator Work()
        {
            while (true)
            {
                yield return null;
                for (int i = 0; i < 2 && queue.Count > 0; i++)
                {
                    var (key, weapon, skin, hero) = queue.Dequeue();
                    var rt = Photograph(weapon, skin, hero);
                    if (done.TryGetValue(key, out var old) && old != null) old.Release();
                    done[key] = rt;
                    if (waiting.TryGetValue(key, out var list)) foreach (var at in list) Put(at, rt);
                    waiting.Remove(key);
                }
            }
        }

        RenderTexture Photograph(string weapon, string skin, string hero)
        {
            var go = RifleFactory.CreatePainted(weapon, transform, content, skin, hero);
            var rt = new RenderTexture(Width, Height, 16, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB) { antiAliasing = 4 };
            if (go == null) return rt;
            go.transform.SetPositionAndRotation(Studio, Quaternion.identity);
            var b = go.GetComponent<MeshFilter>().sharedMesh.bounds;
            cam.orthographicSize = Mathf.Max(0.5f * 1.16f / cam.aspect, b.extents.y * 1.1f); // same scale for all: a carbine is smaller
            cam.transform.position = Studio + new Vector3(2f, b.center.y, b.center.z);
            cam.transform.rotation = Quaternion.Euler(0f, -90f, 0f);
            // Same studio light whatever map is behind the menu.
            var sun = RenderSettings.sun != null ? RenderSettings.sun : FindAnyObjectByType<Light>();
            var (angle, power, tint, shadows) = (sun.transform.rotation, sun.intensity, sun.color, sun.shadows);
            var (mode, sky, equator, ground, fog) = (RenderSettings.ambientMode, RenderSettings.ambientSkyColor, RenderSettings.ambientEquatorColor, RenderSettings.ambientGroundColor, RenderSettings.fog);
            sun.transform.rotation = Quaternion.Euler(38f, -115f, 0f);
            sun.intensity = 1.7f;
            sun.color = Color.white;
            sun.shadows = LightShadows.None;
            RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Trilight;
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
            go.SetActive(false);
            Destroy(go);
            return rt;
        }

        void OnDestroy()
        {
            foreach (var t in done.Values) if (t != null) t.Release();
        }
    }
}
