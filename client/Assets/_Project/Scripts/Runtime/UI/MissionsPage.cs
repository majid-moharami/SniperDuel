using SniperDuel.Meta;
using UnityEngine;
using UnityEngine.UI;

namespace SniperDuel.UI
{
    public sealed class MissionsPage : MenuPage
    {
        readonly Image[] days = new Image[7];
        readonly GameObject[] ticks = new GameObject[7];
        Button claim;
        RectTransform list;

        protected override void Build()
        {
            Title("MISSIONS");
            var card = UIFactory.Panel("Daily", Root, UIFactory.Navy).At(0.03f, 0.56f, 0.97f, 0.905f);
            UIFactory.Text("Head", card.transform, "DAILY REWARD", 46, TextAnchor.MiddleLeft).At(0.04f, 0.84f, 0.6f, 0.98f);
            for (int i = 0; i < 7; i++)
            {
                var r = Economy.Daily[i];
                int row = i < 4 ? 0 : 1, col = i < 4 ? i : i - 4;
                float w = row == 0 ? 0.23f : i == 6 ? 0.46f : 0.23f, x = 0.04f + col * 0.23f, y = row == 0 ? 0.53f : 0.22f;
                days[i] = UIFactory.Panel("Day" + (i + 1), card.transform, UIFactory.NavyLight).At(x, y, x + w - 0.015f, y + 0.29f);
                UIFactory.Text("Day", days[i].transform, "DAY " + (i + 1), 25, TextAnchor.MiddleCenter, UIFactory.Muted).At(0f, 0.68f, 1f, 1f);
                if (r.Coins > 0) Amount(days[i].transform, "icon_coin", UIFactory.Gold, r.Coins, r.Gems > 0 ? 0f : 0.0f, r.Gems > 0 ? 0.5f : 1f);
                if (r.Gems > 0) Amount(days[i].transform, "icon_gem", UIFactory.GemBlue, r.Gems, r.Coins > 0 ? 0.5f : 0f, 1f);
                ticks[i] = UIFactory.Panel("Tick", days[i].transform, UIFactory.Friendly).Box(1f, 1f, -22f, -22f, 44f, 44f).gameObject;
                UIFactory.Icon("icon_check", ticks[i].transform, Color.white).At(0.15f, 0.15f, 0.85f, 0.85f);
            }
            claim = UIFactory.Button("Claim", card.transform, "CLAIM", UIFactory.Accent, () => Run(Meta.ClaimDaily(), "Daily reward collected", "ui_reward"), 42).At(0.2f, 0.03f, 0.8f, 0.18f);

            var missions = UIFactory.Panel("Missions", Root, UIFactory.Navy).At(0.03f, 0.03f, 0.97f, 0.545f);
            UIFactory.Text("Head", missions.transform, "TODAY'S MISSIONS", 46, TextAnchor.MiddleLeft).At(0.04f, 0.88f, 0.96f, 0.99f);
            list = UIFactory.Stretch("List", missions.transform).At(0.03f, 0.03f, 0.97f, 0.87f);
        }

        static void Amount(Transform parent, string icon, Color tint, int value, float x0, float x1)
        {
            var box = UIFactory.Stretch("Amount", parent).At(x0, 0.05f, x1, 0.7f);
            UIFactory.Icon(icon, box, tint).At(0.2f, 0.42f, 0.8f, 1f);
            UIFactory.Text("Value", box, value.ToString(), 34).At(0f, 0f, 1f, 0.44f);
        }

        public override void Refresh()
        {
            var p = Profile;
            int next = Economy.NextDailyStep(p, p.Day); // position the next claim would pay
            bool ready = p.DailyReady;
            int done = ready ? next - 1 : p.DailyStreak;
            for (int i = 0; i < 7; i++)
            {
                ticks[i].SetActive(i < done);
                days[i].color = ready && i == next - 1 ? UIFactory.Accent : UIFactory.NavyLight;
            }
            claim.interactable = ready;
            UIFactory.SetLabel(claim, ready ? "CLAIM DAY " + next : "COME BACK TOMORROW");

            UIFactory.Clear(list);
            for (int i = 0; i < p.Missions.Count; i++)
            {
                var m = p.Missions[i];
                float top = 1f - i * 0.335f;
                var row = UIFactory.Panel(m.Id, list, UIFactory.NavyLight).At(0f, top - 0.31f, 1f, top);
                UIFactory.Text("Title", row.transform, Economy.MissionTitle(m.Id), 40, TextAnchor.MiddleLeft).At(0.04f, 0.5f, 0.68f, 0.95f);
                var fill = UIFactory.Meter("Progress", row.transform, m.Progress >= m.Target ? UIFactory.Friendly : UIFactory.Accent);
                ((RectTransform)fill.transform.parent).At(0.04f, 0.2f, 0.5f, 0.38f);
                UIFactory.SetFill(fill, m.Progress / (float)m.Target);
                UIFactory.Text("Count", row.transform, $"{m.Progress} / {m.Target}", 30, TextAnchor.MiddleLeft).At(0.53f, 0.12f, 0.7f, 0.46f);
                bool gems = m.Gems > 0;
                string id = m.Id;
                var b = UIFactory.Button("Claim", row.transform, m.Claimed ? "DONE" : (gems ? m.Gems : m.Coins).ToString(), m.Claimed ? UIFactory.Slate : UIFactory.Accent,
                    () => Run(Meta.ClaimMission(id), "Mission reward collected", "ui_reward"), 40, m.Claimed ? "icon_check" : gems ? "icon_gem" : "icon_coin").At(0.7f, 0.2f, 0.97f, 0.8f);
                b.interactable = !m.Claimed && m.Progress >= m.Target;
            }
        }
    }
}
