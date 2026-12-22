using System;
using SniperDuel.App;
using SniperDuel.Meta;
using SniperDuel.Protocol;
using UnityEngine;
using UnityEngine.UI;

namespace SniperDuel.UI
{
    /// <summary>Outcome, what was earned and how the duel went. Shown over the hero on the lobby stage.</summary>
    public sealed class ResultScreen : MonoBehaviour
    {
        public event Action PlayAgain, BackToMenu;

        Text title, reason, bonus;
        GameObject bonusBox;
        readonly Text[] gains = new Text[3];
        readonly GameObject[] gainBoxes = new GameObject[3];
        readonly Text[] stats = new Text[4];
        int coins, gems, trophies;
        float time;

        public static ResultScreen Create(Transform parent)
        {
            var canvas = UIFactory.Canvas("Results", 30, parent);
            var s = canvas.gameObject.AddComponent<ResultScreen>();
            var shade = UIFactory.Image("Shade", canvas.transform, new Color(0.03f, 0.05f, 0.1f, 0.85f)).At(0f, 0f, 1f, 0.55f);
            shade.sprite = UIFactory.Sprite("gradient_v");
            shade.rectTransform.localScale = new Vector3(1f, -1f, 1f);
            var root = UIFactory.SafeArea(canvas.transform);
            var band = UIFactory.Panel("Band", root, UIFactory.Navy, true).At(0.06f, 0.84f, 0.94f, 0.955f);
            s.title = UIFactory.Text("Title", band.transform, "", 118);
            s.reason = UIFactory.Text("Reason", root, "", 38, TextAnchor.MiddleCenter, Color.white).At(0f, 0.795f, 1f, 0.835f);

            string[] icons = { "icon_coin", "icon_trophy", "icon_gem" };
            Color[] tints = { UIFactory.Gold, UIFactory.Accent, UIFactory.GemBlue };
            for (int i = 0; i < 3; i++)
            {
                var box = UIFactory.Panel(icons[i], root, UIFactory.Navy, true).At(0.06f + i * 0.3f, 0.335f, 0.34f + i * 0.3f, 0.41f);
                UIFactory.Icon(icons[i], box.transform, tints[i]).At(0.14f, 0.18f, 0.42f, 0.82f);
                s.gains[i] = UIFactory.Text("Value", box.transform, "", 46, TextAnchor.MiddleLeft).At(0.46f, 0f, 1f, 1f);
                s.gainBoxes[i] = box.gameObject;
            }
            s.bonusBox = UIFactory.Panel("BonusBox", root, new Color(0.06f, 0.09f, 0.16f, 0.85f), true).At(0.1f, 0.41f, 0.9f, 0.453f).gameObject;
            s.bonus = UIFactory.Text("Bonus", s.bonusBox.transform, "", 32, TextAnchor.MiddleCenter, UIFactory.Accent);

            var card = UIFactory.Panel("Stats", root, UIFactory.Navy).At(0.06f, 0.2f, 0.94f, 0.325f);
            string[] names = { "HITS", "HEAD SHOTS", "DAMAGE", "COVER BROKEN" };
            for (int i = 0; i < 4; i++)
            {
                s.stats[i] = UIFactory.Text("Value", card.transform, "", 56).At(i * 0.25f, 0.4f, (i + 1) * 0.25f, 0.95f);
                UIFactory.Text("Name", card.transform, names[i], 25, TextAnchor.MiddleCenter, UIFactory.Muted).At(i * 0.25f, 0.08f, (i + 1) * 0.25f, 0.4f);
            }
            UIFactory.Button("Again", root, "DUEL AGAIN", UIFactory.Accent, () => s.PlayAgain?.Invoke(), 60, "icon_crosshair").At(0.06f, 0.1f, 0.94f, 0.185f);
            UIFactory.Button("Menu", root, "LOBBY", UIFactory.Slate, () => s.BackToMenu?.Invoke(), 44, null, true, "ui_back").At(0.3f, 0.03f, 0.7f, 0.085f);
            canvas.gameObject.SetActive(false);
            return s;
        }

        public void Show(MatchOverMsg msg, string localUserId, Reward r)
        {
            bool draw = string.IsNullOrEmpty(msg.WinnerId), won = msg.WinnerId == localUserId;
            title.text = draw ? "DRAW" : won ? "VICTORY" : "DEFEAT";
            title.color = draw ? Color.white : won ? UIFactory.Accent : UIFactory.Danger;
            reason.text = msg.Reason == "FORFEIT" ? (won ? "Your rival left the duel" : "You left the duel") : msg.Reason == "ROUND_LIMIT" ? "Round limit reached" : "";
            r ??= new Reward();
            coins = r.Coins;
            gems = r.Gems;
            trophies = r.Trophies;
            gainBoxes[2].SetActive(gems > 0);
            var notes = new System.Collections.Generic.List<string>();
            if (won && r.Streak > 1) notes.Add($"{r.Streak} WINS IN A ROW");
            if (r.Stats != null && r.Stats.Headshots > 0 && coins > 0) notes.Add($"HEAD SHOT BONUS +{r.Stats.Headshots * Economy.HeadshotCoins}");
            bonus.text = string.Join("     ", notes);
            bonusBox.SetActive(notes.Count > 0);
            var st = r.Stats ?? new MatchStats();
            stats[0].text = $"{st.Hits}/{st.Shots}";
            stats[1].text = st.Headshots.ToString();
            stats[2].text = st.Damage.ToString();
            stats[3].text = st.CoverBroken.ToString();
            time = 0f;
            gameObject.SetActive(true);
            Update();
        }

        public void Hide() => gameObject.SetActive(false);

        void Update()
        {
            time += Time.unscaledDeltaTime;
            float t = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01((time - 0.4f) / 0.9f));
            gains[0].text = "+" + Mathf.RoundToInt(coins * t);
            int tr = Mathf.RoundToInt(trophies * t);
            gains[1].text = (tr >= 0 ? "+" : "") + tr;
            gains[2].text = "+" + Mathf.RoundToInt(gems * t);
        }
    }
}
