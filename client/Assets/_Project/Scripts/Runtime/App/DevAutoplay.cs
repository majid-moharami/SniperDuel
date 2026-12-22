using System;
using System.Collections;
using System.IO;
using UnityEngine;

namespace SniperDuel.App
{
    /// <summary>
    /// QA helper for visual checks without a person at the keyboard. Launch a build with
    ///   -sdAutoplay &lt;seconds&gt; [-sdShots &lt;folder&gt;] [-sdShotEvery &lt;seconds&gt;] [-sdSpeed &lt;0.5..4&gt;]
    /// It screenshots the menu, starts a practice match with the local side on autopilot, saves a screenshot
    /// at a fixed interval and on the results screen, then quits. Does nothing without -sdAutoplay.
    /// </summary>
    public sealed class DevAutoplay : MonoBehaviour
    {
        float duration;
        float every = 1.5f;
        string folder;
        int shot;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Init()
        {
            string[] args = Environment.GetCommandLineArgs();
            float seconds = -1f;
            string dir = null;
            float interval = 1.5f;
            for (int i = 0; i < args.Length - 1; i++)
            {
                if (args[i] == "-sdAutoplay") float.TryParse(args[i + 1], System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out seconds);
                if (args[i] == "-sdShots") dir = args[i + 1];
                if (args[i] == "-sdSpeed" && float.TryParse(args[i + 1], System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out float speed)) Time.timeScale = Mathf.Clamp(speed, 0.5f, 4f);
                if (args[i] == "-sdShotEvery") float.TryParse(args[i + 1], System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out interval);
            }
            if (seconds <= 0f) return;
            var go = new GameObject("DevAutoplay");
            DontDestroyOnLoad(go);
            var auto = go.AddComponent<DevAutoplay>();
            auto.duration = seconds;
            auto.every = Mathf.Max(0.2f, interval);
            auto.folder = string.IsNullOrEmpty(dir) ? Path.Combine(Application.persistentDataPath, "autoplay") : dir;
            Directory.CreateDirectory(auto.folder);
            Debug.Log("[SniperDuel] Autoplay for " + seconds + "s, screenshots -> " + auto.folder);
        }

        IEnumerator Start()
        {
            yield return new WaitForSeconds(1.5f);
            var app = GameApp.Instance;
            foreach (UI.MenuShell.Page page in Enum.GetValues(typeof(UI.MenuShell.Page)))
            {
                app.Menu.Open(page);
                yield return new WaitForSeconds(1.2f);
                yield return Capture("menu_" + page);
            }
            app.Menu.Open(UI.MenuShell.Page.Lobby);
            app.StartPractice();
            yield return null;
            if (app.CurrentMatch != null) app.CurrentMatch.Autopilot = true;

            float end = Time.realtimeSinceStartup + duration;
            float next = Time.realtimeSinceStartup + every;
            while (Time.realtimeSinceStartup < end)
            {
                var m = app.CurrentMatch;
                if (m != null && !m.Autopilot) m.Autopilot = true;
                if (Time.realtimeSinceStartup >= next)
                {
                    next += every;
                    string state = m != null && m.Last != null ? m.Last.State + "_r" + m.Last.Round : "nomatch";
                    yield return Capture(state);
                }
                if (m != null && m.Last != null && m.Last.State == Protocol.MatchStates.MatchEnd)
                {
                    yield return new WaitForSeconds(1.4f);
                    yield return Capture("knockout");
                    yield return new WaitForSeconds(3f);
                    yield return Capture("results");
                    break;
                }
                yield return null;
            }
            Debug.Log("[SniperDuel] Autoplay done, " + shot + " screenshots");
            Application.Quit();
        }

        IEnumerator Capture(string label)
        {
            yield return new WaitForEndOfFrame();
            string path = Path.Combine(folder, $"{shot++:000}_{label}.png");
            var tex = ScreenCapture.CaptureScreenshotAsTexture();
            File.WriteAllBytes(path, tex.EncodeToPNG());
            Destroy(tex);
            var cam = Camera.main;
            var sb = new System.Text.StringBuilder($"[SniperDuel] shot {Path.GetFileName(path)} cam={(cam != null ? cam.transform.position.ToString("F1") : "none")}");
            foreach (var a in FindObjectsByType<Gameplay.CharacterAvatar>(FindObjectsSortMode.None))
            {
                int visible = 0;
                foreach (var r in a.GetComponentsInChildren<Renderer>(false)) if (r.enabled && r.isVisible) visible++;
                sb.Append($" | {a.name} pos={a.transform.position.ToString("F1")} visibleRenderers={visible}");
            }
            Debug.Log(sb.ToString());
        }
    }
}
