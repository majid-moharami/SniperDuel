using System;
using SniperDuel.Protocol;
using UnityEngine;
using UnityEngine.UI;

namespace SniperDuel.UI
{
    public sealed class ResultScreen : MonoBehaviour
    {
        public event Action PlayAgain;
        public event Action BackToMenu;

        Text title, details;

        public static ResultScreen Create(Transform parent)
        {
            var canvas = UIFactory.Canvas("Results", 30, parent);
            var screen = canvas.gameObject.AddComponent<ResultScreen>();
            var root = canvas.transform;
            UIFactory.Image("Dim", root, new Color(0f, 0f, 0f, 0.7f), true);
            screen.title = UIFactory.Text("Title", root, "", 130);
            Set(screen.title.rectTransform, 0.62f, 0.75f);
            screen.details = UIFactory.Text("Details", root, "", 46);
            Set(screen.details.rectTransform, 0.48f, 0.6f);
            var again = UIFactory.Button("Again", root, "PLAY AGAIN", UIFactory.Accent, () => screen.PlayAgain?.Invoke(), 54);
            Set((RectTransform)again.transform, 0.33f, 0.41f, 0.2f, 0.8f);
            var menu = UIFactory.Button("Menu", root, "MENU", new Color(0.25f, 0.27f, 0.3f), () => screen.BackToMenu?.Invoke(), 48);
            Set((RectTransform)menu.transform, 0.22f, 0.29f, 0.3f, 0.7f);
            canvas.gameObject.SetActive(false);
            return screen;
        }

        static void Set(RectTransform rt, float yMin, float yMax, float xMin = 0f, float xMax = 1f)
        {
            rt.anchorMin = new Vector2(xMin, yMin);
            rt.anchorMax = new Vector2(xMax, yMax);
            rt.offsetMin = rt.offsetMax = Vector2.zero;
        }

        public void Show(MatchOverMsg msg, string localUserId)
        {
            gameObject.SetActive(true);
            bool won = msg.WinnerId == localUserId;
            bool draw = string.IsNullOrEmpty(msg.WinnerId);
            title.text = draw ? "DRAW" : (won ? "VICTORY" : "DEFEAT");
            title.color = draw ? Color.white : (won ? UIFactory.Accent : UIFactory.Danger);
            string reason = msg.Reason == "FORFEIT" ? (won ? "Opponent left the match" : "You left the match") : msg.Reason == "ROUND_LIMIT" ? "Round limit reached" : "";
            string reward = "";
            if (msg.Rewards != null && msg.Rewards.TryGetValue(localUserId, out var r))
                reward = $"+{r.Coins} coins   {(r.Trophies >= 0 ? "+" : "")}{r.Trophies} trophies";
            details.text = reason + (reason.Length > 0 ? "\n" : "") + reward;
        }

        public void Hide() => gameObject.SetActive(false);
    }
}
