using System.Collections.Generic;
using SniperDuel.Meta;
using SniperDuel.Rules;
using UnityEngine;
using UnityEngine.UI;

namespace SniperDuel.UI
{
    public sealed class ArmoryPage : MenuPage
    {
        static readonly string[] Rifles = { "rifle_scout", "rifle_breaker", "rifle_hawk" };

        string weapon, skin;
        readonly Dictionary<string, Image> tabs = new Dictionary<string, Image>();
        readonly Dictionary<string, (Image frame, GameObject locked)> skins = new Dictionary<string, (Image, GameObject)>();
        Text title, about, level, skinName;
        readonly Image[] meters = new Image[4];
        readonly Text[] values = new Text[4];
        Button action, skinAction;

        public override LobbyStage.Shot StageShot => LobbyStage.Shot.Rifle;

        protected override void Build()
        {
            Title("ARMORY");
            for (int i = 0; i < Rifles.Length; i++)
            {
                string id = Rifles[i];
                var tab = UIFactory.Panel(id, Root, UIFactory.Navy, true, true).At(0.03f + i * 0.315f, 0.855f, 0.34f + i * 0.315f, 0.91f);
                var b = tab.gameObject.AddComponent<Button>();
                b.transition = Selectable.Transition.None;
                b.onClick.AddListener(() => { App.Sfx.Ui("ui_click"); weapon = id; Refresh(); });
                UIFactory.Text("Name", tab.transform, WeaponCatalog.Get(id).DisplayName.ToUpperInvariant(), 40);
                tabs[id] = tab;
            }

            var card = UIFactory.Panel("Card", Root, UIFactory.Navy).At(0.03f, 0.3f, 0.97f, 0.575f);
            title = UIFactory.Text("Name", card.transform, "", 52, TextAnchor.MiddleLeft).At(0.04f, 0.8f, 0.5f, 0.99f);
            level = UIFactory.Text("Level", card.transform, "", 34, TextAnchor.MiddleRight, UIFactory.Gold).At(0.5f, 0.8f, 0.96f, 0.99f);
            about = UIFactory.Text("About", card.transform, "", 29, TextAnchor.MiddleLeft, UIFactory.Muted).At(0.04f, 0.68f, 0.96f, 0.81f);
            string[] names = { "DAMAGE", "HEAD SHOT", "COVER HOLE", "SCOPE" };
            for (int i = 0; i < 4; i++)
            {
                float y = 0.55f - i * 0.115f;
                UIFactory.Text(names[i], card.transform, names[i], 28, TextAnchor.MiddleLeft).At(0.04f, y, 0.27f, y + 0.1f);
                meters[i] = UIFactory.Meter("Meter", card.transform, UIFactory.Accent);
                ((RectTransform)meters[i].transform.parent).At(0.28f, y + 0.025f, 0.8f, y + 0.075f);
                values[i] = UIFactory.Text("Value", card.transform, "", 30, TextAnchor.MiddleRight).At(0.8f, y, 0.96f, y + 0.1f);
            }
            action = UIFactory.Button("Action", card.transform, "-", UIFactory.Accent, Act, 40, "icon_coin").At(0.04f, 0.03f, 0.96f, 0.19f);

            var back = UIFactory.Image("SkinBack", Root, new Color(0.04f, 0.065f, 0.12f, 0.9f), true).At(0f, 0f, 1f, 0.285f);
            skinName = UIFactory.Text("SkinName", back.transform, "", 34, TextAnchor.MiddleLeft).At(0.04f, 0.79f, 0.6f, 0.98f);
            skinAction = UIFactory.Button("SkinAction", back.transform, "-", UIFactory.Accent, ActSkin, 34, "icon_coin").At(0.6f, 0.79f, 0.97f, 0.97f);
            var gridArea = UIFactory.Stretch("GridArea", back.transform).At(0f, 0f, 1f, 0.77f);
            var grid = UIFactory.ScrollGrid("Grid", gridArea, 5, new Vector2(196f, 128f), 12f);
            foreach (var h in HeroCatalog.All)
            {
                string id = h.Id;
                var frame = UIFactory.Panel(h.Name, grid, UIFactory.NavyLight, false, true);
                var b = frame.gameObject.AddComponent<Button>();
                b.transition = Selectable.Transition.None;
                b.onClick.AddListener(() => { App.Sfx.Ui("ui_click"); skin = id; Refresh(); });
                var inner = UIFactory.Panel("Inner", frame.transform, UIFactory.NavyLight);
                UIFactory.Fill(inner.rectTransform, 5f);
                UIFactory.Icon("icon_rifle", inner.transform, HeroesPage.TierColor(h.Tier)).At(0.12f, 0.3f, 0.88f, 1f);
                UIFactory.Text("Name", inner.transform, h.Name.ToUpperInvariant(), 25).At(0f, 0.02f, 1f, 0.34f);
                var locked = UIFactory.Icon("icon_lock", inner.transform, new Color(1f, 1f, 1f, 0.75f)).Box(0.86f, 0.8f, 0f, 0f, 34f, 34f).gameObject;
                skins[id] = (frame, locked);
            }
        }

        protected override void OnOpen()
        {
            weapon = Profile.WeaponId;
            skin = HeroCatalog.SkinOwner(Profile.SkinId, Profile.CharacterId).Id;
        }

        void Act()
        {
            var w = WeaponCatalog.Get(weapon);
            if (!Profile.OwnsWeapon(weapon)) Run(BuyAndEquip(), w.DisplayName + " unlocked");
            else if (Profile.WeaponId != weapon) Run(Meta.Equip(weapon: weapon), w.DisplayName + " equipped", "bolt");
            else Run(Meta.UpgradeWeapon(weapon), w.DisplayName + " upgraded");
        }

        async System.Threading.Tasks.Task<string> BuyAndEquip()
        {
            string id = weapon;
            return await Meta.BuyWeapon(id) ?? await Meta.Equip(weapon: id);
        }

        void ActSkin()
        {
            string id = skin;
            if (Profile.OwnsSkin(id)) Run(Meta.Equip(skin: id == Profile.CharacterId ? HeroCatalog.OwnSkin : id), "Rifle skin equipped", "bolt");
            else Run(Meta.BuySkin(id), HeroCatalog.Get(id).Name + " rifle skin unlocked");
        }

        public override void Refresh()
        {
            if (weapon == null) return;
            var p = Profile;
            var w = WeaponCatalog.Get(weapon);
            int lv = p.WeaponLevel(weapon);
            bool own = p.OwnsWeapon(weapon), equipped = p.WeaponId == weapon, max = lv >= WeaponCatalog.MaxUpgradeLevel;
            foreach (var t in tabs) t.Value.color = t.Key == weapon ? UIFactory.Accent : t.Key == p.WeaponId ? UIFactory.Slate : UIFactory.Navy;
            title.text = w.DisplayName.ToUpperInvariant();
            level.text = own ? $"LEVEL {lv + 1} / {WeaponCatalog.MaxUpgradeLevel + 1}" : "LOCKED";
            about.text = Shell.Content.GetWeapon(weapon).description;
            int dmg = w.DamageAt(lv);
            Meter(0, dmg / 60f, dmg.ToString());
            Meter(1, dmg * w.HeadshotMultiplier / 110f, Mathf.RoundToInt(dmg * w.HeadshotMultiplier).ToString());
            Meter(2, w.HoleRadiusAt(lv) / 0.55f, Mathf.RoundToInt(w.HoleRadiusAt(lv) * 200f) + " cm");
            Meter(3, 9f / w.ScopeFov, (42f / w.ScopeFov).ToString("0.0", System.Globalization.CultureInfo.InvariantCulture) + "x");

            int price = !own ? w.Price : equipped && !max ? Economy.UpgradeCost(p, weapon) : 0;
            Button(action, !own ? $"BUY   {price}" : !equipped ? "EQUIP" : max ? "MAX LEVEL" : $"UPGRADE   {price}", price > 0, false, !(own && equipped && max) && p.Coins >= price);

            var s = HeroCatalog.Get(skin);
            bool ownSkin = p.OwnsSkin(skin), usesSkin = HeroCatalog.SkinOwner(p.SkinId, p.CharacterId).Id == skin;
            skinName.text = $"RIFLE SKIN: {s.Name.ToUpperInvariant()}";
            Button(skinAction, usesSkin ? "EQUIPPED" : ownSkin ? "EQUIP" : s.SkinPrice.ToString(), !ownSkin, s.SkinInGems, !usesSkin && (ownSkin || (s.SkinInGems ? p.Gems : p.Coins) >= s.SkinPrice));
            foreach (var kv in skins)
            {
                kv.Value.frame.color = kv.Key == skin ? Color.white : UIFactory.NavyLight;
                kv.Value.locked.SetActive(!p.OwnsSkin(kv.Key));
            }
            Shell.Stage?.SetRifle(skin, p.CharacterId);
            Shell.Stage?.Show(LobbyStage.Shot.Rifle);
        }

        void Meter(int i, float t, string value)
        {
            UIFactory.SetFill(meters[i], t);
            values[i].text = value;
        }

        static void Button(Button b, string label, bool showIcon, bool gems, bool enabled)
        {
            UIFactory.SetLabel(b, label);
            var icon = b.transform.GetChild(0).GetComponent<Image>();
            icon.enabled = showIcon;
            icon.sprite = UIFactory.Sprite(gems ? "icon_gem" : "icon_coin");
            b.interactable = enabled;
        }
    }
}
