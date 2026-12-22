using SniperDuel.Content;
using SniperDuel.Meta;
using SniperDuel.Rules;
using UnityEngine;
using UnityEngine.UI;

namespace SniperDuel.UI
{
    public sealed class LobbyPage : MenuPage
    {
        Text playerName, league, heroName, heroLook, online, record, rifle, daily;
        Image leagueFill, portrait, dailyBadge;

        protected override void Build()
        {
            var card = UIFactory.Panel("Player", Root, UIFactory.Navy, false, true).At(0.03f, 0.895f, 0.555f, 0.985f);
            card.gameObject.AddComponent<Button>().onClick.AddListener(() => Shell.Open(MenuShell.Page.Ranks));
            var frame = UIFactory.Panel("Frame", card.transform, UIFactory.Slate).At(0.025f, 0.1f, 0.265f, 0.9f);
            var mask = frame.gameObject.AddComponent<Mask>();
            mask.showMaskGraphic = true;
            portrait = UIFactory.Image("Portrait", frame.transform, Color.white);
            portrait.preserveAspect = true;
            playerName = UIFactory.Text("Name", card.transform, "", 40, TextAnchor.MiddleLeft).At(0.3f, 0.56f, 0.98f, 0.96f);
            league = UIFactory.Text("League", card.transform, "", 28, TextAnchor.MiddleLeft, UIFactory.Gold).At(0.3f, 0.28f, 0.98f, 0.58f);
            leagueFill = UIFactory.Meter("Meter", card.transform, UIFactory.Gold);
            ((RectTransform)leagueFill.transform.parent).At(0.3f, 0.12f, 0.95f, 0.24f);

            Side("icon_settings", 0.83f, () => Shell.Open(MenuShell.Page.Settings));
            var gift = Side("icon_calendar", 0.755f, () => Shell.Open(MenuShell.Page.Missions));
            dailyBadge = UIFactory.Panel("Badge", gift.transform, UIFactory.Danger).Box(0.9f, 0.9f, 0f, 0f, 40f, 40f);
            daily = UIFactory.Text("N", dailyBadge.transform, "1", 26);

            var plate = UIFactory.Panel("HeroPlate", Root, UIFactory.Navy, true).At(0.05f, 0.285f, 0.62f, 0.365f);
            heroName = UIFactory.Text("Name", plate.transform, "", 58, TextAnchor.MiddleLeft).At(0.1f, 0.4f, 0.98f, 1f);
            heroLook = UIFactory.Text("Look", plate.transform, "", 25, TextAnchor.MiddleLeft, UIFactory.Muted).At(0.1f, 0.06f, 0.95f, 0.42f);
            var gun = UIFactory.Panel("Rifle", Root, UIFactory.NavyLight, true, true).At(0.61f, 0.285f, 0.96f, 0.365f);
            gun.gameObject.AddComponent<Button>().onClick.AddListener(() => Shell.Open(MenuShell.Page.Armory));
            UIFactory.Icon("icon_rifle", gun.transform, UIFactory.Accent).At(0.25f, 0.42f, 0.75f, 0.98f);
            rifle = UIFactory.Text("Text", gun.transform, "", 28).At(0f, 0.05f, 1f, 0.45f);

            var play = UIFactory.Button("Online", Root, Shell.OnlineEnabled ? "PLAY ONLINE" : "PLAY", UIFactory.Accent, Shell.RaiseOnline, 74, "icon_crosshair").At(0.05f, 0.155f, 0.95f, 0.265f);
            play.GetComponentInChildren<Text>().alignment = TextAnchor.MiddleCenter;
            UIFactory.Button("Practice", Root, "PRACTICE", UIFactory.Slate, Shell.RaisePractice, 44, "icon_play").At(0.05f, 0.075f, 0.5f, 0.14f);
            record = UIFactory.Text("Record", Root, "", 32, TextAnchor.MiddleCenter).At(0.52f, 0.075f, 0.95f, 0.14f);
            online = UIFactory.Text("Online", Root, "", 27, TextAnchor.MiddleCenter, UIFactory.Muted).At(0.03f, 0.015f, 0.97f, 0.065f);
        }

        Button Side(string icon, float y, System.Action open) =>
            UIFactory.Button(icon, Root, "", UIFactory.Navy, open, 40, icon, false).At(0.855f, y, 0.97f, y + 0.065f);

        public override void Refresh()
        {
            var p = Profile;
            var h = HeroCatalog.Get(p.CharacterId);
            portrait.sprite = HeroLibrary.Portrait(h.Id);
            portrait.enabled = portrait.sprite != null;
            playerName.text = p.DisplayName;
            var now = Leagues.For(p.Trophies);
            var next = Leagues.Next(p.Trophies);
            league.text = next != null ? $"{now.Name.ToUpperInvariant()}   {p.Trophies} / {next.Trophies}" : $"{now.Name.ToUpperInvariant()}   {p.Trophies}";
            UIFactory.SetFill(leagueFill, next != null ? (p.Trophies - now.Trophies) / (float)(next.Trophies - now.Trophies) : 1f);
            heroName.text = h.Name.ToUpperInvariant();
            heroLook.text = h.Look;
            rifle.text = $"{WeaponCatalog.Get(p.WeaponId).DisplayName.ToUpperInvariant()}  LV {p.WeaponLevel(p.WeaponId) + 1}";
            record.text = p.WinStreak > 1 ? $"{p.WinStreak} WINS IN A ROW" : $"WON {p.Wins}   PLAYED {p.Matches}";
            record.color = p.WinStreak > 1 ? UIFactory.Accent : Color.white;
            online.text = !Shell.OnlineEnabled ? "Play for trophies, or practice with nothing to lose" : Meta.Online ? "Connected" : "Not connected: showing your practice profile";
            dailyBadge.gameObject.SetActive(p.DailyReady);
        }
    }
}
