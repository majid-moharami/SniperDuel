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
        Text mapName, heroName, rifleName, streak, status;
        Image map;
        AvatarView face;
        RawImage rifle;
        GameObject gift, streakBox, freshMap;

        protected override void Build()
        {
            // Shortcuts under the money.
            UIFactory.RoundButton("Settings", Root, UIFactory.Slate, "icon_settings", () => Shell.Open(MenuShell.Page.Settings)).Box(1f, 1f, -UIFactory.Edge - 56f, -66f, 112f, 112f);
            var daily = UIFactory.RoundButton("Daily", Root, UIFactory.Danger, "icon_gift", () => Shell.Open(MenuShell.Page.Missions)).Box(1f, 1f, -UIFactory.Edge - 56f, -196f, 112f, 112f);
            gift = UIFactory.Badge(daily.transform);

            var box = UIFactory.Ribbon("Streak", Root, UIFactory.Danger).Box(0f, 1f, 190f, -52f, 330f, 78f);
            UIFactory.Icon("icon_flame", box.transform, UIFactory.Gold).Box(0f, 0.5f, 58f, 2f, 62f, 62f);
            streak = UIFactory.Text("Text", box.transform, "", 34, TextAnchor.MiddleLeft).Fit().Inset(94f, 8f, 26f, 4f);
            streakBox = box.gameObject;

            // Loadout row.
            var hero = UIFactory.CardButton("Hero", Root, UIFactory.Surface, () => Shell.Open(MenuShell.Page.Heroes)).Bottom(232f, 146f, UIFactory.Edge, 7f, 0f, 0.36f);
            face = AvatarView.Create("Face", hero.transform).Box(0f, 0.5f, 68f, 3f, 104f, 104f);
            UIFactory.Note("Caption", hero.transform, "HERO", 24).Top(24f, 34f, 132f, 14f);
            heroName = UIFactory.Text("Name", hero.transform, "", 38, TextAnchor.MiddleLeft).Fit().Top(58f, 54f, 132f, 14f);

            var gun = UIFactory.CardButton("Rifle", Root, UIFactory.Surface, () => Shell.Open(MenuShell.Page.Armory)).Bottom(232f, 146f, 7f, 7f, 0.36f, 0.78f);
            rifle = UIFactory.Stretch("Picture", gun.transform).gameObject.AddComponent<RawImage>().Box(0.5f, 0.5f, 0f, 22f, 214f, 98f);
            rifle.raycastTarget = false;
            rifleName = UIFactory.Text("Name", gun.transform, "", 30).Fit().Bottom(18f, 40f, 14f, 14f);

            var practice = UIFactory.CardButton("Practice", Root, UIFactory.Sky, Shell.RaisePractice).Bottom(232f, 146f, 7f, UIFactory.Edge, 0.78f, 1f);
            UIFactory.Icon("icon_target", practice.transform, Color.white).Box(0.5f, 0.5f, 0f, 20f, 82f, 82f);
            UIFactory.Text("Name", practice.transform, "PRACTICE", 26).Fit().Bottom(16f, 36f, 10f, 10f);

            // Map and play.
            var place = UIFactory.CardButton("Map", Root, UIFactory.Surface, () => Shell.Open(MenuShell.Page.Maps)).Bottom(28f, 190f, UIFactory.Edge, 7f, 0f, 0.36f);
            var window = UIFactory.Window("Window", place.transform, UIFactory.Night, 1.3f).Inset(9f, 15f, 9f, 9f);
            map = UIFactory.Image("Picture", window.transform, Color.white);
            map.gameObject.AddComponent<AspectRatioFitter>().aspectMode = AspectRatioFitter.AspectMode.EnvelopeParent;
            UIFactory.Gradient(UIFactory.Image("Shade", window.transform, Color.white).At(0f, 0f, 1f, 0.6f), UIFactory.Alpha(UIFactory.Ink, 0f), UIFactory.Alpha(UIFactory.Ink, 0.85f));
            mapName = UIFactory.Text("Name", window.transform, "", 32).Fit().Bottom(4f, 50f, 10f, 10f);
            UIFactory.Icon("icon_map", window.transform, Color.white).Box(0f, 1f, 38f, -36f, 54f, 54f);
            freshMap = UIFactory.Badge(place.transform, "!");

            var play = UIFactory.Button("Play", Root, "PLAY", UIFactory.Accent, Shell.RaiseOnline, 104).Bottom(28f, 190f, 7f, UIFactory.Edge, 0.36f, 1f);
            play.gameObject.AddComponent<Shine>();
            status = UIFactory.Note("Status", Root, "", 28, TextAnchor.MiddleCenter, Color.white).Bottom(390f, 36f, 40f, 40f);
        }

        public static Sprite MapPicture(string id) => Resources.Load<Sprite>("Maps/" + id);

        public override void Refresh()
        {
            var p = Profile;
            face.Set("hero:" + p.CharacterId, p.FrameId);
            heroName.text = HeroCatalog.Get(p.CharacterId).Name.ToUpperInvariant();
            rifleName.text = $"{WeaponCatalog.Get(p.WeaponId).DisplayName.ToUpperInvariant()}  LV {p.WeaponLevel(p.WeaponId) + 1}";
            Shell.Thumbs.Show(rifle, p.WeaponId, p.SkinId, p.CharacterId);
            string next = Meta.FreshMap ?? GameSettings.Map;
            bool random = string.IsNullOrEmpty(next);
            mapName.text = random ? "RANDOM MAP" : ArenaLayouts.Info(next).Name.ToUpperInvariant();
            map.sprite = MapPicture(random ? LobbyStage.MapFor(p, Meta) : next);
            map.enabled = map.sprite != null;
            if (map.enabled) map.GetComponent<AspectRatioFitter>().aspectRatio = map.sprite.rect.width / map.sprite.rect.height;
            freshMap.SetActive(Meta.FreshMap != null);
            gift.SetActive(p.DailyReady);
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
