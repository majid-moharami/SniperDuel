using SniperDuel.Meta;
using UnityEngine;
using UnityEngine.UI;

namespace SniperDuel.UI
{
    public sealed class MissionsPage : MenuPage
    {
        sealed class Row { public Text Title, Count; public Image Fill, Icon; public Button Claim; }

        readonly Image[] days = new Image[7];
        readonly GameObject[] ticks = new GameObject[7];
        readonly Row[] rows = new Row[3];
        Button claim;

        public override string Title => "MISSIONS";
        public override bool Solid => true;

        protected override void Build()
        {
            // Tall phones get taller rows instead of an empty bottom.
            float tall = Mathf.Clamp01((Mathf.Max(1920f, 1080f * Screen.height / Mathf.Max(1, Screen.width)) - MenuShell.HeaderHeight - MenuShell.NavHeight - 1540f) / 330f);
            float day = 212f + 44f * tall, line = 142f + 40f * tall;
            var card = Reveal.On(UIFactory.Card("Daily", Root, UIFactory.Surface)).Top(20f, 316f + day * 2f, UIFactory.Edge, UIFactory.Edge);
            Head(card.transform, "color_gift", "DAILY REWARD", "Come back every day. Day 7 pays the most.");
            for (int i = 0; i < 7; i++)
            {
                var r = Economy.Daily[i];
                int row = i / 4, col = i % 4;
                float x0 = 0.025f + col * 0.2375f, x1 = x0 + (i == 6 ? 2f : 1f) * 0.2375f;
                days[i] = UIFactory.Card("Day" + (i + 1), card.transform, UIFactory.Deep).Top(140f + row * (day + 14f), day, 6f, 6f, x0, x1);
                UIFactory.Text("Day", days[i].transform, "DAY " + (i + 1), 28).Fit().Top(12f, 40f, 10f, 10f);
                bool both = r.Coins > 0 && r.Gems > 0;
                if (r.Coins > 0) Prize(days[i].transform, (day - 212f) * 0.5f, false, r.Coins, 0f, both ? 0.5f : 1f);
                if (r.Gems > 0) Prize(days[i].transform, (day - 212f) * 0.5f, true, r.Gems, both ? 0.5f : 0f, 1f);
                var tick = UIFactory.Image("Tick", days[i].transform, UIFactory.Friendly).Box(1f, 1f, -26f, -26f, 62f, 62f);
                tick.sprite = UIFactory.Sprite("btn_round");
                UIFactory.Icon("icon_check", tick.transform, Color.white).At(0.16f, 0.2f, 0.84f, 0.88f);
                ticks[i] = tick.gameObject;
            }
            claim = UIFactory.Button("Claim", card.transform, "CLAIM", UIFactory.Accent, () => Run(Meta.ClaimDaily(), "Daily reward collected", "ui_reward"), 48).Bottom(24f, 114f, 170f, 170f);

            var missions = Reveal.On(UIFactory.Card("Missions", Root, UIFactory.Surface), 0.06f).Top(360f + day * 2f, 170f + line * 3f + 24f, UIFactory.Edge, UIFactory.Edge);
            Head(missions.transform, "color_star", "TODAY'S MISSIONS", "Three new ones every day.");
            for (int i = 0; i < 3; i++)
            {
                int n = i;
                var back = UIFactory.Card("Mission", missions.transform, UIFactory.Deep).Top(140f + i * (line + 12f), line, 26f, 26f);
                rows[i] = new Row
                {
                    Title = UIFactory.Text("Title", back.transform, "", 36, TextAnchor.MiddleLeft).Fit().Top(line * 0.5f - 55f, 52f, 28f, 10f, 0f, 0.68f),
                    Fill = UIFactory.Meter("Progress", back.transform, UIFactory.Sky),
                    Claim = UIFactory.Button("Claim", back.transform, "", UIFactory.Accent, () => Claim(n), 38).Inset(0f, 20f, 18f, 16f),
                };
                ((RectTransform)rows[i].Claim.transform).anchorMin = new Vector2(0.7f, 0f);
                UIFactory.Track(rows[i].Fill).Top(line * 0.5f + 7f, 36f, 28f, 14f, 0f, 0.68f);
                rows[i].Count = UIFactory.Text("Count", UIFactory.Track(rows[i].Fill), "", 25);
            }
        }

        static void Head(Transform card, string icon, string title, string note)
        {
            UIFactory.Icon(icon, card, Color.white).Box(0f, 1f, 78f, -72f, 96f, 96f);
            UIFactory.Text("Head", card, title, 48, TextAnchor.MiddleLeft).Fit().Top(18f, 62f, 142f, 20f);
            UIFactory.Note("Note", card, note, 28).Fit().Top(80f, 40f, 144f, 20f);
        }

        static void Prize(Transform parent, float down, bool gems, int value, float x0, float x1)
        {
            UIFactory.Icon(UIFactory.Money(gems), parent, Color.white).Top(56f + down * 0.7f, 86f + down * 0.6f, 0f, 0f, x0, x1);
            UIFactory.Text("Value", parent, value.ToString(), 36).Fit().Top(144f + down * 1.4f, 48f, 6f, 6f, x0, x1);
        }

        void Claim(int i) => Run(Meta.ClaimMission(Profile.Missions[i].Id), "Mission reward collected", "ui_reward");

        public override void Refresh()
        {
            var p = Profile;
            int next = Economy.NextDailyStep(p, p.Day); // position the next claim would pay
            bool ready = p.DailyReady;
            int done = ready ? next - 1 : p.DailyStreak;
            for (int i = 0; i < 7; i++)
            {
                ticks[i].SetActive(i < done);
                days[i].color = ready && i == next - 1 ? UIFactory.Accent : i < done ? UIFactory.Night : UIFactory.Deep;
            }
            claim.interactable = ready;
            UIFactory.SetLabel(claim, ready ? "CLAIM DAY " + next : "COME BACK TOMORROW");

            for (int i = 0; i < 3 && i < p.Missions.Count; i++)
            {
                var m = p.Missions[i];
                bool full = m.Progress >= m.Target, gems = m.Gems > 0;
                rows[i].Title.text = Economy.MissionTitle(m.Id);
                rows[i].Fill.color = full ? UIFactory.Friendly : UIFactory.Sky;
                UIFactory.SetFill(rows[i].Fill, m.Progress / (float)m.Target);
                rows[i].Count.text = $"{m.Progress} / {m.Target}";
                SetAction(rows[i].Claim, m.Claimed ? "DONE" : "", m.Claimed ? 0 : gems ? m.Gems : m.Coins, gems, full && !m.Claimed, UIFactory.Accent);
            }
        }
    }
}
