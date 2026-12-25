using System.Collections;
using System.Collections.Generic;
using NUnit.Framework;
using SniperDuel.App;
using SniperDuel.Arena;
using SniperDuel.Content;
using SniperDuel.Gameplay;
using SniperDuel.Meta;
using SniperDuel.Protocol;
using SniperDuel.UI;
using UnityEngine;
using UnityEngine.TestTools;

namespace SniperDuel.Tests
{
    public class GameplayPlayTests
    {
        const System.Reflection.BindingFlags Hidden = System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic;

        /// <summary>Removes a duel left over from another test: its walls stand where these tests drop things.</summary>
        [UnitySetUp]
        public IEnumerator ClearWorld()
        {
            Time.timeScale = 1f;
            if (GameApp.Instance != null) typeof(GameApp).GetMethod("EndMatch", Hidden).Invoke(GameApp.Instance, null);
            yield return null;
            yield return new WaitForFixedUpdate();
        }

        [UnityTest]
        public IEnumerator UndercutWallDropsChunkThatSettles()
        {
            Layers.ConfigureCollisionMatrix();
            var arena = ArenaView.Create(GameContent.Load());
            string id = ArenaLayouts.DefaultArenaId;
            arena.Build(id, ArenaLayouts.Walls(id), ArenaLayouts.Barrels(id), ArenaLayouts.Props(id));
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
            // Measure the visible middle: the pivot is the wall's base corner, which lifts when a chunk topples over.
            var body = spawned.GetComponentInChildren<Renderer>();
            float startY = body.bounds.center.y;
            float t = 0f;
            while (settled == null && t < 5f) { t += Time.deltaTime; yield return null; }
            Assert.IsNotNull(settled, "chunk should report settled within the timeout");
            Assert.Greater(transforms, 0, "chunk should stream transforms while falling");
            Assert.Less(body.bounds.center.y, startY - 0.2f, "the chunk must have come down");
            Assert.Greater(body.bounds.min.y, -0.1f, "the chunk must rest on the roof, not sink through it");
            Object.Destroy(arena.gameObject);
        }

        /// <summary>The phone starts the app with a camouflage outfit on: it must be worn again, and never be black.</summary>
        [UnityTest]
        public IEnumerator TheChosenOutfitIsBackAfterARestartAndNeverBlack()
        {
            const string ProfileKey = "sd.profile.v2";
            string saved = PlayerPrefs.GetString(ProfileKey, "");
            GameObject go = null;
            try
            {
                var first = new MetaService(null);
                first.Profile.Coins = 5000;
                string hero = HeroCatalog.DefaultHeroId;
                var buy = first.BuyOutfit(hero, "woodland");
                while (!buy.IsCompleted) yield return null;
                var wear = first.WearOutfit(hero, "woodland");
                while (!wear.IsCompleted) yield return null;

                // A new start: read from the phone, nothing painted yet, and the graphics card fails a few times.
                var again = new MetaService(null);
                Assert.AreEqual("woodland", again.Profile.OutfitOf(hero));
                OutfitPainter.Forget();
                OutfitPainter.Fail = 5;
                go = Object.Instantiate(HeroLibrary.Prefab(hero));
                var model = go.GetComponent<HeroModel>();
                OutfitPainter.Dress(model, hero, again.Profile.OutfitOf(hero), null, GameContent.Load());
                Assert.AreSame(model.ownOutfit, model.outfit[0].sharedMaterial, "their own clothes until the painting works");
                yield return null;
                // Opening the armoury hides the hero in the middle of it.
                go.SetActive(false);
                yield return null;
                go.SetActive(true);
                for (int i = 0; i < 120 && model.dressing != null; i++) yield return null;
                Assert.IsNull(model.dressing, "painted in the end");
                var tex = OutfitPainter.Painting(hero, "woodland");
                Assert.IsNotNull(tex);
                Assert.AreSame(tex, model.outfit[0].sharedMaterial.GetTexture("_BaseMap"));

                var rt = RenderTexture.GetTemporary(64, 64, 0, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB);
                Graphics.Blit(tex, rt);
                RenderTexture.active = rt;
                var small = new Texture2D(64, 64, TextureFormat.RGBA32, false);
                small.ReadPixels(new Rect(0, 0, 64, 64), 0, 0);
                RenderTexture.active = null;
                RenderTexture.ReleaseTemporary(rt);
                float light = 0f;
                foreach (var c in small.GetPixels()) light += c.grayscale / 4096f;
                Object.Destroy(small);
                Assert.Greater(light, 0.12f, "the clothes are not black");
            }
            finally
            {
                OutfitPainter.Fail = 0;
                if (go != null) Object.Destroy(go);
                PlayerPrefs.SetString(ProfileKey, saved);
                PlayerPrefs.Save();
            }
        }

        /// <summary>Menu cards must never stay empty, also on phones that can't copy a picture off the graphics card.</summary>
        [UnityTest]
        public IEnumerator EveryKindOfCardGetsAPicture()
        {
            var canvas = new GameObject("Canvas", typeof(Canvas));
            var sun = new GameObject("Sun").AddComponent<Light>();
            sun.type = LightType.Directional;
            var thumbs = Thumbs.Create(null, GameContent.Load());
            UnityEngine.UI.RawImage Card()
            {
                var card = new GameObject("Card").AddComponent<UnityEngine.UI.RawImage>();
                card.transform.SetParent(canvas.transform, false);
                return card;
            }
            try
            {
                foreach (bool broken in new[] { false, true })
                {
                    Thumbs.Live = false;
                    Thumbs.Fail = broken ? 1 : 0;
                    var cards = new[] { Card(), Card(), Card() };
                    thumbs.Rifle(cards[0], "rifle_scout", broken ? "reef" : "rook", "rook");
                    thumbs.Gear(cards[1], broken ? "boots_desert" : "head_field");
                    thumbs.Outfit(cards[2], "rook", broken ? "desert" : "woodland");
                    for (int i = 0; i < 300 && System.Array.Exists(cards, c => !c.enabled); i++) yield return null;
                    Assert.AreEqual(broken, Thumbs.Live);
                    foreach (var c in cards)
                    {
                        Assert.IsTrue(c.enabled && c.texture != null, "a picture has arrived");
                        Assert.AreEqual(broken, c.texture is RenderTexture);
                        var rt = RenderTexture.GetTemporary(64, 64, 0, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB);
                        Graphics.Blit(c.texture, rt);
                        RenderTexture.active = rt;
                        var small = new Texture2D(64, 64, TextureFormat.RGBA32, false);
                        small.ReadPixels(new Rect(0, 0, 64, 64), 0, 0);
                        RenderTexture.active = null;
                        RenderTexture.ReleaseTemporary(rt);
                        int solid = 0;
                        foreach (var p in small.GetPixels32()) if (p.a > 200) solid++;
                        Object.Destroy(small);
                        Assert.That(solid, Is.InRange(80, 3900), "something stands in front of an empty background");
                    }
                }
            }
            finally
            {
                Thumbs.Live = false;
                Thumbs.Fail = 0;
                Object.Destroy(thumbs.gameObject);
                Object.Destroy(canvas);
                Object.Destroy(sun.gameObject);
            }
        }

        [UnityTest]
        public IEnumerator LeavingADuelCostsTrophiesAndMakesTheNextBotEasier()
        {
            const string ProfileKey = "sd.profile.v2";
            string savedProfile = PlayerPrefs.GetString(ProfileKey, "");
            float savedSkill = SniperDuel.Bot.BotRoster.Skill;
            var app = GameApp.Instance != null ? GameApp.Instance : new GameObject("GameApp").AddComponent<GameApp>();
            yield return null;
            try
            {
                var profile = app.Meta.Profile;
                int trophies = profile.Trophies = 50, played = profile.Matches;
                SniperDuel.Bot.BotRoster.Skill = 0.5f;
                typeof(GameApp).GetMethod("Play", Hidden).Invoke(app, null);
                float guard = Time.realtimeSinceStartup + 10f;
                while (app.CurrentMatch == null && Time.realtimeSinceStartup < guard) yield return null;
                Assert.IsNotNull(app.CurrentMatch, "PLAY must find a bot rival");
                yield return null;
                app.CurrentMatch.GetType().GetMethod("Leave", Hidden).Invoke(app.CurrentMatch, null);
                yield return null;
                Assert.IsTrue(app.CurrentMatch == null, "back in the menu");
                Assert.AreEqual(trophies + SniperDuel.Meta.Economy.BotLossTrophies, profile.Trophies);
                Assert.AreEqual(played + 1, profile.Matches, "counted exactly once");
                Assert.Less(SniperDuel.Bot.BotRoster.Skill, 0.5f);
            }
            finally
            {
                SniperDuel.Bot.BotRoster.Skill = savedSkill;
                if (savedProfile == "") PlayerPrefs.DeleteKey(ProfileKey); else PlayerPrefs.SetString(ProfileKey, savedProfile);
                PlayerPrefs.Save();
            }
        }

        [UnityTest]
        public IEnumerator LeavingDuringASlowMotionHeadShotRestoresNormalSpeed()
        {
            var app = GameApp.Instance != null ? GameApp.Instance : new GameObject("GameApp").AddComponent<GameApp>();
            yield return null;
            app.StartPractice();
            yield return null;
            bool told = false;
            Vector3 hit = new Vector3(0f, 1.6f, 12f);
            HeadshotCinema.Play(Object.FindFirstObjectByType<CameraRig>(), null, null, new Vector3(0f, 1.6f, -12f), hit, () => hit, () => told = true, () => told = true);
            yield return null;
            Assert.IsTrue(HeadshotCinema.Playing);
            Assert.Less(Time.timeScale, 0.1f, "time almost stands still");
            typeof(GameApp).GetMethod("EndMatch", Hidden).Invoke(app, null);
            yield return null;
            Assert.IsFalse(HeadshotCinema.Playing);
            Assert.AreEqual(1f, Time.timeScale, 0.001f);
            yield return new WaitForSecondsRealtime(1.8f);
            Assert.IsFalse(told, "a duel that is gone hears nothing");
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
