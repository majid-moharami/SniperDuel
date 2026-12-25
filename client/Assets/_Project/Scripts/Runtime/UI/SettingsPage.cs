using SniperDuel.App;
using UnityEngine;
using UnityEngine.UI;

namespace SniperDuel.UI
{
    public sealed class SettingsPage : MenuPage
    {
        Button vibration;
        Tabs graphics;

        public override string Title => "SETTINGS";
        public override bool Solid => true;

        const float RowHeight = 128f;

        protected override void Build()
        {
            var sound = Group("SOUND", 16f, 2, 0f);
            Row(sound, "icon_sound", "EFFECTS", 0, Sfx.SoundVolume, v => { Sfx.SoundVolume = v; });
            Row(sound, "icon_music", "MUSIC", 1, Sfx.MusicVolume, v => { Sfx.MusicVolume = v; });

            var control = Group("CONTROLS", 408f, 2, 0.05f);
            Row(control, "icon_crosshair", "AIM SPEED", 0, Mathf.InverseLerp(0.4f, 1.8f, GameSettings.AimSpeed), v => { GameSettings.AimSpeed = Mathf.Lerp(0.4f, 1.8f, v); });
            Label(control, "icon_vibrate", "VIBRATION", 1);
            vibration = UIFactory.Button("Vibration", control, "", UIFactory.Friendly, () => { GameSettings.Vibration = !GameSettings.Vibration; Refresh(); }, 40).Top(Y(1) + 10f, 104f, 0f, 30f, 0.72f, 1f);

            var look = Group("GRAPHICS", 800f, 1, 0.1f);
            Label(look, "icon_star", "QUALITY", 0);
            graphics = UIFactory.Tabs(look, new[] { "AUTO", "HIGH", "LOW" }, i => { GameSettings.Graphics = i; GraphicsQuality.Refresh(); }, 32);
            graphics.Top(Y(0) + 16f, 92f, 0f, 30f, 0.42f, 1f);
            UIFactory.Note("Hint", Root, "Auto picks the best picture your phone can show smoothly.", 28, TextAnchor.MiddleCenter).Fit().Top(1078f, 44f, 40f, 40f);
            UIFactory.Note("Version", Root, "Sniper Duel " + Application.version, 26, TextAnchor.MiddleCenter, UIFactory.Alpha(UIFactory.Muted, 0.6f)).Bottom(24f, 36f, 40f, 40f);

            // Development builds only: which server to use.
            if (!Shell.OnlineEnabled || (!Debug.isDebugBuild && !Application.isEditor)) return;
            var server = UIFactory.Card("Server", Root, UIFactory.Surface).Top(1140f, 290f, UIFactory.Edge, UIFactory.Edge);
            UIFactory.Text("Head", server.transform, "TEST SERVER", 40, TextAnchor.MiddleLeft).Top(20f, 60f, 34f, 20f);
            var host = UIFactory.InputField("Host", server.transform, Shell.Host, "127.0.0.1").Top(88f, 106f, 34f, 34f);
            host.onEndEdit.AddListener(v => { if (v != Shell.Host) { Shell.SetHost(v); Shell.Toast("Server set to " + v); } });
            UIFactory.Note("Hint", server.transform, "On a phone, enter your computer's address on the same Wi-Fi.", 27).Fit().Top(206f, 50f, 36f, 34f);
        }

        static float Y(int row) => 84f + row * RowHeight;

        Transform Group(string title, float y, int rows, float delay)
        {
            var card = Reveal.On(UIFactory.Card(title, Root, UIFactory.Surface), delay).Top(y, Y(rows) + 36f, UIFactory.Edge, UIFactory.Edge);
            UIFactory.Text("Head", card.transform, title, 36, TextAnchor.MiddleLeft, UIFactory.Gold).Top(24f, 50f, 36f, 20f);
            return card.transform;
        }

        static void Label(Transform card, string icon, string text, int row)
        {
            UIFactory.Icon(icon, card, Color.white).Box(0f, 1f, 76f, -Y(row) - RowHeight * 0.5f, 76f, 76f);
            UIFactory.Text(text, card, text, 40, TextAnchor.MiddleLeft).Fit().Top(Y(row), RowHeight, 136f, 0f, 0f, 0.44f);
        }

        static void Row(Transform card, string icon, string text, int row, float value, System.Action<float> changed)
        {
            Label(card, icon, text, row);
            UIFactory.Slider(text + "Slider", card, value, changed).Top(Y(row) + 24f, 80f, 0f, 36f, 0.45f, 1f);
        }

        public override void Refresh()
        {
            graphics.Select(GameSettings.Graphics, false);
            UIFactory.SetLabel(vibration, GameSettings.Vibration ? "ON" : "OFF");
            UIFactory.SetColor(vibration, GameSettings.Vibration ? UIFactory.Friendly : UIFactory.Slate);
        }
    }
}
