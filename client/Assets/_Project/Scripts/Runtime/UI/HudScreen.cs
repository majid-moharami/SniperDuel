using System;
using SniperDuel.App;
using SniperDuel.Content;
using SniperDuel.Protocol;
using UnityEngine;
using UnityEngine.UI;

namespace SniperDuel.UI
{
    /// <summary>In-match interface: health, timer, scope, role-specific controls and feedback.</summary>
    public sealed class HudScreen : MonoBehaviour
    {
        public event Action FirePressed, ZoomPressed, CrouchPressed, LeavePressed;
        public event Action<string> GadgetPressed;

        public DragSurface Drag { get; private set; }

        sealed class Side
        {
            public Image Fill, Ghost, Face;
            public Text Name, Hp;
            public float Shown = 1f, Wanted = 1f;
        }

        sealed class Gadget { public Button Button; public GameObject Count; }

        Side mine, enemy;
        Text timer, round, banner, hint, popup, connection;
        Image bannerPanel, hintPanel, hurt, roundPanel, smokeFill;
        GameObject smokePanel;
        RawImage hitMarker;
        Texture2D markerBody, markerHead;
        Button fire, zoom, crouch;
        Gadget frag, smoke, medkit;
        readonly Image[] bullets = new Image[4];
        GameObject bulletRow, scope, leaveAsk;
        Image crouchIcon;
        float bannerUntil, popupUntil, markerUntil, hurtAlpha;
        int lastTick = -1;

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
            hurt = UIFactory.Image("Hurt", canvas, new Color(0.9f, 0.05f, 0.05f, 0f));
            hitMarker = UIFactory.Stretch("HitMarker", canvas).gameObject.AddComponent<RawImage>().Box(0.5f, 0.5f, 0f, 0f, 170f, 170f);
            hitMarker.raycastTarget = false;
            hitMarker.enabled = false;

            var root = UIFactory.SafeArea(canvas);
            mine = MakeSide(root, true);
            enemy = MakeSide(root, false);
            var clock = UIFactory.Panel("Clock", root, UIFactory.Navy).At(0.425f, 0.915f, 0.575f, 0.985f);
            timer = UIFactory.Text("Timer", clock.transform, "", 74);
            roundPanel = UIFactory.Panel("Round", root, UIFactory.Navy, true).At(0.35f, 0.878f, 0.65f, 0.91f);
            round = UIFactory.Text("Text", roundPanel.transform, "", 28);

            UIFactory.Button("Leave", root, "", new Color(0.05f, 0.09f, 0.16f, 0.75f), () => leaveAsk.SetActive(true), 30, "icon_close", false, "ui_back").At(0.03f, 0.838f, 0.115f, 0.885f);

            bannerPanel = UIFactory.Panel("Banner", root, UIFactory.Navy, true).At(0.12f, 0.755f, 0.88f, 0.825f);
            banner = UIFactory.Text("Text", bannerPanel.transform, "", 66, TextAnchor.MiddleCenter, UIFactory.Accent);
            bannerPanel.gameObject.SetActive(false);
            popup = UIFactory.Text("Popup", root, "", 92).At(0f, 0.6f, 1f, 0.7f);
            connection = UIFactory.Text("Connection", root, "", 40, TextAnchor.MiddleCenter, UIFactory.Danger).At(0f, 0.7f, 1f, 0.75f);

            smokePanel = UIFactory.Panel("SmokeTimer", root, UIFactory.Navy, true).At(0.3f, 0.83f, 0.7f, 0.868f).gameObject;
            UIFactory.Icon("icon_smoke", smokePanel.transform, Color.white).At(0.08f, 0.1f, 0.24f, 0.9f);
            smokeFill = UIFactory.Meter("Meter", smokePanel.transform, Color.white);
            ((RectTransform)smokeFill.transform.parent).At(0.27f, 0.3f, 0.92f, 0.7f);
            smokePanel.SetActive(false);

            hintPanel = UIFactory.Panel("Hint", root, new Color(0.05f, 0.09f, 0.16f, 0.72f), true).At(0.04f, 0.185f, 0.96f, 0.225f);
            hint = UIFactory.Text("Text", hintPanel.transform, "", 31);

            // Shooter controls: fire under the right thumb, everything else on the left.
            fire = UIFactory.Button("Fire", root, "FIRE", UIFactory.Danger, () => FirePressed?.Invoke(), 66, null, false, null).At(0.62f, 0.03f, 0.96f, 0.165f);
            zoom = UIFactory.Button("Zoom", root, "ZOOM", UIFactory.Slate, () => ZoomPressed?.Invoke(), 38, "icon_zoom", false).At(0.04f, 0.03f, 0.33f, 0.095f);
            frag = MakeGadget(root, "icon_frag", Gadgets.Frag, 0.04f, 0.105f, 0.19f, 0.17f);
            bulletRow = UIFactory.Stretch("Bullets", root).At(0.4f, 0.035f, 0.6f, 0.11f).gameObject;
            for (int i = 0; i < bullets.Length; i++) bullets[i] = UIFactory.Icon("icon_bullet", bulletRow.transform, UIFactory.Gold).At(i * 0.25f, 0f, (i + 1) * 0.25f, 1f);

            // Defender controls.
            crouch = UIFactory.Button("Crouch", root, "CROUCH", UIFactory.Friendly, () => CrouchPressed?.Invoke(), 46, "icon_crouch", false).At(0.56f, 0.03f, 0.96f, 0.13f);
            crouchIcon = crouch.transform.GetChild(0).GetComponent<Image>();
            smoke = MakeGadget(root, "icon_smoke", Gadgets.Smoke, 0.04f, 0.03f, 0.21f, 0.105f);
            medkit = MakeGadget(root, "icon_medkit", Gadgets.Medkit, 0.23f, 0.03f, 0.4f, 0.105f);

            leaveAsk = UIFactory.Image("LeaveAsk", canvas, new Color(0.03f, 0.05f, 0.1f, 0.8f), true).gameObject;
            var box = UIFactory.Panel("Box", leaveAsk.transform, UIFactory.Navy).At(0.1f, 0.4f, 0.9f, 0.6f);
            UIFactory.Text("Q", box.transform, "Leave this duel? It counts as a loss.", 44).At(0.05f, 0.5f, 0.95f, 0.95f);
            UIFactory.Button("Stay", box.transform, "KEEP PLAYING", UIFactory.Accent, () => leaveAsk.SetActive(false), 38).At(0.04f, 0.1f, 0.58f, 0.42f);
            UIFactory.Button("Go", box.transform, "LEAVE", UIFactory.Danger, () => { leaveAsk.SetActive(false); LeavePressed?.Invoke(); }, 38).At(0.6f, 0.1f, 0.96f, 0.42f);
            leaveAsk.SetActive(false);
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
            UIFactory.Panel("Dot", img.transform, new Color(1f, 0.2f, 0.12f)).Box(0.5f, 0.5f, 0f, 0f, 9f, 9f);
            scope = img.gameObject;
            scope.SetActive(false);
        }

        static Side MakeSide(Transform root, bool left)
        {
            var s = new Side();
            var p = UIFactory.Panel(left ? "Me" : "Enemy", root, UIFactory.Navy, true).At(left ? 0.02f : 0.585f, 0.915f, left ? 0.415f : 0.98f, 0.985f);
            var frame = UIFactory.Panel("Frame", p.transform, left ? UIFactory.Friendly : UIFactory.Danger).At(left ? 0.05f : 0.73f, 0.08f, left ? 0.27f : 0.95f, 0.92f);
            var inner = UIFactory.Panel("Inner", frame.transform, UIFactory.NavyLight);
            UIFactory.Fill(inner.rectTransform, 4f);
            inner.gameObject.AddComponent<Mask>();
            s.Face = UIFactory.Image("Face", inner.transform, Color.white);
            s.Face.preserveAspect = true;
            float x0 = left ? 0.31f : 0.07f, x1 = left ? 0.93f : 0.69f;
            s.Name = UIFactory.Text("Name", p.transform, "", 30, left ? TextAnchor.MiddleLeft : TextAnchor.MiddleRight).At(x0, 0.52f, x1, 0.98f);
            s.Name.horizontalOverflow = HorizontalWrapMode.Overflow;
            s.Ghost = UIFactory.Meter("Meter", p.transform, new Color(1f, 1f, 1f, 0.75f));
            var bar = ((RectTransform)s.Ghost.transform.parent).At(x0, 0.14f, x1, 0.5f);
            s.Fill = UIFactory.Panel("Hp", bar, left ? UIFactory.Friendly : UIFactory.Danger);
            s.Fill.pixelsPerUnitMultiplier = 3f;
            s.Hp = UIFactory.Text("Value", bar, "", 28);
            return s;
        }

        Gadget MakeGadget(Transform root, string icon, string gadget, float x0, float y0, float x1, float y1)
        {
            var g = new Gadget();
            g.Button = UIFactory.Button(icon, root, "", UIFactory.Accent, () => GadgetPressed?.Invoke(gadget), 40, icon, false, null).At(x0, y0, x1, y1);
            var c = UIFactory.Panel("Count", g.Button.transform, UIFactory.Navy).Box(1f, 1f, -14f, -14f, 44f, 44f);
            UIFactory.Text("N", c.transform, "1", 28);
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
            hurtAlpha = 0f;
            mine.Shown = enemy.Shown = 1f;
            SetSmoke(0f, 1f);
        }

        public void Hide() => gameObject.SetActive(false);

        public void SetPlayers(PlayerState me, PlayerState other)
        {
            Set(mine, me);
            Set(enemy, other);
            Charges(frag, me.Frags);
            Charges(smoke, me.Smokes);
            Charges(medkit, me.Medkits);
            if (me.Hp >= me.MaxHp) medkit.Button.interactable = false;
        }

        static void Set(Side s, PlayerState p)
        {
            s.Name.text = p.DisplayName ?? "Sniper";
            s.Hp.text = p.Hp.ToString();
            s.Wanted = p.MaxHp > 0 ? (float)p.Hp / p.MaxHp : 0f;
            UIFactory.SetFill(s.Fill, s.Wanted);
            var face = HeroLibrary.Portrait(p.CharacterId);
            if (s.Face.sprite != face) s.Face.sprite = face;
            s.Face.enabled = face != null;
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
            if (s != lastTick)
            {
                lastTick = s;
                if (s >= 1 && s <= 3) Sfx.Ui("countdown_tick");
            }
            round.text = suddenDeath ? "SUDDEN DEATH" : roundNumber > 0 ? "ROUND " + roundNumber : "";
            roundPanel.enabled = round.text.Length > 0;
            roundPanel.color = suddenDeath ? new Color(0.6f, 0.12f, 0.1f, 0.95f) : UIFactory.Navy;
        }

        public void SetMode(bool shooterControls, bool defenderControls, bool scoped, bool zoomed, int shotsLeft, bool crouched)
        {
            fire.gameObject.SetActive(shooterControls);
            zoom.gameObject.SetActive(shooterControls);
            frag.Button.gameObject.SetActive(shooterControls);
            bulletRow.SetActive(shooterControls);
            for (int i = 0; i < bullets.Length; i++) bullets[i].gameObject.SetActive(i < shotsLeft);
            crouch.gameObject.SetActive(defenderControls);
            smoke.Button.gameObject.SetActive(defenderControls);
            medkit.Button.gameObject.SetActive(defenderControls);
            UIFactory.SetLabel(crouch, crouched ? "STAND" : "CROUCH");
            crouchIcon.sprite = UIFactory.Sprite(crouched ? "icon_stand" : "icon_crouch");
            UIFactory.SetLabel(zoom, zoomed ? "OUT" : "ZOOM");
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

        public void ShowBanner(string text, float seconds = 1.6f)
        {
            banner.text = text;
            bannerPanel.gameObject.SetActive(true);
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
            hitMarker.texture = head ? markerHead : markerBody;
            hitMarker.enabled = hitMarker.texture != null;
            markerUntil = Time.time + 0.45f;
            Sfx.Ui(head ? "headshot" : "hit_marker");
        }

        public void ShowHurt() => hurtAlpha = 0.5f;
        public void SetConnectionStatus(string text) => connection.text = text ?? "";

        void Update()
        {
            float now = Time.time, dt = Time.deltaTime;
            if (bannerUntil > 0f && now > bannerUntil) { bannerPanel.gameObject.SetActive(false); bannerUntil = 0f; }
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
