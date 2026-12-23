using System.Collections.Generic;
using System.IO;
using SniperDuel.App;
using SniperDuel.Content;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace SniperDuel.EditorTools
{
    /// <summary>
    /// One-click project setup: URP pipeline, placeholder materials, content assets, main scene, build settings
    /// and Android player settings. Safe to re-run: existing assets are kept (your art assignments survive).
    /// </summary>
    public static class ProjectSetup
    {
        const string Root = "Assets/_Project";
        const string SettingsDir = Root + "/Settings";
        const string MaterialsDir = Root + "/Materials";
        const string ContentDir = Root + "/Content";
        const string ResourcesDir = Root + "/Resources";
        const string ScenePath = Root + "/Scenes/Main.unity";

        [MenuItem("Sniper Duel/Setup Project", priority = 0)]
        public static void Setup()
        {
            EnsureDir(SettingsDir);
            EnsureDir(MaterialsDir);
            EnsureDir(ContentDir);
            EnsureDir(ResourcesDir);
            EnsureDir(Root + "/Scenes");

            EnsureUrp();
            var mats = EnsureMaterials();
            var content = EnsureContent(mats);
            EnsureNakamaSettings();
            ArtBuilder.EnsureArt(content);
            EnsureScene();
            ConfigurePlayer();
            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            Debug.Log("[SniperDuel] Project setup complete. Open Assets/_Project/Scenes/Main.unity and press Play.");
            Selection.activeObject = content;
        }

        /// <summary>Batch entry point: Unity -batchmode -quit -executeMethod SniperDuel.EditorTools.ProjectSetup.RunBatch</summary>
        public static void RunBatch() => Setup();

        static void EnsureDir(string path)
        {
            if (!AssetDatabase.IsValidFolder(path))
            {
                Directory.CreateDirectory(path);
                AssetDatabase.Refresh();
            }
        }

        // ------------------------------------------------------------------ URP

        static void EnsureUrp()
        {
            const string assetPath = SettingsDir + "/URP_Mobile.asset";
            const string rendererPath = SettingsDir + "/URP_Mobile_Renderer.asset";
            var urp = AssetDatabase.LoadAssetAtPath<UniversalRenderPipelineAsset>(assetPath);
            if (urp == null)
            {
                var renderer = AssetDatabase.LoadAssetAtPath<UniversalRendererData>(rendererPath);
                if (renderer == null)
                {
                    renderer = ScriptableObject.CreateInstance<UniversalRendererData>();
                    AssetDatabase.CreateAsset(renderer, rendererPath);
                }
                urp = UniversalRenderPipelineAsset.Create(renderer);
                urp.renderScale = 1f;
                urp.msaaSampleCount = 2;
                urp.shadowDistance = 45f;
                urp.supportsHDR = false; // mobile friendly
                AssetDatabase.CreateAsset(urp, assetPath);
            }
            GraphicsSettings.defaultRenderPipeline = urp;
            int current = QualitySettings.GetQualityLevel();
            for (int i = 0; i < QualitySettings.names.Length; i++)
            {
                QualitySettings.SetQualityLevel(i, false);
                QualitySettings.renderPipeline = urp;
            }
            QualitySettings.SetQualityLevel(current, false);
        }

        // ------------------------------------------------------------------ materials

        sealed class Mats
        {
            public Material Ground, Wall, Chunk, Debris, Barrel, Placeholder, Fx;
        }

        static Mats EnsureMaterials()
        {
            return new Mats
            {
                Ground = Mat("M_Ground", "Universal Render Pipeline/Lit", new Color(0.36f, 0.42f, 0.3f)),
                Wall = Mat("M_Wall", "Universal Render Pipeline/Lit", new Color(0.66f, 0.62f, 0.55f)),
                Chunk = Mat("M_WallChunk", "Universal Render Pipeline/Lit", new Color(0.6f, 0.56f, 0.5f)),
                Debris = Mat("M_Debris", "Universal Render Pipeline/Lit", new Color(0.55f, 0.52f, 0.47f)),
                Barrel = Mat("M_Barrel", "Universal Render Pipeline/Lit", new Color(0.75f, 0.12f, 0.08f)),
                Placeholder = Mat("M_Placeholder", "Universal Render Pipeline/Lit", Color.white),
                Fx = Mat("M_Fx", "Universal Render Pipeline/Particles/Unlit", Color.white),
            };
        }

        static Material Mat(string name, string shaderName, Color color)
        {
            string path = $"{MaterialsDir}/{name}.mat";
            var m = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (m != null) return m;
            var shader = Shader.Find(shaderName) ?? Shader.Find("Universal Render Pipeline/Lit");
            m = new Material(shader) { name = name };
            MaterialFactory.SetColor(m, color);
            if (m.HasProperty("_Smoothness")) m.SetFloat("_Smoothness", 0.15f);
            AssetDatabase.CreateAsset(m, path);
            return m;
        }

        // ------------------------------------------------------------------ content

        static GameContent EnsureContent(Mats mats)
        {
            var body = Asset<CharacterDefinition>($"{ContentDir}/Character_Body.asset", c => { });
            var scout = Asset<WeaponDefinition>($"{ContentDir}/Weapon_Scout.asset", w => { w.id = "rifle_scout"; w.displayName = "Scout"; });
            var breaker = Asset<WeaponDefinition>($"{ContentDir}/Weapon_Breaker.asset", w => { w.id = "rifle_breaker"; w.displayName = "Breaker"; });
            var hawk = Asset<WeaponDefinition>($"{ContentDir}/Weapon_Hawk.asset", w => { w.id = "rifle_hawk"; w.displayName = "Hawk"; });
            var viper = Asset<WeaponDefinition>($"{ContentDir}/Weapon_Viper.asset", w => { w.id = "rifle_viper"; w.displayName = "Viper"; });
            var longbow = Asset<WeaponDefinition>($"{ContentDir}/Weapon_Longbow.asset", w => { w.id = "rifle_longbow"; w.displayName = "Longbow"; });
            var arc = Asset<WeaponDefinition>($"{ContentDir}/Weapon_Arc.asset", w => { w.id = "rifle_arc"; w.displayName = "Arc"; });
            Describe(viper, "Compact carbine. Five quick shots to search with.", "shot_viper", new Color(0.7f, 1f, 0.4f));
            Describe(longbow, "Old walnut hunting rifle. Two shots, both hurt.", "shot_longbow", new Color(1f, 0.8f, 0.5f));
            Describe(arc, "Rail gun. Goes through cover without losing power.", "shot_arc", new Color(0.45f, 0.8f, 1f));
            Describe(scout, "Balanced and dependable. A clean head shot takes 80.", "shot_scout", new Color(1f, 0.85f, 0.4f));
            Describe(breaker, "Heavy rounds tear big holes in cover.", "shot_breaker", new Color(1f, 0.5f, 0.2f));
            Describe(hawk, "Long scope, small holes, brutal head shots.", "shot_hawk", new Color(0.5f, 0.9f, 1f));

            var content = Asset<GameContent>($"{ResourcesDir}/GameContent.asset", g => { });
            content.body = body;
            foreach (var w in new[] { scout, viper, breaker, hawk, longbow, arc }) if (!content.weapons.Contains(w)) content.weapons.Add(w);
            if (content.groundMaterial == null) content.groundMaterial = mats.Ground;
            if (content.wallMaterial == null) content.wallMaterial = mats.Wall;
            if (content.chunkMaterial == null) content.chunkMaterial = mats.Chunk;
            if (content.debrisMaterial == null) content.debrisMaterial = mats.Debris;
            if (content.barrelMaterial == null) content.barrelMaterial = mats.Barrel;
            if (content.placeholderMaterial == null) content.placeholderMaterial = mats.Placeholder;
            if (content.fxMaterial == null) content.fxMaterial = mats.Fx;
            EditorUtility.SetDirty(content);
            return content;
        }

        static void Describe(WeaponDefinition w, string text, string sound, Color tracer)
        {
            w.description = text;
            w.fireSound = sound;
            w.tracerColor = tracer;
            EditorUtility.SetDirty(w);
        }

        static void EnsureNakamaSettings() => Asset<NakamaSettings>($"{ResourcesDir}/NakamaSettings.asset", s => { });

        static T Asset<T>(string path, System.Action<T> init) where T : ScriptableObject
        {
            var a = AssetDatabase.LoadAssetAtPath<T>(path);
            if (a != null) return a;
            a = ScriptableObject.CreateInstance<T>();
            init(a);
            AssetDatabase.CreateAsset(a, path);
            return a;
        }

        // ------------------------------------------------------------------ scene

        static void EnsureScene()
        {
            if (!File.Exists(ScenePath))
            {
                var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
                var camGo = new GameObject("Main Camera") { tag = "MainCamera" };
                var cam = camGo.AddComponent<Camera>();
                cam.clearFlags = CameraClearFlags.SolidColor;
                cam.backgroundColor = new Color(0.55f, 0.7f, 0.85f);
                camGo.AddComponent<AudioListener>();
                camGo.AddComponent<UniversalAdditionalCameraData>();
                camGo.transform.SetPositionAndRotation(new Vector3(0f, 3f, -21f), Quaternion.Euler(10f, 0f, 0f));

                var sun = new GameObject("Sun");
                var light = sun.AddComponent<Light>();
                light.type = LightType.Directional;
                light.intensity = 1.2f;
                light.shadows = LightShadows.Soft;
                sun.transform.rotation = Quaternion.Euler(48f, -35f, 0f);

                new GameObject("GameApp").AddComponent<GameApp>();
                EditorSceneManager.SaveScene(scene, ScenePath);
            }
            EditorBuildSettings.scenes = new[] { new EditorBuildSettingsScene(ScenePath, true) };
        }

        // ------------------------------------------------------------------ player settings

        static void ConfigurePlayer()
        {
            PlayerSettings.companyName = "Moharami";
            PlayerSettings.productName = "Sniper Duel";
            PlayerSettings.SetApplicationIdentifier(NamedBuildTarget.Android, "com.moharami.sniperduel");
            PlayerSettings.SetApplicationIdentifier(NamedBuildTarget.iOS, "com.moharami.sniperduel");
            PlayerSettings.bundleVersion = "0.2.0";
            PlayerSettings.colorSpace = ColorSpace.Linear;
            PlayerSettings.defaultInterfaceOrientation = UIOrientation.Portrait;
            PlayerSettings.SetScriptingBackend(NamedBuildTarget.Android, ScriptingImplementation.IL2CPP);
            PlayerSettings.Android.targetArchitectures = AndroidArchitecture.ARM64;
            PlayerSettings.Android.minSdkVersion = AndroidSdkVersions.AndroidApiLevel26;
            // Local Nakama runs on plain http during development. Switch to https + a real domain for release.
            PlayerSettings.insecureHttpOption = InsecureHttpOption.AlwaysAllowed;

            // Enable both input backends so imported asset-store content using the legacy API keeps working.
            var ps = AssetDatabase.LoadAllAssetsAtPath("ProjectSettings/ProjectSettings.asset");
            if (ps != null && ps.Length > 0)
            {
                var so = new SerializedObject(ps[0]);
                var prop = so.FindProperty("activeInputHandler");
                if (prop != null) { prop.intValue = 2; so.ApplyModifiedProperties(); }
            }
        }

        // ------------------------------------------------------------------ build

        /// <summary>The APK to hand to players for testing: full speed, no profiler. Signed with the debug key, so not for the store.</summary>
        [MenuItem("Sniper Duel/Build Android APK", priority = 19)]
        public static void BuildAndroid() => BuildApk("SniperDuel.apk", BuildOptions.None);

        [MenuItem("Sniper Duel/Build Android APK (Development)", priority = 20)]
        public static void BuildAndroidDev() => BuildApk("SniperDuel-dev.apk", BuildOptions.Development);

        static void BuildApk(string file, BuildOptions options)
        {
            Setup();
            Directory.CreateDirectory("Builds/Android");
            Build(new BuildPlayerOptions
            {
                scenes = new[] { ScenePath },
                locationPathName = "Builds/Android/" + file,
                target = BuildTarget.Android,
                options = options,
            }, "Android");
        }

        /// <summary>Windows dev player, used for visual QA with -sdAutoplay (see DevAutoplay).</summary>
        [MenuItem("Sniper Duel/Build Windows Player (Development)", priority = 21)]
        public static void BuildWindowsDev()
        {
            Setup();
            Directory.CreateDirectory("Builds/Windows");
            Build(new BuildPlayerOptions
            {
                scenes = new[] { ScenePath },
                locationPathName = "Builds/Windows/SniperDuel.exe",
                target = BuildTarget.StandaloneWindows64,
                options = BuildOptions.Development,
            }, "Windows");
        }

        static void Build(BuildPlayerOptions options, string label)
        {
            var report = BuildPipeline.BuildPlayer(options);
            var s = report.summary;
            Debug.Log($"[SniperDuel] {label} build: {s.result}, {s.totalErrors} errors, {s.totalSize / (1024 * 1024)} MB in {s.totalTime.TotalSeconds:0}s -> {options.locationPathName}");
            if (Application.isBatchMode) EditorApplication.Exit(s.result == UnityEditor.Build.Reporting.BuildResult.Succeeded ? 0 : 1);
        }

        [MenuItem("Sniper Duel/Open Main Scene", priority = 40)]
        public static void OpenMain()
        {
            if (File.Exists(ScenePath)) EditorSceneManager.OpenScene(ScenePath);
        }
    }
}
