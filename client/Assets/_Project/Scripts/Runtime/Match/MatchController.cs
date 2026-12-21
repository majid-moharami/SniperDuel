using System;
using System.Collections.Generic;
using SniperDuel.Arena;
using SniperDuel.Content;
using SniperDuel.Gameplay;
using SniperDuel.Protocol;
using SniperDuel.Rules;
using SniperDuel.UI;
using UnityEngine;
using UnityEngine.InputSystem;

namespace SniperDuel.Match
{
    /// <summary>
    /// Client-side match presentation and input. Consumes authoritative events from a <see cref="MatchSession"/>
    /// (online or offline) and sends local intents (move, aim, shoot, chunk physics) back.
    /// </summary>
    public sealed class MatchController : MonoBehaviour
    {
        const float MoveSendInterval = 1f / 12f;
        const float AimSendInterval = 1f / 15f;
        const float UnzoomedFov = 42f;

        public event Action<MatchOverMsg> Finished;
        public event Action Abandoned;

        public MatchSession Session { get; private set; }
        public StateSyncMsg Last { get; private set; }

        GameContent content;
        DuelConfig cfg;
        HudScreen hud;
        CameraRig cam;
        ArenaView arena;
        AimLaser myLaser, enemyLaser;
        readonly Dictionary<string, CharacterAvatar> avatars = new Dictionary<string, CharacterAvatar>();
        readonly HashSet<string> hiddenFromMe = new HashSet<string>();

        string me;
        string lastState;
        int lastRound = -1;
        float localTimer;
        bool ended;

        // shooter
        float yaw, pitch;
        bool zoomed;
        bool shotPending;
        float aimSendTimer;

        // defender
        float myX;
        bool crouched;
        float moveSendTimer;
        float sentX = float.NaN;
        bool sentCrouch;

        bool IsShooter => Last != null && Last.ActiveShooterId == me;
        bool IsDefender => Last != null && Last.DefenderId == me;
        string State => Last?.State;

        public static MatchController Create(MatchSession session, GameContent content, HudScreen hud, CameraRig cam, DuelConfig cfg)
        {
            var mc = new GameObject("MatchController").AddComponent<MatchController>();
            mc.Session = session;
            mc.content = content;
            mc.hud = hud;
            mc.cam = cam;
            mc.cfg = cfg;
            mc.me = session.LocalUserId;
            mc.arena = ArenaView.Create(content);
            mc.arena.ChunkSpawned += mc.OnChunkSpawned;
            var laserMat = content.fxMaterial != null ? content.fxMaterial : App.MaterialFactory.Unlit(Color.red);
            mc.myLaser = AimLaser.Create(mc.transform, laserMat, new Color(1f, 0.2f, 0.15f, 0.55f));
            mc.enemyLaser = AimLaser.Create(mc.transform, laserMat, new Color(1f, 0.05f, 0.05f, 0.9f));
            mc.Subscribe();
            hud.Show();
            hud.SetHint("Waiting for opponent...");
            hud.SetMode(false, false, false, 0, false);
            hud.SetConnectionStatus("");
            return mc;
        }

        void Subscribe()
        {
            Session.StateSync += OnStateSync;
            Session.PlayerMove += OnPlayerMove;
            Session.AimUpdate += OnAim;
            Session.ShotResult += OnShotResult;
            Session.WallImpact += OnWallImpact;
            Session.BarrelExplode += OnBarrelExplode;
            Session.ChunkTransform += OnChunkTransform;
            Session.ChunkSettled += OnChunkSettled;
            Session.TurnTimeout += OnTurnTimeout;
            Session.MatchOver += OnMatchOver;
            Session.BotShot += OnBotShot;
            Session.ConnectionChanged += OnConnectionChanged;
            hud.FirePressed += Fire;
            hud.ZoomPressed += ToggleZoom;
            hud.CrouchPressed += ToggleCrouch;
            hud.LeavePressed += Leave;
        }

        void OnDestroy()
        {
            if (Session != null)
            {
                Session.StateSync -= OnStateSync;
                Session.PlayerMove -= OnPlayerMove;
                Session.AimUpdate -= OnAim;
                Session.ShotResult -= OnShotResult;
                Session.WallImpact -= OnWallImpact;
                Session.BarrelExplode -= OnBarrelExplode;
                Session.ChunkTransform -= OnChunkTransform;
                Session.ChunkSettled -= OnChunkSettled;
                Session.TurnTimeout -= OnTurnTimeout;
                Session.MatchOver -= OnMatchOver;
                Session.BotShot -= OnBotShot;
                Session.ConnectionChanged -= OnConnectionChanged;
            }
            if (hud != null)
            {
                hud.FirePressed -= Fire;
                hud.ZoomPressed -= ToggleZoom;
                hud.CrouchPressed -= ToggleCrouch;
                hud.LeavePressed -= Leave;
            }
            foreach (var a in avatars.Values) if (a != null) Destroy(a.gameObject);
            if (arena != null) Destroy(arena.gameObject);
        }

        // ------------------------------------------------------------------ authoritative events

        void OnStateSync(StateSyncMsg s)
        {
            if (!arena.IsBuilt || s.Full)
            {
                if (!arena.IsBuilt)
                    arena.Build(s.Walls ?? ArenaLayouts.Walls(s.ArenaId ?? ArenaLayouts.DefaultArenaId), s.Barrels);
                if (s.Full) arena.Replay(s, cam.transform.position);
            }
            Last = s;
            foreach (var p in s.Players)
            {
                if (!avatars.TryGetValue(p.UserId, out var avatar))
                {
                    avatar = CharacterAvatar.Create(p, content, cfg.SideZ, cfg.FiringZ);
                    avatars[p.UserId] = avatar;
                    if (p.UserId == me) { myX = p.X; crouched = p.Stance == Stances.Crouching; }
                }
                if (p.UserId == me)
                {
                    // Server truth for my position, except while I'm actively steering as defender.
                    if (!IsDefender || s.Full) { myX = p.X; avatar.SnapX(p.X); }
                }
                else if (!hiddenFromMe.Contains(p.UserId))
                {
                    avatar.SetTargetX(p.X);
                    avatar.SetStance(p.Stance == Stances.Crouching);
                }
                avatar.SetFiringStep(p.UserId == s.ActiveShooterId && (s.State == MatchStates.AimingShootingPhase || s.State == MatchStates.ResolveShot));
            }
            arena.SyncBarrels(s.Barrels);
            localTimer = s.Timer;
            RefreshHp();

            if (s.State != lastState || s.Round != lastRound)
            {
                string previous = lastState;
                lastState = s.State;
                lastRound = s.Round;
                OnPhaseEnter(previous);
            }
        }

        void OnPhaseEnter(string previous)
        {
            var mine = MyAvatar;
            var enemy = EnemyAvatar;
            enemyLaser.Hide();
            myLaser.Hide();
            switch (State)
            {
                case MatchStates.RoundPrep:
                    hud.ShowBanner("GET READY", 2.5f);
                    hud.SetHint("");
                    break;
                case MatchStates.HidingPhase:
                    Fx.Instance?.Play(content.turnSfx, 0.6f);
                    shotPending = false;
                    zoomed = false;
                    if (IsDefender)
                    {
                        hud.ShowBanner("HIDE!");
                        hud.SetHint("Drag left/right to move. Crouch behind low cover.");
                    }
                    else
                    {
                        hud.ShowBanner("ENEMY IS HIDING");
                        hud.SetHint("Get ready to shoot...");
                        if (cfg.BlindHiding && enemy != null)
                        {
                            enemy.SetVisible(false);
                            hiddenFromMe.Add(enemy.UserId);
                        }
                    }
                    break;
                case MatchStates.AimingShootingPhase:
                    if (IsShooter && previous != MatchStates.ResolveShot)
                    {
                        hud.ShowBanner("TAKE THE SHOT");
                        hud.SetHint("Drag to aim. Shoot walls to break cover, barrels to explode.");
                    }
                    else if (IsDefender) hud.SetHint("Incoming fire! Keep moving, stay hidden.");
                    if (IsShooter && enemy != null && yaw == 0f && pitch == 0f) AimAt(enemy.ChestPosition);
                    break;
            }
            if (mine != null) mine.SetVisible(!(IsShooter && State == MatchStates.AimingShootingPhase));
            if (State != MatchStates.AimingShootingPhase && State != MatchStates.ResolveShot) { yaw = pitch = 0f; }
        }

        void OnPlayerMove(PlayerMoveMsg m)
        {
            if (m.UserId == me || !avatars.TryGetValue(m.UserId, out var a)) return;
            if (hiddenFromMe.Remove(m.UserId))
            {
                a.SnapX(m.X);
                a.SetVisible(true);
                a.SetStance(m.Stance == Stances.Crouching, true);
                if (IsShooter) AimAt(a.ChestPosition);
            }
            else
            {
                a.SetTargetX(m.X);
                a.SetStance(m.Stance == Stances.Crouching);
            }
        }

        void OnAim(AimUpdateMsg m)
        {
            if (m.UserId == me || m.Origin == null || m.Dir == null) return;
            var dir = WallChunk.ToVector(m.Dir);
            enemyLaser.Show(WallChunk.ToVector(m.Origin), dir, true);
            if (avatars.TryGetValue(m.UserId, out var a)) a.AimWeapon(dir);
        }

        void OnShotResult(ShotResultMsg r)
        {
            if (r.ShooterId == me)
            {
                shotPending = false;
                if (!r.Valid) { hud.SetHint("Shot rejected: " + r.Reason); return; }
            }
            if (!r.Valid) return;

            avatars.TryGetValue(r.ShooterId, out var shooter);
            if (r.ShooterId != me && shooter != null)
            {
                Vector3 from = shooter.MuzzlePosition;
                Vector3 to = r.WorldHit != null ? WallChunk.ToVector(r.WorldHit) : from + shooter.Facing * ShotCaster.MaxRange;
                Fx.Instance?.Tracer(from, to, shooter.Weapon.tracerColor);
                Fx.Instance?.Play(shooter.Weapon.fireSfx, 0.9f);
                shooter.PlayFire();
            }

            if (r.DamageDealt > 0 && r.TargetId != null)
            {
                SetHp(r.TargetId, r.RemainingHp);
                if (avatars.TryGetValue(r.TargetId, out var target))
                {
                    target.PlayHit();
                    Fx.Instance?.Flash(r.WorldHit != null ? WallChunk.ToVector(r.WorldHit) : target.ChestPosition, new Color(0.8f, 0f, 0f), 0.3f);
                    Fx.Instance?.Play(content.bodyImpactSfx, 1f);
                }
                if (r.TargetId == me) { hud.ShowPopup("-" + r.DamageDealt, UIFactory.Danger); CameraShake.Kick(0.5f); }
                else hud.ShowPopup((r.IsHeadshot ? "HEADSHOT  -" : "-") + r.DamageDealt, UIFactory.Accent);
            }
            else if (r.ShooterId == me && r.HitType == HitTypes.Miss) hud.ShowPopup("MISS", Color.white);
            if (Last != null && r.ShooterId == Last.ActiveShooterId) Last.ShotsLeft = r.ShotsLeft;
            RefreshHp();
        }

        void OnWallImpact(WallImpactMsg i) => arena.ApplyWallImpact(i, true, cam.transform.position);

        void OnBarrelExplode(BarrelExplodeMsg b)
        {
            arena.ApplyBarrelExplosion(b, true, cam.transform.position);
            foreach (var d in b.PlayerDamages)
            {
                SetHp(d.UserId, d.RemainingHp);
                if (avatars.TryGetValue(d.UserId, out var a)) a.PlayHit();
                if (d.UserId == me) hud.ShowPopup("BLAST -" + d.Damage, UIFactory.Danger);
                else hud.ShowPopup("BLAST -" + d.Damage, UIFactory.Accent);
            }
            RefreshHp();
        }

        void OnChunkTransform(ChunkTransformMsg m) => arena.ApplyChunkTransform(m);
        void OnChunkSettled(ChunkTransformMsg m) => arena.ApplyChunkSettled(m);

        void OnChunkSpawned(WallChunk chunk)
        {
            if (Last != null && Last.ChunkAuthorityId == me)
            {
                Vector3 push = Vector3.zero;
                if (Last.ActiveShooterId != null && avatars.TryGetValue(Last.ActiveShooterId, out var s)) push = s.Facing * 0.6f;
                chunk.BeginSimulated(
                    msg => Session.Send(OpCodes.ChunkTransform, msg),
                    msg => Session.Send(OpCodes.ChunkSettled, msg),
                    push);
            }
            else chunk.BeginRemote();
        }

        void OnTurnTimeout(TurnTimeoutMsg t) => hud.ShowBanner("TIME UP");

        void OnMatchOver(MatchOverMsg m)
        {
            if (ended) return;
            ended = true;
            foreach (var a in avatars.Values)
                if (a.UserId != m.WinnerId && !string.IsNullOrEmpty(m.WinnerId)) a.PlayDeath();
            Fx.Instance?.Play(m.WinnerId == me ? content.winSfx : content.loseSfx, 1f);
            hud.SetMode(false, false, false, 0, false);
            myLaser.Hide();
            enemyLaser.Hide();
            Invoke(nameof(RaiseFinished), 1.6f);
            pendingOver = m;
        }

        MatchOverMsg pendingOver;
        void RaiseFinished() => Finished?.Invoke(pendingOver);

        /// <summary>A server-side bot fired: trace its ray in our physics world and report the hit.</summary>
        void OnBotShot(BotShotMsg b)
        {
            if (b.Origin == null || b.Dir == null) return;
            var msg = ShotCaster.Trace(WallChunk.ToVector(b.Origin), WallChunk.ToVector(b.Dir), b.ShooterId, out _);
            Session.Send(OpCodes.BotShotReport, msg);
        }

        void OnConnectionChanged(string status)
        {
            switch (status)
            {
                case "lost": hud.SetConnectionStatus("Connection lost - reconnecting..."); break;
                case "restored": hud.SetConnectionStatus(""); break;
                case "failed":
                    hud.SetConnectionStatus("Could not reconnect.");
                    if (!ended) Invoke(nameof(RaiseAbandoned), 2f);
                    break;
            }
        }

        void RaiseAbandoned() => Abandoned?.Invoke();

        // ------------------------------------------------------------------ local input

        void Update()
        {
            if (Last == null || ended) return;
            float dt = Time.deltaTime;
            if (State != MatchStates.ResolveShot && State != MatchStates.MatchEnd) localTimer = Mathf.Max(0f, localTimer - dt);
            hud.SetTimer(localTimer, Last.Round);

            Vector2 drag = hud.Drag.Consume();
            var kb = Keyboard.current;
            var mine = MyAvatar;
            if (mine == null) return;

            bool defending = IsDefender && (State == MatchStates.HidingPhase || State == MatchStates.AimingShootingPhase || State == MatchStates.ResolveShot);
            bool shooting = IsShooter && State == MatchStates.AimingShootingPhase;
            bool shooterResolving = IsShooter && State == MatchStates.ResolveShot;

            if (defending) UpdateDefender(mine, drag, kb, dt);
            if (shooting || shooterResolving) UpdateShooter(mine, drag, kb, dt, shooting);
            else if (defending || State == MatchStates.RoundPrep) cam.FrameCover(mine);
            else if (IsShooter) cam.FrameOverview(mine, cfg.FiringZ);
            else cam.FrameCover(mine);

            hud.SetMode(shooting, defending, shooting || shooterResolving, Last.ShotsLeft, crouched);
            hud.SetFireEnabled(shooting && !shotPending && Last.ShotsLeft > 0);
        }

        void UpdateDefender(CharacterAvatar mine, Vector2 drag, Keyboard kb, float dt)
        {
            float screenToLane = 2.2f * cfg.LaneHalfWidth / Mathf.Max(1f, Screen.width);
            float dx = drag.x * screenToLane;
            if (kb != null)
            {
                if (kb.aKey.isPressed || kb.leftArrowKey.isPressed) dx -= 4f * dt;
                if (kb.dKey.isPressed || kb.rightArrowKey.isPressed) dx += 4f * dt;
                if (kb.cKey.wasPressedThisFrame) ToggleCrouch();
            }
            if (mine.Side == 1) dx = -dx; // side 1 looks down -Z, so screen-right is world -X
            myX = Mathf.Clamp(myX + dx, -cfg.LaneHalfWidth, cfg.LaneHalfWidth);
            mine.SetTargetX(myX);
            mine.SetStance(crouched);

            moveSendTimer -= dt;
            if (moveSendTimer <= 0f && (Mathf.Abs(myX - sentX) > 0.02f || crouched != sentCrouch || float.IsNaN(sentX)))
            {
                moveSendTimer = MoveSendInterval;
                sentX = myX;
                sentCrouch = crouched;
                Session.Send(OpCodes.PlayerMove, new PlayerMoveMsg
                {
                    X = Mathf.Round(myX * 100f) / 100f,
                    Y = 0f,
                    Z = mine.transform.position.z,
                    Stance = crouched ? Stances.Crouching : Stances.Standing,
                });
            }
        }

        void UpdateShooter(CharacterAvatar mine, Vector2 drag, Keyboard kb, float dt, bool canAim)
        {
            if (canAim)
            {
                float degPerPixel = cam.Camera.fieldOfView / Mathf.Max(1f, Screen.height);
                yaw += drag.x * degPerPixel;
                pitch += drag.y * degPerPixel;
                if (kb != null)
                {
                    float rate = cam.Camera.fieldOfView * 0.6f * dt;
                    if (kb.leftArrowKey.isPressed || kb.aKey.isPressed) yaw -= rate;
                    if (kb.rightArrowKey.isPressed || kb.dKey.isPressed) yaw += rate;
                    if (kb.upArrowKey.isPressed || kb.wKey.isPressed) pitch += rate;
                    if (kb.downArrowKey.isPressed || kb.sKey.isPressed) pitch -= rate;
                    if (kb.zKey.wasPressedThisFrame) ToggleZoom();
                    if (kb.spaceKey.wasPressedThisFrame) Fire();
                }
                yaw = Mathf.Clamp(yaw, -30f, 30f);
                pitch = Mathf.Clamp(pitch, -14f, 14f);
            }

            Vector3 eye = FiringEye(mine);
            Quaternion aim = AimRotation(mine);
            Vector3 dir = aim * Vector3.forward;
            float fov = zoomed ? WeaponCatalog.Get(MyState?.WeaponId).ScopeFov : UnzoomedFov;
            cam.FrameScope(eye, aim, fov);
            mine.AimWeapon(dir);
            myLaser.Show(eye + aim * new Vector3(0.05f, -0.06f, 0f), dir, false);

            aimSendTimer -= dt;
            if (canAim && aimSendTimer <= 0f)
            {
                aimSendTimer = AimSendInterval;
                Session.Send(OpCodes.AimUpdate, new AimUpdateMsg { Origin = ShotCaster.V(eye), Dir = ShotCaster.V(dir) });
            }
        }

        Vector3 FiringEye(CharacterAvatar a) =>
            new Vector3(a.transform.position.x, a.Definition.eyeHeight, a.Side == 0 ? -cfg.FiringZ : cfg.FiringZ);

        Quaternion AimRotation(CharacterAvatar a) => Quaternion.LookRotation(a.Facing) * Quaternion.Euler(-pitch, yaw, 0f);

        void AimAt(Vector3 point)
        {
            var mine = MyAvatar;
            if (mine == null) return;
            Vector3 local = Quaternion.Inverse(Quaternion.LookRotation(mine.Facing)) * (point - FiringEye(mine));
            yaw = Mathf.Atan2(local.x, local.z) * Mathf.Rad2Deg;
            pitch = Mathf.Atan2(local.y, new Vector2(local.x, local.z).magnitude) * Mathf.Rad2Deg;
        }

        void Fire()
        {
            if (ended || !IsShooter || State != MatchStates.AimingShootingPhase || shotPending || Last.ShotsLeft <= 0) return;
            var mine = MyAvatar;
            Vector3 eye = FiringEye(mine);
            Vector3 dir = AimRotation(mine) * Vector3.forward;
            var msg = ShotCaster.Trace(eye, dir, me, out Vector3 end);
            shotPending = true;
            Session.Send(OpCodes.ShotFired, msg);
            mine.PlayFire();
            Fx.Instance?.Tracer(eye + Vector3.down * 0.15f, end, mine.Weapon.tracerColor);
            Fx.Instance?.Play(mine.Weapon.fireSfx, 1f);
            CameraShake.Kick(0.25f);
        }

        void ToggleZoom() => zoomed = !zoomed;

        void ToggleCrouch()
        {
            if (!IsDefender) return;
            crouched = !crouched;
        }

        void Leave()
        {
            if (ended) { Abandoned?.Invoke(); return; }
            Session.Leave();
            Abandoned?.Invoke();
        }

        // ------------------------------------------------------------------ helpers

        CharacterAvatar MyAvatar => avatars.TryGetValue(me, out var a) ? a : null;
        PlayerState MyState => Last?.Players.Find(p => p.UserId == me);

        CharacterAvatar EnemyAvatar
        {
            get
            {
                foreach (var kv in avatars) if (kv.Key != me) return kv.Value;
                return null;
            }
        }

        void SetHp(string userId, int hp)
        {
            var p = Last?.Players.Find(x => x.UserId == userId);
            if (p != null) p.Hp = hp;
        }

        void RefreshHp()
        {
            if (Last == null) return;
            var mine = Last.Players.Find(p => p.UserId == me);
            var enemy = Last.Players.Find(p => p.UserId != me);
            if (mine == null || enemy == null) return;
            hud.SetPlayers(mine.DisplayName ?? "You", mine.Hp, mine.MaxHp, enemy.DisplayName ?? "Enemy", enemy.Hp, enemy.MaxHp);
        }
    }
}
