using System;
using UnityEngine;
using UnityEngine.UI;

namespace SniperDuel.UI
{
    public sealed class HudScreen : MonoBehaviour
    {
        public event Action FirePressed;
        public event Action ZoomPressed;
        public event Action CrouchPressed;
        public event Action LeavePressed;

        public DragSurface Drag { get; private set; }

        Image myHp, enemyHp;
        Text myName, enemyName, timer, round, banner, hint, shots, popup, connection;
        Button fire, zoom, crouch;
        GameObject scope;
        float bannerUntil, popupUntil;

        public static HudScreen Create(Transform parent)
        {
            var canvas = UIFactory.Canvas("HUD", 20, parent);
            var hud = canvas.gameObject.AddComponent<HudScreen>();
            var root = canvas.transform;

            // Drag surface sits behind everything else.
            var drag = UIFactory.Image("DragSurface", root, new Color(0, 0, 0, 0), true);
            hud.Drag = drag.gameObject.AddComponent<DragSurface>();

            // Scope overlay (no raycasts, the drag surface underneath still receives input)
            var scopeImg = UIFactory.Image("Scope", root, Color.white);
            scopeImg.sprite = UIFactory.ScopeMask();
            scopeImg.preserveAspect = false;
            var sr = scopeImg.rectTransform;
            sr.anchorMin = sr.anchorMax = new Vector2(0.5f, 0.5f);
            sr.sizeDelta = new Vector2(2600, 2600);
            var h = UIFactory.Image("CrossH", scopeImg.transform, new Color(0, 0, 0, 0.9f));
            h.rectTransform.anchorMin = new Vector2(0.5f - 0.22f, 0.5f); h.rectTransform.anchorMax = new Vector2(0.5f + 0.22f, 0.5f);
            h.rectTransform.offsetMin = new Vector2(0, -2); h.rectTransform.offsetMax = new Vector2(0, 2);
            var v = UIFactory.Image("CrossV", scopeImg.transform, new Color(0, 0, 0, 0.9f));
            v.rectTransform.anchorMin = new Vector2(0.5f, 0.5f - 0.22f); v.rectTransform.anchorMax = new Vector2(0.5f, 0.5f + 0.22f);
            v.rectTransform.offsetMin = new Vector2(-2, 0); v.rectTransform.offsetMax = new Vector2(2, 0);
            var dot = UIFactory.Image("Dot", scopeImg.transform, new Color(1f, 0.15f, 0.1f, 1f));
            dot.rectTransform.anchorMin = dot.rectTransform.anchorMax = new Vector2(0.5f, 0.5f);
            dot.rectTransform.sizeDelta = new Vector2(10, 10);
            hud.scope = scopeImg.gameObject;
            hud.scope.SetActive(false);

            // Top bar
            var top = UIFactory.Rect("Top", root, new Vector2(0, 0.9f), new Vector2(1, 1));
            UIFactory.Image("TopBg", top, new Color(0, 0, 0, 0.45f));
            hud.myHp = Bar(top, "MyHp", 0.03f, 0.4f, UIFactory.Friendly, out hud.myName);
            hud.enemyHp = Bar(top, "EnemyHp", 0.6f, 0.97f, UIFactory.Danger, out hud.enemyName);
            hud.timer = UIFactory.Text("Timer", top, "", 64);
            Set(hud.timer.rectTransform, 0.3f, 0.95f, 0.4f, 0.6f);
            hud.round = UIFactory.Text("Round", top, "", 28);
            Set(hud.round.rectTransform, 0.02f, 0.32f, 0.4f, 0.6f);

            var leave = UIFactory.Button("Leave", root, "X", new Color(0.2f, 0.2f, 0.2f, 0.8f), () => hud.LeavePressed?.Invoke(), 36);
            Set((RectTransform)leave.transform, 0.84f, 0.885f, 0.02f, 0.1f);

            hud.banner = UIFactory.Text("Banner", root, "", 64, TextAnchor.MiddleCenter, UIFactory.Accent);
            Set(hud.banner.rectTransform, 0.7f, 0.8f);
            hud.popup = UIFactory.Text("Popup", root, "", 80, TextAnchor.MiddleCenter, Color.white);
            Set(hud.popup.rectTransform, 0.55f, 0.65f);
            hud.connection = UIFactory.Text("Connection", root, "", 40, TextAnchor.MiddleCenter, UIFactory.Danger);
            Set(hud.connection.rectTransform, 0.8f, 0.85f);
            hud.hint = UIFactory.Text("Hint", root, "", 34);
            Set(hud.hint.rectTransform, 0.17f, 0.22f, 0.05f, 0.95f);
            hud.shots = UIFactory.Text("Shots", root, "", 40, TextAnchor.MiddleRight);
            Set(hud.shots.rectTransform, 0.22f, 0.26f, 0.5f, 0.95f);

            hud.fire = UIFactory.Button("Fire", root, "FIRE", UIFactory.Danger, () => hud.FirePressed?.Invoke(), 60);
            Set((RectTransform)hud.fire.transform, 0.04f, 0.15f, 0.62f, 0.95f);
            hud.zoom = UIFactory.Button("Zoom", root, "ZOOM", new Color(0.2f, 0.4f, 0.65f, 0.9f), () => hud.ZoomPressed?.Invoke(), 44);
            Set((RectTransform)hud.zoom.transform, 0.04f, 0.12f, 0.05f, 0.33f);
            hud.crouch = UIFactory.Button("Crouch", root, "CROUCH", new Color(0.2f, 0.55f, 0.35f, 0.9f), () => hud.CrouchPressed?.Invoke(), 48);
            Set((RectTransform)hud.crouch.transform, 0.04f, 0.13f, 0.3f, 0.7f);

            canvas.gameObject.SetActive(false);
            return hud;
        }

        static Image Bar(Transform parent, string name, float xMin, float xMax, Color color, out Text label)
        {
            var bg = UIFactory.Image(name + "Bg", parent, new Color(0, 0, 0, 0.6f));
            Set(bg.rectTransform, 0.2f, 0.5f, xMin, xMax);
            var fill = UIFactory.Image(name + "Fill", bg.transform, color);
            fill.rectTransform.pivot = new Vector2(0, 0.5f);
            label = UIFactory.Text(name + "Label", parent, "", 32);
            Set(label.rectTransform, 0.55f, 0.95f, xMin, xMax);
            return fill;
        }

        static void Set(RectTransform rt, float yMin, float yMax, float xMin = 0f, float xMax = 1f)
        {
            rt.anchorMin = new Vector2(xMin, yMin);
            rt.anchorMax = new Vector2(xMax, yMax);
            rt.offsetMin = rt.offsetMax = Vector2.zero;
        }

        public void Show() => gameObject.SetActive(true);
        public void Hide() => gameObject.SetActive(false);

        public void SetPlayers(string me, int myHpValue, int myMax, string enemy, int enemyHpValue, int enemyMax)
        {
            myName.text = $"{me}  {myHpValue}";
            enemyName.text = $"{enemy}  {enemyHpValue}";
            SetFill(myHp, myMax > 0 ? (float)myHpValue / myMax : 0f);
            SetFill(enemyHp, enemyMax > 0 ? (float)enemyHpValue / enemyMax : 0f);
        }

        static void SetFill(Image fill, float t)
        {
            var rt = fill.rectTransform;
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = new Vector2(Mathf.Clamp01(t), 1f);
            rt.offsetMin = rt.offsetMax = Vector2.zero;
        }

        public void SetTimer(float seconds, int roundNumber)
        {
            timer.text = seconds > 0f ? Mathf.CeilToInt(seconds).ToString() : "";
            timer.color = seconds <= 3f ? UIFactory.Danger : Color.white;
            round.text = roundNumber > 0 ? "ROUND " + roundNumber : "";
        }

        public void SetMode(bool shooterControls, bool defenderControls, bool scoped, int shotsLeft, bool crouched)
        {
            fire.gameObject.SetActive(shooterControls);
            zoom.gameObject.SetActive(shooterControls);
            crouch.gameObject.SetActive(defenderControls);
            UIFactory.SetLabel(crouch, crouched ? "STAND" : "CROUCH");
            UIFactory.SetLabel(zoom, scoped ? "ZOOM -" : "ZOOM +");
            scope.SetActive(scoped);
            shots.text = shooterControls ? "SHOTS " + new string('|', Mathf.Max(0, shotsLeft)) : "";
        }

        public void SetFireEnabled(bool enabled) => fire.interactable = enabled;
        public void SetHint(string text) => hint.text = text ?? "";

        public void ShowBanner(string text, float seconds = 1.6f)
        {
            banner.text = text;
            bannerUntil = Time.time + seconds;
        }

        public void ShowPopup(string text, Color color)
        {
            popup.text = text;
            popup.color = color;
            popupUntil = Time.time + 1.2f;
        }

        public void SetConnectionStatus(string text) => connection.text = text ?? "";

        void Update()
        {
            if (bannerUntil > 0f && Time.time > bannerUntil) { banner.text = ""; bannerUntil = 0f; }
            if (popupUntil > 0f && Time.time > popupUntil) { popup.text = ""; popupUntil = 0f; }
        }
    }
}
