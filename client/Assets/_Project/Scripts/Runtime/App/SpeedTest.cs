using System;
using System.Collections;
using System.IO;
using SniperDuel.Arena;
using SniperDuel.Bot;
using SniperDuel.Gameplay;
using UnityEngine;
using UnityEngine.Rendering.Universal;

namespace SniperDuel.App
{
    /// <summary>
    /// What each effect costs on a real phone. Stops a bot duel, switches one thing off at a time and writes how long the
    /// graphics chip worked on a frame to speedtest.txt next to events.jsonl. Changes no setting and gives no rewards. Start it with
    ///   adb shell am start -S -n com.moharami.sniperduel/com.unity3d.player.UnityPlayerGameActivity --es sdSpeedTest farm
    /// (or "-sdSpeedTest farm" on a PC). It takes about two minutes and closes the game.
    /// </summary>
    public sealed class SpeedTest : MonoBehaviour
    {
        string map;
        readonly FrameTiming[] timing = new FrameTiming[1];
        StreamWriter file;
        double last;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Init()
        {
            string wanted = null;
#if UNITY_ANDROID && !UNITY_EDITOR
            using (var player = new AndroidJavaClass("com.unity3d.player.UnityPlayer"))
            using (var activity = player.GetStatic<AndroidJavaObject>("currentActivity"))
            using (var intent = activity.Call<AndroidJavaObject>("getIntent"))
                wanted = intent?.Call<string>("getStringExtra", "sdSpeedTest");
#else
            var args = Environment.GetCommandLineArgs();
            int at = Array.IndexOf(args, "-sdSpeedTest");
            if (at >= 0 && at + 1 < args.Length) wanted = args[at + 1];
#endif
            if (string.IsNullOrEmpty(wanted)) return;
            var go = new GameObject("SpeedTest");
            DontDestroyOnLoad(go);
            go.AddComponent<SpeedTest>().map = wanted;
        }

        IEnumerator Duel(string where)
        {
            Time.timeScale = 1f;
            GameApp.Instance.StartBotTest(BotProfile.For(1f, BotStyle.Steady), BotProfile.For(0f, BotStyle.Rusher), "rifle_scout", 7, where);
            yield return new WaitForSecondsRealtime(6.5f); // past the versus screen, behind cover
            Time.timeScale = 0f;
        }

        IEnumerator Measure(string what)
        {
            yield return new WaitForSecondsRealtime(0.4f);
            double gpu = 0, cpu = 0;
            int n = 0, frames = 0;
            float start = Time.realtimeSinceStartup;
            while (Time.realtimeSinceStartup - start < 1.4f)
            {
                yield return null;
                frames++;
                FrameTimingManager.CaptureFrameTimings();
                if (FrameTimingManager.GetLatestTimings(1, timing) == 0 || timing[0].gpuFrameTime <= 0) continue;
                gpu += timing[0].gpuFrameTime;
                cpu += Math.Max(timing[0].cpuMainThreadFrameTime - timing[0].cpuMainThreadPresentWaitTime, timing[0].cpuRenderThreadFrameTime);
                n++;
            }
            last = n > 0 ? gpu / n : 0;
            file.WriteLine(FormattableString.Invariant($"{what,-22} gpu {last,6:0.0} ms   cpu {(n > 0 ? cpu / n : 0),5:0.0} ms   fps {frames / (Time.realtimeSinceStartup - start),4:0}"));
            file.Flush();
        }

        IEnumerator Without(string what, Action off, Action on)
        {
            off();
            yield return Measure(what);
            on();
        }

        IEnumerator Start()
        {
            yield return new WaitForSecondsRealtime(2f);
            file = new StreamWriter(Path.Combine(Application.persistentDataPath, "speedtest.txt"));
            var p = GraphicsQuality.Hold();
            var cam = Camera.main;
            var data = cam.GetUniversalAdditionalCameraData();
            file.WriteLine($"{SystemInfo.deviceModel}, {SystemInfo.graphicsDeviceName}, {Screen.width}x{Screen.height}, quality {GraphicsQuality.Level}, scale {p.renderScale}, map {map}");

            yield return Duel(map);
            yield return Measure("everything");
            float scale = p.renderScale;
            yield return Without("sharpness 70%", () => p.renderScale = scale * 0.7f, () => p.renderScale = scale);
            yield return Without("msaa 2", () => p.msaaSampleCount = 2, () => p.msaaSampleCount = 4);
            yield return Without("msaa off", () => p.msaaSampleCount = 1, () => p.msaaSampleCount = 4);
            yield return Without("no hdr", () => p.supportsHDR = false, () => p.supportsHDR = true);
            yield return Measure("everything");
            var mirrors = FindObjectsByType<PlanarReflection>(FindObjectsSortMode.None);
            yield return Without("no mirrors", () => { foreach (var m in mirrors) m.enabled = false; }, () => { foreach (var m in mirrors) m.enabled = true; });
            yield return Without("no bloom", () => GraphicsQuality.Glow.active = false, () => GraphicsQuality.Glow.active = true);
            yield return Without("no post effects", () => data.renderPostProcessing = false, () => data.renderPostProcessing = true);
            int lights = p.maxAdditionalLightsCount;
            yield return Without("no lamps", () => p.maxAdditionalLightsCount = 0, () => p.maxAdditionalLightsCount = lights);
            yield return Measure("everything");
            Light sun = null;
            foreach (var l in FindObjectsByType<Light>(FindObjectsSortMode.None)) if (l.type == LightType.Directional && l.shadows != LightShadows.None) sun = l;
            if (sun != null)
            {
                var edge = sun.shadows;
                yield return Without("hard shadows", () => sun.shadows = LightShadows.Hard, () => sun.shadows = edge);
                yield return Without("no shadows", () => sun.shadows = LightShadows.None, () => sun.shadows = edge);
            }
            yield return Without("no sky", () => cam.clearFlags = CameraClearFlags.SolidColor, () => cam.clearFlags = CameraClearFlags.Skybox);
            yield return Measure("everything");
            foreach (string shader in new[] { "SniperDuel/Ground", "SniperDuel/Kit", "SniperDuel/Cover", "SniperDuel/Water", "SniperDuel/Lava", "SniperDuel/Skyline", "SniperDuel/Puff", "Universal Render Pipeline/Lit" })
            {
                var some = Array.FindAll(FindObjectsByType<Renderer>(FindObjectsSortMode.None), r => r.enabled && r.sharedMaterial != null && r.sharedMaterial.shader.name == shader);
                if (some.Length == 0) continue;
                yield return Without("without " + shader.Substring(shader.LastIndexOf('/') + 1), () => { foreach (var r in some) r.forceRenderingOff = true; }, () => { foreach (var r in some) if (r != null) r.forceRenderingOff = false; });
            }
            yield return Measure("everything");
            foreach (var info in ArenaLayouts.Infos)
            {
                yield return Duel(info.Id);
                yield return Measure("map " + info.Id);
            }
            file.WriteLine("done");
            file.Dispose();
            Time.timeScale = 1f;
            Application.Quit();
        }
    }
}
