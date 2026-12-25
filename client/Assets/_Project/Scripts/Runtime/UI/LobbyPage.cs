using SniperDuel.App;
using SniperDuel.Arena;
using SniperDuel.Content;
using SniperDuel.Meta;
using SniperDuel.Rules;
using UnityEngine;
using UnityEngine.UI;

namespace SniperDuel.UI
{
    /// <summary>The hero in the middle, one yellow button to play, and shortcuts to what you take into a duel.</summary>
    public sealed class LobbyPage : MenuPage
    {
        Text mapName, heroName, rifleName, rifleLevel, streak, status;
        Image map;
        AvatarView face;
        RawImage rifle;
        GameObject gift, streakBox, freshMap, crateFull, firstWin;
        Text crate;

        protected override void Build()
        {
            // Shortcuts under the money.
            UIFactory.RoundButton("Settings", Root, UIFactory.Slate, "icon_settings", () => Shell.Open(MenuShell.Page.Settings)).Box(1f, 1f, -UIFactory.Edge - 56f, -66f, 112f, 112f);
            var daily = UIFactory.RoundButton("Daily", Root, UIFactory.Danger, "icon_gift", () => Shell.Open(MenuShell.Page.Missions)).Box(1f, 1f, -UIFactory.Edge - 56f, -196f, 112f, 112f);
            gift = UIFactory.Badge(daily.transform);
            UIFactory.RoundButton("Outfits", Root, UIFactory.Sky, "icon_shirt", Shell.OpenOutfits).Box(1f, 1f, -UIFactory.Edge - 56f, -326f, 112f, 112f);

            var supply = UIFactory.CardButton("Crate", Root, UIFactory.Surface, Shell.OpenCrate).Box(1f, 1f, -UIFactory.Edge - 62f, -474f, 124f, 158f);
            UIFactory.Icon("color_crate", supply.transform, Color.white).Box(0.5f, 1f, 0f, -58f, 96f, 96f);
            crate = UIFactory.Text("Count", supply.transform, "", 32).Fit(18).Bottom(14f, 42f, 8f, 8f);
            crateFull = UIFactory.Badge(supply.transform);

            var win = UIFactory.Pill("FirstWin", Root, UIFactory.Alpha(UIFactory.Ink, 0.75f)).Bottom(LoadoutY + 166f, 62f, 230f, 230f);
            UIFactory.Amount(win.transform, "color_coin", $"FIRST WIN TODAY  +{Economy.FirstWinCoins}", 32, out _);
            firstWin = win.gameObject;

            var box = UIFactory.Ribbon("Streak", Root, UIFactory.Danger).Box(0f, 1f, 190f, -52f, 330f, 78f);
            UIFactory.Icon("icon_flame", box.transform, UIFactory.Gold).Box(0f, 0.5f, 58f, 2f, 62f, 62f);
            streak = UIFactory.Text("Text", box.transform, "", 34, TextAnchor.MiddleLeft).Fit().Inset(94f, 8f, 26f, 4f);
            streakBox = box.gameObject;

            // What you take along: two equal cards.
            var hero = UIFactory.CardButton("Hero", Root, UIFactory.Surface, () => Shell.Open(MenuShell.Page.Heroes)).Bottom(LoadoutY, 150f, UIFactory.Edge, 7f, 0f, 0.5f);
            face = AvatarView.Create("Face", hero.transform).Box(0f, 0.5f, 78f, 2f, 114f, 114f);
            UIFactory.Note("Caption", hero.transform, "HERO", 25).Top(28f, 34f, 152f, 14f);
            heroName = UIFactory.Text("Name", hero.transform, "", 42, TextAnchor.MiddleLeft).Fit().Top(62f, 56f, 152f, 50f);
            Arrow(hero.transform);

            var gun = UIFactory.CardButton("Rifle", Root, UIFactory.Surface, () => Shell.Open(MenuShell.Page.Armory)).Bottom(LoadoutY, 150f, 7f, UIFactory.Edge, 0.5f, 1f);
            rifle = UIFactory.Stretch("Picture", gun.transform).gameObject.AddComponent<RawImage>().Box(0f, 0.5f, 132f, 4f, 236f, 108f);
            rifle.raycastTarget = false;
            rifleLevel = UIFactory.Note("Caption", gun.transform, "", 25).Top(28f, 34f, 262f, 14f);
            rifleName = UIFactory.Text("Name", gun.transform, "", 42, TextAnchor.MiddleLeft).Fit(22).Top(62f, 56f, 262f, 46f);
            Arrow(gun.transform);

            // Where, go, or just try things out.
            var place = UIFactory.CardButton("Map", Root, UIFactory.Surface, () => Shell.Open(MenuShell.Page.Maps)).Bottom(PlayY, PlayH, UIFactory.Edge, 7f, 0f, 0.27f);
            var window = UIFactory.Window("Window", place.transform, UIFactory.Night, 1.3f).Inset(9f, 16f, 9f, 9f);
            map = UIFactory.Image("Picture", window.transform, Color.white);
            map.gameObject.AddComponent<AspectRatioFitter>().aspectMode = AspectRatioFitter.AspectMode.EnvelopeParent;
            UIFactory.Gradient(UIFactory.Image("Shade", window.transform, Color.white).At(0f, 0f, 1f, 0.7f), UIFactory.Alpha(UIFactory.Ink, 0f), UIFactory.Alpha(UIFactory.Ink, 0.9f));
            mapName = UIFactory.Text("Name", window.transform, "", 32).Fit().Bottom(8f, 50f, 10f, 10f);
            freshMap = UIFactory.Badge(place.transform, "!");

            var play = UIFactory.Button("Play", Root, "PLAY", UIFactory.Accent, Shell.RaiseOnline, 112).Bottom(PlayY, PlayH, 7f, 7f, 0.27f, 0.77f);
            play.gameObject.AddComponent<Shine>();

            var practice = UIFactory.CardButton("Practice", Root, UIFactory.Sky, Shell.RaisePractice).Bottom(PlayY, PlayH, 7f, UIFactory.Edge, 0.77f, 1f);
            UIFactory.Icon("icon_target", practice.transform, Color.white).Box(0.5f, 0.5f, 0f, 26f, 104f, 104f);
            UIFactory.Text("Name", practice.transform, "PRACTICE", 32).Fit().Bottom(24f, 44f, 12f, 12f);
            status = UIFactory.Note("Status", Root, "", 28, TextAnchor.MiddleCenter, Color.white).Bottom(490f, 36f, 40f, 40f);
        }

        const float PlayY = 28f, PlayH = 206f, LoadoutY = PlayY + PlayH + UIFactory.Gap;

        /// <summary>Shows that a card leads to a page.</summary>
        static void Arrow(Transform card)
        {
            var a = UIFactory.Icon("icon_back", card, UIFactory.Alpha(Color.white, 0.55f)).Box(1f, 0.5f, -32f, 2f, 36f, 36f);
            a.transform.localScale = new Vector3(-1f, 1f, 1f);
        }

        public static Sprite MapPicture(string id) => Resources.Load<Sprite>("Maps/" + id);

        public override void Refresh()
        {
            var p = Profile;
            face.Set("hero:" + p.CharacterId, p.FrameId);
            heroName.text = HeroCatalog.Get(p.CharacterId).Name.ToUpperInvariant();
            rifleName.text = WeaponCatalog.Get(p.WeaponId).DisplayName.ToUpperInvariant();
            rifleLevel.text = "LEVEL " + (p.WeaponLevel(p.WeaponId) + 1);
            Shell.Thumbs.Rifle(rifle, p.WeaponId, p.SkinId, p.CharacterId);
            string next = Meta.FreshMap ?? GameSettings.Map;
            bool random = string.IsNullOrEmpty(next);
            mapName.text = random ? "ANY MAP" : ArenaLayouts.Info(next).Name.ToUpperInvariant();
            map.sprite = MapPicture(random ? LobbyStage.MapFor(p, Meta) : next);
            map.enabled = map.sprite != null;
            if (map.enabled) map.GetComponent<AspectRatioFitter>().aspectRatio = map.sprite.rect.width / map.sprite.rect.height;
            freshMap.SetActive(Meta.FreshMap != null);
            gift.SetActive(p.DailyReady);
            bool full = p.CrateStars >= Crates.Stars;
            crate.text = full ? "OPEN" : $"{p.CrateStars} / {Crates.Stars}";
            crateFull.SetActive(full);
            firstWin.SetActive(p.FirstWinReady);
            streakBox.SetActive(p.WinStreak > 1);
            streak.text = $"{p.WinStreak} WINS IN A ROW";
            status.text = !Shell.OnlineEnabled ? "" : Meta.Online ? "Connected" : "Not connected: showing your practice profile";
        }

        /// <summary>A light that runs over the main button every few seconds.</summary>
        sealed class Shine : MonoBehaviour
        {
            RectTransform bar;

            void Start()
            {
                var window = UIFactory.Window("Shine", transform, new Color(1f, 1f, 1f, 0.004f)).Inset(8f, 20f, 8f, 8f);
                window.transform.SetSiblingIndex(0);
                bar = UIFactory.Image("Bar", window.transform, new Color(1f, 1f, 1f, 0.28f)).Box(0f, 0.5f, -200f, 0f, 90f, 400f).rectTransform;
                bar.localRotation = Quaternion.Euler(0f, 0f, -20f);
            }

            void Update() => bar.anchoredPosition = new Vector2(Mathf.Lerp(-200f, 1000f, Time.unscaledTime % 4f / 0.9f), 0f);
        }
    }
}
