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
        float autoTimer;
        Vector2 autoCover;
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
        float myX, myZ;
        string stance = Stances.Standing;
        float moveSendTimer;
        float sentX = float.NaN, sentZ;
        string sentStance;
        bool steering;              // false while still running back from the firing line
        readonly MatchObstacles obstacles = new MatchObstacles();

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
            mc.myLaser = AimLaser.Create(mc.transform, laserMat, new Color(1f, 0.2f, 0.15f, 0.8f));
            mc.enemyLaser = AimLaser.Create(mc.transform, laserMat, new Color(1f, 0.05f, 0.05f, 0.9f));
            mc.Subscribe();
            hud.Show();
            hud.SetHint("Waiting for opponent...");
            hud.SetMode(false, false, false, false, 0, 0, Stances.Standing);
            hud.SetConnectionStatus("");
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
            hud.StancePressed += SetMyStance;
            hud.LeavePressed += Leave;
            hud.GadgetPressed += UseGadget;
        }

        void OnDestroy()
        {
            HeadshotCinema.Cancel();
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
                hud.StancePressed -= SetMyStance;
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
                string arenaId = s.ArenaId ?? ArenaLayouts.DefaultArenaId;
                Sfx.Scene(arenaId);
                obstacles.Walls = s.Walls ?? ArenaLayouts.Walls(arenaId);
                obstacles.Props = s.Props ?? ArenaLayouts.Props(arenaId);
                if (!arena.IsBuilt)
                {
                    string id = s.ArenaId ?? ArenaLayouts.DefaultArenaId;
                    arena.Build(id, s.Walls ?? ArenaLayouts.Walls(id), s.Barrels, s.Props ?? ArenaLayouts.Props(id));
                    smoke = SmokeScreen.Create(arena.transform, content, cfg);
                }
                if (s.Full) arena.Replay(s, cam.transform.position);
            }
            obstacles.Barrels = s.Barrels;
            bool first = Last == null;
            bool wasSudden = Last != null && Last.SuddenDeath;
            Last = s;
            localTimer = s.Timer;
            // While smoke covers the enemy, their position in this message is only the last one seen.
            bool enemyMasked = IsShooter && s.SmokeLeft > 0f;
            foreach (var p in s.Players)
            {
                if (!avatars.TryGetValue(p.UserId, out var avatar))
                {
                    avatar = CharacterAvatar.Create(p, content, obstacles, cfg.FiringZ);
                    avatars[p.UserId] = avatar;
                    if (p.UserId == me) { myX = p.X; myZ = p.Z; stance = Stances.Clean(p.Stance); }
                }
                if (p.UserId == me)
                {
                    // Server truth for my position, except while I'm actively steering as defender.
                    if (s.Full) avatar.Snap(p.X, p.Z);
                    if (!IsDefender || s.Full || !steering) { myX = p.X; myZ = p.Z; avatar.SetTarget(p.X, p.Z); }
                }
                else if (!hiddenFromMe.Contains(p.UserId) && !enemyMasked)
                {
                    avatar.SetTarget(p.X, p.Z);
                    avatar.SetStance(p.Stance);
                }
                avatar.SetFiringStep(OnFiringStep(p.UserId));
            }
            arena.SyncBarrels(s.Barrels);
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

        // Long enough to run around the cover and shoulder the rifle before the clock of the turn starts.
        const float StepOut = 2.2f;

        /// <summary>The shooter steps out while the last seconds of hiding run down, so their turn starts with the rifle up.</summary>
        bool OnFiringStep(string userId) => userId == Last.ActiveShooterId &&
            (State == MatchStates.AimingShootingPhase || State == MatchStates.ResolveShot || State == MatchStates.HidingPhase && localTimer < StepOut);

        /// <summary>The first two duels say what to do, later ones only remind.</summary>
        string Hint(string first, string later) => hud.Profile != null && hud.Profile.Matches < 2 ? first : later;

        void OnPhaseEnter(string previous)
        {
            var mine = MyAvatar;
            var enemy = EnemyAvatar;
            if (State != MatchStates.ResolveShot && previous != MatchStates.ResolveShot) enemyLaser.Hide();
            myLaser.Hide();
            switch (State)
            {
                case MatchStates.RoundPrep:
                    hud.ShowBanner("GET READY", 2.5f, UIFactory.Sky);
                    hud.SetHint("");
                    break;
                case MatchStates.HidingPhase:
                    Sfx.Ui("turn_start");
                    enemyLaser.Hide();
                    shotPending = false;
                    steering = false;
                    sentX = float.NaN;
                    stance = Stances.Standing;
                    zoomed = false;
                    autoGadget = false;
                    autoStage = 0;
                    autoTimer = 0.8f;
                    if (Autopilot && IsDefender) AutopilotPickCover();
                    if (IsDefender)
                    {
                        hud.ShowBanner(suddenAnnounce ? "SUDDEN DEATH: HIDE!" : "TAKE COVER!", suddenAnnounce ? 2.6f : 1.6f, suddenAnnounce ? UIFactory.Danger : UIFactory.Sky);
                        hud.SetHint(Hint("Move behind something, then crouch or lie down.", "No cover stops a bullet. Three hits and it is gone."));
                    }
                    else
                    {
                        hud.ShowBanner(suddenAnnounce ? "SUDDEN DEATH: 1.5X DAMAGE" : "YOUR RIVAL IS HIDING", suddenAnnounce ? 2.6f : 1.6f, suddenAnnounce ? UIFactory.Danger : UIFactory.Accent);
                        hud.SetHint(Hint("Look at their cover. Where would you hide?", "Get ready to shoot"));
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
                        hud.SetHint(Last.SmokeLeft > 0f ? "Smoke! You only know where they were." : Hint("Drag to aim, press FIRE. Bullets go through cover!", "Shoot through their cover. One hit ends your turn."));
                    }
                    else if (IsDefender) hud.SetHint(Hint("The red laser is their aim. Keep away from it!", "Watch the laser and keep moving."));
                    // The scope opens on the middle of their side. Finding the enemy is the shooter's job.
                    if (IsShooter && mine != null && previous != MatchStates.ResolveShot) AimAt(mine.Facing * 13f + Vector3.up * 1.1f);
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
                a.SetVisible(true);
                a.Snap(m.X, m.Z);
                a.SetStance(m.Stance, true);
            }
            else
            {
                a.SetTarget(m.X, m.Z);
                a.SetStance(m.Stance);
            }
        }

        void OnAim(AimUpdateMsg m)
        {
            if (m.UserId == me || m.Origin == null || m.Dir == null) return;
            var dir = WallChunk.ToVector(m.Dir);
            avatars.TryGetValue(m.UserId, out var a);
            lastAimDir = dir;
            enemyLaser.Show(m.UserId, WallChunk.ToVector(m.Origin), dir, true, true, a);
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
            if (r.ShooterId == me && r.IsHeadshot && r.DamageDealt > 0 && r.WorldHit != null && shooter != null && r.TargetId != null && avatars.TryGetValue(r.TargetId, out var victim) && !HeadshotCinema.Playing)
            {
                Vector3 at = WallChunk.ToVector(r.WorldHit), eyeAt = r.Origin != null ? WallChunk.ToVector(r.Origin) : shooter.EyePosition;
                hud.SetCinema(true);
                myLaser.Hide();
                Fx.Instance?.ClearTracers();
                victim.SetVisible(true);
                HeadshotCinema.Play(cam, content.bullet, content.fxMaterial, eyeAt + Vector3.down * 0.12f + (at - eyeAt).normalized * 0.9f, at, () => victim != null ? victim.HeadPosition : at, () =>
                {
                    ShowResult(r, shooter);
                    if (r.RemainingHp <= 0) victim.PlayDeath(true, false);
                    hud.ShowTitle("HEADSHOT", r.DamageDealt);
                }, () =>
                {
                    if (this == null) return;
                    hud.SetCinema(false);
                    var over = heldOver;
                    heldOver = null;
                    if (over != null) OnMatchOver(over);
                });
                return;
            }
            ShowResult(r, shooter);
        }

        MatchOverMsg heldOver;     // the end of the match waits for the last bullet

        void ShowResult(ShotResultMsg r, CharacterAvatar shooter)
        {
            if (r.ShooterId != me && shooter != null)
            {
                // Bullet, tracer and laser are one line: out of the barrel, to where the trace from the scope ended.
                Vector3 eye = r.Origin != null ? WallChunk.ToVector(r.Origin) : shooter.EyePosition;
                Vector3 flight = r.WorldHit != null ? (WallChunk.ToVector(r.WorldHit) - eye).normalized : lastAimDir != Vector3.zero ? lastAimDir : shooter.Facing;
                Vector3 to = r.WorldHit != null ? WallChunk.ToVector(r.WorldHit) : eye + flight * ShotCaster.MaxRange;
                Vector3 from = shooter.MuzzlePosition;
                enemyLaser.Show(r.ShooterId, eye, flight, false, true, shooter);
                enemyLaser.HideAfter(0.45f);
                Fx.Instance?.Tracer(from, to, shooter.Weapon.tracerColor);
                Fx.Instance?.Muzzle(from, (to - from).normalized);
                Sfx.Play(shooter.Weapon.fireSound, 1f, from, 0.03f);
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
                    bool through = r.Pierced != null && r.Pierced.Count > 0;
                    hud.ShowPopup((r.IsHeadshot ? "HEAD SHOT  -" : through ? "THROUGH COVER  -" : "-") + r.DamageDealt, r.IsHeadshot ? UIFactory.Gold : UIFactory.Accent);
                    hud.ShowHit(r.IsHeadshot);
                }
                if (r.TurnOver && r.RemainingHp > 0) AnnounceTurnOver(r.TargetId);
            }
            else if (r.ShooterId == me && r.HitType == HitTypes.Miss) hud.ShowPopup(PassedClose(r) ? "SO CLOSE!" : "MISS", Color.white);
            if (Last != null && r.ShooterId == Last.ActiveShooterId) Last.ShotsLeft = r.ShotsLeft;
            RefreshHp();
        }

        Vector3 lastAimDir;

        bool PassedClose(ShotResultMsg r)
        {
            var enemy = EnemyAvatar;
            if (enemy == null || Last.SmokeLeft > 0f) return false;
            Vector3 dir = AimRotation(MyAvatar) * Vector3.forward;
            return Vector3.Cross(dir, enemy.ChestPosition - FiringEye(MyAvatar)).magnitude < 0.75f;
        }

        void AnnounceTurnOver(string victimId)
        {
            if (victimId == me) hud.ShowBanner("YOU'RE HIT!  YOUR TURN NEXT", 1.4f, UIFactory.Danger);
            else hud.ShowBanner("HIT!  TURN OVER", 1.4f, UIFactory.Friendly);
            hud.SetHint("");
        }

        /// <summary>Marks where the bullet went through and where it ended.</summary>
        void ShowImpact(ShotResultMsg r)
        {
            if (Fx.Instance == null) return;
            Vector3 toShooter = avatars.TryGetValue(r.ShooterId, out var s) ? -s.Facing : Vector3.up;
            Vector3 flight = r.Origin != null && r.WorldHit != null ? (WallChunk.ToVector(r.WorldHit) - WallChunk.ToVector(r.Origin)).normalized : -toShooter;
            if (r.Pierced != null)
                foreach (var p in r.Pierced)
                {
                    if (p.WorldHit == null || p.Kind == HitTypes.Wall) continue; // walls make their own dust
                    Vector3 hole = WallChunk.ToVector(p.WorldHit);
                    if (p.Kind == HitTypes.Prop && p.Id != null && arena.Props.TryGetValue(p.Id, out var cover))
                    {
                        cover.Pierced(hole, flight);
                        Fx.Instance.Impact(cover.Surface, hole, toShooter);
                    }
                    else Fx.Instance.Impact(arena.WallSurface, hole, toShooter);
                }
            if (r.WorldHit == null) return;
            Vector3 at = WallChunk.ToVector(r.WorldHit);
            switch (r.HitType)
            {
                case HitTypes.Body:
                case HitTypes.Head: Fx.Instance.Impact(Surface.Body, at, toShooter); break;
                case HitTypes.Barrel: Fx.Instance.Impact(Surface.Metal, at, toShooter); break;
                default: Fx.Instance.Impact(Surface.Concrete, at, at.y < 0.05f ? Vector3.up : toShooter, arena.transform); break;
            }
        }

        void OnPropState(PropStateMsg m)
        {
            arena.ApplyPropState(m);
            var known = obstacles.Props.Find(p => p.PropId == m.PropId);
            if (known != null) known.Broken = m.Broken;
            if (m.Broken && IsShooter) hud.ShowPopup("COVER BROKEN", Color.white);
        }

        // ------------------------------------------------------------------ gadgets

        void UseGadget(string gadget)
        {
            if (ended || Last == null) return;
            Vector3 at = Vector3.zero;
            if (gadget == Gadgets.Frag) at = FragTarget();
            Session.Send(OpCodes.UseGadget, new UseGadgetMsg { Gadget = gadget, X = Mathf.Round(at.x * 100f) / 100f, Z = Mathf.Round(at.z * 100f) / 100f });
        }

        /// <summary>Over the thing the scope points at and just behind it, always on the enemy's ground.</summary>
        Vector3 FragTarget()
        {
            Vector3 eye = FiringEye(MyAvatar), dir = AimRotation(MyAvatar) * Vector3.forward;
            float away = MyAvatar.Facing.z;
            float z = ShotCaster.Probe(eye, dir, me).First.z * away + 1.2f;
            z = Mathf.Clamp(z, cfg.MoveNearZ, cfg.MoveFarZ) * away;
            float x = eye.x + dir.x * (z - eye.z) / dir.z;
            return new Vector3(Mathf.Clamp(x, -cfg.LaneHalfWidth, cfg.LaneHalfWidth), 0f, z);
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
                    if (g.UserId != me) { hud.ShowBanner("GRENADE! MOVE!", 1.3f, UIFactory.Danger); Sfx.Ui("ui_error"); }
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

        void OnWallImpact(WallImpactMsg i)
        {
            arena.ApplyWallImpact(i, true, cam.transform.position);
            obstacles.Hit(i);
            if (i.Shatter && IsShooter) hud.ShowPopup("COVER BROKEN", Color.white);
        }

        void OnBarrelExplode(BarrelExplodeMsg b)
        {
            arena.ApplyBarrelExplosion(b, true, cam.transform.position);
            foreach (var i in b.AffectedWalls) obstacles.Hit(i);
            foreach (var d in b.PlayerDamages)
                ApplyBlast(d, "BLAST");
            WarnAboutBarrel(b);
            if (b.PlayerDamages.Count > 0) AnnounceTurnOver(b.PlayerDamages[0].UserId);
            RefreshHp();
        }

        /// <summary>A barrel on my side went off: say so, show where, and let it be felt even when it's out of view.</summary>
        void WarnAboutBarrel(BarrelExplodeMsg b)
        {
            var mine = MyAvatar;
            if (mine == null || b.Pos == null) return;
            Vector3 at = WallChunk.ToVector(b.Pos), local = Quaternion.Inverse(Quaternion.LookRotation(mine.Facing)) * (at - mine.transform.position);
            if (Mathf.Sign(at.z) != Mathf.Sign(mine.transform.position.z)) { CameraShake.Kick(0.25f); return; }
            float distance = new Vector2(local.x, local.z).magnitude;
            float near = Mathf.InverseLerp(9f, 1.5f, distance);
            CameraShake.Kick(Mathf.Lerp(0.35f, 0.8f, near));
            Sfx.Play("explosion_far", Mathf.Lerp(0.55f, 1f, near), null, 0.05f); // the weight of it, on top of the 3D sound
            hud.ShowDanger(Mathf.Atan2(local.x, local.z) * Mathf.Rad2Deg, Mathf.Lerp(0.55f, 1f, near));
            if (GameSettings.Vibration) Handheld_Vibrate();
            bool hurt = b.PlayerDamages.Exists(d => d.UserId == me);
            if (!hurt) hud.ShowBanner("BARREL BLOWN ON YOUR SIDE", 1.5f, UIFactory.Danger);
        }

        static void Handheld_Vibrate()
        {
#if UNITY_ANDROID || UNITY_IOS
            Handheld.Vibrate();
#endif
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
            if (HeadshotCinema.Playing) { heldOver = m; return; }
            ended = true;
            bool draw = string.IsNullOrEmpty(m.WinnerId);
            foreach (var a in avatars.Values)
            {
                a.SetFiringStep(false);
                if (draw) continue;
                if (a.UserId == m.WinnerId) a.PlayVictory();
                else if (m.Reason == "KO") a.PlayDeath(lastHitKind == "head", lastHitKind == "blast");
            }
            // Watch the loser go down from above their cover, so no wall is in the way.
            var loser = draw ? null : m.WinnerId == me ? EnemyAvatar : MyAvatar;
            if (loser != null)
            {
                Vector3 p = loser.transform.position, f = loser.Facing;
                loser.SetVisible(true);
                cam.Frame(p + f * 2.4f + new Vector3(0.8f, 4.8f, 0f), p + Vector3.up * 0.4f, 54f);
            }
            Sfx.Ui(draw ? "turn_start" : m.WinnerId == me ? "win" : "lose");
            hud.SetHint("");
            hud.ShowBanner(draw ? "DRAW" : m.WinnerId == me ? "KNOCKOUT!" : "YOU ARE OUT", 2.4f, draw ? UIFactory.Slate : m.WinnerId == me ? UIFactory.Accent : UIFactory.Danger);
            smoke?.Set(0, 0f);
            hud.SetSmoke(0f, 1f);
            hud.SetMode(false, false, false, false, 0, 0, Stances.Standing);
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
            if (Last == null || ended || HeadshotCinema.Playing) return;
            float dt = Time.deltaTime;
            if (Last.SmokeLeft > 0f && (State == MatchStates.AimingShootingPhase || State == MatchStates.ResolveShot)) Last.SmokeLeft = Mathf.Max(0.01f, Last.SmokeLeft - dt);
            hud.SetSmoke(Last.SmokeLeft, cfg.SmokeSeconds);
            if (State != MatchStates.ResolveShot && State != MatchStates.MatchEnd) localTimer = Mathf.Max(0f, localTimer - dt);
            hud.SetTimer(localTimer, Last.Round, Last.SuddenDeath);
            if (State == MatchStates.HidingPhase && Last.ActiveShooterId != null && avatars.TryGetValue(Last.ActiveShooterId, out var stepping) && !stepping.AtFiringStep && OnFiringStep(Last.ActiveShooterId))
            {
                stepping.SetFiringStep(true);
                stepping.AimWeapon(stepping.Facing);
            }

            Vector2 drag = hud.Drag.Consume();
            var kb = Keyboard.current;
            var mine = MyAvatar;
            if (mine == null) return;

            if (Pilot != null)
            {
                if (IsDefender) mine.MoveTo(Pilot.X, Pilot.Z);
                mine.SetStance(Pilot.Stance);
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

            hud.SetMode(shooting, defending, shooting || shooterResolving, zoomed, Last.ShotsLeft, WeaponCatalog.Get(MyState?.WeaponId).Shots, stance);
            hud.SetFireEnabled(shooting && !shotPending && Last.ShotsLeft > 0);
        }

        void UpdateDefender(CharacterAvatar mine, Vector2 drag, Keyboard kb, float dt)
        {
            Vector2 move = hud.Stick; // to the right, forward
            if (kb != null)
            {
                if (kb.aKey.isPressed || kb.leftArrowKey.isPressed) move.x -= 1f;
                if (kb.dKey.isPressed || kb.rightArrowKey.isPressed) move.x += 1f;
                if (kb.wKey.isPressed || kb.upArrowKey.isPressed) move.y += 1f;
                if (kb.sKey.isPressed || kb.downArrowKey.isPressed) move.y -= 1f;
                if (kb.cKey.wasPressedThisFrame) SetMyStance(stance == Stances.Crouching ? Stances.Standing : Stances.Crouching);
                if (kb.xKey.wasPressedThisFrame) SetMyStance(stance == Stances.Prone ? Stances.Standing : Stances.Prone);
                if (kb.digit1Key.wasPressedThisFrame) UseGadget(Gadgets.Smoke);
                if (kb.digit2Key.wasPressedThisFrame) UseGadget(Gadgets.Medkit);
            }
            if (Autopilot && !autoGadget)
            {
                autoGadget = true;
                var s = MyState;
                if (s != null && s.Hp <= s.MaxHp - cfg.MedkitHeal && s.Medkits > 0) UseGadget(Gadgets.Medkit);
                else if (Last.Round >= 3 && s != null && s.Smokes > 0) UseGadget(Gadgets.Smoke);
            }
            float forward = mine.Facing.z; // side 1 looks down -Z, so its right is world -X
            if (Autopilot)
            {
                float ax = autoCover.x, az = autoCover.y;
                MoveRules.Detour(cfg, mine.Side, myX, myZ, ref ax, ref az, obstacles.Walls, obstacles.Props, obstacles.Barrels);
                move = Vector2.ClampMagnitude(new Vector2(ax - myX, az - myZ) * forward * 4f, 1f);
            }
            if (!steering)
            {
                // Still on the way back from the firing line. The player takes over behind the cover line.
                mine.SetStance(stance);
                if (!mine.InZone(cfg)) return;
                if (move == Vector2.zero && new Vector2(mine.transform.position.x - myX, mine.transform.position.z - myZ).sqrMagnitude > 0.01f) return;
                steering = true;
                myX = mine.transform.position.x;
                myZ = mine.transform.position.z;
            }
            move = Vector2.ClampMagnitude(move, 1f) * (MoveRules.Speed(stance) * dt * forward);
            myX += move.x;
            myZ += move.y;
            MoveRules.Resolve(cfg, mine.Side, ref myX, ref myZ, obstacles.Walls, obstacles.Props, obstacles.Barrels);
            mine.MoveTo(myX, myZ);
            mine.SetStance(stance);

            moveSendTimer -= dt;
            bool changed = float.IsNaN(sentX) || Mathf.Abs(myX - sentX) > 0.02f || Mathf.Abs(myZ - sentZ) > 0.02f || stance != sentStance;
            if (moveSendTimer > 0f || !changed) return;
            moveSendTimer = MoveSendInterval;
            sentX = myX;
            sentZ = myZ;
            sentStance = stance;
            Session.Send(OpCodes.PlayerMove, new PlayerMoveMsg { X = Mathf.Round(myX * 100f) / 100f, Z = Mathf.Round(myZ * 100f) / 100f, Stance = stance });
        }

        void UpdateShooter(CharacterAvatar mine, Vector2 drag, Keyboard kb, float dt, bool canAim)
        {
            if (canAim)
            {
                Vector2 turn = AimFeel.Turn(drag, cam.Camera.fieldOfView, Screen.height, Time.unscaledDeltaTime);
                if (turn != Vector2.zero && Last.SmokeLeft <= 0f) turn *= AimFeel.Hold(FiringEye(mine), AimRotation(mine) * Vector3.forward, EnemyAvatar);
                yaw += turn.x;
                pitch += turn.y;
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
            myLaser.Show(me, eye, dir, false, beam: false);

            aimSendTimer -= dt;
            if (canAim && aimSendTimer <= 0f)
            {
                aimSendTimer = AimSendInterval;
                Session.Send(OpCodes.AimUpdate, new AimUpdateMsg { Origin = ShotCaster.V(eye), Dir = ShotCaster.V5(dir) });
            }
        }

        /// <summary>Where the scope is. Fixed for the whole turn: the hero may still be on the way there, the aim may not.</summary>
        Vector3 FiringEye(CharacterAvatar a) =>
            new Vector3(MyState?.X ?? a.transform.position.x, a.Definition.eyeHeight, a.Side == 0 ? -cfg.FiringZ : cfg.FiringZ);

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
            if (!HeadshotCinema.Playing) 
            {
                // Seen from a few metres on: at the lens the glowing round would fill the scope.
                float ahead = Mathf.Min(5f, Vector3.Distance(eye, end) * 0.5f);
                Fx.Instance?.Tracer(eye + dir * ahead + Vector3.down * 0.15f, end, mine.Weapon.tracerColor);
            }
            Sfx.Play(mine.Weapon.fireSound, 1f, null, 0.02f);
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
                    if (App.DevAutoplay.Heads && enemy != null) target = enemy.HeadPosition;
                    AimAt(target);
                    if (!zoomed) ToggleZoom();
                    autoStage = 1;
                    autoTimer = 1.2f;
                    break;
                default:
                    if (App.DevAutoplay.Heads && enemy != null) AimAt(enemy.HeadPosition);
                    Fire();
                    autoStage = 0;
                    autoTimer = 1.5f;
                    break;
            }
        }

        void AutopilotPickCover()
        {
            var mine = MyAvatar;
            var wall = mine != null ? obstacles.Walls.FindAll(w => w.Side == mine.Side) : obstacles.Walls;
            if (mine == null || wall.Count == 0) return;
            var pick = wall[UnityEngine.Random.Range(0, wall.Count)];
            autoCover = new Vector2(pick.X, pick.Z - mine.Facing.z * UnityEngine.Random.Range(0.8f, 1.8f));
            stance = UnityEngine.Random.value < 0.35f ? Stances.Standing : UnityEngine.Random.value < 0.6f ? Stances.Crouching : Stances.Prone;
        }

        void SetMyStance(string wanted)
        {
            if (!IsDefender || ended || wanted == stance) return;
            stance = wanted;
            Sfx.Footstep(MyAvatar != null ? MyAvatar.transform.position : cam.transform.position);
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
