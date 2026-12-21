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
            var operatorDef = Asset<CharacterDefinition>($"{ContentDir}/Character_Operator.asset", c =>
            {
                c.id = "operator";
                c.displayName = "Operator";
                c.skins = new List<SkinDefinition> { new SkinDefinition { id = "default", displayName = "Default", tint = new Color(0.25f, 0.55f, 0.9f) } };
            });
            var rivalDef = Asset<CharacterDefinition>($"{ContentDir}/Character_Rival.asset", c =>
            {
                c.id = "rival";
                c.displayName = "Rival";
                c.skins = new List<SkinDefinition> { new SkinDefinition { id = "default", displayName = "Default", tint = new Color(0.85f, 0.35f, 0.2f) } };
            });
            var scout = Asset<WeaponDefinition>($"{ContentDir}/Weapon_Scout.asset", w => { w.id = "rifle_scout"; w.displayName = "Scout"; });
            var breaker = Asset<WeaponDefinition>($"{ContentDir}/Weapon_Breaker.asset", w => { w.id = "rifle_breaker"; w.displayName = "Breaker"; w.tracerColor = new Color(1f, 0.5f, 0.2f); });
            var hawk = Asset<WeaponDefinition>($"{ContentDir}/Weapon_Hawk.asset", w => { w.id = "rifle_hawk"; w.displayName = "Hawk"; w.tracerColor = new Color(0.5f, 0.9f, 1f); });

            var content = Asset<GameContent>($"{ResourcesDir}/GameContent.asset", g => { });
            if (content.characters.Count == 0) content.characters.AddRange(new[] { operatorDef, rivalDef });
            if (content.weapons.Count == 0) content.weapons.AddRange(new[] { scout, breaker, hawk });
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
            PlayerSettings.bundleVersion = "0.1.0";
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

        [MenuItem("Sniper Duel/Build Android APK (Development)", priority = 20)]
        public static void BuildAndroidDev()
        {
            Setup();
            Directory.CreateDirectory("Builds/Android");
            var options = new BuildPlayerOptions
            {
                scenes = new[] { ScenePath },
                locationPathName = "Builds/Android/SniperDuel-dev.apk",
                target = BuildTarget.Android,
                options = BuildOptions.Development,
            };
            var report = BuildPipeline.BuildPlayer(options);
            Debug.Log($"[SniperDuel] Android build: {report.summary.result}, {report.summary.totalSize / (1024 * 1024)} MB -> {options.locationPathName}");
        }

        [MenuItem("Sniper Duel/Open Main Scene", priority = 40)]
        public static void OpenMain()
        {
            if (File.Exists(ScenePath)) EditorSceneManager.OpenScene(ScenePath);
        }
    }
}
