using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using SniperDuel.Arena;
using SniperDuel.Protocol;
using SniperDuel.Rules;

namespace SniperDuel.Tests
{
    public class DuelAuthorityTests
    {
        sealed class Outbox : DuelAuthority.IOutbox
        {
            public readonly List<(long op, object payload, string to, string except)> Sent = new List<(long, object, string, string)>();
            public void Send(long opCode, object payload, string to = null, string except = null) => Sent.Add((opCode, payload, to, except));
            public IEnumerable<T> Of<T>(long op) => Sent.Where(s => s.op == op).Select(s => (T)s.payload);
            public void Clear() => Sent.Clear();
        }

        Outbox outbox;
        DuelAuthority auth;
        DuelConfig cfg;

        [SetUp]
        public void SetUp()
        {
            cfg = DuelConfig.Default;
            outbox = new Outbox();
            auth = new DuelAuthority(cfg, outbox, 42);
            auth.AddPlayer(new PlayerState { UserId = "a", DisplayName = "A" }, new DuelAuthority.Loadout { WeaponId = "rifle_scout" });
            auth.AddPlayer(new PlayerState { UserId = "b", DisplayName = "B" }, new DuelAuthority.Loadout { WeaponId = "rifle_scout" });
        }

        void Run(float seconds) { for (float t = 0; t < seconds; t += 0.05f) auth.Tick(0.05f); }

        void ToAiming()
        {
            Run(cfg.RoundPrepSeconds + 0.1f);
            Assert.AreEqual(MatchStates.HidingPhase, auth.State);
            Run(cfg.HidingSeconds + 0.1f);
            Assert.AreEqual(MatchStates.AimingShootingPhase, auth.State);
        }

        string Shot(ShotFiredMsg m) => Wire.ToJson(m);

        ShotFiredMsg BodyShotAt(PlayerState target, string type = HitTypes.Body) => new ShotFiredMsg
        {
            HitType = type,
            TargetId = target.UserId,
            WorldHit = new[] { target.X, 1.2f, target.Z },
        };

        [Test]
        public void JoinSendsFullSyncAndStartsPrep()
        {
            var syncs = outbox.Of<StateSyncMsg>(OpCodes.StateSync).ToList();
            Assert.IsTrue(syncs.Count(s => s.Full) == 2, "each player gets a full sync");
            Assert.AreEqual(MatchStates.RoundPrep, auth.State);
            Assert.IsNotNull(syncs.First(s => s.Full).Walls);
        }

        [Test]
        public void PhasesFlowPrepHideAim()
        {
            ToAiming();
            Assert.IsNotNull(auth.ShooterId);
            Assert.AreNotEqual(auth.ShooterId, auth.DefenderId);
            Assert.AreEqual(WeaponCatalog.Get("rifle_scout").Shots, auth.ShotsLeft);
        }

        [Test]
        public void OneHitDealsDamageAndEndsTheTurn()
        {
            ToAiming();
            var defender = auth.GetPlayer(auth.DefenderId);
            string shooter = auth.ShooterId;
            auth.Handle(shooter, OpCodes.ShotFired, Shot(BodyShotAt(defender)));
            var result = outbox.Of<ShotResultMsg>(OpCodes.ShotResult).Last();
            Assert.IsTrue(result.Valid);
            Assert.AreEqual(WeaponCatalog.Get("rifle_scout").Damage, result.DamageDealt);
            Assert.AreEqual(cfg.MaxHp - result.DamageDealt, defender.Hp);
            Assert.AreEqual(MatchStates.ResolveShot, auth.State);
            Assert.IsTrue(result.TurnOver);
            Assert.AreEqual(0, auth.ShotsLeft);
            int hp = defender.Hp;
            auth.Handle(shooter, OpCodes.ShotFired, Shot(BodyShotAt(defender)));
            Run(cfg.HitPauseSeconds + 0.1f);
            Assert.AreEqual(hp, defender.Hp, "nobody is hit twice in one turn");
            Assert.AreEqual(MatchStates.HidingPhase, auth.State);
            Assert.AreEqual(defender.UserId, auth.ShooterId, "the player who was hit shoots next");
        }

        [Test]
        public void HeadshotAppliesMultiplier()
        {
            ToAiming();
            var defender = auth.GetPlayer(auth.DefenderId);
            auth.Handle(auth.ShooterId, OpCodes.ShotFired, Shot(BodyShotAt(defender, HitTypes.Head)));
            var w = WeaponCatalog.Get("rifle_scout");
            Assert.AreEqual((int)System.Math.Round(w.Damage * w.HeadshotMultiplier), outbox.Of<ShotResultMsg>(OpCodes.ShotResult).Last().DamageDealt);
        }

        [Test]
        public void LastShotSwapsRoles()
        {
            ToAiming();
            string shooter = auth.ShooterId;
            for (int i = 0; i < WeaponCatalog.Get("rifle_scout").Shots; i++)
            {
                auth.Handle(shooter, OpCodes.ShotFired, Shot(new ShotFiredMsg { HitType = HitTypes.Miss }));
                Run(0.8f);
            }
            Assert.AreEqual(MatchStates.HidingPhase, auth.State);
            Assert.AreEqual(shooter, auth.DefenderId);
            Assert.AreEqual(2, auth.Round);
        }

        [Test]
        public void DefenderCannotShootAndCannotDoubleFire()
        {
            ToAiming();
            auth.Handle(auth.DefenderId, OpCodes.ShotFired, Shot(new ShotFiredMsg { HitType = HitTypes.Miss }));
            Assert.AreEqual("not_shooter", outbox.Of<ShotResultMsg>(OpCodes.ShotResult).Last().Reason);
            auth.Handle(auth.ShooterId, OpCodes.ShotFired, Shot(new ShotFiredMsg { HitType = HitTypes.Miss }));
            auth.Handle(auth.ShooterId, OpCodes.ShotFired, Shot(new ShotFiredMsg { HitType = HitTypes.Miss }));
            Assert.AreEqual("wrong_phase", outbox.Of<ShotResultMsg>(OpCodes.ShotResult).Last().Reason);
        }

        [Test]
        public void ImplausibleHitIsDowngradedToMiss()
        {
            ToAiming();
            var defender = auth.GetPlayer(auth.DefenderId);
            var shot = BodyShotAt(defender);
            shot.WorldHit = new[] { defender.X + 8f, 1.2f, 0f };
            auth.Handle(auth.ShooterId, OpCodes.ShotFired, Shot(shot));
            var r = outbox.Of<ShotResultMsg>(OpCodes.ShotResult).Last();
            Assert.AreEqual(HitTypes.Miss, r.HitType);
            Assert.AreEqual(cfg.MaxHp, defender.Hp);
        }

        [Test]
        public void WallHitUsesServerRadiusNotClient()
        {
            ToAiming();
            var defender = auth.GetPlayer(auth.DefenderId);
            string wallId = defender.Side == 0 ? "w0_tall_l" : "w1_tall_l";
            auth.Handle(auth.ShooterId, OpCodes.ShotFired, Shot(new ShotFiredMsg { HitType = HitTypes.Miss, Pierced = new List<PierceMsg> { new PierceMsg { Kind = HitTypes.Wall, Id = wallId, LocalHit = new[] { 1.2f, 1.0f } } } }));
            var impact = outbox.Of<WallImpactMsg>(OpCodes.WallImpact).Single();
            Assert.AreEqual(wallId, impact.WallId);
            Assert.AreEqual(WeaponCatalog.Get("rifle_scout").HoleRadius, impact.Radius, 0.001f);
            Assert.AreEqual(0, impact.ImpactIndex);
            Assert.AreNotEqual(0, impact.Seed);
        }

        [Test]
        public void BarrelExplodesOnlyOnce()
        {
            ToAiming();
            // Shooting an already exploded barrel is a miss and does not re-trigger it. Far from both, so the turn goes on.
            var d = auth.GetPlayer(auth.DefenderId);
            auth.Handle(auth.DefenderId, OpCodes.PlayerMove, Wire.ToJson(new PlayerMoveMsg { X = d.Side == 0 ? -5f : 5f, Z = d.Side == 0 ? -17.5f : 17.5f }));
            auth.Handle(auth.ShooterId, OpCodes.ShotFired, Shot(new ShotFiredMsg { HitType = HitTypes.Barrel, BarrelId = "b0_0" }));
            Assert.AreEqual(1, outbox.Of<BarrelExplodeMsg>(OpCodes.BarrelExplode).Count());
            Run(0.8f);
            auth.Handle(auth.ShooterId, OpCodes.ShotFired, Shot(new ShotFiredMsg { HitType = HitTypes.Barrel, BarrelId = "b0_0" }));
            Assert.AreEqual(HitTypes.Miss, outbox.Of<ShotResultMsg>(OpCodes.ShotResult).Last().HitType);
            Assert.AreEqual(1, outbox.Of<BarrelExplodeMsg>(OpCodes.BarrelExplode).Count());
        }

        [Test]
        public void BarrelBlastCarvesNearbyWalls()
        {
            ToAiming();
            auth.Handle(auth.ShooterId, OpCodes.ShotFired, Shot(new ShotFiredMsg { HitType = HitTypes.Barrel, BarrelId = "b0_0" }));
            var blast = outbox.Of<BarrelExplodeMsg>(OpCodes.BarrelExplode).Single();
            Assert.Greater(blast.AffectedWalls.Count, 0);
            Assert.AreEqual(blast.AffectedWalls.Count, auth.ImpactHistory.Count);
        }

        [Test]
        public void AimTimeoutSwapsRoles()
        {
            ToAiming();
            string shooter = auth.ShooterId;
            Run(cfg.AimingSeconds + 0.2f);
            Assert.AreEqual(1, outbox.Of<TurnTimeoutMsg>(OpCodes.TurnTimeout).Count());
            Assert.AreEqual(shooter, auth.DefenderId);
        }

        [Test]
        public void KnockoutEndsMatch()
        {
            ToAiming();
            var defender = auth.GetPlayer(auth.DefenderId);
            string shooter = auth.ShooterId;
            int guard = 90; // one hit a turn, so it takes two of their turns
            while (auth.State != MatchStates.MatchEnd && guard-- > 0)
            {
                if (auth.State == MatchStates.AimingShootingPhase && auth.ShooterId == shooter)
                    auth.Handle(shooter, OpCodes.ShotFired, Shot(BodyShotAt(defender, HitTypes.Head)));
                Run(1f);
            }
            Assert.AreEqual(MatchStates.MatchEnd, auth.State);
            var over = outbox.Of<MatchOverMsg>(OpCodes.MatchOver).Single();
            Assert.AreEqual(shooter, over.WinnerId);
            Assert.AreEqual("KO", over.Reason);
            Assert.IsTrue(over.Rewards.ContainsKey("a") && over.Rewards.ContainsKey("b"));
        }

        [Test]
        public void ResolveWaitsForChunkSettleUpToCap()
        {
            ToAiming();
            string authority = auth.ChunkAuthorityId;
            auth.Handle(auth.ShooterId, OpCodes.ShotFired, Shot(new ShotFiredMsg { HitType = HitTypes.Miss }));
            auth.Handle(authority, OpCodes.ChunkTransform, Wire.ToJson(new ChunkTransformMsg { ChunkId = "w0_tall_l_0_0", WallId = "w0_tall_l", Pos = new[] { 0f, 1f, -13f }, Rot = new[] { 0f, 0f, 0f, 1f } }));
            Run(cfg.ResolveMinSeconds + 0.5f);
            Assert.AreEqual(MatchStates.ResolveShot, auth.State, "still waiting for the chunk");
            Run(cfg.ChunkSettleMaxSeconds);
            Assert.AreEqual(MatchStates.AimingShootingPhase, auth.State);
            Assert.AreEqual(1, outbox.Of<ChunkTransformMsg>(OpCodes.ChunkSettled).Count(), "server force-settles at the last pose");
        }

        [Test]
        public void ChunkSettledIsClampedIntoArena()
        {
            ToAiming();
            auth.Handle(auth.ChunkAuthorityId, OpCodes.ChunkSettled, Wire.ToJson(new ChunkTransformMsg { ChunkId = "c", WallId = "w0_tall_l", Pos = new[] { 99f, 50f, -13f }, Rot = new[] { 0f, 0f, 0f, 1f } }));
            var settled = outbox.Of<ChunkTransformMsg>(OpCodes.ChunkSettled).Single();
            Assert.LessOrEqual(settled.Pos[0], 12f);
            Assert.LessOrEqual(settled.Pos[1], 2.3f + 0.5f);
        }

        [Test]
        public void BlindHidingDoesNotLeakDefenderMoves()
        {
            Run(cfg.RoundPrepSeconds + 0.1f);
            outbox.Clear();
            auth.Handle(auth.DefenderId, OpCodes.PlayerMove, Wire.ToJson(new PlayerMoveMsg { X = 3f, Stance = Stances.Crouching }));
            Assert.AreEqual(0, outbox.Of<PlayerMoveMsg>(OpCodes.PlayerMove).Count());
            Run(cfg.HidingSeconds + 0.1f);
            var reveal = outbox.Sent.Single(s => s.op == OpCodes.PlayerMove);
            Assert.AreEqual(auth.ShooterId, reveal.to);
            Assert.AreEqual(3f, ((PlayerMoveMsg)reveal.payload).X, 0.001f);
        }

        [Test]
        public void BulletsPassThroughCoverLoseDamageAndStillHit()
        {
            ToAiming();
            var d = auth.GetPlayer(auth.DefenderId);
            var shot = BodyShotAt(d);
            shot.Pierced = new List<PierceMsg>
            {
                new PierceMsg { Kind = HitTypes.Wall, Id = "w" + d.Side + "_tall_l", LocalHit = new[] { 1f, 1f } },
                new PierceMsg { Kind = HitTypes.Prop, Id = "p" + d.Side + "_0" },
            };
            auth.Handle(auth.ShooterId, OpCodes.ShotFired, Shot(shot));
            var r = outbox.Of<ShotResultMsg>(OpCodes.ShotResult).Last();
            Assert.AreEqual(HitTypes.Body, r.HitType);
            Assert.AreEqual(23, r.DamageDealt, "40 x 0.75 x 0.75, rounded");
            Assert.AreEqual(1, outbox.Of<WallImpactMsg>(OpCodes.WallImpact).Count());
            Assert.Less(outbox.Of<PropStateMsg>(OpCodes.PropState).Last().Hp, 3);
        }

        [Test]
        public void NoCoverStopsABulletAndNoneSurvivesTheThird()
        {
            foreach (var k in ArenaLayouts.PropKinds.Values) Assert.LessOrEqual(k.Hits, 3, k.Kind);
            foreach (string kind in new[] { "plate", "sandbags" })
            {
                SetUp();
                ToAiming();
                var d = auth.GetPlayer(auth.DefenderId);
                var shot = BodyShotAt(d, HitTypes.Head);
                shot.Pierced = new List<PierceMsg> { new PierceMsg { Kind = HitTypes.Prop, Id = auth.Props.First(p => p.Side == d.Side && p.Kind == kind).PropId } };
                auth.Handle(auth.ShooterId, OpCodes.ShotFired, Shot(shot));
                var r = outbox.Of<ShotResultMsg>(OpCodes.ShotResult).Last();
                Assert.AreEqual(HitTypes.Head, r.HitType, kind);
                Assert.AreEqual(60, r.DamageDealt, kind);
            }
        }

        [Test]
        public void WallsFallToTheThirdBullet()
        {
            ToAiming();
            var radii = new List<float>();
            int side = auth.GetPlayer(auth.DefenderId).Side;
            var wall = auth.Walls.First(w => w.Side == side);
            var shot = new ShotFiredMsg { HitType = HitTypes.Miss, Pierced = new List<PierceMsg> { new PierceMsg { Kind = HitTypes.Wall, Id = wall.WallId, LocalHit = new[] { 1f, 1f } } } };
            for (int i = 0; i < 3; i++)
            {
                Assert.AreEqual(MatchStates.AimingShootingPhase, auth.State);
                auth.Handle(auth.ShooterId, OpCodes.ShotFired, Shot(shot));
                var hit = outbox.Of<WallImpactMsg>(OpCodes.WallImpact).Last();
                Assert.AreEqual(i == 2, hit.Shatter);
                radii.Add(hit.Radius);
                if (i < 2) Run(0.8f);
            }
            Assert.Less(radii[0], radii[1]);
            Assert.Less(radii[1], radii[2]);
            float x = wall.X, z = wall.Z;
            MoveRules.Resolve(cfg, side, ref x, ref z, auth.Walls, new List<PropState>(), new List<BarrelState>());
            Assert.AreEqual(wall.X, x, 0.001f, "nothing is left to walk around");
            Assert.AreEqual(wall.Z, z, 0.001f);
        }

        [Test]
        public void BarrelsHurtByDistanceAndEndTheTurn()
        {
            int last = int.MaxValue;
            foreach (float z in new[] { 14f, 15f, 16f, 17.4f })
            {
                SetUp();
                ToAiming();
                var d = auth.GetPlayer(auth.DefenderId);
                float s = d.Side == 0 ? 1f : -1f;
                auth.Handle(auth.DefenderId, OpCodes.PlayerMove, Wire.ToJson(new PlayerMoveMsg { X = 1.1f * s, Z = -z * s }));
                auth.Handle(auth.ShooterId, OpCodes.ShotFired, Shot(new ShotFiredMsg { HitType = HitTypes.Barrel, BarrelId = "b" + d.Side + "_0" }));
                int damage = cfg.MaxHp - d.Hp;
                Assert.Less(damage, last, "further away hurts less");
                if (z < 16.5f) { Assert.Greater(damage, 0); Assert.AreEqual(0, auth.ShotsLeft); }
                else Assert.AreEqual(0, damage);
                last = damage;
            }
        }

        [Test]
        public void HidingIsFreeMovementButNotThroughCover()
        {
            ToAiming();
            var d = auth.GetPlayer(auth.DefenderId);
            float s = d.Side == 0 ? -1f : 1f;
            void Go(float x, float z, string stance = Stances.Standing) => auth.Handle(d.UserId, OpCodes.PlayerMove, Wire.ToJson(new PlayerMoveMsg { X = x, Z = z * s, Stance = stance }));
            Go(99f, 99f, Stances.Prone);
            Assert.AreEqual(cfg.LaneHalfWidth, d.X, 0.001f);
            Assert.AreEqual(cfg.MoveFarZ, d.Z * s, 0.001f);
            Assert.AreEqual(Stances.Prone, d.Stance);
            Go(0f, 2f, "flying");
            Assert.GreaterOrEqual(d.Z * s, cfg.MoveNearZ - 0.001f);
            Assert.AreEqual(Stances.Standing, d.Stance);
            Go(2.8f * s, 13.05f); // inside the tall wall
            Assert.GreaterOrEqual(System.Math.Abs(d.Z * s - 13f), 0.4f);
        }

        [Test]
        public void DetourLeadsAroundCoverWithoutGettingStuck()
        {
            foreach (var arena in Arena.ArenaLayouts.All)
            {
                var walls = Arena.ArenaLayouts.Walls(arena);
                var props = Arena.ArenaLayouts.Props(arena);
                var barrels = Arena.ArenaLayouts.Barrels(arena);
                var rng = new System.Random(3);
                for (int i = 0; i < 300; i++)
                {
                    float x = (float)rng.NextDouble() * 10f - 5f, z = -12f - (float)rng.NextDouble() * 5.5f, gx = (float)rng.NextDouble() * 10f - 5f, gz = -12f - (float)rng.NextDouble() * 5.5f;
                    MoveRules.Resolve(cfg, 0, ref x, ref z, walls, props, barrels);
                    MoveRules.Resolve(cfg, 0, ref gx, ref gz, walls, props, barrels);
                    float fx = x, fz = z;
                    int steps = 0;
                    for (; steps < 400 && System.Math.Abs(x - gx) + System.Math.Abs(z - gz) > 0.1f; steps++)
                    {
                        float tx = gx, tz = gz;
                        MoveRules.Detour(cfg, 0, x, z, ref tx, ref tz, walls, props, barrels);
                        float dx = tx - x, dz = tz - z, len = (float)System.Math.Sqrt(dx * dx + dz * dz), k = System.Math.Min(1f, 0.08f / System.Math.Max(len, 1e-4f));
                        x += dx * k;
                        z += dz * k;
                        MoveRules.Resolve(cfg, 0, ref x, ref z, walls, props, barrels);
                    }
                    Assert.Less(steps, 400, $"{arena}: stuck on the way from {fx:0.0},{fz:0.0} to {gx:0.0},{gz:0.0} at {x:0.0},{z:0.0}");
                }
            }
        }

        [Test]
        public void WireFormatIsCamelCase()
        {
            string json = Wire.ToJson(new WallImpactMsg { WallId = "w", LocalX = 1.5f, ImpactIndex = 3 });
            StringAssert.Contains("\"wallId\":\"w\"", json);
            StringAssert.Contains("\"localX\":1.5", json);
            StringAssert.Contains("\"impactIndex\":3", json);
            var back = Wire.FromJson<WallImpactMsg>("{\"wallId\":\"x\",\"localY\":0.25,\"seed\":7}");
            Assert.AreEqual("x", back.WallId);
            Assert.AreEqual(0.25f, back.LocalY, 1e-5f);
            Assert.AreEqual(7, back.Seed);
        }
    }
}
