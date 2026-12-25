using System;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace SniperDuel.App
{
    /// <summary>
    /// How much the phone can take. 2 = everything, 1 = smaller mirror images, no mirrored water, 0 = no mirrors and no bloom.
    /// On "auto" it starts at 2 and steps down when duels don't run smoothly; what it learned is kept.
    /// </summary>
    public sealed class GraphicsQuality : MonoBehaviour
    {
        const string LearnedKey = "sd.graphicsLearned";
        static GraphicsQuality instance;
        static int learned = 2;

        public static event Action Changed;
        public static int Level => GameSettings.Graphics switch { 1 => 2, 2 => 0, _ => learned };
        public static bool Mirrors => Level > 0;

        Volume grade;
        ColorAdjustments colors;
        Bloom bloom;
        float spent;
        int frames, slow;

        public static void Create(Transform parent)
        {
            learned = Mathf.Clamp(PlayerPrefs.GetInt(LearnedKey, 2), 0, 2);
            Instance(parent);
        }

        static GraphicsQuality Instance(Transform parent = null)
        {
            if (instance != null) return instance;
            var go = new GameObject("Graphics");
            if (parent != null) go.transform.SetParent(parent, false);
            instance = go.AddComponent<GraphicsQuality>();
            instance.Build();
            return instance;
        }

        /// <summary>After the player changed the setting. Auto starts over at full quality.</summary>
        public static void Refresh()
        {
            if (GameSettings.Graphics == 0) Learn(2); else Apply();
        }

        static void Learn(int level)
        {
            learned = level;
            PlayerPrefs.SetInt(LearnedKey, level);
            Apply();
        }

        static void Apply()
        {
            if (instance != null) instance.bloom.active = Level > 0;
            Changed?.Invoke();
        }

        /// <summary>Film look shared by all scenes; every arena sets its own exposure, contrast and colour strength.</summary>
        public static void Grade(float exposure, float contrast, float saturation, float glow)
        {
            var g = Instance();
            g.colors.postExposure.Override(exposure);
            g.colors.contrast.Override(contrast);
            g.colors.saturation.Override(saturation);
            g.bloom.intensity.Override(glow);
        }

        /// <summary>Switches the film look on for a camera.</summary>
        public static void Use(Camera cam)
        {
            Instance();
            cam.allowHDR = true;
            var data = cam.GetUniversalAdditionalCameraData();
            data.renderPostProcessing = true;
            data.requiresColorOption = CameraOverrideOption.Off;
            data.requiresDepthOption = CameraOverrideOption.Off;
        }

        void Build()
        {
            grade = gameObject.AddComponent<Volume>();
            grade.isGlobal = true;
            grade.priority = 10f;
            var p = ScriptableObject.CreateInstance<VolumeProfile>();
            p.Add<Tonemapping>().mode.Override(TonemappingMode.Neutral);
            colors = p.Add<ColorAdjustments>();
            bloom = p.Add<Bloom>();
            bloom.threshold.Override(1.05f);
            bloom.scatter.Override(0.62f);
            bloom.intensity.Override(0.5f);
            bloom.highQualityFiltering.Override(false);
            bloom.maxIterations.Override(5);
            var v = p.Add<Vignette>();
            v.intensity.Override(0.2f);
            v.smoothness.Override(0.55f);
            grade.sharedProfile = p;
            bloom.active = Level > 0;
        }

        /// <summary>Steps down after two slow stretches in a row (a single one may be loading).</summary>
        void Update()
        {
            if (GameSettings.Graphics != 0 || learned == 0 || Time.timeScale < 0.9f || Time.unscaledDeltaTime > 0.25f) return;
            spent += Time.unscaledDeltaTime;
            if (++frames < 150) return;
            slow = spent / frames > 1f / 46f ? slow + 1 : 0;
            spent = 0f;
            frames = 0;
            if (slow < 2) return;
            slow = 0;
            Learn(learned - 1);
        }

        void OnDestroy()
        {
            if (instance == this) instance = null;
            if (grade != null && grade.sharedProfile != null) { if (Application.isPlaying) Destroy(grade.sharedProfile); else DestroyImmediate(grade.sharedProfile); }
        }
    }
}
