using System;
using SniperDuel.App;
using SniperDuel.Arena;
using SniperDuel.Meta;
using SniperDuel.Protocol;
using UnityEngine;
using UnityEngine.UI;

namespace SniperDuel.UI
{
    /// <summary>Outcome, what was earned and opened, and how the duel went. Shown over the hero on the lobby stage.</summary>
    public sealed class ResultScreen : MonoBehaviour
    {
        public event Action PlayAgain, BackToMenu;

        Text title, reason, bonus, nextText, mapName;
        Image ribbon, progress;
        RectTransform rays, band;
        GameObject bonusBox, mapBox;
        Transform mapWindow;
        readonly Text[] gains = new Text[3];
        readonly GameObject[] gainBoxes = new GameObject[3];
        readonly Text[] stats = new Text[4];
        int coins, gems, trophies;
        float time, fillFrom, fillTo;

        public static ResultScreen Create(Transform parent)
        {
            var canvas = UIFactory.Canvas("Results", 30, parent);
            var s = canvas.gameObject.AddComponent<ResultScreen>();
            UIFactory.Gradient(UIFactory.Image("Shade", canvas.transform, Color.white).At(0f, 0f, 1f, 0.55f), UIFactory.Alpha(UIFactory.Night, 0f), UIFactory.Alpha(UIFactory.Night, 0.96f));
            var root = UIFactory.SafeArea(canvas.transform);
            var burst = UIFactory.Image("Rays", root, UIFactory.Alpha(UIFactory.Accent, 0.6f)).Box(0.5f, 1f, 0f, -190f, 1300f, 1300f);
            burst.sprite = UIFactory.Sprite("rays");
            s.rays = burst.rectTransform;
            s.ribbon = UIFactory.Ribbon("Band", root, UIFactory.Accent).Top(90f, 200f, 50f, 50f);
            s.band = s.ribbon.rectTransform;
            s.title = UIFactory.Text("Title", s.ribbon.transform, "", 138).Fit().Inset(60f, 22f, 60f, 6f);
            s.reason = UIFactory.Text("Reason", root, "", 38).Top(296f, 54f, 40f, 40f);

            // From the bottom up: buttons, numbers, road, rewards.
            UIFactory.Button("Menu", root, "LOBBY", UIFactory.Sky, () => s.BackToMenu?.Invoke(), 46, null, "ui_back").Bottom(30f, 160f, UIFactory.Edge, 7f, 0f, 0.34f);
            UIFactory.Button("Again", root, "DUEL AGAIN", UIFactory.Accent, () => s.PlayAgain?.Invoke(), 72).Bottom(30f, 160f, 7f, UIFactory.Edge, 0.34f, 1f);

            var card = Reveal.On(UIFactory.Card("Stats", root, UIFactory.Surface), 0.45f).Bottom(210f, 150f, UIFactory.Edge, UIFactory.Edge);
            string[] names = { "HITS", "HEAD SHOTS", "DAMAGE", "COVER BROKEN" };
            for (int i = 0; i < 4; i++)
            {
                s.stats[i] = UIFactory.Text("Value", card.transform, "", 54).Fit().Top(16f, 66f, 8f, 8f, i * 0.25f, (i + 1) * 0.25f);
                UIFactory.Note("Name", card.transform, names[i], 24, TextAnchor.MiddleCenter).Fit(16).Top(86f, 34f, 10f, 10f, i * 0.25f, (i + 1) * 0.25f);
            }

            var road = Reveal.On(UIFactory.Card("Road", root, UIFactory.Surface), 0.3f).Bottom(374f, 120f, UIFactory.Edge, UIFactory.Edge);
            UIFactory.Icon("color_trophy", road.transform, Color.white).Box(0f, 0.5f, 74f, 3f, 88f, 88f);
            s.nextText = UIFactory.Note("Next", road.transform, "", 28, TextAnchor.MiddleLeft, Color.white).Fit().Top(14f, 40f, 138f, 30f);
            s.progress = UIFactory.Meter("Progress", road.transform, UIFactory.Gold);
            UIFactory.Track(s.progress).Top(60f, 32f, 138f, 34f);

            string[] icons = { "color_coin", "color_trophy", "color_gem" };
            for (int i = 0; i < 3; i++)
            {
                var box = Reveal.On(UIFactory.Card(icons[i], root, UIFactory.SurfaceHi), 0.1f + i * 0.08f).Bottom(508f, 128f, i == 0 ? UIFactory.Edge : 7f, i == 2 ? UIFactory.Edge : 7f, i / 3f, (i + 1) / 3f);
                UIFactory.Icon(icons[i], box.transform, Color.white).Box(0f, 0.5f, 76f, 3f, 92f, 92f);
                s.gains[i] = UIFactory.Text("Value", box.transform, "", 56, TextAnchor.MiddleLeft).Fit().Inset(136f, 10f, 14f, 4f);
                s.gainBoxes[i] = box.gameObject;
            }
            var extra = UIFactory.Pill("BonusBox", root, UIFactory.Alpha(UIFactory.Ink, 0.75f)).Bottom(648f, 60f, 130f, 130f);
            s.bonusBox = extra.gameObject;
            s.bonus = UIFactory.Text("Bonus", extra.transform, "", 32, TextAnchor.MiddleCenter, UIFactory.Gold).Fit().Inset(30f, 0f, 30f, 0f);

            var map = Reveal.On(UIFactory.Card("NewMap", root, UIFactory.Accent), 0.9f).Bottom(724f, 190f, 210f, 210f);
            var window = UIFactory.Window("Window", map.transform, UIFactory.Night, 1.3f).Inset(10f, 16f, 10f, 10f);
            s.mapWindow = window.transform;
            s.mapName = UIFactory.Text("Name", map.transform, "", 46).Fit().Inset(24f, 20f, 24f, 78f);
            UIFactory.Text("Head", map.transform, "NEW MAP OPEN!", 40, TextAnchor.MiddleCenter, UIFactory.Gold).Top(18f, 56f, 20f, 20f);
            s.mapBox = map.gameObject;
            canvas.gameObject.SetActive(false);
            return s;
        }

        public void Show(MatchOverMsg msg, string localUserId, Reward r, ProfileData p, string freshMap)
        {
            bool draw = string.IsNullOrEmpty(msg.WinnerId), won = msg.WinnerId == localUserId;
            title.text = draw ? "DRAW" : won ? "VICTORY!" : "DEFEAT";
            ribbon.color = draw ? UIFactory.Slate : won ? UIFactory.Accent : UIFactory.Danger;
            rays.gameObject.SetActive(won);
            reason.text = msg.Reason == "FORFEIT" ? (won ? "Your rival left the duel" : "You left the duel") : msg.Reason == "ROUND_LIMIT" ? "Round limit reached" : "";
            r ??= new Reward();
            coins = r.Coins;
            gems = r.Gems;
            trophies = r.Trophies;
            gainBoxes[2].SetActive(gems > 0);
            int shown = gems > 0 ? 3 : 2;
            for (int i = 0; i < shown; i++) ((RectTransform)gainBoxes[i].transform).Bottom(508f, 128f, i == 0 ? UIFactory.Edge : 7f, i == shown - 1 ? UIFactory.Edge : 7f, i / (float)shown, (i + 1f) / shown);
            var notes = new System.Collections.Generic.List<string>();
            if (won && r.Streak > 1) notes.Add($"{r.Streak} WINS IN A ROW");
            if (r.Stats != null && r.Stats.Headshots > 0 && coins > 0) notes.Add($"HEAD SHOTS +{r.Stats.Headshots * Economy.HeadshotCoins}");
            bonus.text = string.Join("     ", notes);
            bonusBox.SetActive(notes.Count > 0);
            var st = r.Stats ?? new MatchStats();
            stats[0].text = $"{st.Hits}/{st.Shots}";
            stats[1].text = st.Headshots.ToString();
            stats[2].text = st.Damage.ToString();
            stats[3].text = st.CoverBroken.ToString();

            var (from, to, what) = NextReward(p.BestTrophies);
            nextText.text = what == null ? $"{p.Trophies} trophies. Everything is open!" : $"{p.Trophies} / {to} trophies to {what}";
            fillFrom = what == null ? 1f : Mathf.InverseLerp(from, to, p.Trophies - trophies);
            fillTo = what == null ? 1f : Mathf.InverseLerp(from, to, p.Trophies);

            mapBox.SetActive(freshMap != null);
            if (freshMap != null)
            {
                UIFactory.Clear(mapWindow);
                MapsPage.Fill(mapWindow, freshMap);
                mapName.text = ArenaLayouts.Info(freshMap).Name.ToUpperInvariant();
                Sfx.Ui("ui_reward");
            }
            time = 0f;
            gameObject.SetActive(true);
            Update();
        }

        /// <summary>What the next trophies open: a map or a league.</summary>
        static (int from, int to, string what) NextReward(int best)
        {
            int from = 0, to = int.MaxValue;
            string what = null;
            foreach (var m in ArenaLayouts.Infos) Step(m.Trophies, m.Name);
            foreach (var l in Leagues.All) Step(l.Trophies, l.Name + " league");
            return (from, to, what);

            void Step(int at, string name)
            {
                if (at <= best) from = Mathf.Max(from, at);
                else if (at < to) { to = at; what = name; }
            }
        }

        public void Hide() => gameObject.SetActive(false);
        public void Back() => BackToMenu?.Invoke();

        void Update()
        {
            time += Time.unscaledDeltaTime;
            band.localScale = new Vector3(Mathf.SmoothStep(0.2f, 1f, time / 0.25f), 1f, 1f);
            if (rays.gameObject.activeSelf) rays.Rotate(0f, 0f, Time.unscaledDeltaTime * 12f);
            float t = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01((time - 0.4f) / 0.9f));
            gains[0].text = "+" + Mathf.RoundToInt(coins * t);
            int tr = Mathf.RoundToInt(trophies * t);
            gains[1].text = (tr >= 0 ? "+" : "") + tr;
            gains[2].text = "+" + Mathf.RoundToInt(gems * t);
            UIFactory.SetFill(progress, Mathf.Lerp(fillFrom, fillTo, t));
        }
    }
}
