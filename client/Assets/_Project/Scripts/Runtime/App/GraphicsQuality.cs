using System;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace SniperDuel.App
{
    /// <summary>
    /// How much the phone can take. 2 = everything, 1 = a little less sharp, smaller mirror images, no mirrored water,
    /// 0 = no mirrors, no bloom, short hard shadows, simpler models. Buttons and text are always sharp.
    /// When frames take too long the 3D picture first gets a little less sharp, on any setting; on "auto" the steps follow.
    /// On "auto" it starts where the phone's memory suggests and steps down when duels don't run smoothly; what it learned is kept.
    /// </summary>
    public sealed class GraphicsQuality : MonoBehaviour
    {
        const string LearnedKey = "sd.graphicsLearned", SharpKey = "sd.graphicsSharp";
        const float LeastSharp = 0.7f;
        static float sharp = 1f;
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
            sharp = Mathf.Clamp(PlayerPrefs.GetFloat(SharpKey, 1f) + 0.1f, LeastSharp, 1f); // the phone may have been warm last time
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
            SetSharp(1f);
            if (GameSettings.Graphics == 0) Learn(Guess()); else Apply();
        }

        /// <summary>First guess for a phone that hasn't played yet.</summary>
        static int Guess()
        {
            if (!Application.isMobilePlatform) return 2;
            int memory = SystemInfo.systemMemorySize; // MB; phones report a little less than printed on the box
            return memory < 3300 ? 0 : memory < 5200 ? 1 : 2;
        }

        static void SetSharp(float value)
        {
            sharp = Mathf.Clamp(value, LeastSharp, 1f);
            PlayerPrefs.SetFloat(SharpKey, sharp);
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

        /// <summary>For SpeedTest: keeps everything as it is, at full sharpness, and gives access to it.</summary>
        internal static UniversalRenderPipelineAsset Hold()
        {
            hold = true;
            sharp = 1f; // not saved
            Pipeline();
            return pipeline;
        }
        static bool hold;
        internal static Bloom Glow => instance.bloom;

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
            pipeline.renderScale = s.Scale * (Application.isMobilePlatform ? fine * sharp : 1f);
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

        static double cpuAll, gpuAll;
        static int timedAll;

        public static void StartMeasuring() { measured = timedAll = 0; measuredTime = slowest = 0f; cpuAll = gpuAll = 0; }

        /// <summary>Milliseconds a frame kept the processor and the graphics chip busy (0 = the phone doesn't tell), and how sharp the picture is.</summary>
        public static (double cpu, double gpu, float sharp) Load() =>
            (timedAll > 0 ? Math.Round(cpuAll / timedAll, 1) : 0, timedAll > 0 ? Math.Round(gpuAll / timedAll, 1) : 0, sharp);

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
            // The sun on goggles, eyes or a bullet makes single pixels hundreds of times brighter than white. Unlimited,
            // one of them becomes a white ball as large as a head.
            bloom.clamp.Override(5f);
            bloom.intensity.Override(0.5f);
            bloom.highQualityFiltering.Override(false);
            bloom.maxIterations.Override(5);
            var v = p.Add<Vignette>();
            v.intensity.Override(0.2f);
            v.smoothness.Override(0.55f);
            grade.sharedProfile = p;
            bloom.active = Level > 0;
        }

        readonly FrameTiming[] timing = new FrameTiming[1];
        double cpu, gpu;
        int timed;

        void Update()
        {
            Measure(Time.unscaledDeltaTime);
            FrameTimingManager.CaptureFrameTimings();
            if (FrameTimingManager.GetLatestTimings(1, timing) > 0 && timing[0].cpuFrameTime < 250)
            {
                double busy = Math.Max(timing[0].cpuMainThreadFrameTime - timing[0].cpuMainThreadPresentWaitTime, timing[0].cpuRenderThreadFrameTime);
                cpu += busy;
                gpu += timing[0].gpuFrameTime;
                timed++;
                cpuAll += busy;
                gpuAll += timing[0].gpuFrameTime;
                timedAll++;
            }
            if (hold || Time.timeScale < 0.9f || Time.unscaledDeltaTime > 0.25f) return;
            spent += Time.unscaledDeltaTime;
            if (++frames < 75) return;
            Judge(spent / frames * 1000f, timed > 0 ? cpu / timed : 0, timed > 0 ? gpu / timed : 0);
            spent = 0f;
            frames = timed = 0;
            cpu = gpu = 0;
        }

        /// <summary>Makes the picture lighter after two slow stretches in a row (a single one may be loading).</summary>
        void Judge(float ms, double cpuMs, double gpuMs)
        {
            // Nothing is busy, yet frames are slow: the phone limits itself to save power, and a plainer picture would not help.
            bool capped = cpuMs > 0 && gpuMs > 0 && cpuMs < 9 && gpuMs < 9;
            slow = ms > 1000f / 52f && !capped ? slow + 1 : 0;
            if (slow < 2) return;
            slow = 0;
            bool pixelsMatter = gpuMs <= 0 || gpuMs > cpuMs * 0.8;
            if (Application.isMobilePlatform && pixelsMatter && sharp > LeastSharp + 0.01f)
            {
                SetSharp(sharp - (ms > 24f ? 0.2f : 0.1f));
                Pipeline();
            }
            else if (GameSettings.Graphics == 0 && learned > 0)
            {
                SetSharp(1f);
                Learn(learned - 1);
            }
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
