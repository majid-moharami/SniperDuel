using System;
using System.Collections.Generic;
using SniperDuel.App;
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

        public event Action<StateSyncMsg> Ready;           // both players known, once
        public event Action<MatchOverMsg> Finished;
        public event Action Abandoned;

        public MatchSession Session { get; private set; }
        public StateSyncMsg Last { get; private set; }

        /// <summary>Dev/QA: plays the local side automatically through the normal input path (see DevAutoplay).</summary>
        public bool Autopilot { get; set; }
        /// <summary>A bot that plays the local side (bot-against-bot checks). The player's own input is ignored.</summary>
        public Bot.BotController Pilot { get; set; }
        float autoTimer, autoCoverX;
        int autoStage;
        bool autoGadget;

        GameContent content;
        DuelConfig cfg;
        HudScreen hud;
        CameraRig cam;
        ArenaView arena;
        AimLaser myLaser, enemyLaser;
        SmokeScreen smoke;
        LineRenderer fragRing;
        float fragRingUntil;
        string lastHitKind;     // what knocked the loser out, for the death clip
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
        float recoil;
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
            hud.SetMode(false, false, false, false, 0, false);
            hud.SetConnectionStatus("");
            Sfx.Scene(true);
            return mc;
        }

        void Subscribe()
        {
            Session.StateSync += OnStateSync;
            Session.PlayerMove += OnPlayerMove;
            Session.Gadget += OnGadget;
            Session.PropState += OnPropState;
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
            hud.GadgetPressed += UseGadget;
        }

        void OnDestroy()
        {
            if (Session != null)
            {
                Session.StateSync -= OnStateSync;
                Session.PlayerMove -= OnPlayerMove;
                Session.Gadget -= OnGadget;
                Session.PropState -= OnPropState;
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
                hud.GadgetPressed -= UseGadget;
            }
            foreach (var a in avatars.Values) if (a != null) Destroy(a.gameObject);
            if (arena != null) Destroy(arena.gameObject);
            Fx.Instance?.ClearAll();
            CameraShake.Reset();
        }

        // ------------------------------------------------------------------ authoritative events

        void OnStateSync(StateSyncMsg s)
        {
            if (!arena.IsBuilt || s.Full)
            {
                if (!arena.IsBuilt)
                {
                    string id = s.ArenaId ?? ArenaLayouts.DefaultArenaId;
                    arena.Build(id, s.Walls ?? ArenaLayouts.Walls(id), s.Barrels, s.Props ?? ArenaLayouts.Props(id));
                    smoke = SmokeScreen.Create(arena.transform, content, cfg);
                }
                if (s.Full) arena.Replay(s, cam.transform.position);
            }
            bool first = Last == null;
            bool wasSudden = Last != null && Last.SuddenDeath;
            Last = s;
            // While smoke covers the enemy, their position in this message is only the last one seen.
            bool enemyMasked = IsShooter && s.SmokeLeft > 0f;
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
                else if (!hiddenFromMe.Contains(p.UserId) && !enemyMasked)
                {
                    avatar.SetTargetX(p.X);
                    avatar.SetStance(p.Stance == Stances.Crouching);
                }
                avatar.SetFiringStep(p.UserId == s.ActiveShooterId && (s.State == MatchStates.AimingShootingPhase || s.State == MatchStates.ResolveShot));
            }
            arena.SyncBarrels(s.Barrels);
            localTimer = s.Timer;
            RefreshHp();
            smoke.Set(s.DefenderId != null ? s.Players.Find(p => p.UserId == s.DefenderId)?.Side ?? 0 : 0, s.SmokeLeft);
            if (first && s.Players.Count > 1) Ready?.Invoke(s);
            if (s.SuddenDeath && !wasSudden && !first) suddenAnnounce = true;

            if (s.State != lastState || s.Round != lastRound)
            {
                string previous = lastState;
                lastState = s.State;
                lastRound = s.Round;
                OnPhaseEnter(previous);
            }
        }

        bool suddenAnnounce;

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
                    Sfx.Ui("turn_start");
                    shotPending = false;
                    zoomed = false;
                    autoGadget = false;
                    autoStage = 0;
                    autoTimer = 0.8f;
                    if (Autopilot && IsDefender) AutopilotPickCover();
                    if (IsDefender)
                    {
                        hud.ShowBanner(suddenAnnounce ? "SUDDEN DEATH: HIDE!" : "HIDE!", suddenAnnounce ? 2.6f : 1.6f);
                        hud.SetHint("Drag left or right to move. Crouch behind low cover.");
                    }
                    else
                    {
                        hud.ShowBanner(suddenAnnounce ? "SUDDEN DEATH: 1.5X DAMAGE" : "YOUR RIVAL IS HIDING", suddenAnnounce ? 2.6f : 1.6f);
                        hud.SetHint("Get ready to shoot");
                        if (cfg.BlindHiding && enemy != null)
                        {
                            enemy.SetVisible(false);
                            hiddenFromMe.Add(enemy.UserId);
                        }
                    }
                    break;
                case MatchStates.AimingShootingPhase:
                    suddenAnnounce = false;
                    if (IsShooter && previous != MatchStates.ResolveShot)
                    {
                        hud.ShowBanner("TAKE THE SHOT");
                        hud.SetHint(Last.SmokeLeft > 0f ? "Smoke! You only know where they were." : "Drag to aim. Break their cover or blow up a barrel.");
                    }
                    else if (IsDefender) hud.SetHint("Incoming fire! Stay hidden, keep moving.");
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
                if (!r.Valid) { hud.SetHint("That shot didn't count. Try again."); Debug.LogWarning("[SniperDuel] Shot rejected: " + r.Reason); return; }
            }
            if (!r.Valid) return;

            avatars.TryGetValue(r.ShooterId, out var shooter);
            if (r.ShooterId != me && shooter != null)
            {
                Vector3 from = shooter.MuzzlePosition;
                Vector3 to = r.WorldHit != null ? WallChunk.ToVector(r.WorldHit) : from + shooter.Facing * ShotCaster.MaxRange;
                Fx.Instance?.Tracer(from, to, shooter.Weapon.tracerColor);
                Fx.Instance?.Muzzle(from, (to - from).normalized);
                Sfx.Play(shooter.Weapon.fireSound, 1f, from);
                shooter.PlayFire();
            }
            ShowImpact(r);

            if (r.DamageDealt > 0 && r.TargetId != null)
            {
                SetHp(r.TargetId, r.RemainingHp);
                if (avatars.TryGetValue(r.TargetId, out var target))
                {
                    lastHitKind = r.IsHeadshot ? "head" : "body";
                    target.PlayHit(r.IsHeadshot);
                }
                if (r.TargetId == me) { hud.ShowPopup("-" + r.DamageDealt, UIFactory.Danger); hud.ShowHurt(); CameraShake.Kick(0.5f); }
                else
                {
                    hud.ShowPopup((r.IsHeadshot ? "HEAD SHOT  -" : "-") + r.DamageDealt, r.IsHeadshot ? UIFactory.Gold : UIFactory.Accent);
                    hud.ShowHit(r.IsHeadshot);
                }
            }
            else if (r.ShooterId == me && r.HitType == HitTypes.Miss) hud.ShowPopup("MISS", Color.white);
            if (Last != null && r.ShooterId == Last.ActiveShooterId) Last.ShotsLeft = r.ShotsLeft;
            RefreshHp();
        }

        void ShowImpact(ShotResultMsg r)
        {
            if (r.WorldHit == null || Fx.Instance == null || r.HitType == HitTypes.Wall) return; // walls make their own dust
            Vector3 at = WallChunk.ToVector(r.WorldHit);
            Vector3 toShooter = avatars.TryGetValue(r.ShooterId, out var s) ? -s.Facing : Vector3.up;
            switch (r.HitType)
            {
                case HitTypes.Body:
                case HitTypes.Head: Fx.Instance.Impact(Surface.Body, at, toShooter); break;
                case HitTypes.Barrel: Fx.Instance.Impact(Surface.Metal, at, toShooter); break;
                case HitTypes.Prop:
                    if (r.PropId != null && arena.Props.TryGetValue(r.PropId, out var prop)) Fx.Instance.Impact(prop.Surface, at, toShooter, prop.Broken ? null : prop.DecalRoot);
                    break;
                case HitTypes.Cover: Fx.Instance.Impact(arena.WallSurface, at, toShooter); break;
                default: Fx.Instance.Impact(Surface.Concrete, at, at.y < 0.05f ? Vector3.up : toShooter, arena.transform); break;
            }
        }

        void OnPropState(PropStateMsg m)
        {
            arena.ApplyPropState(m);
            if (m.Broken && IsShooter) hud.ShowPopup("COVER BROKEN", Color.white);
        }

        // ------------------------------------------------------------------ gadgets

        void UseGadget(string gadget)
        {
            if (ended || Last == null) return;
            float x = 0f;
            if (gadget == Gadgets.Frag)
            {
                // It lands on the enemy's line where the scope is pointing.
                Vector3 eye = FiringEye(MyAvatar), dir = AimRotation(MyAvatar) * Vector3.forward;
                float enemyZ = MyAvatar.Side == 0 ? cfg.SideZ : -cfg.SideZ;
                x = eye.x + dir.x * (enemyZ - eye.z) / dir.z;
            }
            Session.Send(OpCodes.UseGadget, new UseGadgetMsg { Gadget = gadget, X = Mathf.Round(x * 100f) / 100f });
        }

        void OnGadget(GadgetEventMsg g)
        {
            avatars.TryGetValue(g.UserId, out var user);
            if (g.Stage == GadgetStages.Denied)
            {
                Sfx.Ui("ui_error");
                hud.ShowPopup(g.Reason == "full_health" ? "FULL HEALTH" : "NOT NOW", Color.white);
                return;
            }
            var at = new Vector3(g.X, 0.05f, g.Z);
            switch (g.Gadget)
            {
                case Gadgets.Frag when g.Stage == GadgetStages.Used:
                    if (user != null)
                    {
                        user.PlayThrow();
                        Fx.Instance?.Throw(content.fragGrenade, user.EyePosition + user.Facing * 0.5f, at, g.Seconds);
                        Sfx.Play("grenade_pin", 0.9f, user.transform.position);
                    }
                    ShowFragRing(at, g.Seconds);
                    if (g.UserId != me) { hud.ShowBanner("GRENADE! MOVE!", 1.3f); Sfx.Ui("ui_error"); }
                    break;
                case Gadgets.Frag:
                    fragRingUntil = 0f;
                    Fx.Instance?.Explosion(at, arena.transform);
                    foreach (var d in g.PlayerDamages) ApplyBlast(d, "GRENADE");
                    if (g.PlayerDamages.Count == 0 && g.UserId == me) hud.ShowPopup("DODGED", Color.white);
                    RefreshHp();
                    break;
                case Gadgets.Smoke:
                    Sfx.Play("smoke_hiss", 0.9f, at);
                    hud.ShowBanner(g.UserId == me ? "SMOKE OUT" : "THEY POPPED SMOKE", 1.4f);
                    break;
                case Gadgets.Medkit:
                    SetHp(g.UserId, g.Hp);
                    RefreshHp();
                    if (user != null && !hiddenFromMe.Contains(g.UserId) && !(IsShooter && Last.SmokeLeft > 0f))
                    {
                        user.PlayHeal();
                        Fx.Instance?.Heal(user.transform.position);
                    }
                    Sfx.Ui("heal");
                    if (g.UserId == me) hud.ShowPopup("+" + cfg.MedkitHeal, UIFactory.Friendly);
                    else hud.ShowBanner("THEY USED A MEDKIT", 1.4f);
                    break;
            }
        }

        void ApplyBlast(PlayerDamage d, string label)
        {
            SetHp(d.UserId, d.RemainingHp);
            lastHitKind = "blast";
            if (avatars.TryGetValue(d.UserId, out var a)) a.PlayHit();
            if (d.UserId == me) hud.ShowHurt();
            else hud.ShowHit(false);
            hud.ShowPopup(label + " -" + d.Damage, d.UserId == me ? UIFactory.Danger : UIFactory.Accent);
        }

        /// <summary>Red circle on the ground where a grenade will hurt.</summary>
        void ShowFragRing(Vector3 at, float seconds)
        {
            if (fragRing == null)
            {
                fragRing = new GameObject("FragRing").AddComponent<LineRenderer>();
                fragRing.transform.SetParent(arena.transform, false);
                fragRing.sharedMaterial = content.fxMaterial;
                fragRing.loop = true;
                fragRing.widthMultiplier = 0.07f;
                fragRing.positionCount = 48;
                fragRing.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                fragRing.startColor = fragRing.endColor = new Color(1f, 0.15f, 0.1f, 0.9f);
            }
            for (int i = 0; i < 48; i++)
            {
                float a = i / 48f * Mathf.PI * 2f;
                fragRing.SetPosition(i, at + new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a)) * cfg.FragRadius);
            }
            fragRing.enabled = true;
            fragRingUntil = Time.time + seconds + 0.2f;
        }

        void OnWallImpact(WallImpactMsg i) => arena.ApplyWallImpact(i, true, cam.transform.position);

        void OnBarrelExplode(BarrelExplodeMsg b)
        {
            arena.ApplyBarrelExplosion(b, true, cam.transform.position);
            foreach (var d in b.PlayerDamages)
                ApplyBlast(d, "BLAST");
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
            bool draw = string.IsNullOrEmpty(m.WinnerId);
            foreach (var a in avatars.Values)
            {
                a.SetFiringStep(false);
                if (draw) continue;
                if (a.UserId == m.WinnerId) a.PlayVictory();
                else if (m.Reason == "KO") a.PlayDeath(lastHitKind == "head", lastHitKind == "blast");
            }
            // Watch the loser go down from the winner's side of the street.
            var loser = draw ? null : m.WinnerId == me ? EnemyAvatar : MyAvatar;
            if (loser != null)
            {
                Vector3 p = loser.transform.position, f = loser.Facing;
                loser.SetVisible(true);
                cam.Frame(p + f * 4.6f + new Vector3(1.4f, 2.3f, 0f), p + Vector3.up * 0.7f, 45f);
            }
            Sfx.Ui(draw ? "turn_start" : m.WinnerId == me ? "win" : "lose");
            hud.SetHint("");
            hud.ShowBanner(draw ? "DRAW" : m.WinnerId == me ? "KNOCKOUT!" : "YOU ARE OUT", 2.4f);
            smoke?.Set(0, 0f);
            hud.SetSmoke(0f, 1f);
            hud.SetMode(false, false, false, false, 0, false);
            myLaser.Hide();
            enemyLaser.Hide();
            Invoke(nameof(RaiseFinished), 2.6f);
            pendingOver = m;
        }

        MatchOverMsg pendingOver;
        void RaiseFinished() => Finished?.Invoke(pendingOver);

        /// <summary>A server-side bot fired: trace its ray in our physics world and report the hit.</summary>
        void OnBotShot(BotShotMsg b)
        {
            if (b.Origin == null || b.Dir == null) return;
            var msg = ShotCaster.Trace(WallChunk.ToVector(b.Origin), WallChunk.ToVector(b.Dir), b.ShooterId, out Vector3 _);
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
            if (fragRing != null && fragRing.enabled && Time.time > fragRingUntil) fragRing.enabled = false;
            if (Last == null || ended) return;
            float dt = Time.deltaTime;
            if (Last.SmokeLeft > 0f && (State == MatchStates.AimingShootingPhase || State == MatchStates.ResolveShot)) Last.SmokeLeft = Mathf.Max(0.01f, Last.SmokeLeft - dt);
            hud.SetSmoke(Last.SmokeLeft, cfg.SmokeSeconds);
            if (State != MatchStates.ResolveShot && State != MatchStates.MatchEnd) localTimer = Mathf.Max(0f, localTimer - dt);
            hud.SetTimer(localTimer, Last.Round, Last.SuddenDeath);

            Vector2 drag = hud.Drag.Consume();
            var kb = Keyboard.current;
            var mine = MyAvatar;
            if (mine == null) return;

            if (Pilot != null)
            {
                mine.SnapX(Pilot.X);
                mine.SetStance(Pilot.Crouching);
                cam.FrameCover(mine);
                return;
            }

            bool defending = IsDefender && (State == MatchStates.HidingPhase || State == MatchStates.AimingShootingPhase || State == MatchStates.ResolveShot);
            bool shooting = IsShooter && State == MatchStates.AimingShootingPhase;
            bool shooterResolving = IsShooter && State == MatchStates.ResolveShot;

            if (defending) UpdateDefender(mine, drag, kb, dt);
            if (shooting || shooterResolving) UpdateShooter(mine, drag, kb, dt, shooting);
            else if (defending || State == MatchStates.RoundPrep) cam.FrameCover(mine);
            else if (IsShooter) cam.FrameOverview(mine, cfg.FiringZ);
            else cam.FrameCover(mine);

            hud.SetMode(shooting, defending, shooting || shooterResolving, zoomed, Last.ShotsLeft, crouched);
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
                if (kb.digit1Key.wasPressedThisFrame) UseGadget(Gadgets.Smoke);
                if (kb.digit2Key.wasPressedThisFrame) UseGadget(Gadgets.Medkit);
            }
            if (mine.Side == 1) dx = -dx; // side 1 looks down -Z, so screen-right is world -X
            if (Autopilot && !autoGadget)
            {
                autoGadget = true;
                var s = MyState;
                if (s != null && s.Hp <= s.MaxHp - cfg.MedkitHeal && s.Medkits > 0) UseGadget(Gadgets.Medkit);
                else if (Last.Round >= 3 && s != null && s.Smokes > 0) UseGadget(Gadgets.Smoke);
            }
            if (Autopilot) dx += Mathf.Clamp(autoCoverX - myX, -3f * dt, 3f * dt);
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
                float degPerPixel = cam.Camera.fieldOfView / Mathf.Max(1f, Screen.height) * GameSettings.AimSpeed;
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
                    if (kb.digit1Key.wasPressedThisFrame) UseGadget(Gadgets.Frag);
                }
                yaw = Mathf.Clamp(yaw, -30f, 30f);
                pitch = Mathf.Clamp(pitch, -14f, 14f);
            }

            if (Autopilot && canAim) RunAutopilotShooter(dt);

            Vector3 eye = FiringEye(mine);
            Quaternion aim = AimRotation(mine);
            Vector3 dir = aim * Vector3.forward;
            // Recoil only moves the picture; the shot already left.
            recoil = Mathf.MoveTowards(recoil, 0f, dt * 2.6f);
            Quaternion seen = aim * Quaternion.Euler(-recoil * recoil * 0.09f * cam.Camera.fieldOfView, 0f, 0f);
            float fov = zoomed ? WeaponCatalog.Get(MyState?.WeaponId).ScopeFov : UnzoomedFov;
            cam.FrameScope(eye, seen, fov);
            mine.AimWeapon(dir);
            myLaser.Show(eye, dir, false, beam: false);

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
            Fx.Instance?.Tracer(eye + Vector3.down * 0.15f, end, mine.Weapon.tracerColor);
            Sfx.Ui(mine.Weapon.fireSound);
            recoil = 1f;
            Invoke(nameof(BoltSound), 0.45f);
            CameraShake.Kick(0.25f);
        }

        void BoltSound() => Sfx.Play("bolt", 0.6f);

        void ToggleZoom()
        {
            zoomed = !zoomed;
            Sfx.Play("ui_click", 0.3f);
        }

        void RunAutopilotShooter(float dt)
        {
            autoTimer -= dt;
            if (autoTimer > 0f || shotPending) return;
            var enemy = EnemyAvatar;
            switch (autoStage)
            {
                case 0 when !autoGadget && Last.Round >= 2 && MyState?.Frags > 0:
                    autoGadget = true;
                    if (enemy != null) AimAt(enemy.ChestPosition);
                    UseGadget(Gadgets.Frag);
                    autoTimer = 1f;
                    break;
                case 0: // pick a target: the enemy if visible, otherwise their cover
                    Vector3 target = enemy != null && enemy.gameObject.activeInHierarchy
                        ? enemy.transform.position + new Vector3(UnityEngine.Random.Range(-0.15f, 0.15f), UnityEngine.Random.Range(0.8f, 1.2f), 0f)
                        : new Vector3(UnityEngine.Random.Range(-4f, 4f), UnityEngine.Random.Range(0.3f, 1.6f), MyAvatar.Side == 0 ? 12f : -12f);
                    AimAt(target);
                    if (!zoomed) ToggleZoom();
                    autoStage = 1;
                    autoTimer = 1.2f;
                    break;
                default:
                    Fire();
                    autoStage = 0;
                    autoTimer = 1.5f;
                    break;
            }
        }

        void AutopilotPickCover()
        {
            float[] covers = { -2.8f, 0f, 2.4f, -4.4f, 4.2f };
            autoCoverX = covers[UnityEngine.Random.Range(0, covers.Length)] * (MyAvatar != null && MyAvatar.Side == 1 ? -1f : 1f);
            crouched = UnityEngine.Random.value < 0.4f;
        }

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
            hud.SetPlayers(mine, enemy);
        }
    }
}
