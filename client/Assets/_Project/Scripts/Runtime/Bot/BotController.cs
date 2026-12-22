using System.Collections.Generic;
using SniperDuel.App;
using SniperDuel.Gameplay;
using SniperDuel.Match;
using SniperDuel.Protocol;
using SniperDuel.Rules;
using UnityEngine;

namespace SniperDuel.Bot
{
    /// <summary>
    /// Computer opponent. It is just another client of the authority and plays by a person's rules: it aims at where
    /// it last SAW the enemy (not where they are), needs time to react, and has no hidden bonuses.
    /// The server-side bot lives in server/src/bot.ts.
    /// </summary>
    public sealed class BotController : MonoBehaviour
    {
        MatchSession link;
        DuelConfig cfg;
        BotProfile brain;
        StateSyncMsg last;
        string me, lastState;
        int lastRound = -1;
        System.Random rng;

        // hiding
        float x, targetX;
        bool crouch, peeking;
        float moveTimer, peekTimer, relocateTimer, exposedFor, laserFor, checkTimer, settleTimer;
        float dodgeIn = -1f, dodgeX;
        Vector3 threatEye, threatDir;
        float threatAge = 99f;

        // shooting
        float realX;                // from the network; used only to test whether the enemy can be seen
        bool realCrouch;
        float seenX;                // what the bot believes
        bool seenCrouch;
        float seenFor;
        int blindShots;
        float thinkTimer, aimSendTimer, swayTime;
        bool waitingResult;
        Vector3 aimDir;
        Vector3? aimTarget;
        float aimTargetX;
        bool smoked;
        float gadgetTimer;

        /// <summary>Pose, for a view that shows this bot as the local player (bot-against-bot checks).</summary>
        public float X => x;
        public bool Crouching => crouch && !peeking;

        public static BotController Create(MatchSession link, DuelConfig cfg, BotProfile profile, int seed)
        {
            var bot = new GameObject("BotController").AddComponent<BotController>();
            bot.link = link;
            bot.cfg = cfg;
            bot.brain = profile ?? BotProfile.For(0.5f, BotStyle.Steady);
            bot.me = link.LocalUserId;
            bot.rng = new System.Random(seed);
            link.StateSync += bot.OnState;
            link.PlayerMove += bot.OnEnemyMove;
            link.ShotResult += bot.OnShotResult;
            link.AimUpdate += bot.OnEnemyAim;
            link.Gadget += bot.OnGadget;
            return bot;
        }

        void OnDestroy()
        {
            if (link == null) return;
            link.StateSync -= OnState;
            link.PlayerMove -= OnEnemyMove;
            link.ShotResult -= OnShotResult;
            link.AimUpdate -= OnEnemyAim;
            link.Gadget -= OnGadget;
        }

        float Rand(float a, float b) => a + (float)rng.NextDouble() * (b - a);
        bool Chance(float p) => rng.NextDouble() < p;
        float Reaction => brain.Reaction * Rand(0.8f, 1.3f);

        PlayerState Mine => last?.Players.Find(p => p.UserId == me);
        int MySide => Mine?.Side ?? 1;
        float Sign => MySide == 0 ? 1f : -1f;           // towards the enemy
        float MyZ => -Sign * cfg.SideZ;
        float EnemyZ => Sign * cfg.SideZ;
        float MyFiringZ => -Sign * cfg.FiringZ;
        float EnemyFiringZ => Sign * cfg.FiringZ;
        static float HeadY(bool crouched) => crouched ? 1.17f : 1.65f;
        static float ChestY(bool crouched) => crouched ? 0.75f : 1.15f;
        static bool Blocked(Vector3 from, Vector3 to) => Physics.Linecast(from, to, Layers.CoverMask, QueryTriggerInteraction.Ignore);

        // ---------------------------------------------------------------- what the bot is told

        void OnState(StateSyncMsg s)
        {
            last = s;
            var mine = Mine;
            var enemy = s.Players.Find(p => p.UserId != me);
            if (mine != null && (lastState == null || s.Full)) x = targetX = mine.X;
            smoked = s.SmokeLeft > 0f;
            if (enemy != null && s.State != MatchStates.HidingPhase && !smoked) { realX = enemy.X; realCrouch = enemy.Stance == Stances.Crouching; }
            if (s.State == lastState && s.Round == lastRound) return;
            bool newTurn = s.Round != lastRound || lastState == MatchStates.HidingPhase;
            lastState = s.State;
            lastRound = s.Round;

            if (s.State == MatchStates.HidingPhase && s.DefenderId == me) BeginHiding();
            if (s.State == MatchStates.AimingShootingPhase && s.ActiveShooterId == me && newTurn) BeginShooting(mine);
        }

        void OnEnemyMove(PlayerMoveMsg m)
        {
            if (m.UserId == me) return;
            realX = m.X;
            realCrouch = m.Stance == Stances.Crouching;
        }

        void OnEnemyAim(AimUpdateMsg m)
        {
            if (m.UserId == me || m.Origin == null || m.Dir == null) return;
            threatEye = WallChunk.ToVector(m.Origin);
            threatDir = WallChunk.ToVector(m.Dir);
            threatAge = 0f;
        }

        void OnShotResult(ShotResultMsg r)
        {
            if (!r.Valid) { if (r.ShooterId == me) waitingResult = false; return; }
            if (r.ShooterId == me)
            {
                waitingResult = false;
                thinkTimer = Rand(brain.ThinkMin, brain.ThinkMax) * 0.6f;
                aimTarget = null;
                if (r.DamageDealt > 0) blindShots = 0;
                else if (seenFor <= 0f && ++blindShots >= 2) GuessAgain();
            }
            else if (r.TargetId == me && r.DamageDealt > 0) settleTimer = Mathf.Min(settleTimer, Reaction); // that spot is known now
        }

        void OnGadget(GadgetEventMsg g)
        {
            if (g.Gadget != Gadgets.Frag || g.Stage != GadgetStages.Used || g.UserId == me || last?.DefenderId != me) return;
            if (Mathf.Abs(g.X - x) > cfg.FragRadius + 0.3f || !Chance(brain.Dodge)) return;
            dodgeIn = Reaction;
            dodgeX = g.X;
        }

        // ---------------------------------------------------------------- hiding

        void BeginHiding()
        {
            ChooseCover(null);
            peeking = false;
            peekTimer = Chance(brain.Peek) ? Rand(cfg.HidingSeconds + 2f, cfg.HidingSeconds + 7f) : -1f;
            relocateTimer = cfg.HidingSeconds + Rand(0.6f, 1.4f) * brain.StaySeconds;
            gadgetTimer = Rand(1f, cfg.HidingSeconds + 3f);
            exposedFor = laserFor = 0f;
            settleTimer = 99f;
            dodgeIn = -1f;
            threatAge = 99f;
        }

        Vector3 ShooterEye()
        {
            if (threatAge < 1f) return threatEye;
            var shooter = last.Players.Find(p => p.UserId != me);
            return new Vector3(shooter != null ? shooter.X : 0f, 1.6f, EnemyFiringZ);
        }

        /// <summary>Scores spots along the lane by how well they hide the bot. Weaker bots judge less accurately.</summary>
        /// <param name="avoid">Lane position to get away from: a grenade, or the spot that was found out.</param>
        void ChooseCover(float? avoid, float avoidRadius = 1.2f)
        {
            Vector3 eye = ShooterEye();
            float best = float.MinValue;
            for (float cx = -cfg.LaneHalfWidth + 0.3f; cx <= cfg.LaneHalfWidth - 0.3f; cx += 0.4f)
            for (int c = 0; c < 2; c++)
            {
                bool cr = c == 1;
                float score = 0f;
                if (Blocked(eye, new Vector3(cx, HeadY(cr), MyZ))) score += 2f;
                if (Blocked(eye, new Vector3(cx, ChestY(cr), MyZ))) score += 2f;
                if (Blocked(eye, new Vector3(cx - 0.25f, ChestY(cr), MyZ)) && Blocked(eye, new Vector3(cx + 0.25f, ChestY(cr), MyZ))) score += 1f;
                if (!cr) score += 0.3f;
                score -= Mathf.Abs(cx - x) * 0.08f;
                score -= NearBarrelPenalty(cx) * brain.Barrels;
                if (avoid.HasValue && Mathf.Abs(cx - avoid.Value) < avoidRadius) score -= 4f;
                score += Rand(0f, brain.CoverError);
                if (score <= best) continue;
                best = score;
                targetX = cx;
                crouch = cr;
            }
        }

        float NearBarrelPenalty(float cx)
        {
            float p = 0f;
            foreach (var b in last.Barrels)
            {
                if (b.Exploded) continue;
                float dx = b.X - cx, dz = b.Z - MyZ;
                if (dx * dx + dz * dz < b.BlastRadius * b.BlastRadius) p += 1.5f;
            }
            return p;
        }

        void Update()
        {
            if (last == null || last.State == MatchStates.MatchEnd) return;
            float dt = Time.deltaTime;
            threatAge += dt;
            if (last.DefenderId == me) UpdateDefender(dt);
            if (last.ActiveShooterId == me && last.State == MatchStates.AimingShootingPhase) UpdateShooter(dt);
        }

        void UpdateDefender(float dt)
        {
            UpdateDefenderGadgets(dt);
            if (dodgeIn > 0f && (dodgeIn -= dt) <= 0f)
            {
                peeking = false;
                ChooseCover(dodgeX, cfg.FragRadius + 0.3f);
            }
            else if (dodgeIn <= 0f && (last.State == MatchStates.AimingShootingPhase || last.State == MatchStates.ResolveShot)) UpdateUnderFire(dt);

            x = Mathf.MoveTowards(x, targetX, 3.6f * dt);
            moveTimer -= dt;
            if (moveTimer > 0f) return;
            moveTimer = 0.1f;
            link.Send(OpCodes.PlayerMove, new PlayerMoveMsg { X = Mathf.Round(x * 100f) / 100f, Z = MyZ, Stance = Crouching ? Stances.Crouching : Stances.Standing });
        }

        /// <summary>Leave a spot when it has been shot open, when the laser rests on it, or simply after a while.</summary>
        void UpdateUnderFire(float dt)
        {
            if (peekTimer > 0f && (peekTimer -= dt) <= 0f)
            {
                peeking = true;
                CancelInvoke(nameof(EndPeek));
                Invoke(nameof(EndPeek), Rand(0.6f, 1.3f));
            }

            checkTimer -= dt;
            if (checkTimer <= 0f && Mathf.Abs(x - targetX) < 0.05f && !peeking)
            {
                checkTimer = 0.15f;
                Vector3 eye = ShooterEye();
                bool open = !Blocked(eye, new Vector3(x, ChestY(crouch), MyZ)) || !Blocked(eye, new Vector3(x, HeadY(crouch), MyZ));
                exposedFor = open ? exposedFor + 0.15f : 0f;
                bool laser = false;
                if (threatAge < 0.3f && Mathf.Abs(threatDir.z) > 0.1f)
                    laser = Mathf.Abs(threatEye.x + threatDir.x * (MyZ - threatEye.z) / threatDir.z - x) < 0.35f;
                laserFor = laser ? laserFor + 0.15f : 0f;
            }

            settleTimer -= dt;
            relocateTimer -= dt;
            bool found = settleTimer <= 0f || exposedFor > brain.Reaction + 0.2f || laserFor > brain.Reaction + brain.LaserNerve;
            if (!found && relocateTimer > 0f) return;
            // One decision per scare: go now, or trust the cover for the next few seconds. Without the pause every
            // bot would slip away before each shot and duels would never end.
            if (!found || Chance(brain.Dodge)) ChooseCover(found ? x : (float?)null);
            checkTimer = found ? Rand(2.5f, 4.5f) : 0f;
            exposedFor = laserFor = 0f;
            settleTimer = 99f;
            relocateTimer = Rand(0.6f, 1.4f) * brain.StaySeconds;
        }

        void EndPeek() => peeking = false;

        void UpdateDefenderGadgets(float dt)
        {
            if (gadgetTimer <= 0f || (gadgetTimer -= dt) > 0f) return;
            var mine = Mine;
            if (mine == null) return;
            if (mine.Medkits > 0 && mine.Hp <= mine.MaxHp - cfg.MedkitHeal) link.Send(OpCodes.UseGadget, new UseGadgetMsg { Gadget = Gadgets.Medkit });
            else if (mine.Smokes > 0 && mine.Hp <= brain.SmokeBelowHp) link.Send(OpCodes.UseGadget, new UseGadgetMsg { Gadget = Gadgets.Smoke });
        }

        // ---------------------------------------------------------------- shooting

        void BeginShooting(PlayerState mine)
        {
            thinkTimer = Rand(brain.ThinkMin, brain.ThinkMax);
            waitingResult = false;
            aimDir = Vector3.forward * Sign;
            aimTarget = null;
            blindShots = 0;
            seenFor = 0f;
            // The turn opens with one look at the enemy, exactly like the player's scope does.
            seenX = realX + Rand(-1f, 1f) * brain.MemoryError;
            seenCrouch = realCrouch;
            swayTime = Rand(0f, 100f);
            gadgetTimer = mine != null && mine.Frags > 0 && Chance(brain.Frag) ? Rand(0.8f, 4f) : -1f;
        }

        void Look(Vector3 eye, float dt)
        {
            bool visible = !smoked && (!Blocked(eye, new Vector3(realX, ChestY(realCrouch), EnemyZ)) || !Blocked(eye, new Vector3(realX, HeadY(realCrouch), EnemyZ)));
            seenFor = visible ? seenFor + dt : 0f;
            if (seenFor < brain.Reaction) return;
            blindShots = 0;
            seenCrouch = realCrouch;
            seenX = Mathf.MoveTowards(seenX, realX, 6f * dt); // follows with a small lag
        }

        /// <summary>Two shots into cover found nothing: assume the enemy moved along it.</summary>
        void GuessAgain()
        {
            blindShots = 0;
            seenX = Mathf.Clamp(seenX + (Chance(0.5f) ? 1f : -1f) * Rand(0.8f, 2.4f), -cfg.LaneHalfWidth + 0.3f, cfg.LaneHalfWidth - 0.3f);
        }

        void UpdateShooter(float dt)
        {
            Vector3 eye = new Vector3(x, 1.6f, MyFiringZ);
            Look(eye, dt);
            if (aimTarget == null || Mathf.Abs(aimTargetX - seenX) > 0.12f)
            {
                aimTarget = ChooseAimPoint(eye);
                aimTargetX = seenX;
            }
            Vector3 wanted = (aimTarget.Value - eye).normalized;
            swayTime += dt;
            Vector3 swayed = Quaternion.Euler((Mathf.PerlinNoise(swayTime, 3f) - 0.5f) * brain.Spread, (Mathf.PerlinNoise(7f, swayTime) - 0.5f) * brain.Spread, 0f) * wanted;
            // Fast across the street, slower for the last bit, like a thumb on glass.
            float angle = Vector3.Angle(aimDir, swayed);
            aimDir = Vector3.RotateTowards(aimDir, swayed, Mathf.Clamp(angle * 2.5f, 3f, brain.TurnSpeed) * Mathf.Deg2Rad * dt, 0f);

            aimSendTimer -= dt;
            if (aimSendTimer <= 0f)
            {
                aimSendTimer = 1f / 12f;
                link.Send(OpCodes.AimUpdate, new AimUpdateMsg { Origin = ShotCaster.V(eye), Dir = ShotCaster.V(aimDir) });
            }

            if (gadgetTimer > 0f && (gadgetTimer -= dt) <= 0f)
                link.Send(OpCodes.UseGadget, new UseGadgetMsg { Gadget = Gadgets.Frag, X = seenX + Rand(-1f, 1f) * (0.3f + brain.MemoryError) });

            if (waitingResult || last.ShotsLeft <= 0) return;
            thinkTimer -= dt;
            // Don't let the clock run out with bullets left.
            bool hurry = last.Timer > 0f && turnClock > cfg.AimingSeconds - 2.5f;
            if ((thinkTimer > 0f && !hurry) || Vector3.Angle(aimDir, wanted) > 1.5f) return;

            float spread = brain.Spread * (smoked ? 1.8f : 1f) * 0.5f;
            Vector3 dir = Quaternion.AngleAxis(Rand(-spread, spread), Vector3.up) * Quaternion.AngleAxis(Rand(-spread, spread) * 0.6f, Vector3.right) * wanted;
            waitingResult = true;
            link.Send(OpCodes.ShotFired, ShotCaster.Trace(eye, dir, me, out Vector3 _));
        }

        float turnClock;
        void LateUpdate()
        {
            if (last != null && last.ActiveShooterId == me && last.State == MatchStates.AimingShootingPhase) turnClock += Time.deltaTime;
            else if (last == null || last.State != MatchStates.ResolveShot) turnClock = 0f;
        }

        Vector3 ChooseAimPoint(Vector3 eye)
        {
            var head = new Vector3(seenX, HeadY(seenCrouch), EnemyZ);
            var chest = new Vector3(seenX, ChestY(seenCrouch), EnemyZ);
            bool headOpen = !Blocked(eye, head), chestOpen = !Blocked(eye, chest);
            if (headOpen && (!chestOpen || Chance(brain.HeadShots))) return head;
            if (chestOpen) return chest;

            // Hidden: a barrel close by is the best option, otherwise open the cover where they should be.
            foreach (var b in last.Barrels)
            {
                if (b.Exploded) continue;
                float dx = b.X - seenX, dz = b.Z - EnemyZ;
                if (dx * dx + dz * dz > b.BlastRadius * b.BlastRadius * 0.8f) continue;
                var at = new Vector3(b.X, b.Y, b.Z);
                if (Chance(brain.Barrels) && !Blocked(eye, at + (eye - at).normalized * 0.45f)) return at;
            }
            return chest;
        }
    }
}
