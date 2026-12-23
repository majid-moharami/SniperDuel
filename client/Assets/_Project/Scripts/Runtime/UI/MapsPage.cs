using System.Collections.Generic;
using SniperDuel.App;
using SniperDuel.Arena;
using UnityEngine;
using UnityEngine.UI;

namespace SniperDuel.UI
{
    /// <summary>Pick where to fight. New maps open with trophies and stay open.</summary>
    public sealed class MapsPage : MenuPage
    {
        sealed class Card { public Button Button; public Image Dim, Lock, Tick; public Text Need; public GameObject NeedBox; public int At; }

        readonly Dictionary<string, Card> cards = new Dictionary<string, Card>();
        Image randomTick;
        Button random;

        public override string Title => "MAPS";
        public override bool Solid => true;

        /// <summary>Picture of a map that covers its parent, with a dark foot for text.</summary>
        public static void Fill(Transform window, string id)
        {
            var img = UIFactory.Image("Map", window, Color.white);
            img.sprite = LobbyPage.MapPicture(id);
            if (img.sprite == null) { img.color = UIFactory.SurfaceHi; return; }
            var fit = img.gameObject.AddComponent<AspectRatioFitter>();
            fit.aspectMode = AspectRatioFitter.AspectMode.EnvelopeParent;
            fit.aspectRatio = img.sprite.rect.width / img.sprite.rect.height;
        }

        protected override void Build()
        {
            random = UIFactory.CardButton("Random", Root, UIFactory.Surface, () => Pick("")).Top(20f, 132f, UIFactory.Edge, UIFactory.Edge);
            UIFactory.Icon("icon_dice", random.transform, Color.white).Box(0f, 0.5f, 78f, 3f, 88f, 88f);
            UIFactory.Text("Name", random.transform, "SURPRISE ME", 44, TextAnchor.MiddleLeft).Fit().Top(16f, 56f, 146f, 110f);
            UIFactory.Note("About", random.transform, "A different open map every duel", 28).Fit().Top(70f, 40f, 148f, 110f);
            randomTick = Tick(random.transform);

            var area = UIFactory.Stretch("Area", Root).Inset(UIFactory.Edge, 0f, UIFactory.Edge, 160f);
            var grid = UIFactory.ScrollGrid("Maps", area, 1, new Vector2(1010f, 330f), 16f);
            foreach (var m in ArenaLayouts.Infos)
            {
                string id = m.Id;
                var c = cards[id] = new Card { At = m.Trophies, Button = UIFactory.CardButton(id, grid, UIFactory.Surface, () => Pick(id)) };
                var window = UIFactory.Window("Window", c.Button.transform, UIFactory.Night, 1.2f).Inset(10f, 16f, 10f, 10f);
                Fill(window.transform, id);
                c.Dim = UIFactory.Image("Dim", window.transform, UIFactory.Alpha(UIFactory.Night, 0.62f));
                UIFactory.Gradient(UIFactory.Image("Shade", window.transform, Color.white).At(0f, 0f, 1f, 0.55f), UIFactory.Alpha(UIFactory.Ink, 0f), UIFactory.Alpha(UIFactory.Ink, 0.88f));
                UIFactory.Text("Name", window.transform, m.Name.ToUpperInvariant(), 56, TextAnchor.MiddleLeft).Fit().Bottom(50f, 70f, 26f, 26f);
                UIFactory.Note("About", window.transform, m.About, 28, TextAnchor.MiddleLeft, Color.white).Fit().Bottom(14f, 40f, 28f, 26f);
                var need = UIFactory.Pill("Need", window.transform, UIFactory.Alpha(UIFactory.Ink, 0.85f)).Box(0.5f, 0.6f, 0f, 0f, 330f, 84f);
                UIFactory.Icon("icon_lock", need.transform, Color.white).Box(0f, 0.5f, 52f, 2f, 60f, 60f);
                UIFactory.Icon("color_trophy", need.transform, Color.white).Box(0f, 0.5f, 122f, 2f, 60f, 60f);
                c.Need = UIFactory.Text("Text", need.transform, "", 40, TextAnchor.MiddleLeft).Fit().Inset(164f, 0f, 20f, 0f);
                c.NeedBox = need.gameObject;
                c.Tick = Tick(c.Button.transform);
            }
        }

        static Image Tick(Transform card)
        {
            var t = UIFactory.Image("Tick", card, UIFactory.Friendly).Box(1f, 1f, -58f, -58f, 84f, 84f);
            t.sprite = UIFactory.Sprite("btn_round");
            UIFactory.Icon("icon_check", t.transform, Color.white).At(0.16f, 0.2f, 0.84f, 0.88f);
            return t;
        }

        void Pick(string id)
        {
            if (id.Length > 0 && Profile.BestTrophies < cards[id].At) { Sfx.Ui("ui_error"); Shell.Toast($"Opens at {cards[id].At} trophies", true); return; }
            GameSettings.Map = id;
            Meta.FreshMap = null;
            Refresh();
            Shell.Stage?.SetMap(LobbyStage.MapFor(Profile, Meta));
        }

        public override void Refresh()
        {
            int best = Profile.BestTrophies;
            string now = Meta.FreshMap ?? GameSettings.Map;
            foreach (var kv in cards)
            {
                var c = kv.Value;
                bool open = best >= c.At, on = kv.Key == now;
                c.Dim.enabled = !open;
                c.NeedBox.SetActive(!open);
                c.Need.text = $"{Profile.Trophies} / {c.At}";
                c.Tick.gameObject.SetActive(on);
                UIFactory.SetColor(c.Button, on ? UIFactory.Accent : UIFactory.Surface);
            }
            bool any = string.IsNullOrEmpty(now);
            randomTick.gameObject.SetActive(any);
            UIFactory.SetColor(random, any ? UIFactory.Accent : UIFactory.Surface);
        }
    }
}
