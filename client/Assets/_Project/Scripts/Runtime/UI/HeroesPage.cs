using System.Collections.Generic;
using SniperDuel.Content;
using SniperDuel.Gameplay;
using SniperDuel.Meta;
using UnityEngine;
using UnityEngine.UI;

namespace SniperDuel.UI
{
    /// <summary>Choose a hero and what they wear. Whatever is tapped is shown on the hero before it is bought.</summary>
    public sealed class HeroesPage : MenuPage
    {
        sealed class Card { public Button Button; public Image Dim, Lock, Tick, Price; public Color Color; }

        readonly Dictionary<string, Card> heroes = new Dictionary<string, Card>(), outfits = new Dictionary<string, Card>();
        string hero, outfit;
        Text heroName, look, tier;
        Image tierChip;
        Button action;
        Tabs tabs;
        GameObject heroGrid, outfitGrid;

        public override LobbyStage.Shot StageShot => LobbyStage.Shot.Heroes;
        public override string Title => "HEROES";

        protected override void Build()
        {
            var sheet = UIFactory.Panel("Sheet", Root, UIFactory.Night, true).At(0f, 0f, 1f, 0.56f);
            sheet.rectTransform.offsetMin = new Vector2(-20f, -60f);
            sheet.rectTransform.offsetMax = new Vector2(20f, 0f);
            var area = UIFactory.Stretch("Area", Root).At(0f, 0f, 1f, 0.56f);

            var info = UIFactory.Card("Info", area, UIFactory.Surface).Top(-66f, 164f, UIFactory.Edge, UIFactory.Edge);
            heroName = UIFactory.Text("Name", info.transform, "", 58, TextAnchor.MiddleLeft).Fit(30).Top(14f, 74f, 30f, 10f, 0f, 0.4f);
            tierChip = UIFactory.Pill("Tier", info.transform, Color.white).Box(0.4f, 1f, 96f, -52f, 184f, 46f);
            tier = UIFactory.Text("Text", tierChip.transform, "", 25).Fit().Inset(12f, 0f, 14f, 0f);
            look = UIFactory.Note("Look", info.transform, "", 28).Fit(22).Top(90f, 48f, 32f, 8f, 0f, 0.64f);
            action = UIFactory.Button("Action", info.transform, "-", UIFactory.Accent, Act, 44).Top(20f, 118f, 0f, 22f, 0.65f, 1f);

            tabs = UIFactory.Tabs(area, new[] { "HEROES", "OUTFITS" }, _ => ShowTab()).Top(112f, 88f, UIFactory.Edge, UIFactory.Edge);
            var list = UIFactory.Stretch("Lists", area).Inset(0f, 0f, 0f, 208f);
            var grid = UIFactory.ScrollGrid("Heroes", list, 4, new Vector2(245f, 292f));
            heroGrid = grid.parent.gameObject;
            foreach (var h in HeroCatalog.All)
            {
                string id = h.Id;
                var c = heroes[id] = MakeCard(grid, UIFactory.Tier(h.Tier), h.Name, h.Price, h.InGems, () => { hero = id; outfit = Profile.OutfitOf(id); Preview(); });
                var window = c.Button.transform.Find("Window");
                var face = UIFactory.Image("Face", window, Color.white).At(-0.05f, -0.08f, 1.05f, 1.02f);
                face.transform.SetAsFirstSibling();
                face.sprite = HeroLibrary.Portrait(id);
                face.preserveAspect = true;
                face.enabled = face.sprite != null;
            }

            grid = UIFactory.ScrollGrid("Outfits", list, 4, new Vector2(245f, 292f));
            outfitGrid = grid.parent.gameObject;
            foreach (var o in Outfits.All)
            {
                string id = o.Id;
                var tint = id == Outfits.Original ? UIFactory.Slate : o.InGems ? UIFactory.Tier(HeroTier.Legendary) : o.Price > 500 ? UIFactory.Tier(HeroTier.Epic) : UIFactory.Tier(HeroTier.Rare);
                var c = outfits[id] = MakeCard(grid, tint, o.Name, o.Price, o.InGems, () => { outfit = id; Preview(); });
                Clothes(c.Button.transform.Find("Window"), id);
            }
        }

        /// <summary>Jacket and trousers in the colours of the outfit.</summary>
        static void Clothes(Transform window, string id)
        {
            var root = UIFactory.Stretch("Clothes", window).At(0.1f, 0.2f, 0.9f, 0.98f);
            root.SetAsFirstSibling();
            var (top, legs, trim) = id == Outfits.Original ? (UIFactory.Hex("E8EEF8"), UIFactory.Hex("9FB3D1"), UIFactory.Accent) : OutfitPainter.Swatch(id);
            UIFactory.Icon("wear_legs", root, Bright(legs));
            UIFactory.Icon("wear_top", root, Bright(top));
            UIFactory.Icon("wear_trim", root, Bright(trim));
        }

        /// <summary>Very dark cloth would vanish on the card.</summary>
        static Color Bright(Color c)
        {
            float v = Mathf.Max(c.r, Mathf.Max(c.g, c.b));
            return v < 0.28f ? Color.Lerp(c, Color.white, 0.16f) : c;
        }

        static Card MakeCard(Transform grid, Color color, string name, int price, bool gems, System.Action pick)
        {
            var c = new Card { Color = color, Button = UIFactory.CardButton(name, grid, color, pick) };
            var window = UIFactory.Window("Window", c.Button.transform, UIFactory.Alpha(UIFactory.Ink, 0.28f), 1.3f).Inset(10f, 16f, 10f, 10f);
            c.Dim = UIFactory.Image("Dim", window.transform, UIFactory.Alpha(UIFactory.Ink, 0.45f));
            UIFactory.Gradient(UIFactory.Image("Shade", window.transform, Color.white).At(0f, 0f, 1f, 0.42f), UIFactory.Alpha(UIFactory.Ink, 0f), UIFactory.Alpha(UIFactory.Ink, 0.92f));
            UIFactory.Text("Name", window.transform, name.ToUpperInvariant(), 32).Fit().Bottom(6f, 48f, 8f, 8f);
            c.Price = UIFactory.Pill("Price", c.Button.transform, UIFactory.Alpha(UIFactory.Ink, 0.85f)).Top(16f, 50f, 40f, 40f);
            UIFactory.Amount(c.Price.transform, UIFactory.Money(gems), price.ToString(), 32, out _);
            c.Lock = UIFactory.Icon("icon_lock", c.Button.transform, Color.white).Box(1f, 0f, -44f, 86f, 52f, 52f);
            c.Tick = UIFactory.Image("Tick", c.Button.transform, UIFactory.Friendly).Box(1f, 1f, -28f, -28f, 66f, 66f);
            c.Tick.sprite = UIFactory.Sprite("btn_round");
            UIFactory.Icon("icon_check", c.Tick.transform, Color.white).At(0.16f, 0.2f, 0.84f, 0.88f);
            return c;
        }

        protected override void OnOpen()
        {
            hero = Profile.CharacterId;
            outfit = Profile.OutfitOf(hero);
            tabs.Select(0, false);
            ShowTab();
        }

        public void ShowOutfits() { tabs.Select(1); }

        void ShowTab()
        {
            heroGrid.SetActive(tabs.Current == 0);
            outfitGrid.SetActive(tabs.Current == 1);
            if (tabs.Current == 0) outfit = Profile.OutfitOf(hero);
            Preview();
        }

        void Preview()
        {
            // The hero's own rifle paint unless this is the equipped one, so the preview shows what a purchase includes.
            Shell.Stage?.SetHero(hero, hero == Profile.CharacterId ? Profile.SkinId : HeroCatalog.OwnSkin, Profile.WeaponId, outfit, true);
            Refresh();
        }

        void Act()
        {
            var h = HeroCatalog.Get(hero);
            if (tabs.Current == 1 && Profile.OwnsHero(hero))
            {
                var o = Outfits.Get(outfit);
                string id = hero, style = outfit;
                if (Profile.OwnsOutfit(hero, outfit)) Run(Meta.WearOutfit(hero, outfit), $"{h.Name} wears {o.Name}", "ui_reward");
                else Run(BuyAndWear(id, style), o.Name + " unlocked");
            }
            else if (Profile.OwnsHero(h.Id)) Run(Meta.Equip(hero: h.Id), h.Name + " is ready", "ui_reward");
            else Run(Meta.BuyHero(h.Id), h.Name + " joined your crew");
        }

        async System.Threading.Tasks.Task<string> BuyAndWear(string id, string style) => await Meta.BuyOutfit(id, style) ?? await Meta.WearOutfit(id, style);

        public override void Refresh()
        {
            if (hero == null) return;
            var p = Profile;
            var s = HeroCatalog.Get(hero);
            bool own = p.OwnsHero(hero), wardrobe = tabs.Current == 1;
            foreach (var h in HeroCatalog.All) Paint(heroes[h.Id], p.OwnsHero(h.Id), h.Id == p.CharacterId, h.Id == hero);
            foreach (var x in Outfits.All) Paint(outfits[x.Id], p.OwnsOutfit(hero, x.Id), x.Id == p.OutfitOf(hero), x.Id == outfit);

            var o = Outfits.Get(outfit);
            heroName.text = s.Name.ToUpperInvariant();
            tier.text = wardrobe ? o.Name.ToUpperInvariant() : s.Tier.ToString().ToUpperInvariant();
            tierChip.color = wardrobe ? UIFactory.SurfaceHi : UIFactory.Tier(s.Tier);
            look.text = wardrobe ? o.About : s.Look;
            if (!own)
            {
                bool can = (s.InGems ? p.Gems : p.Coins) >= s.Price;
                SetAction(action, "", s.Price, s.InGems, can, UIFactory.Friendly);
            }
            else if (!wardrobe) SetAction(action, hero == p.CharacterId ? "SELECTED" : "SELECT", 0, false, hero != p.CharacterId, UIFactory.Accent);
            else if (p.OwnsOutfit(hero, outfit)) SetAction(action, p.OutfitOf(hero) == outfit ? "WEARING" : "WEAR", 0, false, p.OutfitOf(hero) != outfit, UIFactory.Accent);
            else SetAction(action, "", o.Price, o.InGems, (o.InGems ? p.Gems : p.Coins) >= o.Price, UIFactory.Friendly);
        }

        static void Paint(Card c, bool owned, bool used, bool picked)
        {
            c.Dim.enabled = !owned;
            c.Lock.enabled = !owned;
            c.Price.gameObject.SetActive(!owned);
            c.Tick.gameObject.SetActive(used);
            UIFactory.SetColor(c.Button, picked ? Color.white : c.Color);
        }
    }
}
