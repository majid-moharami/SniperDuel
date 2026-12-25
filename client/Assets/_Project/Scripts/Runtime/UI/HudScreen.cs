using System;
using SniperDuel.App;
using SniperDuel.Content;
using SniperDuel.Meta;
using SniperDuel.Protocol;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace SniperDuel.UI
{
    /// <summary>In-match interface: health, timer, scope, role-specific controls and feedback.</summary>
    public sealed class HudScreen : MonoBehaviour
    {
        public event Action FirePressed, ZoomPressed, LeavePressed;
        public event Action<string> StancePressed;
        public event Action<string> GadgetPressed;

        public DragSurface Drag { get; private set; }
        VirtualStick stick;
        /// <summary>Movement stick: right and forward, length 0..1.</summary>
        public Vector2 Stick => stick.Value;
        readonly Button[] stances = new Button[3];
        static readonly string[] StanceIds = { Stances.Standing, Stances.Crouching, Stances.Prone };
        /// <summary>The local player's profile, for their own picture.</summary>
        public ProfileData Profile { get; set; }
        Image danger;
        float dangerAlpha;

        sealed class Side
        {
            public Image Fill, Ghost;
            public AvatarView Face;
            public Text Name, Hp;
            public string Shows;
            public float Shown = 1f, Wanted = 1f;
        }

        sealed class Gadget { public Button Button; public GameObject Count; }

        Side mine, enemy;
        Text timer, round, banner, hint, popup, connection;
        Image bannerPanel, hintPanel, hurt, roundPanel, smokeFill;
        GameObject smokePanel;
        RawImage hitMarker;
        Texture2D markerBody, markerHead;
        Button fire, zoom;
        Gadget frag, smoke, medkit;
        readonly Image[] bullets = new Image[5];
        GameObject bulletRow, scope, leaveAsk, postures;
        float bannerUntil, bannerFrom, popupUntil, markerUntil, hurtAlpha;
        int lastTick = -1, rackSize = -1;

        CanvasGroup controls;
        GameObject cinema;
        Text title, titleSub;
        float titleFrom = -9f;
        bool scopeBefore;

        /// <summary>Clears the screen for a directed moment: only black bars and the title.</summary>
        public void SetCinema(bool on)
        {
            controls.alpha = on ? 0f : 1f;
            controls.blocksRaycasts = !on;
            cinema.SetActive(on);
            title.text = titleSub.text = "";
            titleFrom = -9f;
            if (on) { scopeBefore = scope.activeSelf; scope.SetActive(false); }
            else if (scopeBefore) scope.SetActive(true);
        }

        public void ShowTitle(string text, int damage)
        {
            title.text = text;
            titleSub.text = "-" + damage;
            titleFrom = Time.unscaledTime;
        }

        public static HudScreen Create(Transform parent, GameContent content)
        {
            var canvas = UIFactory.Canvas("HUD", 20, parent);
            var hud = canvas.gameObject.AddComponent<HudScreen>();
            hud.markerBody = content.hitMarker;
            hud.markerHead = content.hitMarkerHead;
            hud.Build(canvas.transform);
            canvas.gameObject.SetActive(false);
            return hud;
        }

        void Build(Transform canvas)
        {
            Drag = UIFactory.Image("DragSurface", canvas, new Color(0, 0, 0, 0), true).gameObject.AddComponent<DragSurface>();
            BuildScope(canvas);
            hurt = UIFactory.Image("Hurt", canvas, new Color(0.9f, 0.05f, 0.05f, 0f)).Inset(-20f, -20f, -20f, -20f);
            hurt.sprite = UIFactory.Sprite("edge");
            hitMarker = UIFactory.Stretch("HitMarker", canvas).gameObject.AddComponent<RawImage>().Box(0.5f, 0.5f, 0f, 0f, 170f, 170f);
            hitMarker.raycastTarget = false;
            hitMarker.enabled = false;

            var root = UIFactory.SafeArea(canvas);
            controls = root.gameObject.AddComponent<CanvasGroup>();
            cinema = UIFactory.Stretch("Cinema", canvas).gameObject;
            foreach (bool top in new[] { true, false })
            {
                var bar = UIFactory.Image("Bar", cinema.transform, Color.black);
                if (top) bar.At(0f, 0.86f, 1f, 1f); else bar.At(0f, 0f, 1f, 0.14f);
            }
            title = UIFactory.Text("Title", cinema.transform, "", 168).Fit(60).At(0.04f, 0.18f, 0.96f, 0.29f);
            titleSub = UIFactory.Text("Damage", cinema.transform, "", 88, TextAnchor.MiddleCenter, UIFactory.Gold).At(0.1f, 0.145f, 0.9f, 0.19f);
            cinema.SetActive(false);
            // Defender: any drag on free screen moves the hero; the ring rests under the right thumb. First, so every button lies above it.
            stick = VirtualStick.Create("Stick", root, 150f, UIFactory.Accent, new Vector2(-222f, 238f)).Inset(0f, 0f, 0f, 0f);
            mine = MakeSide(root, true);
            enemy = MakeSide(root, false);
            var clock = UIFactory.Card("Clock", root, UIFactory.Night).Box(0.5f, 1f, 0f, -80f, 168f, 132f);
            timer = UIFactory.Text("Timer", clock.transform, "", 82).Inset(6f, 14f, 10f, 4f);
            roundPanel = UIFactory.Pill("Round", root, UIFactory.Alpha(UIFactory.Ink, 0.8f)).Box(0.5f, 1f, 0f, -176f, 300f, 50f);
            round = UIFactory.Text("Text", roundPanel.transform, "", 28).Fit().Inset(18f, 0f, 20f, 0f);

            UIFactory.RoundButton("Leave", root, UIFactory.Slate, "icon_close", () => leaveAsk.SetActive(true), "ui_back").Box(0f, 1f, 72f, -210f, 92f, 92f);

            bannerPanel = UIFactory.Ribbon("Banner", root, UIFactory.Accent).Top(290f, 136f, 60f, 60f);
            banner = UIFactory.Text("Text", bannerPanel.transform, "", 66).Fit(30).Inset(56f, 16f, 56f, 6f);
            bannerPanel.gameObject.SetActive(false);
            popup = UIFactory.Text("Popup", root, "", 100).Fit(40).At(0.03f, 0.6f, 0.97f, 0.7f);
            connection = UIFactory.Text("Connection", root, "", 40, TextAnchor.MiddleCenter, UIFactory.Danger).Top(530f, 60f);

            var smokeBar = UIFactory.Card("SmokeTimer", root, UIFactory.Night).Box(0.5f, 1f, 0f, -480f, 430f, 76f);
            smokePanel = smokeBar.gameObject;
            UIFactory.Icon("icon_smoke", smokePanel.transform, Color.white).Box(0f, 0.5f, 48f, 2f, 56f, 56f);
            smokeFill = UIFactory.Meter("Meter", smokePanel.transform, Color.white);
            UIFactory.Track(smokeFill).Inset(88f, 26f, 24f, 20f);
            smokePanel.SetActive(false);

            hintPanel = UIFactory.Pill("Hint", root, UIFactory.Alpha(UIFactory.Ink, 0.72f)).Top(216f, 60f, 130f, 130f);
            hint = UIFactory.Note("Text", hintPanel.transform, "", 30, TextAnchor.MiddleCenter, Color.white).Fit().Inset(30f, 0f, 30f, 0f);

            // Shooter: everything sits in an arc around the right thumb. The rest of the screen turns the aim.
            fire = UIFactory.RoundButton("Fire", root, UIFactory.Danger, "icon_bullet", null, null).Box(1f, 0f, -176f, 196f, 284f, 284f);
            fire.gameObject.AddComponent<Trigger>().Hud = this;
            fire.transform.GetChild(0).At(0.27f, 0.4f, 0.73f, 0.86f);
            UIFactory.Text("Label", fire.transform, "FIRE", 56).At(0f, 0.17f, 1f, 0.42f);
            zoom = UIFactory.RoundButton("Zoom", root, UIFactory.Sky, "icon_zoom", () => ZoomPressed?.Invoke()).Box(1f, 0f, -408f, 132f, 158f, 158f);
            frag = MakeGadget(root, "icon_frag", Gadgets.Frag, UIFactory.Hex("FF8A2B"), 1f, -372f, 318f, 158f);
            var rack = UIFactory.Card("Bullets", root, UIFactory.Night).Box(0f, 0f, 150f, 88f, 244f, 116f);
            bulletRow = rack.gameObject;
            UIFactory.Note("Caption", rack.transform, "BULLETS", 22, TextAnchor.MiddleCenter).Bottom(12f, 28f);
            for (int i = 0; i < bullets.Length; i++) bullets[i] = UIFactory.Icon("icon_bullet", rack.transform, UIFactory.Gold);

            // Defender: posture and gadgets under the left thumb.
            var well = UIFactory.Panel("Postures", root, UIFactory.Alpha(UIFactory.Ink, 0.6f)).Box(0f, 0f, 120f, 246f, 184f, 436f);
            postures = well.gameObject;
            string[] icons = { "icon_stand", "icon_crouch", "icon_prone" }, names = { "STAND", "CROUCH", "PRONE" };
            for (int i = 0; i < 3; i++)
            {
                string id = StanceIds[i];
                stances[i] = UIFactory.Button(names[i], well.transform, "", UIFactory.Slate, () => StancePressed?.Invoke(id), 30, icons[i]).Top(8f + i * 141f, 138f, 8f, 8f);
                stances[i].transform.GetChild(0).Inset(20f, 50f, 20f, 12f);
                UIFactory.Text("Name", stances[i].transform, names[i], 26).Bottom(20f, 34f);
            }
            smoke = MakeGadget(root, "icon_smoke", Gadgets.Smoke, UIFactory.Hex("8F7BE8"), 0f, 306f, 107f, 156f);
            medkit = MakeGadget(root, "icon_medkit", Gadgets.Medkit, UIFactory.Friendly, 0f, 306f, 285f, 156f);

            danger = UIFactory.Image("Danger", canvas, new Color(1f, 0.45f, 0.1f, 0f));
            danger.sprite = UIFactory.Sprite("danger_arc");
            danger.Box(0.5f, 0.5f, 0f, 0f, 900f, 900f);

            leaveAsk = UIFactory.Image("LeaveAsk", canvas, UIFactory.Alpha(UIFactory.Ink, 0.8f), true).gameObject;
            var box = UIFactory.Card("Box", leaveAsk.transform, UIFactory.Surface).Box(0.5f, 0.5f, 0f, 0f, 920f, 440f);
            UIFactory.Text("Head", box.transform, "LEAVE THE DUEL?", 60).Fit().Top(34f, 80f, 40f, 40f);
            UIFactory.Note("Q", box.transform, "It counts as a loss.", 38, TextAnchor.MiddleCenter).Top(130f, 60f, 40f, 40f);
            UIFactory.Button("Go", box.transform, "LEAVE", UIFactory.Danger, () => { leaveAsk.SetActive(false); LeavePressed?.Invoke(); }, 46).Bottom(40f, 136f, 40f, 8f, 0f, 0.4f);
            UIFactory.Button("Stay", box.transform, "KEEP PLAYING", UIFactory.Accent, () => leaveAsk.SetActive(false), 46).Bottom(40f, 136f, 8f, 40f, 0.4f, 1f);
            leaveAsk.SetActive(false);
        }

        /// <summary>The shot leaves when the thumb goes down, not when it comes up; kept down, the same thumb goes on aiming.</summary>
        sealed class Trigger : MonoBehaviour, IInitializePotentialDragHandler, IPointerDownHandler, IDragHandler
        {
            public HudScreen Hud;
            Vector2 from;
            bool aiming;

            public void OnInitializePotentialDrag(PointerEventData e) => e.useDragThreshold = false;

            public void OnPointerDown(PointerEventData e)
            {
                from = e.position;
                aiming = false;
                if (Hud.fire.interactable) Hud.FirePressed?.Invoke();
            }

            public void OnDrag(PointerEventData e)
            {
                // A press always wobbles a little; that must not throw off the next shot.
                if (!aiming) aiming = (e.position - from).magnitude > Screen.height * 0.02f;
                else Hud.Drag.Add(e.delta);
            }
        }

        /// <summary>Height of the round scope picture as a part of the screen.</summary>
        public float ScopeShare
        {
            get
            {
                var r = (RectTransform)scope.transform;
                return Mathf.Clamp(r.rect.height * r.lossyScale.y / Mathf.Max(1, Screen.height), 0.1f, 1f);
            }
        }

        void BuildScope(Transform canvas)
        {
            var img = UIFactory.Image("Scope", canvas, Color.black);
            img.sprite = UIFactory.ScopeMask();
            img.rectTransform.Box(0.5f, 0.5f, 0f, 0f, 1180f, 1180f);
            // Black out what the round mask doesn't cover on tall and wide screens.
            for (int i = 0; i < 4; i++)
            {
                var bar = UIFactory.Image("Bar", img.transform, Color.black).rectTransform;
                bool vertical = i < 2;
                float s = i % 2 == 0 ? 0f : 1f;
                bar.anchorMin = vertical ? new Vector2(0f, s) : new Vector2(s, 0f);
                bar.anchorMax = vertical ? new Vector2(1f, s) : new Vector2(s, 1f);
                bar.pivot = vertical ? new Vector2(0.5f, 1f - s) : new Vector2(1f - s, 0.5f);
                bar.sizeDelta = vertical ? new Vector2(4000f, 2000f) : new Vector2(2000f, 0f);
            }
            var line = new Color(0.02f, 0.02f, 0.03f, 0.85f);
            foreach (var (x, y, w, h) in new[] { (-330f, 0f, 420f, 7f), (330f, 0f, 420f, 7f), (0f, -330f, 7f, 420f), (0f, 0f, 260f, 2.5f), (0f, 0f, 2.5f, 260f) })
                UIFactory.Image("Line", img.transform, line).Box(0.5f, 0.5f, x, y, w, h);
            for (int i = 1; i <= 3; i++)
            {
                UIFactory.Image("Tick", img.transform, line).Box(0.5f, 0.5f, 0f, -i * 34f, 34f - i * 6f, 2.5f);
                UIFactory.Image("Tick", img.transform, line).Box(0.5f, 0.5f, i * 34f, 0f, 2.5f, 18f);
                UIFactory.Image("Tick", img.transform, line).Box(0.5f, 0.5f, -i * 34f, 0f, 2.5f, 18f);
            }
            UIFactory.Pill("Dot", img.transform, new Color(1f, 0.2f, 0.12f)).Box(0.5f, 0.5f, 0f, 0f, 10f, 10f);
            scope = img.gameObject;
            scope.SetActive(false);
        }

        static Side MakeSide(Transform root, bool left)
        {
            var s = new Side();
            var p = UIFactory.Stretch(left ? "Me" : "Enemy", root).Top(16f, 132f, left ? 20f : 0f, left ? 0f : 20f, left ? 0f : 0.5f, left ? 0.5f : 1f);
            if (left) p.offsetMax = new Vector2(-94f, p.offsetMax.y); else p.offsetMin = new Vector2(94f, p.offsetMin.y);
            var plate = UIFactory.Card("Plate", p, left ? UIFactory.Hex("2467C9") : UIFactory.Hex("B8323F")).Inset(left ? 60f : 0f, 8f, left ? 0f : 60f, 8f);
            float near = 74f, far = 20f;
            s.Name = UIFactory.Text("Name", plate.transform, "", 34, left ? TextAnchor.MiddleLeft : TextAnchor.MiddleRight).Fit(18).Top(8f, 44f, left ? near : far, left ? far : near);
            s.Ghost = UIFactory.Meter("Meter", plate.transform, Color.white);
            var bar = UIFactory.Track(s.Ghost).Top(56f, 42f, left ? near : far, left ? far : near);
            s.Fill = UIFactory.Pill("Hp", bar, left ? UIFactory.Friendly : UIFactory.Danger, true);
            s.Hp = UIFactory.Text("Value", bar, "", 30);
            s.Face = AvatarView.Create("Face", p).Box(left ? 0f : 1f, 0.5f, left ? 64f : -64f, 0f, 128f, 128f);
            return s;
        }

        Gadget MakeGadget(Transform root, string icon, string gadget, Color color, float ax, float x, float y, float size)
        {
            var g = new Gadget { Button = UIFactory.RoundButton(icon, root, color, icon, () => GadgetPressed?.Invoke(gadget), null).Box(ax, 0f, x, y, size, size) };
            var c = UIFactory.Image("Count", g.Button.transform, UIFactory.Gold).Box(1f, 1f, -20f, -20f, 54f, 54f);
            c.sprite = UIFactory.Sprite("btn_round");
            UIFactory.Text("N", c.transform, "1", 28).Inset(0f, 4f, 2f, 0f);
            g.Count = c.gameObject;
            return g;
        }

        // ---------------------------------------------------------------- state

        public void Show()
        {
            gameObject.SetActive(true);
            leaveAsk.SetActive(false);
            banner.text = popup.text = "";
            bannerPanel.gameObject.SetActive(false);
            hitMarker.enabled = false;
            hurtAlpha = dangerAlpha = 0f;
            mine.Shown = enemy.Shown = 1f;
            SetSmoke(0f, 1f);
        }

        public void Hide() => gameObject.SetActive(false);
        /// <summary>Asks before leaving; once more goes on playing.</summary>
        public void Back() => leaveAsk.SetActive(!leaveAsk.activeSelf);

        public void SetPlayers(PlayerState me, PlayerState other)
        {
            Set(mine, me, Profile);
            Set(enemy, other, null);
            Charges(frag, me.Frags);
            Charges(smoke, me.Smokes);
            Charges(medkit, me.Medkits);
            if (me.Hp >= me.MaxHp) medkit.Button.interactable = false;
        }

        static void Set(Side s, PlayerState p, ProfileData own)
        {
            s.Name.text = p.DisplayName ?? "Sniper";
            s.Hp.text = p.Hp.ToString();
            s.Wanted = p.MaxHp > 0 ? (float)p.Hp / p.MaxHp : 0f;
            UIFactory.SetFill(s.Fill, s.Wanted);
            string shows = p.CharacterId + p.FrameId + own?.AvatarId;
            if (s.Shows == shows) return;
            s.Shows = shows;
            s.Face.Set(p, own);
        }

        static void Charges(Gadget g, int left)
        {
            g.Button.interactable = left > 0;
            g.Count.SetActive(left > 0);
        }

        public void SetTimer(float seconds, int roundNumber, bool suddenDeath)
        {
            int s = Mathf.CeilToInt(seconds);
            timer.text = seconds > 0f ? s.ToString() : "";
            timer.color = seconds <= 3f ? UIFactory.Danger : Color.white;
            timer.transform.localScale = Vector3.one * (seconds > 0f && seconds <= 3f ? 1f + 0.18f * (seconds - Mathf.Floor(seconds)) : 1f);
            if (s != lastTick)
            {
                lastTick = s;
                if (s >= 1 && s <= 3) Sfx.Ui("countdown_tick");
            }
            round.text = suddenDeath ? "SUDDEN DEATH" : roundNumber > 0 ? "ROUND " + roundNumber : "";
            roundPanel.enabled = round.text.Length > 0;
            roundPanel.color = suddenDeath ? UIFactory.Danger : UIFactory.Alpha(UIFactory.Ink, 0.8f);
        }

        public void SetMode(bool shooterControls, bool defenderControls, bool scoped, bool zoomed, int shotsLeft, int shotsPerTurn, string stance)
        {
            fire.gameObject.SetActive(shooterControls);
            zoom.gameObject.SetActive(shooterControls);
            frag.Button.gameObject.SetActive(shooterControls);
            bulletRow.SetActive(shooterControls);
            if (shotsPerTurn != rackSize)
            {
                rackSize = shotsPerTurn;
                for (int i = 0; i < bullets.Length; i++) bullets[i].Box(0.5f, 1f, (i - (shotsPerTurn - 1) * 0.5f) * 42f, -44f, 62f, 62f);
            }
            for (int i = 0; i < bullets.Length; i++)
            {
                bullets[i].gameObject.SetActive(i < shotsPerTurn);
                bullets[i].color = i < shotsLeft ? UIFactory.Gold : new Color(0.35f, 0.42f, 0.55f, 0.7f); // spent
            }
            stick.gameObject.SetActive(defenderControls);
            postures.SetActive(defenderControls);
            for (int i = 0; i < 3; i++)
            {
                UIFactory.SetColor(stances[i], StanceIds[i] == stance ? UIFactory.Accent : UIFactory.Slate);
            }
            smoke.Button.gameObject.SetActive(defenderControls);
            medkit.Button.gameObject.SetActive(defenderControls);
            UIFactory.SetColor(zoom, zoomed ? UIFactory.Accent : UIFactory.Sky);
            scope.SetActive(scoped);
        }

        public void SetFireEnabled(bool enabled) => fire.interactable = enabled;

        public void SetSmoke(float left, float total)
        {
            smokePanel.SetActive(left > 0f);
            if (left > 0f) UIFactory.SetFill(smokeFill, left / total);
        }

        // ---------------------------------------------------------------- feedback

        public void SetHint(string text)
        {
            hint.text = text ?? "";
            hintPanel.gameObject.SetActive(!string.IsNullOrEmpty(text));
        }

        public void ShowBanner(string text, float seconds = 1.6f, Color? color = null)
        {
            banner.text = text;
            bannerPanel.color = color ?? UIFactory.Accent;
            bannerPanel.gameObject.SetActive(true);
            bannerFrom = Time.time;
            bannerUntil = Time.time + seconds;
        }

        public void ShowPopup(string text, Color color)
        {
            popup.text = text;
            popup.color = color;
            popupUntil = Time.time + 1.2f;
        }

        public void ShowHit(bool head)
        {
            if (cinema.activeSelf) return; // the slow-motion picture needs no marker
            hitMarker.texture = head ? markerHead : markerBody;
            hitMarker.enabled = hitMarker.texture != null;
            markerUntil = Time.time + 0.45f;
            Sfx.Ui(head ? "headshot" : "hit_marker");
        }

        public void ShowHurt() => hurtAlpha = 0.9f;

        /// <summary>Glowing arc towards a danger out of view. 0 = ahead, 90 = to the right, 180 = behind.</summary>
        public void ShowDanger(float angle, float strength)
        {
            danger.rectTransform.localRotation = Quaternion.Euler(0f, 0f, -angle);
            dangerAlpha = strength * 1.6f; // stays full for a moment before it fades
        }

        public void SetConnectionStatus(string text) => connection.text = text ?? "";

        void Update()
        {
            if (cinema.activeSelf)
            {
                // Lands big and settles.
                float t = Mathf.Clamp01((Time.unscaledTime - titleFrom) / 0.16f);
                title.transform.localScale = Vector3.one * Mathf.Lerp(1.9f, 1f, 1f - (1f - t) * (1f - t));
                title.color = UIFactory.Alpha(Color.white, t);
            }
            float now = Time.time, dt = Time.deltaTime;
            if (bannerUntil > 0f && now > bannerUntil) { bannerPanel.gameObject.SetActive(false); bannerUntil = 0f; }
            if (bannerUntil > 0f) // unrolls, then shrinks away
                bannerPanel.transform.localScale = new Vector3(Mathf.SmoothStep(0.3f, 1f, (now - bannerFrom) / 0.14f), Mathf.Clamp01((bannerUntil - now) / 0.12f), 1f);
            if (popupUntil > 0f)
            {
                float left = popupUntil - now;
                popup.transform.localScale = Vector3.one * (1f + Mathf.Max(0f, left - 1.05f) * 3f);
                if (left < 0f) { popup.text = ""; popupUntil = 0f; }
            }
            if (hitMarker.enabled)
            {
                float left = (markerUntil - now) / 0.45f;
                hitMarker.color = new Color(1f, 1f, 1f, Mathf.Clamp01(left * 2f));
                hitMarker.transform.localScale = Vector3.one * Mathf.Lerp(0.85f, 1.2f, left);
                if (left <= 0f) hitMarker.enabled = false;
            }
            hurtAlpha = Mathf.MoveTowards(hurtAlpha, 0f, dt * 0.8f);
            hurt.color = new Color(0.9f, 0.05f, 0.05f, hurtAlpha);
            dangerAlpha = Mathf.MoveTowards(dangerAlpha, 0f, dt * 0.9f);
            danger.color = new Color(1f, 0.45f, 0.1f, Mathf.Min(1f, dangerAlpha));
            Ghost(mine, dt);
            Ghost(enemy, dt);
        }

        /// <summary>White bar that trails behind lost health.</summary>
        static void Ghost(Side s, float dt)
        {
            s.Shown = s.Shown < s.Wanted ? s.Wanted : Mathf.MoveTowards(s.Shown, s.Wanted, dt * 0.45f);
            UIFactory.SetFill(s.Ghost, s.Shown);
        }
    }
}
