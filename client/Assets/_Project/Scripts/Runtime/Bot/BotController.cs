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
    /// Offline practice opponent. It is just another client of the local authority: it only knows what the
    /// protocol tells it (no peeking during blind hiding) and uses Unity physics for visibility and shots.
    /// The online bot lives in the Nakama module (server/src/bot.ts).
    /// </summary>
    public sealed class BotController : MonoBehaviour
    {
        public sealed class Difficulty
        {
            public float AimSpreadDeg = 1.4f;
            public float ThinkMin = 1.2f, ThinkMax = 3.2f;
            public float PeekChance = 0.35f;      // per aiming phase, chance to expose itself briefly
            public float HeadshotBias = 0.3f;
            public float BarrelAwareness = 0.7f;  // chance to use a barrel near the target
            public static Difficulty Normal => new Difficulty();
        }

        MatchSession link;
        DuelConfig cfg;
        Difficulty diff;
        StateSyncMsg last;
        string me;
        string lastState;
        int lastRound = -1;
        System.Random rng;

        // defender
        float x, targetX;
        bool crouch;
        float moveTimer, peekTimer, relocateTimer;
        bool peeking;

        // shooter
        float thinkTimer;
        bool waitingResult;
        float enemyX;
        bool enemyCrouched;
        Vector3 aimDir;
        float aimSendTimer;
        Vector3? aimTarget;
        float aimTargetEnemyX;

        public static BotController Create(MatchSession link, DuelConfig cfg, Difficulty difficulty, int seed)
        {
            var bot = new GameObject("BotController").AddComponent<BotController>();
            bot.link = link;
            bot.cfg = cfg;
            bot.diff = difficulty ?? Difficulty.Normal;
            bot.me = link.LocalUserId;
            bot.rng = new System.Random(seed);
            link.StateSync += bot.OnState;
            link.PlayerMove += bot.OnEnemyMove;
            link.ShotResult += bot.OnShotResult;
            return bot;
        }

        void OnDestroy()
        {
            if (link == null) return;
            link.StateSync -= OnState;
            link.PlayerMove -= OnEnemyMove;
            link.ShotResult -= OnShotResult;
        }

        float Rand(float a, float b) => a + (float)rng.NextDouble() * (b - a);

        void OnState(StateSyncMsg s)
        {
            last = s;
            var mine = s.Players.Find(p => p.UserId == me);
            var enemy = s.Players.Find(p => p.UserId != me);
            if (mine != null && (lastState == null || s.Full)) { x = targetX = mine.X; }
            if (enemy != null && s.State != MatchStates.HidingPhase) { enemyX = enemy.X; enemyCrouched = enemy.Stance == Stances.Crouching; }
            if (s.State == lastState && s.Round == lastRound) return;
            lastState = s.State;
            lastRound = s.Round;

            if (s.State == MatchStates.HidingPhase && s.DefenderId == me)
            {
                ChooseCover();
                peeking = false;
                peekTimer = rng.NextDouble() < diff.PeekChance ? Rand(cfg.HidingSeconds + 2f, cfg.HidingSeconds + 7f) : -1f;
                relocateTimer = Rand(4f, 9f) + cfg.HidingSeconds;
            }
            if (s.State == MatchStates.AimingShootingPhase && s.ActiveShooterId == me)
            {
                thinkTimer = Rand(diff.ThinkMin, diff.ThinkMax);
                waitingResult = false;
                aimDir = Facing;
                aimTarget = null;
            }
        }

        void OnEnemyMove(PlayerMoveMsg m)
        {
            if (m.UserId == me) return;
            enemyX = m.X;
            enemyCrouched = m.Stance == Stances.Crouching;
        }

        void OnShotResult(ShotResultMsg r)
        {
            if (r.ShooterId != me) return;
            waitingResult = false;
            thinkTimer = Rand(diff.ThinkMin * 0.6f, diff.ThinkMax * 0.7f);
            aimTarget = null;
        }

        Vector3 Facing => MySide == 0 ? Vector3.forward : Vector3.back;
        int MySide => last?.Players.Find(p => p.UserId == me)?.Side ?? 1;
        float MyZ => MySide == 0 ? -cfg.SideZ : cfg.SideZ;
        float EnemyZ => MySide == 0 ? cfg.SideZ : -cfg.SideZ;
        float EnemyFiringZ => MySide == 0 ? cfg.FiringZ : -cfg.FiringZ;
        float MyFiringZ => MySide == 0 ? -cfg.FiringZ : cfg.FiringZ;

        void Update()
        {
            if (last == null || last.State == MatchStates.MatchEnd) return;
            float dt = Time.deltaTime;
            if (last.DefenderId == me) UpdateDefender(dt);
            if (last.ActiveShooterId == me && last.State == MatchStates.AimingShootingPhase) UpdateShooter(dt);
        }

        // ---------------------------------------------------------------- hiding

        void ChooseCover()
        {
            // Sample lane positions and score how well each hides from the enemy's firing step.
            var shooter = last.Players.Find(p => p.UserId != me);
            Vector3 eye = new Vector3(shooter != null ? shooter.X : 0f, 1.6f, EnemyFiringZ);
            float best = float.MinValue;
            var candidates = new List<(float x, bool crouch, float score)>();
            for (float cx = -cfg.LaneHalfWidth + 0.3f; cx <= cfg.LaneHalfWidth - 0.3f; cx += 0.4f)
            {
                for (int c = 0; c < 2; c++)
                {
                    bool cr = c == 1;
                    float head = cr ? 0.95f : 1.65f;
                    float chest = cr ? 0.6f : 1.15f;
                    float score = 0f;
                    if (Blocked(eye, new Vector3(cx, head, MyZ))) score += 2f;
                    if (Blocked(eye, new Vector3(cx, chest, MyZ))) score += 2f;
                    if (Blocked(eye, new Vector3(cx - 0.25f, chest, MyZ)) && Blocked(eye, new Vector3(cx + 0.25f, chest, MyZ))) score += 1f;
                    if (!cr) score += 0.5f;                           // prefer standing cover (can't be hit while crouching under low walls... but tall walls are best)
                    score -= Mathf.Abs(cx - x) * 0.08f;               // mild preference for short moves
                    score -= NearBarrelPenalty(cx);
                    score += Rand(0f, 0.6f);                          // variety
                    candidates.Add((cx, cr, score));
                    best = Mathf.Max(best, score);
                }
            }
            var pick = candidates.Find(cnd => Mathf.Approximately(cnd.score, best));
            targetX = pick.x;
            crouch = pick.crouch;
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

        static bool Blocked(Vector3 from, Vector3 to) => Physics.Linecast(from, to, Layers.CoverMask, QueryTriggerInteraction.Ignore);

        void UpdateDefender(float dt)
        {
            if (last.State == MatchStates.AimingShootingPhase || last.State == MatchStates.ResolveShot)
            {
                if (peekTimer > 0f)
                {
                    peekTimer -= dt;
                    if (peekTimer <= 0f) { peeking = true; peekTimer = -1f; Invoke(nameof(EndPeek), Rand(0.8f, 1.6f)); }
                }
                relocateTimer -= dt;
                if (relocateTimer <= 0f) { relocateTimer = Rand(5f, 10f); ChooseCover(); }
            }
            x = Mathf.MoveTowards(x, targetX, 3.6f * dt);
            moveTimer -= dt;
            if (moveTimer <= 0f)
            {
                moveTimer = 0.1f;
                link.Send(OpCodes.PlayerMove, new PlayerMoveMsg
                {
                    X = Mathf.Round(x * 100f) / 100f,
                    Z = MyZ,
                    Stance = crouch && !peeking ? Stances.Crouching : Stances.Standing,
                });
            }
        }

        void EndPeek() => peeking = false;

        // ---------------------------------------------------------------- shooting

        void UpdateShooter(float dt)
        {
            Vector3 eye = new Vector3(x, 1.6f, MyFiringZ);
            if (aimTarget == null || Mathf.Abs(aimTargetEnemyX - enemyX) > 0.3f)
            {
                aimTarget = ChooseAimPoint(eye, out _);
                aimTargetEnemyX = enemyX;
            }
            Vector3 targetPoint = aimTarget.Value;
            Vector3 wanted = (targetPoint - eye).normalized;
            aimDir = Vector3.RotateTowards(aimDir, wanted, 0.9f * dt, 0f);

            aimSendTimer -= dt;
            if (aimSendTimer <= 0f)
            {
                aimSendTimer = 1f / 12f;
                link.Send(OpCodes.AimUpdate, new AimUpdateMsg { Origin = ShotCaster.V(eye), Dir = ShotCaster.V(aimDir) });
            }

            if (waitingResult || last.ShotsLeft <= 0) return;
            thinkTimer -= dt;
            if (thinkTimer > 0f || Vector3.Angle(aimDir, wanted) > 2f) return;

            Vector3 shotDir = Quaternion.AngleAxis(Rand(-diff.AimSpreadDeg, diff.AimSpreadDeg), Vector3.up)
                              * Quaternion.AngleAxis(Rand(-diff.AimSpreadDeg, diff.AimSpreadDeg) * 0.6f, Vector3.right) * wanted;
            var msg = ShotCaster.Trace(eye, shotDir, me, out _);
            waitingResult = true;
            link.Send(OpCodes.ShotFired, msg);
        }

        Vector3 ChooseAimPoint(Vector3 eye, out bool exposed)
        {
            float head = enemyCrouched ? 0.95f : 1.65f;
            float chest = enemyCrouched ? 0.6f : 1.15f;
            Vector3 headP = new Vector3(enemyX, head, EnemyZ);
            Vector3 chestP = new Vector3(enemyX, chest, EnemyZ);
            exposed = false;
            if (!Blocked(eye, headP) && rng.NextDouble() < diff.HeadshotBias + 0.2f) { exposed = true; return headP; }
            if (!Blocked(eye, chestP)) { exposed = true; return chestP; }
            if (!Blocked(eye, headP)) { exposed = true; return headP; }

            // Hidden: a barrel close to the target is the best option, otherwise carve through the cover.
            foreach (var b in last.Barrels)
            {
                if (b.Exploded) continue;
                float dx = b.X - enemyX, dz = b.Z - EnemyZ;
                if (dx * dx + dz * dz > b.BlastRadius * b.BlastRadius * 0.8f) continue;
                if ((rng.NextDouble() < diff.BarrelAwareness) && !Blocked(eye, new Vector3(b.X, b.Y, b.Z) + (eye - new Vector3(b.X, b.Y, b.Z)).normalized * 0.45f))
                    return new Vector3(b.X, b.Y, b.Z);
            }
            return chestP; // ray hits the wall in front of the target -> WALL impact opens a hole
        }
    }
}
