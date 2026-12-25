using System;
using System.Collections.Generic;
using SniperDuel.Arena;
using SniperDuel.Protocol;

namespace SniperDuel.Rules
{
    /// <summary>
    /// Engine-independent authoritative match logic. This is a C# port of the Nakama match handler in
    /// server/src/match.ts and must keep the same semantics. Offline practice runs it locally; online the
    /// server runs the TypeScript version. Input: JSON payloads per op code (exactly what clients send).
    /// Output: messages through <see cref="IOutbox"/>.
    /// </summary>
    public sealed class DuelAuthority
    {
        public interface IOutbox
        {
            /// <param name="to">null = broadcast</param>
            /// <param name="except">user to skip when broadcasting (relay semantics)</param>
            void Send(long opCode, object payload, string to = null, string except = null);
        }

        public struct Loadout
        {
            public string WeaponId;
            public int WeaponLevel;
        }

        sealed class Player
        {
            public PlayerState State;
            public Loadout Loadout;
            public readonly MatchStats Stats = new MatchStats();
        }

        sealed class PendingFrag
        {
            public string UserId, TargetId;
            public float At, X, Z;
        }

        readonly DuelConfig cfg;
        readonly IOutbox outbox;
        readonly Random rng;
        readonly List<Player> players = new List<Player>();
        readonly List<WallSpec> walls;
        readonly List<BarrelState> barrels;
        readonly List<PropState> props;
        PendingFrag frag;
        float smokeLeft;
        float shownX, shownZ;       // defender pose the shooter last learned about
        string shownStance = Stances.Standing;
        readonly List<WallImpactMsg> impactHistory = new List<WallImpactMsg>();
        readonly Dictionary<string, ChunkTransformMsg> settledChunks = new Dictionary<string, ChunkTransformMsg>();
        readonly Dictionary<string, ChunkTransformMsg> lastChunkTransform = new Dictionary<string, ChunkTransformMsg>();
        readonly HashSet<string> pendingChunks = new HashSet<string>();
        readonly List<KeyValuePair<float, string>> pendingExplosions = new List<KeyValuePair<float, string>>();
        readonly string arenaId;

        public string State { get; private set; } = MatchStates.WaitingForPlayers;
        public int Round { get; private set; }
        public string ShooterId { get; private set; }
        public string DefenderId { get; private set; }
        public int ShotsLeft { get; private set; }
        public string WinnerId { get; private set; }
        public float StateTimer { get; private set; }
        public float AimTimeRemaining { get; private set; }
        public float Clock { get; private set; }
        public IReadOnlyList<WallImpactMsg> ImpactHistory => impactHistory;

        float resolveElapsed, resolveNeeded;
        bool matchEnded;
        bool turnHit;                                              // the turn's one hit has landed

        /// <summary>Reward policy hook (server: wallet + leaderboard). Default: offline practice coins only.</summary>
        public Func<string, bool, MatchStats, Reward> RewardFor = (userId, won, stats) => new Reward { Coins = won ? 40 : 10 };

        public bool SuddenDeath => Round >= cfg.SuddenDeathRound;
        public float SmokeLeft => smokeLeft;
        public IReadOnlyList<PropState> Props => props;
        public List<WallSpec> Walls => walls;

        int Scaled(double damage) => (int)Math.Floor(damage * (SuddenDeath ? cfg.SuddenDeathMultiplier : 1f) + 0.5); // Math.round semantics

        /// <summary>Who shoots first; null = drawn. Used for a player's very first duel, offline only.</summary>
        public string FirstShooter;

        public DuelAuthority(DuelConfig config, IOutbox outbox, int seed, string arena = ArenaLayouts.DefaultArenaId)
        {
            cfg = config ?? DuelConfig.Default;
            this.outbox = outbox;
            rng = new Random(seed);
            arenaId = arena;
            walls = ArenaLayouts.Walls(arena);
            barrels = ArenaLayouts.Barrels(arena);
            props = ArenaLayouts.Props(arena);
        }

        public PlayerState GetPlayer(string userId) => Find(userId)?.State;

        public bool AddPlayer(PlayerState state, Loadout loadout)
        {
            if (players.Count >= 2 || Find(state.UserId) != null) return false;
            state.Side = players.Count;
            state.MaxHp = cfg.MaxHp;
            state.Hp = cfg.MaxHp;
            state.X = state.Side == 0 ? 0.5f : -0.5f;
            state.Z = SideZ(state.Side);
            MoveRules.Resolve(cfg, state.Side, ref state.X, ref state.Z, walls, props, barrels);
            state.Stance = Stances.Standing;
            state.Connected = true;
            state.Frags = state.Smokes = state.Medkits = cfg.GadgetCharges;
            players.Add(new Player { State = state, Loadout = loadout });
            if (players.Count == 2)
            {
                foreach (var p in players) SendFullSync(p.State.UserId);
                Enter(MatchStates.RoundPrep, cfg.RoundPrepSeconds);
            }
            return true;
        }

        // ---------------------------------------------------------------- loop

        public void Tick(float dt)
        {
            if (dt <= 0f || matchEnded) return;
            Clock += dt;

            // Chain reactions scheduled by barrel explosions.
            for (int i = 0; i < pendingExplosions.Count; i++)
            {
                if (pendingExplosions[i].Key > Clock) continue;
                string id = pendingExplosions[i].Value;
                pendingExplosions.RemoveAt(i--);
                var barrel = barrels.Find(b => b.BarrelId == id);
                if (barrel != null && !barrel.Exploded) Explode(barrel);
                if (matchEnded) return;
            }

            if (frag != null && frag.At <= Clock)
            {
                DetonateFrag();
                if (matchEnded) return;
            }
            if (smokeLeft > 0f && (State == MatchStates.AimingShootingPhase || State == MatchStates.ResolveShot))
            {
                smokeLeft = Math.Max(0f, smokeLeft - dt);
                if (smokeLeft <= 0f) SendDefenderPosition(ShooterId); // the screen cleared: the shooter sees again
            }

            switch (State)
            {
                case MatchStates.RoundPrep:
                    StateTimer -= dt;
                    if (StateTimer <= 0f)
                    {
                        // Random first shooter; the other player hides first.
                        int first = rng.Next(2);
                        if (FirstShooter != null) first = players.FindIndex(x => x.State.UserId == FirstShooter);
                        ShooterId = players[first].State.UserId;
                        DefenderId = players[1 - first].State.UserId;
                        Round = 1;
                        StartTurn();
                    }
                    break;

                case MatchStates.HidingPhase:
                    StateTimer -= dt;
                    if (StateTimer <= 0f)
                    {
                        AimTimeRemaining = cfg.AimingSeconds;
                        PlaceShooter();
                        Enter(MatchStates.AimingShootingPhase, cfg.AimingSeconds);
                        // Blind hiding: the shooter now learns where the defender ended up.
                        if (cfg.BlindHiding && smokeLeft <= 0f) SendDefenderPosition(ShooterId);
                    }
                    break;

                case MatchStates.AimingShootingPhase:
                    AimTimeRemaining = Math.Max(0f, AimTimeRemaining - dt);
                    StateTimer = AimTimeRemaining;
                    if (AimTimeRemaining <= 0f && frag == null) // never swap with a grenade in the air
                    {
                        outbox.Send(OpCodes.TurnTimeout, new TurnTimeoutMsg { NextShooterId = DefenderId, NextState = MatchStates.HidingPhase });
                        SwapRoles();
                    }
                    break;

                case MatchStates.ResolveShot:
                    resolveElapsed += dt;
                    if (pendingExplosions.Count > 0 || frag != null) break;
                    if (resolveElapsed < resolveNeeded) break;
                    if (pendingChunks.Count > 0 && resolveElapsed < cfg.ChunkSettleMaxSeconds) break;
                    ForceSettlePendingChunks();
                    if (!turnHit && ShotsLeft > 0 && AimTimeRemaining > 0f) Enter(MatchStates.AimingShootingPhase, AimTimeRemaining);
                    else SwapRoles();
                    break;
            }
        }

        // ---------------------------------------------------------------- input

        public void Handle(string userId, long opCode, string json)
        {
            var sender = Find(userId);
            if (sender == null || matchEnded) return;
            switch (opCode)
            {
                case OpCodes.PlayerMove: OnMove(sender, Wire.FromJson<PlayerMoveMsg>(json)); break;
                case OpCodes.AimUpdate: OnAim(sender, Wire.FromJson<AimUpdateMsg>(json)); break;
                case OpCodes.ShotFired: OnShot(sender, Wire.FromJson<ShotFiredMsg>(json)); break;
                case OpCodes.UseGadget: OnGadget(sender, Wire.FromJson<UseGadgetMsg>(json)); break;
                case OpCodes.ChunkTransform: OnChunkTransform(sender, Wire.FromJson<ChunkTransformMsg>(json)); break;
                case OpCodes.ChunkSettled: OnChunkSettled(sender, Wire.FromJson<ChunkTransformMsg>(json)); break;
            }
        }

        void OnMove(Player sender, PlayerMoveMsg msg)
        {
            if (msg == null || sender.State.UserId != DefenderId) return;
            if (State != MatchStates.HidingPhase && State != MatchStates.AimingShootingPhase && State != MatchStates.ResolveShot) return;
            if (float.IsNaN(msg.X) || float.IsNaN(msg.Z)) return;
            sender.State.X = msg.X;
            sender.State.Z = msg.Z;
            MoveRules.Resolve(cfg, sender.State.Side, ref sender.State.X, ref sender.State.Z, walls, props, barrels);
            sender.State.Stance = Stances.Clean(msg.Stance);
            if (State == MatchStates.HidingPhase && cfg.BlindHiding) return;
            if (smokeLeft > 0f) return;
            SendDefenderPosition(ShooterId);
        }

        void OnAim(Player sender, AimUpdateMsg msg)
        {
            if (msg == null || sender.State.UserId != ShooterId || State != MatchStates.AimingShootingPhase) return;
            msg.UserId = sender.State.UserId;
            outbox.Send(OpCodes.AimUpdate, msg, null, sender.State.UserId);
        }

        void OnShot(Player sender, ShotFiredMsg msg)
        {
            string reason = null;
            if (msg == null) reason = "bad_payload";
            else if (State != MatchStates.AimingShootingPhase) reason = "wrong_phase";
            else if (sender.State.UserId != ShooterId) reason = "not_shooter";
            else if (ShotsLeft <= 0) reason = "no_ammo";
            if (reason != null)
            {
                outbox.Send(OpCodes.ShotResult, new ShotResultMsg { ShooterId = sender.State.UserId, Valid = false, Reason = reason, ShotsLeft = ShotsLeft }, sender.State.UserId);
                return;
            }

            ShotsLeft--;
            sender.Stats.Shots++;
            resolveElapsed = 0f;
            Enter(MatchStates.ResolveShot, 0f, broadcast: false);

            var weapon = WeaponCatalog.Get(sender.Loadout.WeaponId);
            var result = new ShotResultMsg
            {
                ShooterId = sender.State.UserId,
                Valid = true,
                HitType = msg.HitType ?? HitTypes.Miss,
                Origin = msg.Origin,
                WorldHit = msg.WorldHit,
                Pierced = new List<PierceMsg>(),
            };
            resolveNeeded = Math.Max(cfg.ResolveMinSeconds, weapon.CycleSeconds);
            var defender = Find(DefenderId);
            var hitProps = new List<PropState>();
            if (msg.Pierced != null)
                foreach (var p in msg.Pierced)
                {
                    if (p == null || result.Pierced.Count >= cfg.MaxPierced) break;
                    if (p.Kind == HitTypes.Wall)
                    {
                        var wall = walls.Find(w => w.WallId == p.Id);
                        if (!OnWall(wall, p.LocalHit)) continue;
                        AddWallImpact(wall, p.LocalHit[0], p.LocalHit[1], weapon.HoleRadiusAt(sender.Loadout.WeaponLevel), weapon.Breach, sender, true);
                    }
                    else if (p.Kind == HitTypes.Prop)
                    {
                        var prop = props.Find(x => x.PropId == p.Id);
                        if (prop == null || prop.Broken || hitProps.Contains(prop)) continue;
                        hitProps.Add(prop);
                    }
                    else if (p.Kind != HitTypes.Cover) continue;
                    result.Pierced.Add(p);
                }
            BarrelState barrel = null;

            switch (result.HitType)
            {
                case HitTypes.Body:
                case HitTypes.Head:
                    if (msg.TargetId != DefenderId || !HitIsPlausible(defender.State, msg.WorldHit))
                    {
                        result.HitType = HitTypes.Miss; // implausible claim: treat as a miss
                        break;
                    }
                    bool head = result.HitType == HitTypes.Head;
                    int dmg = Scaled(weapon.HitDamage(sender.Loadout.WeaponLevel, head, result.Pierced.Count, cfg.PierceFloor));
                    if (!Hurt(defender, dmg, sender)) { result.HitType = HitTypes.Miss; break; }
                    sender.Stats.Hits++;
                    if (head) sender.Stats.Headshots++;
                    result.TurnOver = true;
                    result.TargetId = DefenderId;
                    result.DamageDealt = dmg;
                    result.IsHeadshot = head;
                    break;

                case HitTypes.Barrel:
                    barrel = barrels.Find(b => b.BarrelId == msg.BarrelId);
                    if (barrel == null || barrel.Exploded) { barrel = null; result.HitType = HitTypes.Miss; break; }
                    sender.Stats.CoverBroken++;
                    break;

                default:
                    result.HitType = HitTypes.Miss;
                    break;
            }

            // The result goes first, so clients show the bullet before what it breaks.
            FinishShotResult(result, defender);
            foreach (var p in hitProps) DamageProp(p, weapon.Breach, sender);
            if (barrel != null) Explode(barrel);
            CheckForKnockout();
            if (!matchEnded) SendSync(); // everyone learns that the shot is being resolved
        }

        /// <summary>
        /// Every way a player can lose health. A player is hit at most once in a turn, and that hit ends the turn:
        /// later bullets, chained barrels or a grenade already in the air do nothing. False = nothing happened.
        /// </summary>
        bool Hurt(Player target, int damage, Player by)
        {
            if (turnHit || target.State.UserId != DefenderId) return false;
            if (by != null) by.Stats.Damage += Math.Min(damage, target.State.Hp);
            target.State.Hp = Math.Max(0, target.State.Hp - damage);
            turnHit = true;
            ShotsLeft = 0;
            resolveElapsed = 0f;
            resolveNeeded = cfg.HitPauseSeconds;
            if (State == MatchStates.AimingShootingPhase && target.State.Hp > 0) Enter(MatchStates.ResolveShot, 0f);
            return true;
        }

        static bool OnWall(WallSpec wall, float[] at) =>
            wall != null && wall.Hp > 0 && at != null && at.Length >= 2 && at[0] >= -0.2f && at[0] <= wall.Width + 0.2f && at[1] >= -0.2f && at[1] <= wall.Height + 0.2f;

        void PlaceShooter()
        {
            var s = Find(ShooterId).State;
            s.Z = s.Side == 0 ? -cfg.FiringZ : cfg.FiringZ;
            s.Stance = Stances.Standing;
        }

        void FinishShotResult(ShotResultMsg result, Player defender)
        {
            result.RemainingHp = defender.State.Hp;
            result.ShotsLeft = ShotsLeft;
            outbox.Send(OpCodes.ShotResult, result);
        }

        bool HitIsPlausible(PlayerState target, float[] worldHit)
        {
            if (worldHit == null || worldHit.Length < 3) return false;
            float dx = worldHit[0] - target.X;
            float dz = worldHit[2] - target.Z;
            return dx * dx + dz * dz <= cfg.HitValidationRadius * cfg.HitValidationRadius && worldHit[1] > -0.5f && worldHit[1] < 2.6f;
        }

        void OnChunkTransform(Player sender, ChunkTransformMsg msg)
        {
            if (msg == null || string.IsNullOrEmpty(msg.ChunkId) || sender.State.UserId != ChunkAuthorityId) return;
            if (settledChunks.ContainsKey(msg.ChunkId)) return;
            pendingChunks.Add(msg.ChunkId);
            lastChunkTransform[msg.ChunkId] = msg;
            outbox.Send(OpCodes.ChunkTransform, msg, null, sender.State.UserId);
        }

        void OnChunkSettled(Player sender, ChunkTransformMsg msg)
        {
            if (msg == null || string.IsNullOrEmpty(msg.ChunkId) || sender.State.UserId != ChunkAuthorityId) return;
            if (settledChunks.ContainsKey(msg.ChunkId)) return;
            LockChunk(Sanitize(msg));
        }

        // ---------------------------------------------------------------- destruction

        /// <summary>Every hit tears a bigger hole than the one before, and the last one brings the whole wall down.</summary>
        WallImpactMsg AddWallImpact(WallSpec wall, float localX, float localY, float radius, int hits, Player by, bool broadcast)
        {
            radius *= 1f + cfg.HoleGrowth * (wall.MaxHp - wall.Hp);
            wall.Hp = Math.Max(0, wall.Hp - hits);
            if (wall.Hp == 0 && by != null) by.Stats.CoverBroken++;
            var impact = new WallImpactMsg
            {
                WallId = wall.WallId,
                LocalX = Round2(Clamp(localX, 0f, wall.Width)),
                LocalY = Round2(Clamp(localY, 0f, wall.Height)),
                Radius = Round2(radius),
                Seed = rng.Next(1, int.MaxValue),
                ImpactIndex = impactHistory.Count,
                Shatter = wall.Hp == 0,
            };
            impactHistory.Add(impact);
            if (broadcast) outbox.Send(OpCodes.WallImpact, impact);
            return impact;
        }

        // ---------------------------------------------------------------- gadgets & props

        void OnGadget(Player sender, UseGadgetMsg msg)
        {
            if (msg == null) return;
            string reason = null;
            var s = sender.State;
            bool shooter = s.UserId == ShooterId, defender = s.UserId == DefenderId;
            bool defending = State == MatchStates.HidingPhase || State == MatchStates.AimingShootingPhase || State == MatchStates.ResolveShot;
            switch (msg.Gadget)
            {
                case Gadgets.Frag:
                    if (!shooter) reason = "wrong_role";
                    else if (State != MatchStates.AimingShootingPhase) reason = "wrong_phase";
                    else if (s.Frags <= 0 || frag != null) reason = "no_charge";
                    break;
                case Gadgets.Smoke:
                    if (!defender) reason = "wrong_role";
                    else if (!defending) reason = "wrong_phase";
                    else if (s.Smokes <= 0) reason = "no_charge";
                    break;
                case Gadgets.Medkit:
                    if (!defender) reason = "wrong_role";
                    else if (!defending) reason = "wrong_phase";
                    else if (s.Medkits <= 0) reason = "no_charge";
                    else if (s.Hp >= s.MaxHp) reason = "full_health";
                    break;
                default: reason = "unknown_gadget"; break;
            }
            var ev = new GadgetEventMsg { UserId = s.UserId, Gadget = msg.Gadget, Stage = GadgetStages.Used, X = s.X, Z = SideZ(s.Side), Hp = s.Hp };
            if (reason != null)
            {
                ev.Stage = GadgetStages.Denied;
                ev.Reason = reason;
                outbox.Send(OpCodes.GadgetEvent, ev, s.UserId);
                return;
            }
            switch (msg.Gadget)
            {
                case Gadgets.Frag:
                    s.Frags--;
                    float x = float.IsNaN(msg.X) ? 0f : Round2(Clamp(msg.X, -cfg.LaneHalfWidth, cfg.LaneHalfWidth));
                    float side = Math.Sign(SideZ(Find(DefenderId).State.Side));
                    float z = float.IsNaN(msg.Z) || msg.Z == 0f ? shownZ : side * Round2(Clamp(msg.Z * side, cfg.MoveNearZ, cfg.MoveFarZ));
                    frag = new PendingFrag { UserId = s.UserId, TargetId = DefenderId, At = Clock + cfg.FragFuseSeconds, X = x, Z = z };
                    ev.X = frag.X; ev.Z = frag.Z; ev.Seconds = cfg.FragFuseSeconds;
                    break;
                case Gadgets.Smoke:
                    s.Smokes--;
                    smokeLeft = cfg.SmokeSeconds;
                    ev.X = 0f; // a screen across the whole lane; the defender's position stays secret
                    ev.Seconds = cfg.SmokeSeconds;
                    break;
                case Gadgets.Medkit:
                    s.Medkits--;
                    s.Hp = Math.Min(s.MaxHp, s.Hp + cfg.MedkitHeal);
                    ev.X = 0f;
                    ev.Hp = s.Hp;
                    break;
            }
            outbox.Send(OpCodes.GadgetEvent, ev);
            SendSync();
        }

        void DetonateFrag()
        {
            var f = frag;
            frag = null;
            var ev = new GadgetEventMsg { UserId = f.UserId, Gadget = Gadgets.Frag, Stage = GadgetStages.Detonated, X = f.X, Z = f.Z };
            var target = Find(f.TargetId);
            double fx = target.State.X - f.X, fz = target.State.Z - f.Z;
            double d = Math.Sqrt(fx * fx + fz * fz);
            if (d <= cfg.FragRadius)
            {
                int dmg = Scaled(Math.Max(5, Math.Floor(cfg.FragDamage * (1.0 - d / cfg.FragRadius) + 0.5)));
                if (Hurt(target, dmg, Find(f.UserId)))
                    ev.PlayerDamages.Add(new PlayerDamage { UserId = target.State.UserId, Damage = dmg, RemainingHp = target.State.Hp });
            }
            outbox.Send(OpCodes.GadgetEvent, ev);
            SendSync();
            CheckForKnockout();
        }

        /// <summary>Hits a barrel deals to cover: all of them up close, one at the edge of the blast.</summary>
        int BlastHits(double falloff) => Math.Max(1, (int)Math.Floor(cfg.BarrelCoverHits * falloff + 0.5));

        void DamageProp(PropState prop, int damage, Player by)
        {
            if (prop.Broken || damage <= 0) return;
            prop.Hp = Math.Max(0, prop.Hp - damage);
            if (prop.Hp == 0)
            {
                prop.Broken = true;
                if (by != null) by.Stats.CoverBroken++;
            }
            outbox.Send(OpCodes.PropState, new PropStateMsg { PropId = prop.PropId, Hp = prop.Hp, Broken = prop.Broken });
        }

        float SideZ(int side) => side == 0 ? -cfg.SideZ : cfg.SideZ;

        void Explode(BarrelState barrel)
        {
            barrel.Exploded = true;
            var msg = new BarrelExplodeMsg
            {
                BarrelId = barrel.BarrelId,
                BlastRadius = barrel.BlastRadius,
                Seed = rng.Next(1, int.MaxValue),
                Pos = new[] { barrel.X, barrel.Y, barrel.Z },
            };

            foreach (var wall in walls)
            {
                if (wall.Hp <= 0) continue;
                ClosestPointOnWall(wall, barrel.X, barrel.Y, barrel.Z, out float lx, out float ly, out float dist);
                if (dist > barrel.BlastRadius) continue;
                float falloff = 1f - dist / barrel.BlastRadius;
                msg.AffectedWalls.Add(AddWallImpact(wall, lx, ly, 0.5f + 0.45f * falloff, BlastHits(falloff), Find(ShooterId), false));
            }

            foreach (var p in players)
            {
                double dx = p.State.X - barrel.X, dz = p.State.Z - barrel.Z;
                double d = Math.Sqrt(dx * dx + dz * dz);
                if (d > cfg.BarrelHurtRadius) continue;
                int dmg = Math.Max(5, (int)Math.Floor(cfg.BarrelDamage * (1.0 - d / cfg.BarrelHurtRadius) + 0.5));
                if (!Hurt(p, dmg, Find(ShooterId))) continue;
                msg.PlayerDamages.Add(new PlayerDamage { UserId = p.State.UserId, Damage = dmg, RemainingHp = p.State.Hp });
            }

            foreach (var other in barrels)
            {
                if (other.Exploded || other == barrel) continue;
                if (pendingExplosions.Exists(e => e.Value == other.BarrelId)) continue;
                float dx = other.X - barrel.X, dy = other.Y - barrel.Y, dz = other.Z - barrel.Z;
                if (dx * dx + dy * dy + dz * dz <= barrel.BlastRadius * barrel.BlastRadius)
                    pendingExplosions.Add(new KeyValuePair<float, string>(Clock + cfg.ChainExplosionDelay, other.BarrelId));
            }

            outbox.Send(OpCodes.BarrelExplode, msg);
            foreach (var prop in props)
            {
                if (prop.Broken) continue;
                float px = prop.X - barrel.X, pz = prop.Z - barrel.Z;
                double pd = Math.Sqrt(px * px + pz * pz);
                if (pd <= barrel.BlastRadius) DamageProp(prop, BlastHits(1.0 - pd / barrel.BlastRadius), Find(ShooterId));
            }
            CheckForKnockout();
        }

        /// <summary>Closest point on the wall's front rectangle (wall-local metres from bottom-left) and its distance.</summary>
        public static void ClosestPointOnWall(WallSpec wall, float px, float py, float pz, out float localX, out float localY, out float distance)
        {
            double yaw = wall.Yaw * Math.PI / 180.0;
            // Unity: rotating +X by yaw around +Y gives (cos, 0, -sin).
            float rx = (float)Math.Cos(yaw), rz = (float)-Math.Sin(yaw);
            float fx = (float)Math.Sin(yaw), fz = (float)Math.Cos(yaw);
            float ox = px - wall.X, oz = pz - wall.Z;
            float along = ox * rx + oz * rz;            // along wall right axis, centred
            float depth = ox * fx + oz * fz;            // along wall forward axis
            localX = Clamp(along + wall.Width * 0.5f, 0f, wall.Width);
            localY = Clamp(py, 0f, wall.Height);
            float cx = localX - wall.Width * 0.5f - along;
            float cy = localY - py;
            float cd = Math.Max(0f, Math.Abs(depth) - wall.Thickness * 0.5f);
            distance = (float)Math.Sqrt(cx * cx + cy * cy + cd * cd);
        }

        void LockChunk(ChunkTransformMsg msg)
        {
            settledChunks[msg.ChunkId] = msg;
            pendingChunks.Remove(msg.ChunkId);
            lastChunkTransform.Remove(msg.ChunkId);
            outbox.Send(OpCodes.ChunkSettled, msg);
        }

        void ForceSettlePendingChunks()
        {
            if (pendingChunks.Count == 0) return;
            var ids = new List<string>(pendingChunks);
            ids.Sort(StringComparer.Ordinal);
            foreach (var id in ids)
            {
                if (lastChunkTransform.TryGetValue(id, out var last)) LockChunk(Sanitize(last));
                else pendingChunks.Remove(id);
            }
        }

        ChunkTransformMsg Sanitize(ChunkTransformMsg msg)
        {
            var wall = walls.Find(w => w.WallId == msg.WallId);
            float maxY = wall != null ? wall.Height + 0.5f : 4f;
            if (msg.Pos == null || msg.Pos.Length < 3) msg.Pos = new[] { wall?.X ?? 0f, 0f, wall?.Z ?? 0f };
            if (msg.Rot == null || msg.Rot.Length < 4) msg.Rot = new[] { 0f, 0f, 0f, 1f };
            msg.Pos[0] = Clamp(msg.Pos[0], -12f, 12f);
            msg.Pos[1] = Clamp(msg.Pos[1], -1f, maxY);
            msg.Pos[2] = Clamp(msg.Pos[2], -20f, 20f);
            return msg;
        }

        // ---------------------------------------------------------------- flow

        public string ChunkAuthorityId
        {
            get
            {
                var shooter = Find(ShooterId);
                if (shooter != null && !shooter.State.IsBot) return ShooterId;
                var defender = Find(DefenderId);
                return defender != null && !defender.State.IsBot ? DefenderId : ShooterId;
            }
        }

        void StartTurn()
        {
            turnHit = false;
            ShotsLeft = WeaponCatalog.Get(Find(ShooterId).Loadout.WeaponId).Shots;
            AimTimeRemaining = cfg.AimingSeconds;
            // The new defender just stood at the firing line in plain sight, so this pose is no secret.
            var d = Find(DefenderId).State;
            d.Z = SideZ(d.Side);
            d.Stance = Stances.Standing;
            MoveRules.Resolve(cfg, d.Side, ref d.X, ref d.Z, walls, props, barrels);
            shownX = d.X;
            shownZ = d.Z;
            shownStance = d.Stance;
            Enter(MatchStates.HidingPhase, cfg.HidingSeconds);
        }

        void SwapRoles()
        {
            ForceSettlePendingChunks();
            if (Round >= cfg.MaxRounds)
            {
                var a = players[0].State;
                var b = players[1].State;
                EndMatch(a.Hp == b.Hp ? null : (a.Hp > b.Hp ? a.UserId : b.UserId), "ROUND_LIMIT");
                return;
            }
            string s = ShooterId;
            ShooterId = DefenderId;
            DefenderId = s;
            Round++;
            smokeLeft = 0f;
            StartTurn();
        }

        void CheckForKnockout()
        {
            if (matchEnded) return;
            Player dead = players.Find(p => p.State.Hp <= 0);
            if (dead == null) return;
            bool bothDead = players.TrueForAll(p => p.State.Hp <= 0);
            // Both down (barrel splash): the shooter caused it, so the defender's side wins.
            string winner = bothDead ? DefenderId : players.Find(p => p.State.Hp > 0).State.UserId;
            EndMatch(winner, "KO");
        }

        public void Forfeit(string loserUserId)
        {
            if (matchEnded) return;
            var winner = players.Find(p => p.State.UserId != loserUserId);
            EndMatch(winner?.State.UserId, "FORFEIT");
        }

        void EndMatch(string winnerId, string reason)
        {
            matchEnded = true;
            WinnerId = winnerId;
            pendingExplosions.Clear();
            frag = null;
            var over = new MatchOverMsg { WinnerId = winnerId, Reason = reason };
            foreach (var p in players)
            {
                var reward = RewardFor(p.State.UserId, p.State.UserId == winnerId, p.Stats) ?? new Reward();
                reward.Stats = p.Stats;
                over.Rewards[p.State.UserId] = reward;
            }
            Enter(MatchStates.MatchEnd, 0f);
            outbox.Send(OpCodes.MatchOver, over);
        }

        void Enter(string state, float timer, bool broadcast = true)
        {
            State = state;
            StateTimer = timer;
            if (broadcast) SendSync();
        }

        void SendDefenderPosition(string to)
        {
            var d = Find(DefenderId);
            if (d == null || to == null) return;
            shownX = d.State.X;
            shownZ = d.State.Z;
            shownStance = d.State.Stance;
            outbox.Send(OpCodes.PlayerMove, new PlayerMoveMsg
            {
                UserId = d.State.UserId,
                X = d.State.X,
                Y = 0f,
                Z = d.State.Z,
                Stance = d.State.Stance,
            }, to);
        }

        public void SendFullSync(string to) => outbox.Send(OpCodes.StateSync, BuildSync(true, to), to);

        /// <summary>Everyone gets their own copy, because the shooter must not learn where a hidden defender is.</summary>
        void SendSync()
        {
            foreach (var p in players) outbox.Send(OpCodes.StateSync, BuildSync(false, p.State.UserId), p.State.UserId);
        }

        /// <summary>True while the shooter must not learn the defender's position: blind hiding, or active smoke.</summary>
        bool DefenderHidden =>
            State == MatchStates.HidingPhase ? cfg.BlindHiding
            : smokeLeft > 0f && (State == MatchStates.AimingShootingPhase || State == MatchStates.ResolveShot);

        /// <param name="viewerId">Who receives it; null = nobody in particular (nothing masked).</param>
        public StateSyncMsg BuildSync(bool full, string viewerId = null)
        {
            var msg = new StateSyncMsg
            {
                Full = full,
                State = State,
                Round = Round,
                ActiveShooterId = ShooterId,
                DefenderId = DefenderId,
                ChunkAuthorityId = ShooterId != null ? ChunkAuthorityId : null,
                Timer = State == MatchStates.AimingShootingPhase || State == MatchStates.ResolveShot ? AimTimeRemaining : Math.Max(0f, StateTimer),
                ShotsLeft = ShotsLeft,
                ArenaId = arenaId,
                SuddenDeath = SuddenDeath,
                SmokeLeft = smokeLeft,
            };
            bool masked = viewerId != null && viewerId == ShooterId && DefenderHidden;
            foreach (var p in players)
            {
                if (masked && p.State.UserId == DefenderId)
                {
                    var hidden = p.State.Copy();
                    hidden.X = shownX;
                    hidden.Z = shownZ;
                    hidden.Stance = shownStance;
                    msg.Players.Add(hidden);
                }
                else msg.Players.Add(p.State);
            }
            foreach (var b in barrels) msg.Barrels.Add(b);
            if (full)
            {
                msg.Props = new List<PropState>(props);
                msg.Walls = new List<WallSpec>(walls);
                msg.ImpactHistory = new List<WallImpactMsg>(impactHistory);
                msg.SettledChunks = new List<ChunkTransformMsg>(settledChunks.Values);
            }
            return msg;
        }

        Player Find(string userId) => userId == null ? null : players.Find(p => p.State.UserId == userId);

        static float Clamp(float v, float min, float max) => v < min ? min : (v > max ? max : v);
        static float Round2(float v) => (float)Math.Round(v, 2);
    }
}
