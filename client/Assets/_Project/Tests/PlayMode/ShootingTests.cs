using System.Collections;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using SniperDuel.App;
using SniperDuel.Arena;
using SniperDuel.Bot;
using SniperDuel.Content;
using SniperDuel.Gameplay;
using SniperDuel.Protocol;
using SniperDuel.Rules;
using UnityEngine;
using UnityEngine.TestTools;

namespace SniperDuel.Tests
{
    /// <summary>What the crosshair and the laser show is what the bullet does.</summary>
    public class ShootingTests
    {
        const System.Reflection.BindingFlags Hidden = System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic;
        readonly List<GameObject> made = new List<GameObject>();
        ArenaView arena;
        MatchObstacles obstacles;

        [UnitySetUp]
        public IEnumerator SetUp()
        {
            Time.timeScale = 1f;
            if (GameApp.Instance != null) typeof(GameApp).GetMethod("EndMatch", Hidden).Invoke(GameApp.Instance, null);
            yield return null;
            Layers.ConfigureCollisionMatrix();
            string id = "rooftop";
            obstacles = new MatchObstacles { Walls = ArenaLayouts.Walls(id), Props = ArenaLayouts.Props(id), Barrels = ArenaLayouts.Barrels(id) };
            arena = ArenaView.Create(GameContent.Load());
            arena.Build(id, obstacles.Walls, obstacles.Barrels, obstacles.Props);
            made.Add(arena.gameObject);
            yield return null;
        }

        [TearDown]
        public void TearDown()
        {
            Time.timeScale = 1f;
            foreach (var g in made) if (g != null) Object.Destroy(g);
            made.Clear();
        }

        CharacterAvatar Stand(float x, float z, string stance)
        {
            var a = CharacterAvatar.Create(new PlayerState { UserId = "foe", Side = 1, X = x, Z = z, Stance = stance, CharacterId = "rook", WeaponId = "rifle_scout" }, GameContent.Load(), obstacles, DuelConfig.Default.FiringZ);
            made.Add(a.gameObject);
            return a;
        }

        static readonly Vector3 Eye = new Vector3(0f, 1.6f, -10.4f);
        static ShotFiredMsg Shoot(Vector3 at) => ShotCaster.Trace(Eye, at - Eye, "me", out Vector3 _);

        [UnityTest]
        public IEnumerator EveryPartOfTheVisibleBodyCanBeHitInEveryStance()
        {
            foreach (string stance in new[] { Stances.Standing, Stances.Crouching, Stances.Prone })
            {
                var a = Stand(4.4f, 16.6f, stance); // open ground
                yield return new WaitForSeconds(0.4f);
                Assert.AreEqual(HitTypes.Head, Shoot(a.HeadPosition).HitType, stance + " head");
                if (a.Hero != null)
                {
                    Assert.AreEqual(HitTypes.Body, Shoot(a.Hero.Pelvis.position).HitType, stance + " hips");
                    Assert.AreEqual(HitTypes.Body, Shoot(Vector3.Lerp(a.Hero.Pelvis.position, a.Hero.spine.position, 0.6f)).HitType, stance + " chest");
                    if (stance != Stances.Prone) Assert.AreEqual(HitTypes.Body, Shoot(Vector3.Lerp(a.Hero.Pelvis.position, a.Hero.FootL.position, 0.5f)).HitType, stance + " leg");
                }
                Vector3 clear = a.HeadPosition + Vector3.up * 0.5f;
                Assert.AreEqual(HitTypes.Miss, Shoot(clear).HitType, stance + ": over the head is a miss");
                Object.Destroy(a.gameObject);
                yield return null;
            }
        }

        [UnityTest]
        public IEnumerator BulletsGoThroughWallsAndSandbagsButNotArmour()
        {
            foreach (var w in obstacles.Walls.Where(w => w.Side == 1))
            {
                var a = Stand(w.X, w.Z + 1f, Stances.Crouching);
                yield return new WaitForSeconds(0.3f);
                var shot = Shoot(a.HeadPosition + Vector3.down * 0.45f);
                Assert.AreEqual(HitTypes.Body, shot.HitType, "behind " + w.WallId);
                Assert.IsTrue(shot.Pierced.Any(p => p.Kind == HitTypes.Wall && p.Id == w.WallId));
                Object.Destroy(a.gameObject);
                yield return null;
            }
            foreach (var p in obstacles.Props.Where(p => p.Side == 1))
            {
                bool heavy = ArenaLayouts.PropKinds[p.Kind].Heavy;
                var a = Stand(p.X, p.Z + 1f, Stances.Prone);
                yield return new WaitForSeconds(0.3f);
                // From straight ahead, so only this piece is in the way.
                Vector3 aim = a.HeadPosition;
                var shot = ShotCaster.Trace(new Vector3(aim.x, 0.5f, p.Z - 1f), aim - new Vector3(aim.x, 0.5f, p.Z - 1f), "me", out Vector3 _);
                if (heavy) { Assert.AreEqual(HitTypes.Blocked, shot.HitType, p.Kind); Assert.AreEqual(p.PropId, shot.PropId); }
                else { Assert.AreEqual(HitTypes.Head, shot.HitType, p.Kind); Assert.IsTrue(shot.Pierced.Any(q => q.Id == p.PropId)); }
                Object.Destroy(a.gameObject);
                yield return null;
            }
        }

        [UnityTest]
        public IEnumerator HitboxesMoveInTheSameFrameAsTheBody()
        {
            var a = Stand(4.4f, 16.6f, Stances.Standing);
            yield return new WaitForSeconds(0.3f);
            for (int i = 0; i < 10; i++)
            {
                a.MoveTo(4.4f - i * 0.12f, 16.6f);
                yield return new WaitForEndOfFrame0();
                Assert.AreEqual(HitTypes.Head, Shoot(a.HeadPosition).HitType, "step " + i);
            }
        }

        /// <summary>Resumes on the next frame, after LateUpdate of this one.</summary>
        sealed class WaitForEndOfFrame0 : CustomYieldInstruction { public override bool keepWaiting => false; }

        /// <summary>A bot's bullet leaves exactly along the laser it last showed, in real duels.</summary>
        [UnityTest, Timeout(120000)]
        public IEnumerator BotBulletsFollowTheLaserTheyShow()
        {
            Object.Destroy(arena.gameObject);
            var app = GameApp.Instance != null ? GameApp.Instance : new GameObject("GameApp").AddComponent<GameApp>();
            yield return null;
            app.StartBotTest(BotProfile.For(0.5f, BotStyle.Steady), BotProfile.For(0.2f, BotStyle.Rusher), "rifle_scout", 5);
            var auth = app.OfflineHost.Authority;
            var aims = new Dictionary<string, Vector3>();
            int shots = 0, direct = 0, victims = 0;
            app.CurrentMatch.Session.AimUpdate += m => aims[m.UserId] = new Vector3(m.Dir[0], m.Dir[1], m.Dir[2]);
            app.CurrentMatch.Session.ShotResult += r =>
            {
                if (!r.Valid) return;
                shots++;
                if (r.DamageDealt > 0) victims++;
                if (r.WorldHit == null || !aims.TryGetValue(r.ShooterId, out var dir)) return;
                Vector3 flew = new Vector3(r.WorldHit[0] - r.Origin[0], r.WorldHit[1] - r.Origin[1], r.WorldHit[2] - r.Origin[2]);
                Assert.Less(Vector3.Angle(flew, dir), 0.1f, "bullet and laser must agree");
                direct++;
            };
            Application.targetFrameRate = -1;
            Time.timeScale = 20f;
            float guard = Time.realtimeSinceStartup + 40f;
            while (auth.State != MatchStates.MatchEnd && direct < 5 && Time.realtimeSinceStartup < guard) yield return null;
            Time.timeScale = 1f;
            Application.targetFrameRate = 60;
            Debug.Log($"[BotDuel] laser check: {shots} shots, {direct} compared, {victims} hits");
            Assert.Greater(direct, 2);
        }
    }
}
