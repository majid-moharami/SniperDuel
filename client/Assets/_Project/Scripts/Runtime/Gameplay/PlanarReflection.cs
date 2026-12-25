using SniperDuel.App;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace SniperDuel.Gameplay
{
    /// <summary>
    /// A real mirror image for one flat surface: a second camera below it sees the scene the way the reflection does,
    /// at a lower resolution and without shadows. Shaders read it through Planar.hlsl; without it (low quality) they
    /// use the arena's reflection probe.
    /// </summary>
    [DefaultExecutionOrder(1000)] // after the camera has moved
    public sealed class PlanarReflection : MonoBehaviour
    {
        const int NoMirrorLayer = 1; // TransparentFX: rain, snow and other drifting specks

        string texture, matrix, on;
        float height, scale;
        bool relaxed;       // may lag a frame behind
        Camera cam;
        RenderTexture image;

        /// <param name="surface">"Ground" or "Water".</param>
        /// <param name="relaxed">Drawn every second frame; the image is still placed correctly.</param>
        public static PlanarReflection Add(Transform parent, string surface, float height, float scale, bool relaxed)
        {
            var go = new GameObject("Mirror_" + surface);
            go.transform.SetParent(parent, false);
            var r = go.AddComponent<PlanarReflection>();
            r.texture = "_Planar" + surface;
            r.matrix = r.texture + "VP";
            r.on = r.texture + "On";
            r.height = height;
            r.scale = scale;
            r.relaxed = relaxed;
            return r;
        }

        public static void Hide(GameObject go) => go.layer = NoMirrorLayer;

        void OnDisable()
        {
            if (on != null) Shader.SetGlobalFloat(on, 0f);
            if (cam != null) cam.enabled = false;
        }

        void OnDestroy() => Free();

        void Free()
        {
            if (cam != null) cam.targetTexture = null;
            if (image == null) return;
            image.Release();
            if (Application.isPlaying) Destroy(image); else DestroyImmediate(image);
            image = null;
        }

        void LateUpdate()
        {
            var main = Camera.main;
            bool use = main != null && GraphicsQuality.Mirrors && !(relaxed && GraphicsQuality.Level < 2) && main.transform.position.y > height + 0.02f;
            if (!use)
            {
                if (cam != null) cam.enabled = false;
                Shader.SetGlobalFloat(on, 0f);
                return;
            }
            bool now = image == null || !relaxed && GraphicsQuality.Level >= 2 || Time.frameCount % 2 == 0;
            if (now) Aim(main);
            cam.enabled = now;
        }

        /// <summary>One picture right away, for renders outside the game loop.</summary>
        public void RenderFor(Camera main)
        {
            Aim(main);
            cam.enabled = false;
            cam.Render();
        }

        void Aim(Camera main)
        {
            if (cam == null)
            {
                cam = gameObject.AddComponent<Camera>();
                cam.depth = main.depth - 10f;
                cam.allowMSAA = false;
                cam.useOcclusionCulling = false;
                var data = cam.GetUniversalAdditionalCameraData();
                data.renderShadows = false;
                data.renderPostProcessing = false;
                data.requiresColorOption = CameraOverrideOption.Off;
                data.requiresDepthOption = CameraOverrideOption.Off;
            }
            float k = scale * (GraphicsQuality.Level >= 2 ? 1f : 0.7f);
            int w = Mathf.Max(64, Mathf.RoundToInt(main.pixelWidth * k)), h = Mathf.Max(64, Mathf.RoundToInt(main.pixelHeight * k));
            if (image == null || image.width != w || image.height != h)
            {
                Free();
                bool hdr = SystemInfo.SupportsRenderTextureFormat(RenderTextureFormat.RGB111110Float);
                image = new RenderTexture(w, h, 16, hdr ? RenderTextureFormat.RGB111110Float : RenderTextureFormat.Default) { name = texture, useMipMap = true, autoGenerateMips = true, filterMode = FilterMode.Trilinear, wrapMode = TextureWrapMode.Clamp };
                cam.targetTexture = image;
            }
            cam.targetTexture = image;
            cam.clearFlags = main.clearFlags;
            cam.backgroundColor = main.backgroundColor;
            cam.cullingMask = main.cullingMask & ~(1 << NoMirrorLayer);
            cam.nearClipPlane = main.nearClipPlane;
            cam.farClipPlane = main.farClipPlane;
            cam.fieldOfView = main.fieldOfView;
            cam.aspect = main.aspect;

            Vector3 Flip(Vector3 v) => new Vector3(v.x, -v.y, v.z);
            Vector3 p = main.transform.position;
            transform.SetPositionAndRotation(new Vector3(p.x, 2f * height - p.y, p.z), Quaternion.LookRotation(Flip(main.transform.forward), Flip(main.transform.up)));

            cam.ResetProjectionMatrix();
            Matrix4x4 view = cam.worldToCameraMatrix;
            Shader.SetGlobalTexture(texture, image);
            Shader.SetGlobalMatrix(matrix, cam.projectionMatrix * view);
            Shader.SetGlobalFloat(on, 1f);
            // Nothing below the surface may show.
            Vector3 n = view.MultiplyVector(Vector3.up).normalized, at = view.MultiplyPoint(new Vector3(0f, height + 0.005f, 0f));
            cam.projectionMatrix = cam.CalculateObliqueMatrix(new Vector4(n.x, n.y, n.z, -Vector3.Dot(at, n)));
        }
    }
}
