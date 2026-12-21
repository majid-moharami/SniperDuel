using System.Collections;
using System.Collections.Generic;
using NUnit.Framework;
using SniperDuel.App;
using SniperDuel.Arena;
using SniperDuel.Content;
using SniperDuel.Gameplay;
using SniperDuel.Protocol;
using UnityEngine;
using UnityEngine.TestTools;

namespace SniperDuel.Tests
{
    public class GameplayPlayTests
    {
        [UnityTest]
        public IEnumerator UndercutWallDropsChunkThatSettles()
        {
            Layers.ConfigureCollisionMatrix();
            var arena = ArenaView.Create(GameContent.Load());
            arena.Build(ArenaLayouts.Walls(ArenaLayouts.DefaultArenaId), ArenaLayouts.Barrels(ArenaLayouts.DefaultArenaId));
            WallChunk spawned = null;
            ChunkTransformMsg settled = null;
            int transforms = 0;
            arena.ChunkSpawned += c =>
            {
                spawned = c;
                c.BeginSimulated(_ => transforms++, m => settled = m, Vector3.forward * 0.5f);
            };
            yield return null;

            // Cut the whole base of the tall wall with a row of impacts.
            var wall = arena.Walls["w0_tall_l"];
            for (int i = 0; i < 6; i++)
                arena.ApplyWallImpact(new WallImpactMsg { WallId = wall.WallId, LocalX = 0.2f + i * 0.4f, LocalY = 0.3f, Radius = 0.3f, Seed = 100 + i, ImpactIndex = i }, true, new Vector3(0, 2, 10));

            Assert.IsNotNull(spawned, "an unsupported chunk should detach");
            float startY = spawned.transform.position.y;
            float t = 0f;
            while (settled == null && t < 5f) { t += Time.deltaTime; yield return null; }
            Assert.IsNotNull(settled, "chunk should report settled within the timeout");
            Assert.Greater(transforms, 0, "chunk should stream transforms while falling");
            Assert.LessOrEqual(settled.Pos[1], startY + 0.01f, "chunk must not move upward");
            Object.Destroy(arena.gameObject);
        }

        [UnityTest]
        public IEnumerator PracticeMatchRunsWithBot()
        {
            var app = GameApp.Instance != null ? GameApp.Instance : new GameObject("GameApp").AddComponent<GameApp>();
            yield return null;
            app.StartPractice();
            yield return null;

            var host = app.OfflineHost;
            Assert.IsNotNull(host);
            var states = new HashSet<string>();
            int botShots = 0;
            Time.timeScale = 4f;
            float t = 0f;
            int startImpacts = 0;
            while (t < 120f && host != null && host.Authority.State != MatchStates.MatchEnd)
            {
                states.Add(host.Authority.State);
                if (host.Authority.ShooterId == "bot" && host.Authority.State == MatchStates.ResolveShot) botShots++;
                t += Time.deltaTime;
                yield return null;
                if (host.Authority.Round >= 4) break;
            }
            Time.timeScale = 1f;
            Assert.IsTrue(states.Contains(MatchStates.HidingPhase));
            Assert.IsTrue(states.Contains(MatchStates.AimingShootingPhase));
            Assert.GreaterOrEqual(host.Authority.Round, 2, "roles should swap at least once");
            Assert.Greater(botShots, 0, "the bot should fire during its turn");
            Debug.Log($"[SniperDuel] Practice smoke: round {host.Authority.Round}, impacts {host.Authority.ImpactHistory.Count - startImpacts}, state {host.Authority.State}");
        }
    }
}
