using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using SniperDuel.Arena;
using SniperDuel.Protocol;
using SniperDuel.Rules;

namespace SniperDuel.Tests
{
    /// <summary>Gadgets, breakable props, smoke secrecy and sudden death. Same cases as server/test/simulate.js.</summary>
    public class GadgetRulesTests
    {
        sealed class Outbox : DuelAuthority.IOutbox
        {
            public readonly List<(long op, string json, string to)> Sent = new List<(long, string, string)>();
            // Serialised at once, like the real link, so later state changes can't alter what was sent.
            public void Send(long op, object payload, string to = null, string except = null) => Sent.Add((op, Wire.ToJson(payload), to));
            public List<T> Of<T>(long op, string to = null) =>
                Sent.Where(s => s.op == op && (to == null || s.to == null || s.to == to)).Select(s => Wire.FromJson<T>(s.json)).ToList();
        }

        Outbox outbox;
        DuelAuthority auth;
        DuelConfig cfg;

        [SetUp]
        public void SetUp() => Start("rooftop");

        void Start(string arena)
        {
            cfg = DuelConfig.Default;
            outbox = new Outbox();
            auth = new DuelAuthority(cfg, outbox, 7, arena);
            foreach (var id in new[] { "a", "b" })
                auth.AddPlayer(new PlayerState { UserId = id, DisplayName = id }, new DuelAuthority.Loadout { WeaponId = "rifle_scout" });
        }

        void Run(float seconds) { for (float t = 0; t < seconds; t += 0.05f) auth.Tick(0.05f); }
        void ToHiding() => Run(cfg.RoundPrepSeconds + 0.1f);
        void ToAiming() { ToHiding(); Run(cfg.HidingSeconds + 0.1f); Assert.AreEqual(MatchStates.AimingShootingPhase, auth.State); }
        PlayerState Shooter => auth.GetPlayer(auth.ShooterId);
        PlayerState Defender => auth.GetPlayer(auth.DefenderId);
        void Use(string who, string gadget, float x = 0f, float z = 0f) => auth.Handle(who, OpCodes.UseGadget, Wire.ToJson(new UseGadgetMsg { Gadget = gadget, X = x, Z = z }));
        void Move(string who, float x, string stance = Stances.Standing) => auth.Handle(who, OpCodes.PlayerMove, Wire.ToJson(new PlayerMoveMsg { X = x, Z = auth.GetPlayer(who).Side == 0 ? -17f : 17f, Stance = stance }));
        void Shoot(ShotFiredMsg m) => auth.Handle(auth.ShooterId, OpCodes.ShotFired, Wire.ToJson(m));
        GadgetEventMsg LastGadget => outbox.Of<GadgetEventMsg>(OpCodes.GadgetEvent).Last();

        [Test]
        public void FragHurtsADefenderWhoStaysAndSparesOneWhoIsFar()
        {
            ToAiming();
            Use(auth.ShooterId, Gadgets.Frag, Defender.X, Defender.Z);
            Assert.AreEqual(GadgetStages.Used, LastGadget.Stage);
            Assert.AreEqual(0, Shooter.Frags);
            Assert.AreEqual(cfg.MaxHp, Defender.Hp, "nothing happens before the fuse ends");
            Run(cfg.FragFuseSeconds + 0.1f);
            Assert.Less(Defender.Hp, cfg.MaxHp);
            Assert.GreaterOrEqual(Defender.Hp, cfg.MaxHp - cfg.FragDamage);
            Assert.AreEqual(1, LastGadget.PlayerDamages.Count);

            Start("rooftop");
            ToAiming();
            float far = Defender.X > 0f ? -cfg.LaneHalfWidth : cfg.LaneHalfWidth;
            Use(auth.ShooterId, Gadgets.Frag, far);
            Run(cfg.FragFuseSeconds + 0.1f);
            Assert.AreEqual(cfg.MaxHp, Defender.Hp);
        }

        [Test]
        public void GadgetsAreRefusedOutOfRoleOrWithoutCharges()
        {
            ToAiming();
            Use(auth.DefenderId, Gadgets.Frag);
            Assert.AreEqual("wrong_role", LastGadget.Reason);
            Use(auth.ShooterId, Gadgets.Smoke);
            Assert.AreEqual("wrong_role", LastGadget.Reason);
            Use(auth.DefenderId, Gadgets.Medkit);
            Assert.AreEqual("full_health", LastGadget.Reason);
            Use(auth.DefenderId, Gadgets.Smoke);
            Assert.AreEqual(GadgetStages.Used, LastGadget.Stage);
            Use(auth.DefenderId, Gadgets.Smoke);
            Assert.AreEqual("no_charge", LastGadget.Reason);
            Use(auth.DefenderId, "rocket");
            Assert.AreEqual("unknown_gadget", LastGadget.Reason);
        }

        [Test]
        public void MedkitHealsButNotAboveMax()
        {
            ToAiming();
            string hit = auth.DefenderId;
            Shoot(new ShotFiredMsg { HitType = HitTypes.Body, TargetId = hit, WorldHit = new[] { Defender.X, 1.2f, Defender.Z } });
            int hurt = Defender.Hp;
            Assert.Less(hurt, cfg.MaxHp);
            // The hit ended the turn; heal the next time this player hides.
            for (int guard = 0; guard < 900 && (auth.DefenderId != hit || auth.State != MatchStates.HidingPhase || auth.Round < 3); guard++) auth.Tick(0.05f);
            Use(hit, Gadgets.Medkit);
            Assert.AreEqual(System.Math.Min(cfg.MaxHp, hurt + cfg.MedkitHeal), Defender.Hp);
            Assert.AreEqual(Defender.Hp, LastGadget.Hp);
        }

        [Test]
        public void SmokeKeepsTheDefendersPlaceSecretFromTheShooterOnly()
        {
            ToAiming();
            string shooter = auth.ShooterId, defender = auth.DefenderId;
            float before = Defender.X;
            Use(defender, Gadgets.Smoke);
            outbox.Sent.Clear();
            for (int i = 0; i < 10; i++) { Move(defender, before > 0f ? before - 0.15f * (i + 1) : before + 0.15f * (i + 1), Stances.Crouching); Run(0.1f); }
            Assert.AreNotEqual(before, Defender.X);
            Use(defender, "rocket");      // denied: must not leak anything either
            auth.SendFullSync(shooter);
            auth.SendFullSync(defender);
            Assert.AreEqual(17f, System.Math.Abs(Defender.Z), 0.001f);
            foreach (var s in outbox.Of<StateSyncMsg>(OpCodes.StateSync, shooter))
                Assert.AreNotEqual(17f, System.Math.Abs(s.Players.Find(p => p.UserId == defender).Z), "depth is a secret too");
            Assert.IsEmpty(outbox.Of<PlayerMoveMsg>(OpCodes.PlayerMove, shooter), "no live moves through smoke");
            foreach (var s in outbox.Of<StateSyncMsg>(OpCodes.StateSync, shooter))
                Assert.AreEqual(before, s.Players.Find(p => p.UserId == defender).X, 0.001f);
            Assert.AreEqual(Defender.X, outbox.Of<StateSyncMsg>(OpCodes.StateSync, defender).Last().Players.Find(p => p.UserId == defender).X, 0.001f);
            Assert.IsEmpty(outbox.Of<GadgetEventMsg>(OpCodes.GadgetEvent, shooter), "a refusal goes to the sender only");
        }

        [Test]
        public void HidingPhaseSyncDoesNotLeakTheDefender()
        {
            ToHiding();
            string shooter = auth.ShooterId, defender = auth.DefenderId;
            float before = Defender.X;
            for (int i = 0; i < 5; i++) { Move(defender, before + 0.2f * (i + 1)); Run(0.1f); }
            auth.SendFullSync(shooter);
            Assert.AreEqual(before, outbox.Of<StateSyncMsg>(OpCodes.StateSync, shooter).Last().Players.Find(p => p.UserId == defender).X, 0.001f);
        }

        [Test]
        public void PropsWearDownAndBreakOnce()
        {
            ToAiming();
            var prop = auth.Props.First(p => p.Side == Defender.Side && p.Kind == "crate");
            int shots = 0;
            while (!prop.Broken && shots++ < 12)
            {
                if (auth.State == MatchStates.AimingShootingPhase && Defender.Side == prop.Side) Shoot(new ShotFiredMsg { HitType = HitTypes.Miss, Pierced = new List<PierceMsg> { new PierceMsg { Kind = HitTypes.Prop, Id = prop.PropId } } });
                Run(0.8f);
                if (Defender.Side != prop.Side) { Run(cfg.AimingSeconds + cfg.HidingSeconds); }
            }
            Assert.IsTrue(prop.Broken);
            Assert.LessOrEqual(shots, 6);
            Assert.AreEqual(1, outbox.Of<PropStateMsg>(OpCodes.PropState).Count(m => m.PropId == prop.PropId && m.Broken));
        }

        [Test]
        public void EveryArenaIsMirroredAndHasUniqueIds()
        {
            foreach (var id in ArenaLayouts.All)
            {
                var walls = ArenaLayouts.Walls(id);
                var props = ArenaLayouts.Props(id);
                var barrels = ArenaLayouts.Barrels(id);
                Assert.IsNotEmpty(walls);
                foreach (var w in walls.Where(w => w.Side == 0))
                    Assert.IsTrue(walls.Any(o => o.Side == 1 && o.X == -w.X && o.Z == -w.Z && o.Width == w.Width), id + " " + w.WallId);
                foreach (var p in props.Where(p => p.Side == 0))
                    Assert.IsTrue(props.Any(o => o.Side == 1 && o.X == -p.X && o.Z == -p.Z && o.Kind == p.Kind), id + " " + p.PropId);
                var ids = walls.Select(w => w.WallId).Concat(props.Select(p => p.PropId)).Concat(barrels.Select(b => b.BarrelId)).ToList();
                CollectionAssert.AllItemsAreUnique(ids);
                Assert.GreaterOrEqual(walls.Count(w => w.Side == 0) + props.Count(p => p.Side == 0), 6, id + " has enough cover");
            }
        }

        [Test]
        public void SuddenDeathRaisesDamageAndIsAnnounced()
        {
            ToAiming();
            int guard = 60;
            while (auth.Round < cfg.SuddenDeathRound && guard-- > 0) Run(cfg.AimingSeconds + 1f);
            Assert.IsTrue(auth.SuddenDeath);
            while (auth.State != MatchStates.AimingShootingPhase) Run(0.1f);
            Shoot(new ShotFiredMsg { HitType = HitTypes.Body, TargetId = auth.DefenderId, WorldHit = new[] { Defender.X, 1.2f, Defender.Z } });
            int expected = (int)System.Math.Floor(WeaponCatalog.Get("rifle_scout").Damage * cfg.SuddenDeathMultiplier + 0.5);
            Assert.AreEqual(expected, outbox.Of<ShotResultMsg>(OpCodes.ShotResult).Last().DamageDealt);
            Assert.IsTrue(outbox.Of<StateSyncMsg>(OpCodes.StateSync).Last().SuddenDeath);
        }
    }
}
