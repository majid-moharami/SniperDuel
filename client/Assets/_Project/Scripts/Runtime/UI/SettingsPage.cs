using SniperDuel.App;
using UnityEngine;
using UnityEngine.UI;

namespace SniperDuel.UI
{
    public sealed class SettingsPage : MenuPage
    {
        InputField playerName, host;

        protected override void Build()
        {
            Title("SETTINGS");
            var card = UIFactory.Panel("Card", Root, UIFactory.Navy).At(0.03f, 0.3f, 0.97f, 0.905f);
            Label(card.transform, "icon_edit", "Your name", 0.88f);
            playerName = UIFactory.InputField("Name", card.transform, "", "3 to 16 characters").At(0.05f, 0.79f, 0.66f, 0.87f);
            playerName.characterLimit = 16;
            UIFactory.Button("Save", card.transform, "SAVE", UIFactory.Accent, () => Run(Meta.SetName(playerName.text), "Name saved", "ui_reward"), 38).At(0.68f, 0.79f, 0.95f, 0.87f);

            Row(card.transform, "icon_sound", "Sound", 0.66f, Sfx.SoundVolume, v => { Sfx.SoundVolume = v; });
            Row(card.transform, "icon_music", "Music", 0.52f, Sfx.MusicVolume, v => { Sfx.MusicVolume = v; });
            Row(card.transform, "icon_crosshair", "Aim speed", 0.38f, Mathf.InverseLerp(0.4f, 1.8f, GameSettings.AimSpeed), v => { GameSettings.AimSpeed = Mathf.Lerp(0.4f, 1.8f, v); });

            // Development builds only: which server to use.
            if (!Shell.OnlineEnabled || (!Debug.isDebugBuild && !Application.isEditor)) return;
            Label(card.transform, "icon_wifi_off", "Test server address", 0.24f);
            host = UIFactory.InputField("Host", card.transform, Shell.Host, "127.0.0.1").At(0.05f, 0.14f, 0.95f, 0.22f);
            host.onEndEdit.AddListener(v => { if (v != Shell.Host) { Shell.SetHost(v); Shell.Toast("Server set to " + v); } });
            UIFactory.Text("Hint", card.transform, "On a phone, enter your computer's address on the same Wi-Fi.", 26, TextAnchor.MiddleLeft, UIFactory.Muted).At(0.05f, 0.06f, 0.95f, 0.13f);
        }

        static void Label(Transform card, string icon, string text, float y)
        {
            UIFactory.Icon(icon, card, UIFactory.Accent).At(0.04f, y + 0.01f, 0.11f, y + 0.07f);
            UIFactory.Text(text, card, text, 38, TextAnchor.MiddleLeft).At(0.13f, y, 0.9f, y + 0.08f);
        }

        static void Row(Transform card, string icon, string text, float y, float value, System.Action<float> changed)
        {
            Label(card, icon, text, y);
            UIFactory.Slider(text + "Slider", card, value, changed).At(0.42f, y + 0.005f, 0.95f, y + 0.075f);
        }

        protected override void OnOpen() => playerName.text = Profile.DisplayName;
    }
}
