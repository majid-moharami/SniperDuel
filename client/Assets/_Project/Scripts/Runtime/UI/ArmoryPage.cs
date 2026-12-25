using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using SniperDuel.Meta;
using SniperDuel.Rules;
using UnityEngine;
using UnityEngine.UI;

namespace SniperDuel.UI
{
    /// <summary>Six rifles with their numbers, upgrades, and the paint they wear.</summary>
    public sealed class ArmoryPage : MenuPage
    {
        sealed class Cell { public Button Button; public RawImage Picture; public Image Lock, Tick; public GameObject Price; public Color Color; public Text Level; }

        string weapon, skin;
        readonly Dictionary<string, Cell> rifles = new Dictionary<string, Cell>(), paints = new Dictionary<string, Cell>();
        Text title, about, level;
        readonly Image[] meters = new Image[6], gains = new Image[6];
        readonly Text[] values = new Text[6];
        readonly Image[] pips = new Image[WeaponCatalog.MaxUpgradeLevel + 1];
        Button action;
        Tabs tabs;
        GameObject rifleGrid, paintGrid;

        public override LobbyStage.Shot StageShot => LobbyStage.Shot.Rifle;
        public override string Title => "ARMORY";

        protected override void Build()
        {
            var sheet = UIFactory.Panel("Sheet", Root, UIFactory.Night, true).At(0f, 0f, 1f, 0.7f);
            sheet.rectTransform.offsetMin = new Vector2(-20f, -60f);
            sheet.rectTransform.offsetMax = new Vector2(20f, 0f);
            var area = UIFactory.Stretch("Area", Root).At(0f, 0f, 1f, 0.7f);

            var card = UIFactory.Card("Info", area, UIFactory.Surface).Top(-60f, 436f, UIFactory.Edge, UIFactory.Edge);
            title = UIFactory.Text("Name", card.transform, "", 60, TextAnchor.MiddleLeft).Fit(30).Top(14f, 72f, 30f, 0f, 0f, 0.5f);
            level = UIFactory.Text("Level", card.transform, "", 28, TextAnchor.MiddleRight, UIFactory.Gold).Fit().Top(16f, 40f, 0f, 32f, 0.5f, 1f);
            for (int i = 0; i < pips.Length; i++) pips[i] = UIFactory.Pill("Pip", card.transform, UIFactory.Ink).Box(1f, 1f, -58f - (pips.Length - 1 - i) * 54f, -70f, 46f, 18f);
            about = UIFactory.Note("About", card.transform, "", 28).Fit(22).Top(86f, 42f, 32f, 30f);
            string[] names = { "DAMAGE", "HEAD SHOT", "BULLETS", "PIERCE", "HOLE", "SCOPE" };
            for (int i = 0; i < names.Length; i++)
            {
                float x0 = i % 2 == 0 ? 0f : 0.5f, y = 138f + i / 2 * 56f;
                UIFactory.Note(names[i], card.transform, names[i], 25, TextAnchor.MiddleLeft, Color.white).Top(y, 44f, i % 2 == 0 ? 32f : 14f, 0f, x0, x0 + 0.5f);
                gains[i] = UIFactory.Meter("Meter", card.transform, UIFactory.Friendly);
                UIFactory.Track(gains[i]).Top(y + 8f, 28f, i % 2 == 0 ? 190f : 172f, i % 2 == 0 ? 104f : 118f, x0, x0 + 0.5f);
                meters[i] = UIFactory.Pill("Now", UIFactory.Track(gains[i]), UIFactory.Accent, true);
                values[i] = UIFactory.Text("Value", card.transform, "", 30, TextAnchor.MiddleRight).Fit().Top(y, 44f, 0f, i % 2 == 0 ? 14f : 30f, x0 + 0.38f, x0 + 0.5f);
            }
            action = UIFactory.Button("Action", card.transform, "-", UIFactory.Accent, Act, 44).Bottom(22f, 102f, 200f, 200f);

            tabs = UIFactory.Tabs(area, new[] { "RIFLES", "PAINT" }, _ => ShowTab()).Top(390f, 88f, UIFactory.Edge, UIFactory.Edge);
            var lists = UIFactory.Stretch("Lists", area).Inset(0f, 0f, 0f, 486f);
            var grid = UIFactory.ScrollGrid("Rifles", lists, 3, new Vector2(332f, 226f));
            rifleGrid = grid.parent.gameObject;
            foreach (var w in WeaponCatalog.All.Values.OrderBy(w => w.OpenLevel))
            {
                string id = w.Id;
                rifles[id] = MakeCell(grid, UIFactory.Surface, w.DisplayName, w.Price, false, () =>
                {
                    weapon = id;
                    Refresh();
                    if (Profile.OwnsWeapon(id) && Profile.WeaponId != id) Run(Meta.Equip(weapon: id), null, "ui_equip"); // one tap takes it along
                });
            }
            grid = UIFactory.ScrollGrid("Paints", lists, 3, new Vector2(332f, 226f));
            paintGrid = grid.parent.gameObject;
            foreach (var h in HeroCatalog.All)
            {
                string id = h.Id;
                paints[id] = MakeCell(grid, UIFactory.Tier(h.Tier), h.Name, h.SkinPrice, h.SkinInGems, () =>
                {
                    skin = id;
                    Refresh();
                    if (Profile.OwnsSkin(id) && HeroCatalog.SkinOwner(Profile.SkinId, Profile.CharacterId).Id != id) Run(Meta.Equip(skin: id == Profile.CharacterId ? HeroCatalog.OwnSkin : id), null, "ui_equip");
                });
            }
        }

        static Cell MakeCell(Transform grid, Color color, string name, int price, bool gems, System.Action pick)
        {
            var c = new Cell { Color = color, Button = UIFactory.CardButton(name, grid, color, pick) };
            var well = UIFactory.Window("Well", c.Button.transform, UIFactory.Alpha(UIFactory.Hex("A9CBFF"), 0.34f)).Inset(10f, 62f, 10f, 10f);
            UIFactory.Image("Light", well.transform, new Color(1f, 1f, 1f, 0.5f)).Box(0.5f, 0.5f, 0f, 0f, 420f, 260f).sprite = UIFactory.Sprite("glow");
            c.Picture = UIFactory.Stretch("Picture", c.Button.transform).gameObject.AddComponent<RawImage>().Box(0.5f, 1f, 0f, -84f, 300f, 137f);
            c.Picture.raycastTarget = false;
            UIFactory.Text("Name", c.Button.transform, name.ToUpperInvariant(), 32, TextAnchor.MiddleLeft).Fit().Bottom(14f, 48f, 22f, 0f, 0f, 0.56f);
            var tag = UIFactory.Stretch("Price", c.Button.transform).Bottom(14f, 48f, 0f, 14f, 0.52f, 1f);
            UIFactory.Amount(tag, UIFactory.Money(gems), price.ToString(), 28, out _);
            c.Price = tag.gameObject;
            c.Level = UIFactory.Text("Level", c.Button.transform, "", 28, TextAnchor.MiddleRight, UIFactory.Muted).Fit(18).Bottom(14f, 48f, 0f, 20f, 0.52f, 1f);
            c.Level.enabled = false;
            c.Lock = UIFactory.Icon("icon_lock", c.Button.transform, Color.white).Box(0f, 1f, 42f, -42f, 50f, 50f);
            c.Tick = UIFactory.Image("Tick", c.Button.transform, UIFactory.Friendly).Box(1f, 1f, -30f, -30f, 62f, 62f);
            c.Tick.sprite = UIFactory.Sprite("btn_round");
            UIFactory.Icon("icon_check", c.Tick.transform, Color.white).At(0.16f, 0.2f, 0.84f, 0.88f);
            return c;
        }

        protected override void OnOpen()
        {
            weapon = Profile.WeaponId;
            skin = HeroCatalog.SkinOwner(Profile.SkinId, Profile.CharacterId).Id;
            ShowTab(); // the tab from last time stays open
            UIFactory.ScrollTo((RectTransform)(tabs.Current == 0 ? rifles[weapon] : paints[skin]).Button.transform);
        }

        void ShowTab()
        {
            rifleGrid.SetActive(tabs.Current == 0);
            paintGrid.SetActive(tabs.Current == 1);
            if (tabs.Current == 0) skin = HeroCatalog.SkinOwner(Profile.SkinId, Profile.CharacterId).Id;
            Refresh();
        }

        void Act()
        {
            if (tabs.Current == 1) { ActPaint(); return; }
            var w = WeaponCatalog.Get(weapon);
            if (!Profile.OwnsWeapon(weapon)) Run(BuyAndEquip(), w.DisplayName + " unlocked");
            else if (Profile.WeaponId != weapon) Run(Meta.Equip(weapon: weapon), w.DisplayName + " equipped", "ui_equip");
            else Run(Meta.UpgradeWeapon(weapon), w.DisplayName + " upgraded");
        }

        async System.Threading.Tasks.Task<string> BuyAndEquip()
        {
            string id = weapon;
            return await Meta.BuyWeapon(id) ?? await Meta.Equip(weapon: id);
        }

        void ActPaint()
        {
            string id = skin, use = id == Profile.CharacterId ? HeroCatalog.OwnSkin : id;
            if (Profile.OwnsSkin(id)) Run(Meta.Equip(skin: use), "Paint changed", "ui_equip");
            else Run(BuyAndPaint(id, use), HeroCatalog.Get(id).Name + " paint unlocked");
        }

        async System.Threading.Tasks.Task<string> BuyAndPaint(string id, string use) => await Meta.BuySkin(id) ?? await Meta.Equip(skin: use);

        public override void Refresh()
        {
            if (weapon == null) return;
            var p = Profile;
            var w = WeaponCatalog.Get(weapon);
            int lv = p.WeaponLevel(weapon);
            bool own = p.OwnsWeapon(weapon), equipped = p.WeaponId == weapon, max = lv >= WeaponCatalog.MaxUpgradeLevel, painting = tabs.Current == 1;
            var s = HeroCatalog.Get(skin);
            title.text = w.DisplayName.ToUpperInvariant();
            level.text = !own ? "LOCKED" : max ? "MAX LEVEL" : "LEVEL " + (lv + 1);
            for (int i = 0; i < pips.Length; i++) pips[i].color = own && i <= lv ? UIFactory.Gold : UIFactory.Ink;
            about.text = painting ? $"Paint: {s.Name}. {s.Look}" : Shell.Content.GetWeapon(weapon).description;
            // Green shows what the next upgrade adds.
            int up = own && equipped && !max && !painting ? lv + 1 : lv;
            var inv = CultureInfo.InvariantCulture;
            Stat(0, w.DamageAt(lv) / 80f, w.DamageAt(up) / 80f, w.DamageAt(lv).ToString());
            Stat(1, w.DamageAt(lv) * w.HeadshotMultiplier / 140f, w.DamageAt(up) * w.HeadshotMultiplier / 140f, Mathf.RoundToInt(w.DamageAt(lv) * w.HeadshotMultiplier).ToString());
            Stat(2, w.Shots / 5f, w.Shots / 5f, w.Shots.ToString());
            Stat(3, w.PierceKeep, w.PierceKeep, Mathf.RoundToInt(w.PierceKeep * 100f) + "%");
            Stat(4, w.HoleRadiusAt(lv) / 0.55f, w.HoleRadiusAt(up) / 0.55f, Mathf.RoundToInt(w.HoleRadiusAt(lv) * 200f) + "cm");
            Stat(5, 9f / w.ScopeFov, 9f / w.ScopeFov, (42f / w.ScopeFov).ToString("0.0", inv) + "x");

            string used = HeroCatalog.SkinOwner(p.SkinId, p.CharacterId).Id;
            if (painting)
            {
                bool have = p.OwnsSkin(skin);
                if (have) SetAction(action, skin == used ? "IN USE" : "USE PAINT", 0, false, skin != used, UIFactory.Accent);
                else SetAction(action, "BUY", s.SkinPrice, s.SkinInGems, (s.SkinInGems ? p.Gems : p.Coins) >= s.SkinPrice, UIFactory.Friendly);
            }
            else if (!own && p.Level < w.OpenLevel) SetAction(action, "OPENS AT LEVEL " + w.OpenLevel, 0, false, false, UIFactory.Slate);
            else if (!own) SetAction(action, "BUY", w.Price, false, p.Coins >= w.Price, UIFactory.Friendly);
            else if (!equipped) SetAction(action, "EQUIP", 0, false, true, UIFactory.Accent);
            else if (max) SetAction(action, "MAX LEVEL", 0, false, false, UIFactory.Accent);
            else SetAction(action, "UPGRADE", Economy.UpgradeCost(p, weapon), false, p.Coins >= Economy.UpgradeCost(p, weapon), UIFactory.Friendly);

            foreach (var kv in rifles)
            {
                int opens = WeaponCatalog.Get(kv.Key).OpenLevel;
                bool closed = !p.OwnsWeapon(kv.Key) && p.Level < opens;
                Paint(kv.Value, p.OwnsWeapon(kv.Key), kv.Key == p.WeaponId, kv.Key == weapon);
                kv.Value.Level.enabled = closed;
                kv.Value.Level.text = "LEVEL " + opens;
                if (closed) kv.Value.Price.SetActive(false);
                kv.Value.Lock.enabled = closed;
            }
            foreach (var kv in paints) Paint(kv.Value, p.OwnsSkin(kv.Key), kv.Key == used, kv.Key == skin);
            if (rifleGrid.activeSelf) foreach (var kv in rifles) Shell.Thumbs.Rifle(kv.Value.Picture, kv.Key, used, p.CharacterId);
            else foreach (var kv in paints) Shell.Thumbs.Rifle(kv.Value.Picture, weapon, kv.Key, kv.Key);
            Shell.Stage?.SetRifle(weapon, skin, p.CharacterId);
        }

        static void Paint(Cell c, bool owned, bool used, bool picked)
        {
            c.Lock.enabled = !owned;
            c.Price.SetActive(!owned);
            c.Tick.gameObject.SetActive(used);
            c.Picture.color = owned ? Color.white : new Color(0.72f, 0.76f, 0.84f);
            UIFactory.SetColor(c.Button, picked ? UIFactory.Accent : c.Color);
        }

        void Stat(int i, float now, float then, string value)
        {
            UIFactory.SetFill(gains[i], then > now + 0.001f ? then : 0f);
            UIFactory.SetFill(meters[i], now);
            values[i].text = value;
        }
    }
}
