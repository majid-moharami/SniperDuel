using System;
using SniperDuel.App;
using SniperDuel.Rules;
using UnityEngine;
using UnityEngine.UI;

namespace SniperDuel.UI
{
    public sealed class MainMenuScreen : MonoBehaviour
    {
        public event Action PlayOnline;
        public event Action PlayPractice;
        public event Action CycleWeapon;
        public event Action<string> ServerHostChanged;

        Text profileText;
        Text statusText;
        Text weaponText;
        Button onlineButton;
        InputField hostField;
        GameObject searchingPanel;
        Text searchingText;
        public event Action CancelSearch;

        public static MainMenuScreen Create(Transform parent, string host)
        {
            var canvas = UIFactory.Canvas("MainMenu", 10, parent);
            var screen = canvas.gameObject.AddComponent<MainMenuScreen>();
            var root = canvas.transform;
            UIFactory.Image("Background", root, new Color(0.08f, 0.1f, 0.13f, 1f));

            var title = UIFactory.Text("Title", root, "SNIPER DUEL", 120, TextAnchor.MiddleCenter, UIFactory.Accent);
            Place(title.rectTransform, 0.78f, 0.9f);
            var subtitle = UIFactory.Text("Subtitle", root, "Hide. Aim. Break their cover.", 40);
            Place(subtitle.rectTransform, 0.74f, 0.78f);

            screen.profileText = UIFactory.Text("Profile", root, "", 40);
            Place(screen.profileText.rectTransform, 0.64f, 0.72f);

            screen.onlineButton = UIFactory.Button("PlayOnline", root, "PLAY ONLINE", UIFactory.Accent, () => screen.PlayOnline?.Invoke(), 60);
            Place((RectTransform)screen.onlineButton.transform, 0.5f, 0.6f, 0.15f, 0.85f);
            var practice = UIFactory.Button("Practice", root, "PRACTICE VS BOT", new Color(0.2f, 0.45f, 0.75f), () => screen.PlayPractice?.Invoke(), 52);
            Place((RectTransform)practice.transform, 0.38f, 0.47f, 0.15f, 0.85f);
            var weapon = UIFactory.Button("Weapon", root, "", new Color(0.25f, 0.27f, 0.3f), () => screen.CycleWeapon?.Invoke(), 40);
            Place((RectTransform)weapon.transform, 0.28f, 0.35f, 0.15f, 0.85f);
            screen.weaponText = weapon.GetComponentInChildren<Text>();

            var hostLabel = UIFactory.Text("HostLabel", root, "Server host (your PC's LAN IP when testing on a phone)", 30);
            Place(hostLabel.rectTransform, 0.2f, 0.24f);
            screen.hostField = UIFactory.InputField("Host", root, host, "127.0.0.1");
            Place((RectTransform)screen.hostField.transform, 0.14f, 0.19f, 0.2f, 0.8f);
            screen.hostField.onEndEdit.AddListener(v => screen.ServerHostChanged?.Invoke(v));

            screen.statusText = UIFactory.Text("Status", root, "", 32, TextAnchor.MiddleCenter, new Color(1f, 0.85f, 0.6f));
            Place(screen.statusText.rectTransform, 0.05f, 0.12f, 0.05f, 0.95f);

            // Searching overlay
            var overlay = UIFactory.Image("Searching", root, new Color(0f, 0f, 0f, 0.85f), true);
            screen.searchingPanel = overlay.gameObject;
            screen.searchingText = UIFactory.Text("SearchingText", overlay.transform, "Searching...", 56);
            Place(screen.searchingText.rectTransform, 0.5f, 0.6f);
            var cancel = UIFactory.Button("Cancel", overlay.transform, "CANCEL", UIFactory.Danger, () => screen.CancelSearch?.Invoke(), 44);
            Place((RectTransform)cancel.transform, 0.36f, 0.43f, 0.3f, 0.7f);
            screen.searchingPanel.SetActive(false);
            return screen;
        }

        static void Place(RectTransform rt, float yMin, float yMax, float xMin = 0f, float xMax = 1f)
        {
            rt.anchorMin = new Vector2(xMin, yMin);
            rt.anchorMax = new Vector2(xMax, yMax);
            rt.offsetMin = rt.offsetMax = Vector2.zero;
        }

        public void Show(PlayerProfile profile)
        {
            gameObject.SetActive(true);
            var w = WeaponCatalog.Get(profile.weaponId);
            profileText.text = $"{profile.displayName}   Trophies {profile.trophies}   Coins {profile.coins}   Wins {profile.wins}/{profile.matches}";
            weaponText.text = $"WEAPON: {w.DisplayName.ToUpperInvariant()}  (Lv {profile.WeaponLevel(w.Id)})  - tap to change";
        }

        public void Hide() => gameObject.SetActive(false);
        public void SetStatus(string text) => statusText.text = text ?? "";

        public void SetSearching(bool searching, string text = null)
        {
            searchingPanel.SetActive(searching);
            if (text != null) searchingText.text = text;
            onlineButton.interactable = !searching;
        }
    }
}
