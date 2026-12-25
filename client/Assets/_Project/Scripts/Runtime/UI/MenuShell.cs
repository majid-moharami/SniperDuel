using System;
using System.Collections.Generic;
using System.Globalization;
using SniperDuel.App;
using SniperDuel.Content;
using SniperDuel.Meta;
using UnityEngine;
using UnityEngine.UI;

namespace SniperDuel.UI
{
    /// <summary>Base for a full menu page. Pages are built once and refreshed whenever the profile changes.</summary>
    public abstract class MenuPage
    {
        protected MenuShell Shell;
        protected RectTransform Root;
        protected MetaService Meta => Shell.Meta;
        protected ProfileData Profile => Shell.Meta.Profile;
        public virtual LobbyStage.Shot StageShot => LobbyStage.Shot.Lobby;
        /// <summary>Shown next to the back arrow; null on the lobby.</summary>
        public virtual string Title => null;
        /// <summary>Covers the 3D scene.</summary>
        public virtual bool Solid => false;

        internal void Init(MenuShell shell, RectTransform root) { Shell = shell; Root = root; Build(); }
        internal void SetOpen(bool open)
        {
            if (Root.gameObject.activeSelf == open && !open) return;
            Root.gameObject.SetActive(open);
            if (open) { OnOpen(); Refresh(); }
        }

        protected abstract void Build();
        public virtual void Refresh() { }
        protected virtual void OnOpen() { }

        /// <summary>Runs a profile action and reports the outcome with a sound and a short message.</summary>
        protected async void Run(System.Threading.Tasks.Task<string> action, string success, string sound = "ui_buy")
        {
            string error = await action;
            if (error != null || sound != null) Sfx.Ui(error == null ? sound : "ui_error");
            if (error != null || success != null) Shell.Toast(error ?? success, error != null);
        }

        /// <summary>Buy or use button: price with its coin or gem, or a word.</summary>
        protected static void SetAction(Button b, string label, int price, bool gems, bool enabled, Color color)
        {
            var icon = b.transform.Find("Price")?.GetComponent<Image>();
            if (icon == null)
            {
                icon = UIFactory.Icon(UIFactory.Money(gems), b.transform, Color.white);
                icon.name = "Price";
            }
            icon.enabled = price > 0;
            icon.sprite = UIFactory.Sprite(UIFactory.Money(gems));
            var text = b.transform.Find("Label").GetComponent<Text>();
            text.text = price > 0 ? (string.IsNullOrEmpty(label) ? "" : label + "  ") + price.ToString("N0", CultureInfo.InvariantCulture) : label;
            float s = text.fontSize * 1.35f;
            icon.Box(1f, 0.5f, -s * 0.5f - 24f, 5f, s, s);
            text.rectTransform.offsetMax = new Vector2(price > 0 ? -s - 30f : -20f, text.rectTransform.offsetMax.y);
            b.interactable = enabled;
            UIFactory.SetColor(b, color);
        }
    }

    /// <summary>Menu frame: who you are and what you own on top, page tabs at the bottom, messages, and the search overlay.</summary>
    public sealed class MenuShell : MonoBehaviour
    {
        public enum Page { Lobby, Heroes, Armory, Missions, Road, Maps, Profile, Settings }

        public const float HeaderHeight = 176f, NavHeight = 168f;

        public event Action PlayOnline, PlayPractice, CancelSearch, CrateWanted;
        public event Action<string> HostChanged;

        public MetaService Meta { get; private set; }
        public GameContent Content { get; private set; }
        public LobbyStage Stage { get; private set; }
        public Thumbs Thumbs { get; private set; }
        public Page Current { get; private set; }
        /// <summary>Server address, or null while the game is bots only.</summary>
        public string Host { get; private set; }
        public bool OnlineEnabled => Host != null;

        sealed class NavItem { public Image Back, Icon; public Text Label; }

        readonly Dictionary<Page, MenuPage> pages = new Dictionary<Page, MenuPage>();
        readonly Dictionary<Page, PageMotion> motions = new Dictionary<Page, PageMotion>();
        readonly Dictionary<Page, NavItem> nav = new Dictionary<Page, NavItem>();
        Text coins, gems, toast, searchText, searchHint, title;
        Image toastPanel, backdrop, shade;
        PlayerCard card;
        GameObject missionBadge, searchPanel, titleRow;
        RectTransform searchRing, searchRays;
        float toastUntil, shownCoins = -1f, shownGems = -1f;
        Page cameFrom;
        float leaveUntil;
        static readonly Page[] row = { Page.Heroes, Page.Armory, Page.Lobby, Page.Missions, Page.Road };

        public static MenuShell Create(Transform parent, MetaService meta, GameContent content, string host)
        {
            var canvas = UIFactory.Canvas("Menu", 10, parent);
            var shell = canvas.gameObject.AddComponent<MenuShell>();
            shell.Meta = meta;
            shell.Content = content;
            shell.Host = host;
            shell.Thumbs = UI.Thumbs.Create(parent, content);
            shell.Build(canvas.transform);
            meta.Changed += shell.Refresh;
            canvas.gameObject.SetActive(false);
            return shell;
        }

        void OnDestroy() { if (Meta != null) Meta.Changed -= Refresh; }

        void Build(Transform canvas)
        {
            var drag = UIFactory.Image("Turn", canvas, new Color(0, 0, 0, 0), true).gameObject.AddComponent<DragSurface>();
            drag.gameObject.AddComponent<TurnStage>().Init(this, drag);
            shade = UIFactory.Gradient(UIFactory.Image("Shade", canvas, Color.white), UIFactory.Alpha(UIFactory.Night, 0f), UIFactory.Alpha(UIFactory.Night, 0.85f)).At(0f, 0f, 1f, 0.34f);
            backdrop = UIFactory.Backdrop(canvas, UIFactory.Hex("2A5DAE"), UIFactory.Hex("142A56"));

            var safe = UIFactory.SafeArea(canvas);
            var pageRoot = UIFactory.Stretch("Pages", safe).Inset(0f, NavHeight, 0f, HeaderHeight);
            Add(Page.Lobby, new LobbyPage(), pageRoot);
            Add(Page.Heroes, new HeroesPage(), pageRoot);
            Add(Page.Armory, new ArmoryPage(), pageRoot);
            Add(Page.Missions, new MissionsPage(), pageRoot);
            Add(Page.Road, new RoadPage(), pageRoot);
            Add(Page.Maps, new MapsPage(), pageRoot);
            Add(Page.Profile, new ProfilePage(), pageRoot);
            Add(Page.Settings, new SettingsPage(), pageRoot);

            // Header: the player card on the lobby, a back arrow and the title elsewhere; money always on the right.
            card = PlayerCard.Create(safe, false).Top(22f, 132f, UIFactory.Edge, 0f, 0f, 0f);
            ((RectTransform)card.transform).offsetMax = new Vector2(UIFactory.Edge + 500f, -22f);
            var open = card.gameObject.AddComponent<GameButton>();
            open.onClick.AddListener(() => { Sfx.Ui("ui_click"); Open(Page.Profile); });
            card.gameObject.AddComponent<PressScale>();
            titleRow = UIFactory.Stretch("TitleRow", safe).Top(22f, 132f, UIFactory.Edge, 480f).gameObject;
            UIFactory.Button("Back", titleRow.transform, "", UIFactory.Sky, Back, 40, "icon_back", "ui_back").Box(0f, 0.5f, 56f, 0f, 112f, 112f);
            title = UIFactory.Text("Title", titleRow.transform, "", 60, TextAnchor.MiddleLeft).Fit(30).Inset(136f, 0f, 0f, 0f);

            coins = Money(safe, false, -UIFactory.Edge, 224f);
            gems = Money(safe, true, -UIFactory.Edge - 244f, 172f);

            var bar = UIFactory.Image("Nav", safe, UIFactory.Night, true).Bottom(0f, NavHeight - 14f);
            bar.rectTransform.offsetMin = new Vector2(-400f, -200f); // runs under the gesture bar
            bar.rectTransform.offsetMax = new Vector2(400f, NavHeight - 14f);
            UIFactory.Image("Line", bar.transform, UIFactory.Ink).Top(0f, 7f);
            UIFactory.Image("Light", bar.transform, UIFactory.Deep).Top(7f, 5f);
            var items = new[] { (Page.Heroes, "HEROES", "icon_hero"), (Page.Armory, "ARMORY", "icon_rifle"), (Page.Lobby, "DUEL", "icon_crosshair"), (Page.Missions, "MISSIONS", "icon_mission"), (Page.Road, "TROPHIES", "icon_trophy") };
            for (int i = 0; i < items.Length; i++)
            {
                var (page, label, icon) = items[i];
                var hit = UIFactory.Image("Tab" + label, safe, new Color(1, 1, 1, 0f), true).Bottom(0f, NavHeight, 0f, 0f, i / 5f, (i + 1) / 5f);
                var b = hit.gameObject.AddComponent<Button>();
                b.transition = Selectable.Transition.None;
                b.onClick.AddListener(() => { Sfx.Ui("ui_click"); Open(page); });
                hit.gameObject.AddComponent<PressScale>();
                var item = new NavItem { Back = UIFactory.Card("Raised", hit.transform, UIFactory.Sky).Inset(5f, 10f, 5f, 0f) };
                item.Icon = UIFactory.Icon(icon, hit.transform, Color.white);
                item.Label = UIFactory.Text("Label", hit.transform, label, 27).Fit().Bottom(16f, 40f, 8f, 8f);
                nav[page] = item;
                if (page == Page.Missions) missionBadge = UIFactory.Badge(hit.transform);
            }
            missionBadge.transform.SetAsLastSibling();
            ((RectTransform)missionBadge.transform).anchoredPosition = new Vector2(-40f, -26f);

            toastPanel = UIFactory.Ribbon("Toast", safe, UIFactory.Sky).Top(HeaderHeight + 20f, 96f, 70f, 70f);
            toast = UIFactory.Text("Text", toastPanel.transform, "", 38).Fit().Inset(46f, 12f, 46f, 6f);
            toastPanel.gameObject.SetActive(false);

            var overlay = UIFactory.Gradient(UIFactory.Image("Searching", canvas, Color.white, true), UIFactory.Alpha(UIFactory.Hex("2A5DAE"), 0.94f), UIFactory.Alpha(UIFactory.Night, 0.97f));
            searchPanel = overlay.gameObject;
            var rays = UIFactory.Image("Rays", overlay.transform, new Color(1f, 1f, 1f, 0.1f)).Box(0.5f, 0.6f, 0f, 0f, 1500f, 1500f);
            rays.sprite = UIFactory.Sprite("rays");
            searchRays = rays.rectTransform;
            var ring = UIFactory.Image("Ring", overlay.transform, UIFactory.Accent).Box(0.5f, 0.6f, 0f, 0f, 380f, 380f);
            ring.sprite = UIFactory.Sprite("btn_round");
            searchRing = ring.rectTransform;
            UIFactory.Icon("icon_crosshair", ring.transform, Color.white).At(0.16f, 0.19f, 0.84f, 0.87f);
            searchText = UIFactory.Text("Text", overlay.transform, "", 72).At(0f, 0.4f, 1f, 0.47f);
            searchHint = UIFactory.Note("Hint", overlay.transform, "", 34, TextAnchor.MiddleCenter).At(0.1f, 0.35f, 0.9f, 0.4f);
            UIFactory.Button("Cancel", overlay.transform, "CANCEL", UIFactory.Danger, () => CancelSearch?.Invoke(), 46, null, "ui_back").Box(0.5f, 0.22f, 0f, 0f, 420f, 130f);
            searchPanel.SetActive(false);
        }

        void Add(Page id, MenuPage page, Transform root)
        {
            var rt = UIFactory.Stretch(id.ToString(), root);
            pages[id] = page;
            motions[id] = rt.gameObject.AddComponent<PageMotion>();
            page.Init(this, rt);
            rt.gameObject.SetActive(false);
        }

        static Text Money(Transform root, bool gem, float right, float width)
        {
            var p = UIFactory.Pill(gem ? "Gems" : "Coins", root, UIFactory.Alpha(UIFactory.Ink, 0.82f)).Box(1f, 1f, right - width * 0.5f + 6f, -88f, width - 12f, 62f);
            UIFactory.Icon(UIFactory.Money(gem), p.transform, Color.white).Box(0f, 0.5f, 22f, 2f, 80f, 80f);
            return UIFactory.Text("Value", p.transform, "0", 36, TextAnchor.MiddleRight).Fit().Inset(62f, 0f, 22f, 0f);
        }

        public void Show(LobbyStage stage, Page page = Page.Lobby)
        {
            Stage = stage;
            gameObject.SetActive(true);
            Open(page);
        }

        public void Hide()
        {
            gameObject.SetActive(false);
            Stage = null;
        }

        /// <summary>One step back; from the lobby twice to leave the game.</summary>
        public void Back()
        {
            if (searchPanel.activeSelf) { CancelSearch?.Invoke(); return; }
            if (Current != Page.Lobby) { Open(cameFrom); return; }
            if (Time.unscaledTime < leaveUntil) { Application.Quit(); return; }
            leaveUntil = Time.unscaledTime + 2.4f;
            Toast("Go back once more to leave the game", false, UIFactory.Slate);
        }

        /// <summary>Place of a page in the row at the bottom; pages behind another one come from the right.</summary>
        int Place(Page page)
        {
            int i = Array.IndexOf(row, page);
            return i < 0 ? row.Length : i;
        }

        public void Open(Page page)
        {
            int way = Math.Sign(Place(page) - Place(Current));
            // Maps, profile and settings open from another page; the arrow goes back there.
            if (page != Current) cameFrom = nav.ContainsKey(page) || !nav.ContainsKey(Current) ? Page.Lobby : Current;
            Current = page;
            var p = pages[page];
            Stage?.Show(p.StageShot);
            backdrop.gameObject.SetActive(p.Solid);
            shade.enabled = page == Page.Lobby;
            card.gameObject.SetActive(p.Title == null);
            titleRow.SetActive(p.Title != null);
            title.text = p.Title;
            foreach (var kv in nav)
            {
                bool on = kv.Key == page;
                kv.Value.Back.enabled = on;
                kv.Value.Icon.Box(0.5f, 0f, 0f, on ? 108f : 92f, on ? 112f : 84f, on ? 112f : 84f);
                kv.Value.Icon.color = on ? Color.white : UIFactory.Hex("8FA9D6");
                kv.Value.Label.color = on ? Color.white : UIFactory.Hex("8FA9D6");
            }
            foreach (var kv in pages) kv.Value.SetOpen(kv.Key == page);
            if (way != 0) motions[page].Play(way);
            Refresh();
        }

        void Refresh()
        {
            if (!gameObject.activeInHierarchy || Stage == null) return;
            var p = Meta.Profile;
            card.Set(p);
            missionBadge.SetActive(p.DailyReady || p.Missions.Exists(m => !m.Claimed && m.Progress >= m.Target));
            if (Current != Page.Heroes) Stage.SetHero(p.CharacterId, p.SkinId, p.WeaponId, p.OutfitOf(p.CharacterId), p.GearOf(p.CharacterId));
            pages[Current].Refresh();
        }

        public void Toast(string text, bool isError = false, Color? color = null)
        {
            toast.text = text;
            toastPanel.color = color ?? (isError ? UIFactory.Danger : UIFactory.Friendly);
            toastPanel.gameObject.SetActive(true);
            toastPanel.transform.localScale = new Vector3(1f, 0.2f, 1f);
            toastUntil = Time.unscaledTime + 2.4f;
        }

        public void OpenOutfits() { Open(Page.Heroes); ((HeroesPage)pages[Page.Heroes]).ShowOutfits(); }
        public void OpenCrate() => CrateWanted?.Invoke();
        public void RaiseOnline() => PlayOnline?.Invoke();
        public void RaisePractice() => PlayPractice?.Invoke();
        public void SetHost(string host) { Host = host; HostChanged?.Invoke(host); }

        public void SetSearching(string text, string hint = "")
        {
            searchPanel.SetActive(text != null);
            if (text == null) return;
            searchText.text = text;
            searchHint.text = hint;
        }

        void Update()
        {
            float dt = Time.unscaledDeltaTime;
            if (toastPanel.gameObject.activeSelf)
            {
                toastPanel.transform.localScale = new Vector3(1f, Mathf.MoveTowards(toastPanel.transform.localScale.y, 1f, dt * 7f), 1f);
                if (Time.unscaledTime > toastUntil) toastPanel.gameObject.SetActive(false);
            }
            if (searchPanel.activeSelf)
            {
                searchRing.localScale = Vector3.one * (1f + Mathf.Sin(Time.unscaledTime * 4f) * 0.05f);
                searchRays.Rotate(0f, 0f, dt * 14f);
            }
            Count(coins, ref shownCoins, Meta.Profile.Coins, dt);
            Count(gems, ref shownGems, Meta.Profile.Gems, dt);
        }

        /// <summary>Money runs up and down to its new value, so a purchase or reward is felt.</summary>
        static void Count(Text t, ref float shown, int wanted, float dt)
        {
            if (shown == wanted) return;
            shown = shown < 0f ? wanted : Mathf.MoveTowards(shown, wanted, Mathf.Max(60f, Mathf.Abs(wanted - shown) * 5f) * dt);
            t.text = Mathf.RoundToInt(shown).ToString("N0", CultureInfo.InvariantCulture);
        }

        /// <summary>Dragging empty space turns the hero.</summary>
        sealed class TurnStage : MonoBehaviour
        {
            MenuShell shell;
            DragSurface drag;
            public void Init(MenuShell s, DragSurface d) { shell = s; drag = d; }
            void Update()
            {
                var d = drag.Consume();
                if (d.x != 0f && shell.Stage != null) shell.Stage.Turn(-d.x * 360f / Mathf.Max(1, Screen.width));
                // A tap on the hero in the lobby leads to the wardrobe.
                if (drag.Tapped() && shell.Current == Page.Lobby) { Sfx.Ui("ui_click"); shell.Open(Page.Heroes); }
            }
        }
    }
}
