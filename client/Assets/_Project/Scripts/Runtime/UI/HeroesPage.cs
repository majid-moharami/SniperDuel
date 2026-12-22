using System.Collections.Generic;
using SniperDuel.Content;
using SniperDuel.Meta;
using UnityEngine;
using UnityEngine.UI;

namespace SniperDuel.UI
{
    public sealed class HeroesPage : MenuPage
    {
        sealed class Card { public Image Frame, Lock, Tick, Price; public Text Cost; }

        readonly Dictionary<string, Card> cards = new Dictionary<string, Card>();
        string selected;
        Text heroName, look, tier;
        Button action;
        Image actionIcon;

        public override LobbyStage.Shot StageShot => LobbyStage.Shot.Heroes;

        public static Color TierColor(HeroTier t) => t switch
        {
            HeroTier.Common => new Color(0.45f, 0.62f, 0.8f),
            HeroTier.Rare => new Color(0.2f, 0.6f, 1f),
            HeroTier.Epic => new Color(0.7f, 0.35f, 1f),
            HeroTier.Legendary => new Color(1f, 0.7f, 0.15f),
            _ => new Color(0.4f, 0.7f, 0.5f),
        };

        protected override void Build()
        {
            Title("HEROES");
            var info = UIFactory.Panel("Info", Root, UIFactory.Navy, true).At(0.03f, 0.435f, 0.62f, 0.53f);
            heroName = UIFactory.Text("Name", info.transform, "", 56, TextAnchor.MiddleLeft).At(0.09f, 0.45f, 0.65f, 1f);
            tier = UIFactory.Text("Tier", info.transform, "", 28, TextAnchor.MiddleRight).At(0.6f, 0.5f, 0.9f, 0.95f);
            look = UIFactory.Text("Look", info.transform, "", 27, TextAnchor.MiddleLeft, UIFactory.Muted).At(0.09f, 0.06f, 0.93f, 0.48f);
            action = UIFactory.Button("Action", Root, "-", UIFactory.Accent, Act, 46, "icon_coin").At(0.61f, 0.435f, 0.97f, 0.53f);
            actionIcon = action.transform.Find("icon_coin").GetComponent<Image>();

            var back = UIFactory.Image("GridBack", Root, new Color(0.04f, 0.065f, 0.12f, 0.9f), true).At(0f, 0f, 1f, 0.42f);
            var grid = UIFactory.ScrollGrid("Grid", back.transform, 4, new Vector2(245f, 300f), 16f);
            foreach (var h in HeroCatalog.All)
            {
                var hero = h;
                var card = new Card();
                card.Frame = UIFactory.Panel(h.Name, grid, TierColor(h.Tier), false, true);
                var b = card.Frame.gameObject.AddComponent<Button>();
                b.transition = Selectable.Transition.None;
                b.onClick.AddListener(() => { App.Sfx.Ui("ui_click"); Select(hero.Id); });
                var inner = UIFactory.Panel("Inner", card.Frame.transform, UIFactory.NavyLight);
                UIFactory.Fill(inner.rectTransform, 7f);
                inner.gameObject.AddComponent<Mask>();
                var face = UIFactory.Image("Face", inner.transform, Color.white).At(0f, 0.14f, 1f, 1f);
                face.sprite = HeroLibrary.Portrait(h.Id);
                face.preserveAspect = true;
                face.enabled = face.sprite != null;
                UIFactory.Image("NameBack", inner.transform, new Color(0.04f, 0.065f, 0.12f, 0.92f)).At(0f, 0f, 1f, 0.2f);
                UIFactory.Text("Name", inner.transform, h.Name.ToUpperInvariant(), 30).At(0f, 0f, 1f, 0.2f);
                card.Lock = UIFactory.Image("Lock", inner.transform, new Color(0.02f, 0.04f, 0.08f, 0.5f)).At(0f, 0.2f, 1f, 1f);
                card.Price = UIFactory.Panel("Price", card.Frame.transform, new Color(0.03f, 0.05f, 0.1f, 0.9f)).At(0.1f, 0.8f, 0.9f, 0.96f);
                UIFactory.Icon(h.InGems ? "icon_gem" : "icon_coin", card.Price.transform, h.InGems ? UIFactory.GemBlue : UIFactory.Gold).At(0.05f, 0.12f, 0.35f, 0.88f);
                card.Cost = UIFactory.Text("Cost", card.Price.transform, h.Price.ToString(), 30).At(0.32f, 0f, 1f, 1f);
                card.Tick = UIFactory.Panel("Tick", card.Frame.transform, UIFactory.Friendly).Box(0.86f, 0.9f, 0f, 0f, 48f, 48f);
                UIFactory.Icon("icon_check", card.Tick.transform, Color.white).At(0.15f, 0.15f, 0.85f, 0.85f);
                cards[h.Id] = card;
            }
        }

        protected override void OnOpen() => Select(Profile.CharacterId);

        public void Select(string id)
        {
            selected = HeroCatalog.Get(id).Id;
            // Show the hero with its own rifle, so the preview matches what a purchase includes.
            Shell.Stage?.SetHero(selected, selected == Profile.CharacterId ? Profile.SkinId : HeroCatalog.OwnSkin, true);
            Refresh();
        }

        void Act()
        {
            var h = HeroCatalog.Get(selected);
            if (Profile.OwnsHero(h.Id)) Run(Meta.Equip(hero: h.Id), h.Name + " is ready", "ui_reward");
            else Run(Meta.BuyHero(h.Id), h.Name + " joined your crew");
        }

        public override void Refresh()
        {
            if (selected == null) return;
            var p = Profile;
            foreach (var h in HeroCatalog.All)
            {
                var c = cards[h.Id];
                bool owned = p.OwnsHero(h.Id);
                c.Lock.gameObject.SetActive(!owned);
                c.Price.gameObject.SetActive(!owned);
                c.Tick.gameObject.SetActive(h.Id == p.CharacterId);
                c.Frame.color = h.Id == selected ? Color.white : TierColor(h.Tier);
            }
            var s = HeroCatalog.Get(selected);
            heroName.text = s.Name.ToUpperInvariant();
            tier.text = s.Tier.ToString().ToUpperInvariant();
            tier.color = TierColor(s.Tier);
            look.text = s.Look;
            bool own = p.OwnsHero(s.Id), equipped = s.Id == p.CharacterId;
            actionIcon.enabled = !own;
            actionIcon.sprite = UIFactory.Sprite(s.InGems ? "icon_gem" : "icon_coin");
            UIFactory.SetLabel(action, equipped ? "EQUIPPED" : own ? "SELECT" : s.Price.ToString());
            action.interactable = !equipped && (own || (s.InGems ? p.Gems : p.Coins) >= s.Price);
        }
    }
}
