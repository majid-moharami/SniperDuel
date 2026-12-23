using System;
using System.Collections.Generic;
using System.Linq;
using SniperDuel.App;
using SniperDuel.Arena;
using SniperDuel.Meta;
using UnityEngine;
using UnityEngine.UI;

namespace SniperDuel.UI
{
    /// <summary>Everything trophies open, in order: maps, leagues, picture frames. Online there is a leaderboard next to it.</summary>
    public sealed class RoadPage : MenuPage
    {
        sealed class Stop { public int At; public Image Card, Dot, Lock, Tick; public Color Color; }

        readonly List<Stop> stops = new List<Stop>();
        Text total, next;
        Image progress;
        RectTransform list;
        Text note;
        int request;

        public override string Title => "TROPHIES";
        public override bool Solid => true;

        protected override void Build()
        {
            var head = UIFactory.Card("Head", Root, UIFactory.Surface).Top(20f, 196f, UIFactory.Edge, UIFactory.Edge);
            UIFactory.Icon("color_trophy", head.transform, Color.white).Box(0f, 0.5f, 102f, 2f, 140f, 140f);
            total = UIFactory.Text("Total", head.transform, "", 68, TextAnchor.MiddleLeft).Fit().Top(16f, 80f, 192f, 20f);
            next = UIFactory.Note("Next", head.transform, "", 30).Fit().Top(94f, 40f, 194f, 20f);
            progress = UIFactory.Meter("Progress", head.transform, UIFactory.Gold);
            UIFactory.Track(progress).Top(142f, 32f, 192f, 34f);

            RectTransform area = UIFactory.Stretch("Area", Root).Inset(UIFactory.Edge, 0f, UIFactory.Edge, 232f);
            if (Shell.OnlineEnabled)
            {
                var tabs = UIFactory.Tabs(Root, new[] { "ROAD", "BEST PLAYERS" }, i => { area.gameObject.SetActive(i == 0); list.parent.gameObject.SetActive(i == 1); if (i == 1) Load(); }).Top(230f, 88f, UIFactory.Edge, UIFactory.Edge);
                area.Inset(UIFactory.Edge, 0f, UIFactory.Edge, 330f);
                list = UIFactory.ScrollGrid("Board", Root, 1, new Vector2(1010f, 96f));
                ((RectTransform)list.parent).Inset(UIFactory.Edge, 0f, UIFactory.Edge, 330f);
                note = UIFactory.Note("Note", list.parent, "", 36, TextAnchor.MiddleCenter);
                list.parent.gameObject.SetActive(false);
            }

            var road = UIFactory.ScrollGrid("Road", area, 1, new Vector2(1010f, 176f), 16f);
            var all = ArenaLayouts.Infos.Select(m => (m.Trophies, map: m, league: (League)null)).Concat(Leagues.All.Skip(1).Select(l => (l.Trophies, map: (ArenaInfo)null, league: l))).OrderBy(x => x.Trophies);
            foreach (var (at, map, league) in all) Add(road, at, map, league);
        }

        void Add(Transform road, int at, ArenaInfo map, League league)
        {
            var cell = UIFactory.Stretch("Stop" + at, road);
            UIFactory.Image("Line", cell, UIFactory.Ink).Box(0f, 0.5f, 74f, 0f, 16f, 200f);
            var s = new Stop { At = at, Color = map != null ? UIFactory.Surface : UIFactory.Hex("5A3FA8") };
            s.Dot = UIFactory.Image("Dot", cell, UIFactory.Gold).Box(0f, 0.5f, 74f, 0f, 128f, 128f);
            s.Dot.sprite = UIFactory.Sprite("btn_round");
            UIFactory.Text("At", s.Dot.transform, at.ToString(), 36).Fit(20).Inset(14f, 16f, 16f, 6f);
            s.Card = UIFactory.Card("Card", cell, s.Color).Inset(156f, 0f, 0f, 0f);
            Transform c = s.Card.transform;
            float x = 30f;
            if (map != null)
            {
                var window = UIFactory.Window("Picture", c, UIFactory.Night, 1.4f).Inset(9f, 15f, 0f, 9f);
                window.rectTransform.anchorMax = new Vector2(0f, 1f);
                window.rectTransform.offsetMax = new Vector2(262f, -9f);
                MapsPage.Fill(window.transform, map.Id);
                x = 290f;
            }
            else
            {
                var frame = ProfileItems.Frames.FirstOrDefault(f => f.Trophies == at);
                var pic = AvatarView.Create("Frame", c).Box(0f, 0.5f, 96f, 3f, 128f, 128f);
                pic.Set("hero:" + Profile.CharacterId, frame?.Id);
                x = 184f;
            }
            UIFactory.Note("Kind", c, map != null ? "NEW MAP" : "LEAGUE AND FRAME", 25).Top(24f, 34f, x, 90f);
            UIFactory.Text("Name", c, (map != null ? map.Name : league.Name).ToUpperInvariant(), 46, TextAnchor.MiddleLeft).Fit(26).Top(56f, 60f, x, 90f);
            if (league != null && league.Gems > 0)
            {
                var row = UIFactory.Stretch("Gems", c).Top(114f, 46f, x, 0f, 0f, 0f);
                row.offsetMax = new Vector2(x + 130f, row.offsetMax.y);
                UIFactory.Amount(row, "color_gem", "+" + league.Gems, 32, out _);
            }
            else if (map != null) UIFactory.Note("About", c, at == 0 ? "Where every sniper starts" : map.About, 26).Fit(20).Top(114f, 38f, x, 90f);
            s.Lock = UIFactory.Icon("icon_lock", c, Color.white).Box(1f, 0.5f, -56f, 4f, 70f, 70f);
            s.Tick = UIFactory.Image("Tick", c, UIFactory.Friendly).Box(1f, 0.5f, -56f, 4f, 74f, 74f);
            s.Tick.sprite = UIFactory.Sprite("btn_round");
            UIFactory.Icon("icon_check", s.Tick.transform, Color.white).At(0.16f, 0.2f, 0.84f, 0.88f);
            stops.Add(s);
        }

        public override void Refresh()
        {
            var p = Profile;
            total.text = $"{p.Trophies}   {Leagues.For(p.Trophies).Name.ToUpperInvariant()}";
            var ahead = stops.FirstOrDefault(s => s.At > p.BestTrophies);
            int from = stops.LastOrDefault(s => s.At <= p.BestTrophies)?.At ?? 0;
            next.text = ahead == null ? "You have opened everything" : $"{ahead.At - p.Trophies} trophies to the next reward. Best so far: {p.BestTrophies}";
            UIFactory.SetFill(progress, ahead == null ? 1f : Mathf.InverseLerp(from, ahead.At, p.Trophies));
            foreach (var s in stops)
            {
                bool open = p.BestTrophies >= s.At;
                s.Lock.enabled = !open;
                s.Tick.gameObject.SetActive(open);
                s.Dot.color = open ? UIFactory.Gold : UIFactory.Slate;
                s.Card.color = open ? s.Color : Color.Lerp(s.Color, UIFactory.Night, 0.45f);
            }
        }

        async void Load()
        {
            int mine = ++request;
            UIFactory.Clear(list);
            if (!Meta.Online) { note.text = "Connect to the server to see the leaderboard."; return; }
            note.text = "Loading...";
            try
            {
                var data = await Meta.Leaderboard("trophies");
                if (mine != request || list == null) return;
                note.text = data?.Entries == null || data.Entries.Count == 0 ? "No results yet. Win a duel to be first." : "";
                if (data?.Entries == null) return;
                foreach (var e in data.Entries) Row(e, data.Own != null && e.UserId == data.Own.UserId);
                if (data.Own != null && !data.Entries.Exists(e => e.UserId == data.Own.UserId)) Row(data.Own, true);
            }
            catch (Exception e) { if (mine == request && note != null) note.text = "Couldn't load the leaderboard: " + e.Message; }
        }

        void Row(MetaService.BoardEntry e, bool own)
        {
            var row = UIFactory.Card("Row", list, own ? UIFactory.Sky : UIFactory.Surface);
            UIFactory.Text("Rank", row.transform, e.Rank.ToString(), 38, TextAnchor.MiddleCenter, e.Rank <= 3 ? UIFactory.Gold : Color.white).At(0f, 0f, 0.13f, 1f);
            UIFactory.Text("Name", row.transform, e.DisplayName, 36, TextAnchor.MiddleLeft).Fit().At(0.15f, 0f, 0.76f, 1f);
            UIFactory.Text("Score", row.transform, e.Score.ToString(), 38, TextAnchor.MiddleRight).At(0.72f, 0f, 0.96f, 1f);
        }
    }
}
