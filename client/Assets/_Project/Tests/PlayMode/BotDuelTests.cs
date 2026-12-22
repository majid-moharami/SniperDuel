using System.Collections;
using NUnit.Framework;
using SniperDuel.App;
using SniperDuel.Bot;
using SniperDuel.Protocol;
using UnityEngine;
using UnityEngine.TestTools;

namespace SniperDuel.Tests
{
    /// <summary>Bots playing bots through the real rules, walls and physics.</summary>
    public class BotDuelTests
    {
        sealed class Tally { public int Duels, LocalWins, Draws, Rounds, Shots, Hits, Frames; public float Seconds; public readonly System.Collections.Generic.SortedDictionary<string, int> Types = new System.Collections.Generic.SortedDictionary<string, int>(); }

        static IEnumerator PlayDuels(int duels, System.Func<int, BotProfile> local, System.Func<int, BotProfile> rival, Tally t)
        {
            var app = GameApp.Instance != null ? GameApp.Instance : new GameObject("GameApp").AddComponent<GameApp>();
            yield return null;
            Application.targetFrameRate = -1; // small time steps even when sped up
            QualitySettings.vSyncCount = 0;
            Time.timeScale = 30f;
            for (int i = 0; i < duels; i++)
            {
                app.StartBotTest(local(i), rival(i), "rifle_scout", 1000 + i);
                var auth = app.OfflineHost.Authority;
                MatchOverMsg over = null;
                app.CurrentMatch.Session.MatchOver += m => over = m;
                app.CurrentMatch.Session.ShotResult += r => { if (r.Valid) t.Types[r.HitType] = t.Types.TryGetValue(r.HitType, out var n) ? n + 1 : 1; };
                float start = Time.time, guard = Time.realtimeSinceStartup + 60f;
                while (over == null && Time.realtimeSinceStartup < guard) { t.Frames++; yield return null; }
                Assert.IsNotNull(over, "a duel must end");
                t.Duels++;
                t.Seconds += Time.time - start;
                t.Rounds += auth.Round;
                if (over.WinnerId == "local") t.LocalWins++;
                else if (string.IsNullOrEmpty(over.WinnerId)) t.Draws++;
                foreach (var r in over.Rewards.Values) if (r.Stats != null) { t.Shots += r.Stats.Shots; t.Hits += r.Stats.Hits; }
            }
            Time.timeScale = 1f;
        }

        [TearDown] public void TearDown() { Time.timeScale = 1f; Application.targetFrameRate = 60; }

        static void Report(string label, Tally t) => Debug.Log($"[BotDuel] {label}: local won {t.LocalWins}/{t.Duels} (draws {t.Draws}), {t.Rounds / (float)t.Duels:0.0} rounds, {t.Seconds / t.Duels:0} s, {t.Shots / (float)t.Rounds:0.0} shots a round, hit rate {100f * t.Hits / Mathf.Max(1, t.Shots):0}%, step {t.Seconds / t.Frames * 1000f:0} ms, {string.Join(" ", System.Linq.Enumerable.Select(t.Types, k => k.Key + "=" + k.Value))}");

        [UnityTest, Timeout(300000)]
        public IEnumerator StrongBotBeatsWeakBotAndDuelsEnd()
        {
            var t = new Tally();
            yield return PlayDuels(8, i => BotProfile.For(1f, (BotStyle)(i % 3)), i => BotProfile.For(0f, (BotStyle)((i + 1) % 3)), t);
            Report("skill 1.0 vs 0.0", t);
            Assert.GreaterOrEqual(t.LocalWins, 6, "skill must matter");
        }

        /// <summary>Tuning aid, run by name: prints pace and win rates for several match-ups.</summary>
        [UnityTest, Explicit, Timeout(600000)]
        public IEnumerator MeasureBalance()
        {
            foreach (var (a, b) in new[] { (0.6f, 0.1f), (0.6f, 0.6f), (0.9f, 0.9f) })
            {
                var t = new Tally();
                yield return PlayDuels(6, i => BotProfile.For(a, (BotStyle)(i % 3)), i => BotProfile.For(b, (BotStyle)((i + 1) % 3)), t);
                Report($"skill {a:0.0} vs {b:0.0}", t);
            }
        }
    }
}
