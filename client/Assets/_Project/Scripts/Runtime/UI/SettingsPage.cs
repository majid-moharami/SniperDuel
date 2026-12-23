using SniperDuel.App;
using UnityEngine;
using UnityEngine.UI;

namespace SniperDuel.UI
{
    public sealed class SettingsPage : MenuPage
    {
        Button vibration;

        public override string Title => "SETTINGS";
        public override bool Solid => true;

        protected override void Build()
        {
            var card = Reveal.On(UIFactory.Card("Card", Root, UIFactory.Surface)).Top(20f, 640f, UIFactory.Edge, UIFactory.Edge);
            Row(card.transform, "icon_sound", "SOUND", 0, Sfx.SoundVolume, v => { Sfx.SoundVolume = v; });
            Row(card.transform, "icon_music", "MUSIC", 1, Sfx.MusicVolume, v => { Sfx.MusicVolume = v; });
            Row(card.transform, "icon_crosshair", "AIM SPEED", 2, Mathf.InverseLerp(0.4f, 1.8f, GameSettings.AimSpeed), v => { GameSettings.AimSpeed = Mathf.Lerp(0.4f, 1.8f, v); });
            Label(card.transform, "icon_vibrate", "VIBRATION", 3);
            vibration = UIFactory.Button("Vibration", card.transform, "", UIFactory.Friendly, () => { GameSettings.Vibration = !GameSettings.Vibration; Refresh(); }, 42).Top(26f + 3 * 150f, 116f, 0f, 36f, 0.72f, 1f);

            // Development builds only: which server to use.
            if (!Shell.OnlineEnabled || (!Debug.isDebugBuild && !Application.isEditor)) return;
            var server = UIFactory.Card("Server", Root, UIFactory.Surface).Top(680f, 290f, UIFactory.Edge, UIFactory.Edge);
            UIFactory.Text("Head", server.transform, "TEST SERVER", 40, TextAnchor.MiddleLeft).Top(20f, 60f, 34f, 20f);
            var host = UIFactory.InputField("Host", server.transform, Shell.Host, "127.0.0.1").Top(88f, 106f, 34f, 34f);
            host.onEndEdit.AddListener(v => { if (v != Shell.Host) { Shell.SetHost(v); Shell.Toast("Server set to " + v); } });
            UIFactory.Note("Hint", server.transform, "On a phone, enter your computer's address on the same Wi-Fi.", 27).Fit().Top(206f, 50f, 36f, 34f);
        }

        static void Label(Transform card, string icon, string text, int row)
        {
            UIFactory.Icon(icon, card, Color.white).Box(0f, 1f, 80f, -84f - row * 150f, 84f, 84f);
            UIFactory.Text(text, card, text, 42, TextAnchor.MiddleLeft).Fit().Top(44f + row * 150f, 80f, 144f, 0f, 0f, 0.44f);
        }

        static void Row(Transform card, string icon, string text, int row, float value, System.Action<float> changed)
        {
            Label(card, icon, text, row);
            UIFactory.Slider(text + "Slider", card, value, changed).Top(44f + row * 150f, 80f, 0f, 40f, 0.45f, 1f);
        }

        public override void Refresh()
        {
            UIFactory.SetLabel(vibration, GameSettings.Vibration ? "ON" : "OFF");
            UIFactory.SetColor(vibration, GameSettings.Vibration ? UIFactory.Friendly : UIFactory.Slate);
        }
    }
}
