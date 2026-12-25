using System;
using System.Collections;
using System.IO;
using UnityEngine;

namespace SniperDuel.App
{
    /// <summary>
    /// QA helper for visual checks without a person at the keyboard. Launch a build with
    ///   -sdAutoplay &lt;seconds&gt; [-sdShots &lt;folder&gt;] [-sdShotEvery &lt;seconds&gt;] [-sdSpeed &lt;0.5..4&gt;] [-sdGraphics &lt;0 auto, 1 high, 2 low&gt;]
    /// It screenshots the menu, starts a practice match with the local side on autopilot, saves a screenshot
    /// at a fixed interval and on the results screen, then quits. Does nothing without -sdAutoplay.
    /// "-sdRanked" (development builds) plays for rewards instead, just before a level-up and a full crate, and opens it.
    /// </summary>
    public sealed class DevAutoplay : MonoBehaviour
    {
        /// <summary>"-sdHead": the autopilot goes for head shots, to look at the slow-motion moment.</summary>
        public static bool Heads { get; private set; }

        float duration;
        float every = 1.5f;
        bool menusOnly, ranked, nan;
        string map;
        string folder;
        int shot;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Init()
        {
            string[] args = Environment.GetCommandLineArgs();
            float seconds = -1f;
            string dir = null, map = null;
            float interval = 1.5f;
            for (int i = 0; i < args.Length - 1; i++)
            {
                if (args[i] == "-sdAutoplay") float.TryParse(args[i + 1], System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out seconds);
                if (args[i] == "-sdShots") dir = args[i + 1];
                if (args[i] == "-sdMap") map = args[i + 1];
                if (args[i] == "-sdGraphics" && int.TryParse(args[i + 1], out int look)) { GameSettings.Graphics = look; GraphicsQuality.Refresh(); }
                if (args[i] == "-sdSpeed" && float.TryParse(args[i + 1], System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out float speed)) Time.timeScale = Mathf.Clamp(speed, 0.5f, 4f);
                if (args[i] == "-sdShotEvery") float.TryParse(args[i + 1], System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out interval);
            }
            if (seconds <= 0f) return;
            Application.runInBackground = true; // several test runs side by side
            Heads = Array.IndexOf(args, "-sdHead") >= 0;
            var go = new GameObject("DevAutoplay");
            DontDestroyOnLoad(go);
            var auto = go.AddComponent<DevAutoplay>();
            auto.duration = seconds;
            auto.map = map;
            auto.menusOnly = Array.IndexOf(args, "-sdMenus") >= 0;
            auto.nan = Array.IndexOf(args, "-sdNan") >= 0;
            auto.ranked = Debug.isDebugBuild && Array.IndexOf(args, "-sdRanked") >= 0;
            auto.every = Mathf.Max(0.2f, interval);
            auto.folder = string.IsNullOrEmpty(dir) ? Path.Combine(Application.persistentDataPath, "autoplay") : dir;
            Directory.CreateDirectory(auto.folder);
            Debug.Log("[SniperDuel] Autoplay for " + seconds + "s, screenshots -> " + auto.folder);
        }

        IEnumerator Start()
        {
            yield return new WaitForSeconds(1.5f);
            var app = GameApp.Instance;
            // "-sdMap <id>": straight into a duel there, a strong bot on your side against a weak one.
            if (map == null && !ranked) foreach (UI.MenuShell.Page page in Enum.GetValues(typeof(UI.MenuShell.Page)))
            {
                app.Menu.Open(page);
                yield return new WaitForSecondsRealtime(0.9f);
                yield return Capture("menu_" + page);
                // Pages with tabs: look at the others too.
                foreach (var tabs in app.Menu.GetComponentsInChildren<UI.Tabs>())
                    for (int i = 1; i < tabs.Count; i++)
                    {
                        tabs.Select(i);
                        yield return new WaitForSecondsRealtime(1.3f);
                        yield return Capture($"menu_{page}_{i}");
                        if (page == UI.MenuShell.Page.Heroes)
                            foreach (string card in i == 1 ? new[] { "Arctic Ops", "Night Shift", "Ghillie" } : new[] { "Night Vision Helmet" })
                            {
                                foreach (var b in app.Menu.GetComponentsInChildren<UnityEngine.UI.Button>()) if (b.name == card) { b.onClick.Invoke(); break; }
                                yield return new WaitForSecondsRealtime(0.6f);
                                yield return Capture($"menu_{page}_{i}_try");
                            }
                        foreach (var inner in app.Menu.GetComponentsInChildren<UI.Tabs>())
                            for (int j = 1; inner != tabs && j < inner.Count; j++)
                            {
                                inner.Select(j);
                                yield return new WaitForSecondsRealtime(1.3f);
                                yield return Capture($"menu_{page}_{i}_{j}");
                            }
                    }
            }
            if (menusOnly) { Application.Quit(); yield break; }
            app.Menu.Open(UI.MenuShell.Page.Lobby);
            if (Heads && map != null) { app.Meta.FreshMap = map; map = null; app.StartPractice(); }
            else if (map != null) app.StartBotTest(Bot.BotProfile.For(1f, Bot.BotStyle.Steady), Bot.BotProfile.For(0f, Bot.BotStyle.Rusher), app.Meta.Profile.WeaponId, 7, map);
            else if (ranked)
            {
                var p = app.Meta.Profile;
                p.Xp = 960; // 40 short of level 6, which opens the Breaker
                p.CrateStars = 4;
                p.CrateMisses = Meta.Crates.GearSureAfter;
                p.FirstWinDay = 0;
                app.Play();
                yield return new WaitForSecondsRealtime(1f);
                yield return Capture("search");
                while (app.CurrentMatch == null) yield return null;
            }
            else app.StartPractice();
            yield return null;
            if (map == null && app.CurrentMatch != null) app.CurrentMatch.Autopilot = true;

            float end = Time.realtimeSinceStartup + duration;
            float next = Time.realtimeSinceStartup + every;
            while (Time.realtimeSinceStartup < end)
            {
                var m = app.CurrentMatch;
                if (map == null && m != null && !m.Autopilot) m.Autopilot = true;
                if (Gameplay.HeadshotCinema.Playing) { yield return Capture("headshot"); yield return new WaitForSecondsRealtime(0.08f); continue; }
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
                    if (!ranked) app.Meta.FreshMap = map; // shows the "new map" card
                    yield return new WaitForSeconds(1.5f);
                    yield return new WaitForSecondsRealtime(2.5f); // the menus animate in real time
                    yield return Capture("results");
                    if (ranked)
                        foreach (var (name, wait) in new[] { ("Crate", 0.8f), ("Open", 2.5f), ("Back", 0.8f) })
                        {
                            foreach (var b in FindObjectsByType<UnityEngine.UI.Button>(FindObjectsSortMode.None))
                                if (b.name == name && b.isActiveAndEnabled && b.GetComponentInParent<UI.CrateScreen>() != null == (name != "Crate") && (name != "Crate" || b.GetComponentInParent<UI.ResultScreen>() != null)) { b.onClick.Invoke(); break; }
                            yield return new WaitForSecondsRealtime(wait);
                            yield return Capture("crate_" + name);
                        }
                    break;
                }
                yield return null;
            }
            Debug.Log("[SniperDuel] Autoplay done, " + shot + " screenshots");
            Application.Quit();
        }

        // ---- "-sdNan": names what draws pixels that are not a number or absurdly bright. Bloom could turn one into a white ball.

        static int broken;

        /// <summary>First broken or absurdly bright pixel of the picture before any post-processing, or -1.</summary>
        static int Broken(Camera cam, RenderTexture rt, Texture2D copy)
        {
            var data = cam.GetComponent<UnityEngine.Rendering.Universal.UniversalAdditionalCameraData>();
            bool post = data.renderPostProcessing;
            data.renderPostProcessing = false;
            cam.targetTexture = rt;
            cam.Render();
            cam.targetTexture = null;
            data.renderPostProcessing = post;
            RenderTexture.active = rt;
            copy.ReadPixels(new Rect(0, 0, rt.width, rt.height), 0, 0, false);
            RenderTexture.active = null;
            var px = copy.GetRawTextureData<float>();
            for (int i = 0; i < px.Length; i++) if (!(Mathf.Abs(px[i]) < 200f)) return i / 4;
            return -1;
        }

        static void FindBroken(string where)
        {
            var cam = Camera.main;
            if (cam == null || broken > 12) return;
            var rt = RenderTexture.GetTemporary(Screen.width, Screen.height, 24, RenderTextureFormat.ARGBFloat);
            var copy = new Texture2D(rt.width, rt.height, TextureFormat.RGBAFloat, false, true);
            int at = Broken(cam, rt, copy);
            if (at >= 0)
            {
                broken++;
                var c = copy.GetPixel(at % rt.width, at / rt.width);
                string found = "?";
                foreach (var r in FindObjectsByType<Renderer>(FindObjectsSortMode.None))
                {
                    if (!r.enabled || !r.isVisible || r.forceRenderingOff) continue;
                    r.forceRenderingOff = true;
                    bool gone = Broken(cam, rt, copy) != at;
                    r.forceRenderingOff = false;
                    if (!gone) continue;
                    string path = r.name;
                    for (var t = r.transform.parent; t != null; t = t.parent) path = t.name + "/" + path;
                    found = path + " | " + string.Join(", ", Array.ConvertAll(r.sharedMaterials, m => m == null ? "-" : m.name + ":" + m.shader.name));
                    break;
                }
                Debug.Log($"[SniperDuel] broken pixel {where} ({at % rt.width}, {at / rt.width}) = {c}: {found}");
            }
            Destroy(copy);
            RenderTexture.ReleaseTemporary(rt);
        }

        IEnumerator Capture(string label)
        {
            yield return new WaitForEndOfFrame();
            if (nan) FindBroken(shot + "_" + label);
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
