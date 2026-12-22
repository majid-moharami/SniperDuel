using System;
using SniperDuel.Meta;
using UnityEngine;
using UnityEngine.UI;

namespace SniperDuel.UI
{
    public sealed class RanksPage : MenuPage
    {
        readonly Image[] leagueRows = new Image[Leagues.All.Length];
        readonly GameObject[] leagueTicks = new GameObject[Leagues.All.Length];
        RectTransform list;
        Text note;
        Button trophies, weekly;
        string board = "trophies";
        int request;

        public static Color LeagueColor(int i) => new[]
        {
            new Color(0.8f, 0.5f, 0.3f), new Color(0.75f, 0.82f, 0.9f), new Color(1f, 0.8f, 0.25f),
            new Color(0.5f, 0.9f, 0.85f), new Color(0.4f, 0.7f, 1f), new Color(1f, 0.45f, 0.3f),
        }[i];

        protected override void Build()
        {
            Title("RANKS");
            var card = UIFactory.Panel("Leagues", Root, UIFactory.Navy).At(0.03f, 0.6f, 0.97f, 0.905f);
            UIFactory.Text("Head", card.transform, "LEAGUES", 44, TextAnchor.MiddleLeft).At(0.04f, 0.85f, 0.6f, 0.99f);
            for (int i = 0; i < Leagues.All.Length; i++)
            {
                var l = Leagues.All[i];
                int row = i / 3, col = i % 3;
                var cell = leagueRows[i] = UIFactory.Panel(l.Name, card.transform, UIFactory.NavyLight).At(0.03f + col * 0.315f, 0.44f - row * 0.41f, 0.335f + col * 0.315f, 0.83f - row * 0.41f);
                UIFactory.Icon("icon_trophy", cell.transform, LeagueColor(i)).At(0.04f, 0.3f, 0.38f, 0.92f);
                UIFactory.Text("Name", cell.transform, l.Name.ToUpperInvariant(), 32, TextAnchor.MiddleLeft).At(0.4f, 0.55f, 1f, 0.95f);
                UIFactory.Text("From", cell.transform, l.Trophies.ToString(), 28, TextAnchor.MiddleLeft, UIFactory.Muted).At(0.4f, 0.28f, 1f, 0.58f);
                if (l.Gems > 0)
                {
                    UIFactory.Icon("icon_gem", cell.transform, UIFactory.GemBlue).At(0.4f, 0.04f, 0.54f, 0.28f);
                    UIFactory.Text("Gems", cell.transform, l.Gems.ToString(), 26, TextAnchor.MiddleLeft).At(0.56f, 0.02f, 0.9f, 0.3f);
                }
                leagueTicks[i] = UIFactory.Icon("icon_check", cell.transform, UIFactory.Friendly).Box(1f, 0f, -26f, 26f, 34f, 34f).gameObject;
            }

            trophies = UIFactory.Button("Trophies", Root, "TROPHIES", UIFactory.Accent, () => Load("trophies"), 36).At(0.03f, 0.545f, 0.5f, 0.59f);
            weekly = UIFactory.Button("Weekly", Root, "WINS THIS WEEK", UIFactory.Slate, () => Load("weekly_wins"), 36).At(0.5f, 0.545f, 0.97f, 0.59f);
            var back = UIFactory.Panel("Board", Root, UIFactory.Navy).At(0.03f, 0.02f, 0.97f, 0.535f);
            list = UIFactory.ScrollGrid("List", back.transform, 1, new Vector2(960f, 72f), 8f);
            note = UIFactory.Text("Note", back.transform, "", 36, TextAnchor.MiddleCenter, UIFactory.Muted).At(0.08f, 0.35f, 0.92f, 0.65f);
        }

        protected override void OnOpen() => Load(board);

        public override void Refresh()
        {
            int now = Leagues.IndexFor(Profile.Trophies);
            for (int i = 0; i < leagueRows.Length; i++)
            {
                leagueRows[i].color = i == now ? UIFactory.Slate : UIFactory.NavyLight;
                leagueTicks[i].SetActive(Profile.BestTrophies >= Leagues.All[i].Trophies);
            }
        }

        async void Load(string id)
        {
            board = id;
            int mine = ++request;
            UIFactory.SetColor(trophies, id == "trophies" ? UIFactory.Accent : UIFactory.Slate);
            UIFactory.SetColor(weekly, id == "trophies" ? UIFactory.Slate : UIFactory.Accent);
            UIFactory.Clear(list);
            if (!Meta.Online) { note.text = Shell.OnlineEnabled ? "Connect to the server to see the leaderboard." : "Leaderboards open together with online play."; return; }
            note.text = "Loading...";
            try
            {
                var data = await Meta.Leaderboard(id);
                if (mine != request || list == null) return;
                note.text = data?.Entries == null || data.Entries.Count == 0 ? "No results yet. Win a duel to be first." : "";
                if (data?.Entries == null) return;
                foreach (var e in data.Entries) Row(e, data.Own != null && e.UserId == data.Own.UserId);
                if (data.Own != null && !data.Entries.Exists(e => e.UserId == data.Own.UserId)) Row(data.Own, true);
            }
            catch (Exception e) { if (mine == request && note != null) note.text = "Couldn't load the leaderboard: " + e.Message; }
        }

        void Row(App.MetaService.BoardEntry e, bool own)
        {
            var row = UIFactory.Panel("Row", list, own ? UIFactory.Slate : UIFactory.NavyLight);
            UIFactory.Text("Rank", row.transform, e.Rank.ToString(), 34, TextAnchor.MiddleCenter, e.Rank <= 3 ? UIFactory.Gold : Color.white).At(0f, 0f, 0.12f, 1f);
            UIFactory.Text("Name", row.transform, e.DisplayName, 34, TextAnchor.MiddleLeft).At(0.14f, 0f, 0.75f, 1f);
            UIFactory.Text("Score", row.transform, e.Score.ToString(), 34, TextAnchor.MiddleRight).At(0.7f, 0f, 0.96f, 1f);
        }
    }
}
