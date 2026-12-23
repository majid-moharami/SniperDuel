using System.Collections.Generic;
using SniperDuel.App;
using SniperDuel.Arena;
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
        float x, z, targetX, targetZ;
        string stance = Stances.Standing;
        bool peeking;
        float moveTimer, peekTimer, relocateTimer, exposedFor, laserFor, checkTimer, settleTimer;
        float dodgeIn = -1f;
        Vector2 dodgeFrom;
        Vector3 threatEye, threatDir;
        float threatAge = 99f;
        readonly MatchObstacles obstacles = new MatchObstacles();

        // shooting
        Vector2 real;               // from the network; used only to test whether the enemy can be seen
        string realStance = Stances.Standing;
        Vector2 seen;               // what the bot believes
        string seenStance = Stances.Standing;
        float seenFor;
        float heardRadius;          // how rough the last noise was; 0 = it saw the enemy
        NoiseTracker ears;
        readonly List<Vector2> tried = new List<Vector2>();   // places it already shot at this turn
        float thinkTimer, aimSendTimer, swayTime, steadyFor;
        bool waitingResult;
        Vector3 aimDir;
        Vector3? aimTarget;
        Vector2 aimError, aimedAt;
        bool smoked;
        Vector2 heard;
        float gadgetTimer;

        /// <summary>Pose, for a view that shows this bot as the local player (bot-against-bot checks).</summary>
        public float X => x;
        public float Z => z;
        public string Stance => shownStance;
        string shownStance = Stances.Standing;

        public static BotController Create(MatchSession link, DuelConfig cfg, BotProfile profile, int seed)
        {
            var bot = new GameObject("BotController").AddComponent<BotController>();
            bot.link = link;
            bot.cfg = cfg;
            bot.brain = profile ?? BotProfile.For(0.5f, BotStyle.Steady);
            bot.me = link.LocalUserId;
            bot.rng = new System.Random(seed);
            bot.ears = new NoiseTracker(seed + 1);
            link.StateSync += bot.OnState;
            link.PlayerMove += bot.OnEnemyMove;
            link.ShotResult += bot.OnShotResult;
            link.AimUpdate += bot.OnEnemyAim;
            link.Gadget += bot.OnGadget;
            link.PropState += bot.OnPropState;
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
            link.PropState -= OnPropState;
        }

        float Rand(float a, float b) => a + (float)rng.NextDouble() * (b - a);
        bool Chance(float p) => rng.NextDouble() < p;
        float Reaction => brain.Reaction * Rand(0.8f, 1.3f);

        PlayerState Mine => last?.Players.Find(p => p.UserId == me);
        int MySide => Mine?.Side ?? 1;
        float Sign => MySide == 0 ? 1f : -1f;           // towards the enemy
        float MyFiringZ => -Sign * cfg.FiringZ;
        float EnemyFiringZ => Sign * cfg.FiringZ;

        // Same places as the hitboxes of CharacterAvatar.
        static Vector3 Head(float x, float z, string stance, float facing) =>
            stance == Stances.Prone ? new Vector3(x, 0.45f, z + 0.5f * facing) : new Vector3(x, stance == Stances.Crouching ? 1.17f : 1.66f, z);
        static Vector3 Chest(float x, float z, string stance, float facing) =>
            stance == Stances.Prone ? new Vector3(x, 0.25f, z + 0.1f * facing) : new Vector3(x, stance == Stances.Crouching ? 0.78f : 1.2f, z);

        static bool Blocked(Vector3 from, Vector3 to) => Physics.Linecast(from, to, Layers.CoverMask, QueryTriggerInteraction.Ignore);

        static readonly RaycastHit[] between = new RaycastHit[16];

        /// <summary>0 = open, 1 = hidden but bullets get through, 2 = behind armour.</summary>
        static int CoverBetween(Vector3 from, Vector3 to)
        {
            Vector3 d = to - from;
            int n = Physics.RaycastNonAlloc(from, d.normalized, between, d.magnitude, Layers.CoverMask, QueryTriggerInteraction.Ignore), best = 0;
            for (int i = 0; i < n; i++)
            {
                var prop = between[i].collider.GetComponent<PropView>();
                best = Mathf.Max(best, prop != null && prop.Heavy ? 2 : 1);
            }
            return best;
        }

        // ---------------------------------------------------------------- what the bot is told

        void OnState(StateSyncMsg s)
        {
            last = s;
            var mine = Mine;
            var enemy = s.Players.Find(p => p.UserId != me);
            if (s.Walls != null) obstacles.Walls = s.Walls;
            if (s.Props != null) obstacles.Props = s.Props;
            obstacles.Barrels = s.Barrels;
            if (mine != null && (lastState == null || s.Full)) { x = targetX = mine.X; z = targetZ = mine.Z; }
            smoked = s.SmokeLeft > 0f;
            if (enemy != null && s.State != MatchStates.HidingPhase && !smoked) { real = new Vector2(enemy.X, enemy.Z); realStance = Stances.Clean(enemy.Stance); }
            if (s.State == lastState && s.Round == lastRound) return;
            bool newTurn = s.Round != lastRound || lastState == MatchStates.HidingPhase;
            lastState = s.State;
            lastRound = s.Round;

            if (s.State == MatchStates.HidingPhase && s.DefenderId == me && mine != null) { x = mine.X; z = mine.Z; BeginHiding(); }
            if (s.State == MatchStates.AimingShootingPhase && s.ActiveShooterId == me && newTurn) BeginShooting(mine);
        }

        void OnEnemyMove(PlayerMoveMsg m)
        {
            if (m.UserId == me) return;
            real = new Vector2(m.X, m.Z);
            realStance = Stances.Clean(m.Stance);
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
                if (r.DamageDealt <= 0 && seenFor <= 0f) GuessAgain();
            }
            else if (r.TargetId == me && r.DamageDealt > 0) settleTimer = Mathf.Min(settleTimer, Reaction); // that spot is known now
        }

        void OnGadget(GadgetEventMsg g)
        {
            if (g.Gadget != Gadgets.Frag || g.Stage != GadgetStages.Used || g.UserId == me || last?.DefenderId != me) return;
            if (new Vector2(g.X - x, g.Z - z).magnitude > cfg.FragRadius + 0.3f || !Chance(brain.Dodge)) return;
            dodgeIn = Reaction;
            dodgeFrom = new Vector2(g.X, g.Z);
        }

        void OnPropState(PropStateMsg m)
        {
            var p = obstacles.Props.Find(o => o.PropId == m.PropId);
            if (p != null) p.Broken = m.Broken;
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

        /// <summary>
        /// Scores places all over its own side by how well they hide the bot and whether anything there stops a
        /// bullet. Weaker bots judge less accurately.
        /// </summary>
        /// <param name="avoid">Place to get away from: a grenade, or the spot that was found out.</param>
        void ChooseCover(Vector2? avoid, float avoidRadius = 1.2f)
        {
            Vector3 eye = ShooterEye();
            float best = float.MinValue;
            foreach (var spot in Spots(MySide, obstacles))
            {
                float cx = spot.x, cz = spot.y;
                MoveRules.Resolve(cfg, MySide, ref cx, ref cz, obstacles.Walls, obstacles.Props, obstacles.Barrels);
                float place = -Vector2.Distance(new Vector2(cx, cz), new Vector2(x, z)) * 0.1f - NearBarrelPenalty(cx, cz) * brain.Barrels;
                if (avoid.HasValue && Vector2.Distance(new Vector2(cx, cz), avoid.Value) < avoidRadius) place -= 4f;
                foreach (string st in AllStances)
                {
                    int head = CoverBetween(eye, Head(cx, cz, st, Sign)), chest = CoverBetween(eye, Chest(cx, cz, st, Sign));
                    float score = place + (head > 0 ? 2f : 0f) + (chest > 0 ? 2f : 0f);
                    if (head == 2) score += brain.Armour;
                    if (chest == 2) score += brain.Armour;
                    if (chest > 0)
                    {
                        Vector3 c = Chest(cx, cz, st, Sign);
                        if (Blocked(eye, c + Vector3.left * 0.25f) && Blocked(eye, c + Vector3.right * 0.25f)) score += 1f;
                    }
                    if (st == Stances.Prone) score -= 0.5f;     // safe but slow to leave
                    else if (st == Stances.Standing) score += 0.2f;
                    score += Rand(0f, brain.CoverError);
                    if (score <= best) continue;
                    best = score;
                    targetX = cx;
                    targetZ = cz;
                    stance = st;
                }
            }
        }

        static readonly string[] AllStances = { Stances.Standing, Stances.Crouching, Stances.Prone };

        /// <summary>Places worth hiding at: behind each piece of cover, close to it and a few steps back, off-centre too.</summary>
        static List<Vector2> Spots(int side, MatchObstacles o)
        {
            var list = new List<Vector2>();
            float back = side == 0 ? -1f : 1f;
            void Behind(float cx, float cz, float width, float depth)
            {
                for (int k = -1; k <= 1; k++)
                {
                    float at = cx + k * Mathf.Max(0f, width * 0.5f - 0.35f);
                    list.Add(new Vector2(at, cz + back * (depth * 0.5f + 0.5f)));
                    list.Add(new Vector2(at * 1.05f, cz + back * (depth * 0.5f + 1.6f)));
                }
            }
            foreach (var w in o.Walls) if (w.Side == side) Behind(w.X, w.Z, w.Width, w.Thickness);
            foreach (var p in o.Props)
                if (p.Side == side && !p.Broken) Behind(p.X, p.Z, ArenaLayouts.PropKinds[p.Kind].Width, ArenaLayouts.PropKinds[p.Kind].Depth);
            return list;
        }

        float NearBarrelPenalty(float cx, float cz)
        {
            float p = 0f;
            foreach (var b in last.Barrels)
            {
                if (b.Exploded) continue;
                float d = new Vector2(b.X - cx, b.Z - cz).magnitude;
                if (d < cfg.BarrelHurtRadius) p += 2.2f * (1f - d / cfg.BarrelHurtRadius);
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
                ChooseCover(dodgeFrom, cfg.FragRadius + 0.3f);
            }
            else if (dodgeIn <= 0f && (last.State == MatchStates.AimingShootingPhase || last.State == MatchStates.ResolveShot)) UpdateUnderFire(dt);

            // Walks at the same speed as a player, around cover, and lies down only once it is there.
            float tx = targetX, tz = targetZ;
            MoveRules.Detour(cfg, MySide, x, z, ref tx, ref tz, obstacles.Walls, obstacles.Props, obstacles.Barrels);
            bool far = Vector2.Distance(new Vector2(x, z), new Vector2(targetX, targetZ)) > 0.6f;
            string gait = far && last.State == MatchStates.HidingPhase ? Stances.Standing : far && stance == Stances.Prone ? Stances.Crouching : stance;
            var next = Vector2.MoveTowards(new Vector2(x, z), new Vector2(tx, tz), MoveRules.Speed(gait) * dt);
            x = next.x;
            z = next.y;
            MoveRules.Resolve(cfg, MySide, ref x, ref z, obstacles.Walls, obstacles.Props, obstacles.Barrels);
            shownStance = peeking ? Stances.Standing : gait;
            moveTimer -= dt;
            if (moveTimer > 0f) return;
            moveTimer = 0.1f;
            link.Send(OpCodes.PlayerMove, new PlayerMoveMsg { X = Mathf.Round(x * 100f) / 100f, Z = Mathf.Round(z * 100f) / 100f, Stance = shownStance });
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
            if (checkTimer <= 0f && Vector2.Distance(new Vector2(x, z), new Vector2(targetX, targetZ)) < 0.08f && !peeking)
            {
                checkTimer = 0.15f;
                Vector3 eye = ShooterEye();
                Vector3 chest = Chest(x, z, stance, Sign);
                bool open = !Blocked(eye, chest) || !Blocked(eye, Head(x, z, stance, Sign));
                exposedFor = open ? exposedFor + 0.15f : 0f;
                bool laser = threatAge < 0.3f && Vector3.Cross(threatDir.normalized, chest - threatEye).magnitude < 0.5f;
                laserFor = laser ? laserFor + 0.15f : 0f;
            }

            settleTimer -= dt;
            relocateTimer -= dt;
            bool found = settleTimer <= 0f || exposedFor > brain.Reaction + 0.2f || laserFor > brain.Reaction + brain.LaserNerve;
            if (!found && relocateTimer > 0f) return;
            // One decision per scare: go now, or trust the cover for the next few seconds. Without the pause every
            // bot would slip away before each shot and duels would never end.
            if (!found || Chance(brain.Dodge)) ChooseCover(found ? new Vector2(x, z) : (Vector2?)null);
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
            seenFor = steadyFor = heardRadius = 0f;
            tried.Clear();
            ears.NewTurn();
            GuessAgain();
            swayTime = Rand(0f, 100f);
            gadgetTimer = mine != null && mine.Frags > 0 && Chance(brain.Frag) ? Rand(0.8f, 4f) : -1f;
        }

        void Look(Vector3 eye, float dt)
        {
            bool visible = !smoked && (!Blocked(eye, Chest(real.x, real.y, realStance, -Sign)) || !Blocked(eye, Head(real.x, real.y, realStance, -Sign)));
            seenFor = visible ? seenFor + dt : 0f;
            if (!smoked && ears.Listen(dt, real.x, real.y, realStance, out var ping) && seenFor < brain.Reaction)
            {
                heard = new Vector2(ping.X, ping.Z);
                heardRadius = ping.Radius;
                tried.Clear();
                GuessAgain();
                thinkTimer = Mathf.Max(thinkTimer, brain.Reaction + 0.4f);
            }
            if (seenFor < brain.Reaction) return;
            heardRadius = 0f;
            seenStance = realStance;
            seen = Vector2.MoveTowards(seen, real, 7f * dt); // follows with a small lag
        }

        /// <summary>Nobody in sight: suspect a piece of cover, big ones first, and not one it already shot through.</summary>
        void GuessAgain()
        {
            aimTarget = null;
            if (heardRadius > 0f)
            {
                // Search the circle, skipping what it already shot at. Weak bots search it sloppily.
                float wide = heardRadius * (0.75f + brain.MemoryError * 0.6f);
                Vector2 choice = heard;
                float far = -1f;
                for (int i = 0; i < 5; i++)
                {
                    var p = heard + new Vector2(Rand(-wide, wide), Rand(-0.5f, 0.5f) * wide);
                    float gap = 9f;
                    foreach (var old in tried) gap = Mathf.Min(gap, Mathf.Abs(old.x - p.x));
                    if (gap <= far) continue;
                    far = gap;
                    choice = p;
                }
                seen = choice;
                seenStance = Chance(0.45f) ? Stances.Crouching : Chance(0.55f) ? Stances.Standing : Stances.Prone;
                tried.Add(choice);
                return;
            }
            float best = float.MinValue;
            Vector2 pick = new Vector2(Rand(-3f, 3f), Sign * cfg.SideZ);
            void Consider(float cx, float cz, float width, float height, bool heavy)
            {
                var at = new Vector2(cx + Rand(-0.35f, 0.35f) * width, cz + Sign * Rand(0.6f, 1.2f));
                float score = width * 0.5f + height * 0.6f + Rand(0f, 2.4f) - (heavy ? 1.2f : 0f);
                foreach (var old in tried) if (Vector2.Distance(old, at) < 1.1f) score -= 1.5f;
                if (score <= best) return;
                best = score;
                pick = at;
                seenStance = height > 1.9f || Chance(0.3f) ? Stances.Standing : Stances.Crouching;
            }
            foreach (var w in obstacles.Walls) if (w.Side != MySide) Consider(w.X, w.Z, w.Width, w.Height, false);
            foreach (var p in obstacles.Props)
            {
                if (p.Side == MySide || p.Broken) continue;
                var k = ArenaLayouts.PropKinds[p.Kind];
                Consider(p.X, p.Z, k.Width, k.Height, k.Heavy);
            }
            seen = pick;
            tried.Add(pick);
        }

        void UpdateShooter(float dt)
        {
            Vector3 eye = new Vector3(x, 1.6f, MyFiringZ);
            Look(eye, dt);
            if (aimTarget == null || Vector2.Distance(aimedAt, seen) > 0.12f)
            {
                if (aimTarget == null)
                {
                    // How far off this shot is held. It is part of the aim, so the laser shows it honestly.
                    float spread = brain.Spread * (smoked ? 1.8f : 1f) * 0.5f;
                    aimError = new Vector2(Rand(-spread, spread) * 0.6f, Rand(-spread, spread));
                }
                aimTarget = ChooseAimPoint(eye);
                aimedAt = seen;
            }
            Vector3 straight = (aimTarget.Value - eye).normalized;
            swayTime += dt;
            // The hand gets calm just before the shot.
            float sway = brain.Spread * (thinkTimer > 0.35f ? 1f : 0f);
            Vector3 wanted = Quaternion.Euler(aimError.x + (Mathf.PerlinNoise(swayTime, 3f) - 0.5f) * sway, aimError.y + (Mathf.PerlinNoise(7f, swayTime) - 0.5f) * sway, 0f) * straight;
            // Fast across the street, slower for the last bit, like a thumb on glass.
            float angle = Vector3.Angle(aimDir, wanted);
            float turn = Mathf.Clamp(angle * 4f, 1.5f, brain.TurnSpeed) * dt;
            // RotateTowards does nothing for the last quarter of a degree, so blend that part.
            aimDir = (angle > 1f ? Vector3.RotateTowards(aimDir, wanted, turn * Mathf.Deg2Rad, 0f) : Vector3.Lerp(aimDir, wanted, turn / Mathf.Max(angle, 0.001f))).normalized;

            aimSendTimer -= dt;
            if (aimSendTimer <= 0f) SendAim(eye);

            if (gadgetTimer > 0f && (gadgetTimer -= dt) <= 0f)
                link.Send(OpCodes.UseGadget, new UseGadgetMsg { Gadget = Gadgets.Frag, X = seen.x + Rand(-1f, 1f) * (0.3f + brain.MemoryError), Z = seen.y });

            if (waitingResult || last.ShotsLeft <= 0) return;
            thinkTimer -= dt;
            // Don't let the clock run out with bullets left.
            bool hurry = last.Timer > 0f && turnClock > cfg.AimingSeconds - 2.5f;
            if (hurry) thinkTimer = Mathf.Min(thinkTimer, 0.3f);
            steadyFor = Vector3.Angle(aimDir, wanted) < 0.12f ? steadyFor + dt : 0f;
            if (thinkTimer > 0f || steadyFor < 0.25f) return;

            // The bullet leaves exactly along the laser everybody can see.
            waitingResult = true;
            steadyFor = 0f;
            SendAim(eye);
            link.Send(OpCodes.ShotFired, ShotCaster.Trace(eye, aimDir, me, out Vector3 _));
        }

        void SendAim(Vector3 eye)
        {
            aimSendTimer = 1f / 12f;
            link.Send(OpCodes.AimUpdate, new AimUpdateMsg { Origin = ShotCaster.V(eye), Dir = ShotCaster.V5(aimDir) });
        }

        float turnClock;
        void LateUpdate()
        {
            if (last != null && last.ActiveShooterId == me && last.State == MatchStates.AimingShootingPhase) turnClock += Time.deltaTime;
            else if (last == null || last.State != MatchStates.ResolveShot) turnClock = 0f;
        }

        Vector3 ChooseAimPoint(Vector3 eye)
        {
            Vector3 head = Head(seen.x, seen.y, seenStance, -Sign), chest = Chest(seen.x, seen.y, seenStance, -Sign);
            if (seenFor > 0f)
            {
                bool headOpen = !Blocked(eye, head), chestOpen = !Blocked(eye, chest);
                if (headOpen && (!chestOpen || Chance(brain.HeadShots))) return head;
                return chest; // through the cover if need be
            }
            // Nobody in sight: a barrel next to the suspected spot is worth more than a blind shot.
            foreach (var b in last.Barrels)
            {
                if (b.Exploded || new Vector2(b.X - seen.x, b.Z - seen.y).magnitude > cfg.BarrelHurtRadius * 0.5f) continue;
                var at = new Vector3(b.X, b.Y, b.Z);
                if (Chance(brain.Barrels * 0.6f) && CoverBetween(eye, at + (eye - at).normalized * 0.45f) < 2) return at;
            }
            return chest;
        }
    }
}
