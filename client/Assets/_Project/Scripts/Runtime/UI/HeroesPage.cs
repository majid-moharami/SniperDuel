using System.Collections.Generic;
using System.Threading.Tasks;
using SniperDuel.Content;
using SniperDuel.Gameplay;
using SniperDuel.Meta;
using UnityEngine;
using UnityEngine.UI;

namespace SniperDuel.UI
{
    /// <summary>
    /// Choose a hero, an outfit and single pieces of gear. Things you own are put on with one tap. Anything else is tried
    /// on first, with the price on the button.
    /// </summary>
    public sealed class HeroesPage : MenuPage
    {
        const int HeroTab = 0, OutfitTab = 1, GearTab = 2;
        const string AsOutfit = "";

        sealed class Card { public Button Button; public Image Dim, Lock, Tick, Price; public RawImage Picture; public Color Color; }

        readonly Dictionary<string, Card> heroes = new Dictionary<string, Card>(), outfits = new Dictionary<string, Card>();
        readonly Dictionary<string, Card>[] gear = new Dictionary<string, Card>[GearCatalog.Slots];
        readonly RectTransform[] gearGrids = new RectTransform[GearCatalog.Slots];
        RectTransform heroGrid, outfitGrid;
        string hero, outfit, item;
        Text heroName, look, tier;
        Image tierChip;
        Button action;
        Tabs tabs, slots;

        int Slot => slots.Current;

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
            tierChip = UIFactory.Pill("Tier", info.transform, Color.white).Box(0.4f, 1f, 104f, -52f, 204f, 46f);
            tier = UIFactory.Text("Text", tierChip.transform, "", 25).Fit().Inset(12f, 0f, 14f, 0f);
            look = UIFactory.Note("Look", info.transform, "", 28).Fit(20).Top(90f, 48f, 32f, 8f, 0f, 0.64f);
            action = UIFactory.Button("Action", info.transform, "-", UIFactory.Accent, Act, 44).Top(20f, 118f, 0f, 22f, 0.65f, 1f);

            tabs = UIFactory.Tabs(area, new[] { "HEROES", "OUTFITS", "GEAR" }, _ => ShowTab()).Top(112f, 88f, UIFactory.Edge, UIFactory.Edge);
            var list = UIFactory.Stretch("Lists", area).Inset(0f, 0f, 0f, 208f);
            heroGrid = UIFactory.ScrollGrid("Heroes", list, 4, new Vector2(245f, 292f));
            foreach (var h in HeroCatalog.All)
            {
                string id = h.Id;
                var c = heroes[id] = MakeCard(heroGrid, UIFactory.Tier(h.Tier), h.Name, h.Price, h.InGems, () => PickHero(id), false);
                var face = UIFactory.Image("Face", c.Button.transform.Find("Window"), Color.white).At(-0.05f, -0.08f, 1.05f, 1.02f);
                face.transform.SetAsFirstSibling();
                face.sprite = HeroLibrary.Portrait(id);
                face.preserveAspect = true;
                face.enabled = face.sprite != null;
            }

            outfitGrid = UIFactory.ScrollGrid("Outfits", list, 4, new Vector2(245f, 292f));
            foreach (var o in Outfits.All)
            {
                string id = o.Id;
                outfits[id] = MakeCard(outfitGrid, Worth(o.Price, o.InGems, 500, 900), o.Name, o.Price, o.InGems, () => PickOutfit(id), true);
            }

            slots = UIFactory.Tabs(area, new[] { "HEAD", "VEST", "PACK", "BOOTS" }, _ => ShowTab(), 28).Top(212f, 76f, UIFactory.Edge, UIFactory.Edge);
            for (int i = 0; i < GearCatalog.Slots; i++)
            {
                gear[i] = new Dictionary<string, Card>();
                gearGrids[i] = UIFactory.ScrollGrid("Gear" + (GearSlot)i, UIFactory.Stretch("Slot", list).Inset(0f, 0f, 0f, 92f), 4, new Vector2(245f, 262f));
                Plain(i, AsOutfit, "Standard", "icon_shirt");
                if (i != (int)GearSlot.Boots) Plain(i, GearCatalog.None, "Nothing", "icon_close");
                foreach (var g in GearCatalog.All)
                {
                    if ((int)g.Slot != i) continue;
                    string id = g.Id;
                    var c = gear[i][id] = MakeCard(gearGrids[i], Worth(g.Price, g.InGems, 400, 700), g.Name, g.Price, g.InGems, () => PickGear(id), true);
                    c.Picture.At(0.06f, 0.2f, 0.94f, 0.98f);
                }
            }
        }

        void Plain(int slot, string id, string name, string icon)
        {
            var c = gear[slot][id] = MakeCard(gearGrids[slot], UIFactory.Slate, name, 0, false, () => PickGear(id), false);
            var i = UIFactory.Icon(icon, c.Button.transform.Find("Window"), UIFactory.Alpha(Color.white, 0.85f)).At(0.26f, 0.32f, 0.74f, 0.88f);
            i.preserveAspect = true;
        }

        static Color Worth(int price, bool gems, int rare, int epic) =>
            UIFactory.Tier(gems ? HeroTier.Legendary : price >= epic ? HeroTier.Epic : price >= rare ? HeroTier.Rare : price > 0 ? HeroTier.Common : HeroTier.Starter);

        static Card MakeCard(Transform grid, Color color, string name, int price, bool gems, System.Action pick, bool picture)
        {
            var c = new Card { Color = color, Button = UIFactory.CardButton(name, grid, color, pick) };
            var window = UIFactory.Window("Window", c.Button.transform, picture ? UIFactory.Hex("5B7FB4") : UIFactory.Alpha(UIFactory.Ink, 0.28f), 1.3f).Inset(10f, 16f, 10f, 10f);
            if (picture)
            {
                UIFactory.Image("Light", window.transform, new Color(1f, 1f, 1f, 0.55f)).Box(0.5f, 0.62f, 0f, 0f, 330f, 330f).sprite = UIFactory.Sprite("glow");
                c.Picture = UIFactory.Stretch("Picture", window.transform).gameObject.AddComponent<RawImage>();
                c.Picture.raycastTarget = false;
                c.Picture.enabled = false;
                var fit = c.Picture.gameObject.AddComponent<PictureFit>();
                fit.enabled = true;
            }
            c.Dim = UIFactory.Image("Dim", window.transform, UIFactory.Alpha(UIFactory.Ink, picture ? 0.22f : 0.45f));
            UIFactory.Gradient(UIFactory.Image("Shade", window.transform, Color.white).At(0f, 0f, 1f, 0.42f), UIFactory.Alpha(UIFactory.Ink, 0f), UIFactory.Alpha(UIFactory.Ink, 0.92f));
            UIFactory.Text("Name", window.transform, name.ToUpperInvariant(), 30).Fit(16).Bottom(6f, 48f, 8f, 8f);
            c.Price = UIFactory.Pill("Price", c.Button.transform, UIFactory.Alpha(UIFactory.Ink, 0.85f)).Top(14f, 46f, 14f, 84f);
            UIFactory.Amount(c.Price.transform, UIFactory.Money(gems), price.ToString(), 28, out _);
            c.Lock = UIFactory.Icon("icon_lock", c.Button.transform, Color.white).Box(1f, 1f, -44f, -38f, 44f, 44f);
            c.Tick = UIFactory.Image("Tick", c.Button.transform, UIFactory.Friendly).Box(1f, 1f, -28f, -28f, 66f, 66f);
            c.Tick.sprite = UIFactory.Sprite("btn_round");
            UIFactory.Icon("icon_check", c.Tick.transform, Color.white).At(0.16f, 0.2f, 0.84f, 0.88f);
            return c;
        }

        protected override void OnOpen()
        {
            // The tab from last time stays open.
            hero = Profile.CharacterId;
            outfit = Profile.OutfitOf(hero);
            ShowTab();
        }

        public void ShowOutfits() => tabs.Select(OutfitTab);
        public void ShowGear(GearSlot slot) { slots.Select((int)slot, false); tabs.Select(GearTab); }

        void ShowTab()
        {
            int tab = tabs.Current;
            heroGrid.parent.gameObject.SetActive(tab == HeroTab);
            outfitGrid.parent.gameObject.SetActive(tab == OutfitTab);
            slots.gameObject.SetActive(tab == GearTab);
            for (int i = 0; i < gearGrids.Length; i++) gearGrids[i].parent.gameObject.SetActive(tab == GearTab && i == Slot);
            outfit = Profile.OutfitOf(hero);
            item = GearCatalog.Split(Profile.GearOf(hero))[Slot];
            Preview();
            // Close to the part being chosen, packs from behind.
            Shell.Stage?.Focus(tab != GearTab ? LobbyStage.Shot.Heroes : Slot switch { 0 => LobbyStage.Shot.Head, 1 => LobbyStage.Shot.Chest, 2 => LobbyStage.Shot.Back, _ => LobbyStage.Shot.Feet });
            var used = tab == HeroTab ? heroes[hero] : tab == OutfitTab ? outfits[outfit] : gear[Slot][item];
            UIFactory.ScrollTo((RectTransform)used.Button.transform);
        }

        // ---- picking

        void PickHero(string id)
        {
            hero = id;
            outfit = Profile.OutfitOf(id);
            Preview();
            if (Profile.OwnsHero(id) && id != Profile.CharacterId) Run(Meta.Equip(hero: id), null, null);
        }

        void PickOutfit(string id)
        {
            outfit = id;
            Preview();
            if (Profile.OwnsHero(hero) && Profile.OwnsOutfit(hero, id) && Profile.OutfitOf(hero) != id) Run(Meta.WearOutfit(hero, id), null, null);
        }

        void PickGear(string id)
        {
            item = id;
            Preview();
            bool own = id == AsOutfit || id == GearCatalog.None || Profile.OwnsGear(id);
            if (own && Profile.OwnsHero(hero) && Worn() != Profile.GearOf(hero)) Run(Meta.WearGear(hero, Worn()), null, null);
        }

        /// <summary>What the hero wears with the piece that was tapped.</summary>
        string Worn()
        {
            var parts = GearCatalog.Split(Profile.GearOf(hero));
            parts[Slot] = item;
            return GearCatalog.Join(parts);
        }

        void Preview()
        {
            // An outfit is put on complete; pieces chosen by hand belong to what is worn now.
            string worn = tabs.Current == GearTab ? Worn() : outfit == Profile.OutfitOf(hero) ? Profile.GearOf(hero) : "";
            // The hero's own rifle paint unless this is the equipped one, so the preview shows what a purchase includes.
            Shell.Stage?.SetHero(hero, hero == Profile.CharacterId ? Profile.SkinId : HeroCatalog.OwnSkin, Profile.WeaponId, outfit, worn, tabs.Current != GearTab);
            Refresh();
        }

        void Act()
        {
            var h = HeroCatalog.Get(hero);
            string id = hero;
            if (!Profile.OwnsHero(id)) Run(Then(Meta.BuyHero(id), () => Meta.Equip(hero: id)), h.Name + " joined your crew");
            else if (tabs.Current == OutfitTab)
            {
                string style = outfit;
                Run(Then(Meta.BuyOutfit(id, style), () => Meta.WearOutfit(id, style)), Outfits.Get(style).Name + " unlocked");
            }
            else if (tabs.Current == GearTab && GearCatalog.Get(item) != null)
            {
                string worn = Worn();
                Run(Then(Meta.BuyGear(item), () => Meta.WearGear(id, worn)), GearCatalog.Get(item).Name + " unlocked");
            }
        }

        static async Task<string> Then(Task<string> buy, System.Func<Task<string>> use) => await buy ?? await use();

        public override void Refresh()
        {
            if (hero == null) return;
            var p = Profile;
            var s = HeroCatalog.Get(hero);
            var o = Outfits.Get(outfit);
            string worn = GearCatalog.Split(p.GearOf(hero))[Slot];
            foreach (var h in HeroCatalog.All) Paint(heroes[h.Id], p.OwnsHero(h.Id), h.Id == p.CharacterId, h.Id == hero);
            foreach (var x in Outfits.All) Paint(outfits[x.Id], p.OwnsOutfit(hero, x.Id), x.Id == p.OutfitOf(hero), x.Id == outfit);
            foreach (var kv in gear[Slot]) Paint(kv.Value, GearCatalog.Get(kv.Key) == null || p.OwnsGear(kv.Key), kv.Key == worn, kv.Key == item);
            if (tabs.Current == OutfitTab) foreach (var kv in outfits) Shell.Thumbs.Outfit(kv.Value.Picture, hero, kv.Key);
            if (tabs.Current == GearTab) foreach (var kv in gear[Slot]) if (kv.Value.Picture != null) Shell.Thumbs.Gear(kv.Value.Picture, kv.Key);

            heroName.text = s.Name.ToUpperInvariant();
            tierChip.color = tabs.Current == HeroTab ? UIFactory.Tier(s.Tier) : UIFactory.SurfaceHi;
            int price = 0;
            bool gems = false;
            if (!p.OwnsHero(hero))
            {
                (tier.text, look.text, price, gems) = (s.Tier.ToString().ToUpperInvariant(), s.Look, s.Price, s.InGems);
                if (tabs.Current != HeroTab) look.text = $"Unlock {s.Name} first to dress them.";
            }
            else if (tabs.Current == HeroTab) (tier.text, look.text) = (s.Tier.ToString().ToUpperInvariant(), s.Look);
            else if (tabs.Current == OutfitTab)
            {
                (tier.text, look.text) = (o.Name.ToUpperInvariant(), o.About);
                if (!p.OwnsOutfit(hero, outfit)) (price, gems) = (o.Price, o.InGems);
            }
            else
            {
                var g = GearCatalog.Get(item);
                tier.text = g != null ? g.Name.ToUpperInvariant() : item == AsOutfit ? "STANDARD" : "NOTHING";
                look.text = g != null ? g.About : item == AsOutfit ? $"The usual gear for {(o.Id == Outfits.Original ? "this hero" : o.Name)}." : "Leave this place empty.";
                if (g != null && !p.OwnsGear(item)) (price, gems) = (g.Price, g.InGems);
            }

            if (price == 0) { SetAction(action, tabs.Current == HeroTab ? "SELECTED" : "WEARING", 0, false, false, UIFactory.Accent); return; }
            int missing = price - (gems ? p.Gems : p.Coins);
            SetAction(action, "", price, gems, missing <= 0, UIFactory.Friendly);
            if (missing > 0) look.text = $"You need {missing} more {(gems ? "gems" : "coins")}. Duels and missions pay them.";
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

    /// <summary>Shows a picture whole, in its own proportions, standing on the lower edge of the card.</summary>
    [RequireComponent(typeof(RawImage))]
    public sealed class PictureFit : MonoBehaviour
    {
        Texture shown;
        Vector2 size;

        void LateUpdate()
        {
            var img = GetComponent<RawImage>();
            var rt = img.rectTransform;
            var parent = ((RectTransform)rt.parent).rect.size;
            if (img.texture == null || img.texture == shown && size == parent) return;
            shown = img.texture;
            size = parent;
            Vector2 room = new Vector2(parent.x * (rt.anchorMax.x - rt.anchorMin.x), parent.y * (rt.anchorMax.y - rt.anchorMin.y));
            if (room.x <= 0f || room.y <= 0f) return;
            // Cut the sides or the foot of the picture, never squeeze it.
            float want = room.x / room.y, have = shown.width / (float)shown.height;
            if (have > want) img.uvRect = new Rect(0.5f - want / have * 0.5f, 0f, want / have, 1f);
            else img.uvRect = new Rect(0f, 1f - have / want, 1f, have / want);
        }
    }
}
