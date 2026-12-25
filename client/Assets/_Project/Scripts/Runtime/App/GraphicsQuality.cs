using System;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace SniperDuel.App
{
    /// <summary>
    /// How much the phone can take. 2 = everything, 1 = a little less sharp, smaller mirror images, no mirrored water,
    /// 0 = no mirrors, no bloom, short hard shadows, simpler models. Buttons and text are always sharp.
    /// On "auto" it starts where the phone's memory suggests and steps down when duels don't run smoothly; what it learned is kept.
    /// </summary>
    public sealed class GraphicsQuality : MonoBehaviour
    {
        const string LearnedKey = "sd.graphicsLearned";
        static GraphicsQuality instance;
        static int learned = 2;

        struct Step { public float Scale, Shadows, Lod; public int Msaa; public LightShadows Edge; }
        static readonly Step[] steps =
        {
            new Step { Scale = 0.72f, Msaa = 2, Shadows = 26f, Lod = 0.6f, Edge = LightShadows.Hard },
            new Step { Scale = 0.86f, Msaa = 2, Shadows = 36f, Lod = 0.85f, Edge = LightShadows.Soft },
            new Step { Scale = 1f, Msaa = 4, Shadows = 45f, Lod = 1f, Edge = LightShadows.Soft },
        };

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
            learned = Mathf.Clamp(PlayerPrefs.GetInt(LearnedKey, Guess()), 0, 2);
            Instance(parent);
        }

        static GraphicsQuality Instance(Transform parent = null)
        {
            if (instance != null) return instance;
            var go = new GameObject("Graphics");
            if (parent != null) go.transform.SetParent(parent, false);
            instance = go.AddComponent<GraphicsQuality>();
            instance.Build();
            Pipeline();
            return instance;
        }

        /// <summary>After the player changed the setting. Auto starts over at full quality.</summary>
        public static void Refresh()
        {
            if (GameSettings.Graphics == 0) Learn(Guess()); else Apply();
        }

        /// <summary>First guess for a phone that hasn't played yet.</summary>
        static int Guess()
        {
            if (!Application.isMobilePlatform) return 2;
            int memory = SystemInfo.systemMemorySize; // MB; phones report a little less than printed on the box
            return memory < 3300 ? 0 : memory < 5200 ? 1 : 2;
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
            Pipeline();
            Changed?.Invoke();
        }

        static UniversalRenderPipelineAsset pipeline, before;
        static float lod;

        /// <summary>Works on a copy: the settings asset itself must not change while playing in the editor.</summary>
        static void Pipeline()
        {
            if (!Application.isPlaying) return;
            if (pipeline == null)
            {
                if (GraphicsSettings.currentRenderPipeline is not UniversalRenderPipelineAsset original) return;
                before = original;
                lod = QualitySettings.lodBias;
                pipeline = Instantiate(original);
                pipeline.name = original.name + " (running)";
                QualitySettings.renderPipeline = pipeline;
            }
            var s = steps[Level];
            // Very fine screens cost a lot and show no more than 1080 points across.
            float fine = Mathf.Min(1f, 1080f / Mathf.Max(1, Mathf.Min(Screen.width, Screen.height)));
            pipeline.renderScale = s.Scale * (Application.isMobilePlatform ? fine : 1f);
            pipeline.msaaSampleCount = s.Msaa;
            pipeline.shadowDistance = s.Shadows;
            QualitySettings.lodBias = lod * s.Lod;
            Sun();
        }

        /// <summary>Shadow edges as this phone can afford them. Called again when a scene brings its own sun.</summary>
        public static void Sun()
        {
            foreach (var l in FindObjectsByType<Light>(FindObjectsSortMode.None))
                if (l.type == LightType.Directional && l.shadows != LightShadows.None) l.shadows = steps[Level].Edge;
        }

        // ---- how smoothly a duel ran

        static int measured;
        static float measuredTime, slowest;
        static readonly float[] recent = new float[30];

        public static void StartMeasuring() { measured = 0; measuredTime = slowest = 0f; }

        /// <summary>Average frames per second since StartMeasuring, and of the worst half second.</summary>
        public static (int average, int worst) Measured() =>
            measured < recent.Length ? (0, 0) : (Mathf.RoundToInt(measured / measuredTime), Mathf.RoundToInt(recent.Length / Mathf.Max(0.001f, slowest)));

        static void Measure(float dt)
        {
            if (dt > 0.25f) return; // loading, or the game was in the background
            recent[measured++ % recent.Length] = dt;
            measuredTime += dt;
            if (measured < 90 || measured % 10 != 0) return; // the first moments build the arena
            float sum = 0f;
            foreach (float t in recent) sum += t;
            slowest = Mathf.Max(slowest, sum);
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
            Measure(Time.unscaledDeltaTime);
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
            if (instance == this)
            {
                instance = null;
                if (pipeline != null)
                {
                    QualitySettings.renderPipeline = before;
                    QualitySettings.lodBias = lod;
                    if (Application.isPlaying) Destroy(pipeline); else DestroyImmediate(pipeline);
                    pipeline = null;
                }
            }
            if (grade != null && grade.sharedProfile != null) { if (Application.isPlaying) Destroy(grade.sharedProfile); else DestroyImmediate(grade.sharedProfile); }
        }
    }
}
