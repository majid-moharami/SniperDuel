using System;
using System.Collections.Generic;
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

        internal void Init(MenuShell shell, RectTransform root) { Shell = shell; Root = root; Build(); }
        internal void SetOpen(bool open)
        {
            Root.gameObject.SetActive(open);
            if (open) { OnOpen(); Refresh(); }
        }

        protected abstract void Build();
        public virtual void Refresh() { }
        protected virtual void OnOpen() { }

        protected Text Title(string text)
        {
            var bar = UIFactory.Panel("Title", Root, UIFactory.Navy, true).At(0.03f, 0.925f, 0.55f, 0.985f);
            return UIFactory.Text("Text", bar.transform, text, 52);
        }

        /// <summary>Runs a profile action and reports the outcome with a sound and a short message.</summary>
        protected async void Run(System.Threading.Tasks.Task<string> action, string success, string sound = "ui_buy")
        {
            string error = await action;
            Sfx.Ui(error == null ? sound : "ui_error");
            Shell.Toast(error ?? success, error != null);
        }
    }

    /// <summary>Menu frame: currencies on top, page tabs at the bottom, messages, and the search overlay.</summary>
    public sealed class MenuShell : MonoBehaviour
    {
        public enum Page { Lobby, Heroes, Armory, Missions, Ranks, Settings }

        public event Action PlayOnline, PlayPractice, CancelSearch;
        public event Action<string> HostChanged;

        public MetaService Meta { get; private set; }
        public GameContent Content { get; private set; }
        public LobbyStage Stage { get; private set; }
        public Page Current { get; private set; }
        /// <summary>Server address, or null while the game is bots only.</summary>
        public string Host { get; private set; }
        public bool OnlineEnabled => Host != null;

        readonly Dictionary<Page, MenuPage> pages = new Dictionary<Page, MenuPage>();
        readonly Dictionary<Page, Image> tabs = new Dictionary<Page, Image>();
        Text coins, gems, toast, searchText, searchHint;
        Image toastPanel, missionBadge, dim;
        GameObject searchPanel;
        RectTransform searchRing;
        float toastUntil;

        public static MenuShell Create(Transform parent, MetaService meta, GameContent content, string host)
        {
            var canvas = UIFactory.Canvas("Menu", 10, parent);
            var shell = canvas.gameObject.AddComponent<MenuShell>();
            shell.Meta = meta;
            shell.Content = content;
            shell.Host = host;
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
            var shade = UIFactory.Image("Shade", canvas, new Color(0.03f, 0.05f, 0.1f, 0.75f)).At(0f, 0f, 1f, 0.42f);
            shade.sprite = UIFactory.Sprite("gradient_v");
            shade.rectTransform.localScale = new Vector3(1f, -1f, 1f); // dark at the bottom

            dim = UIFactory.Image("Dim", canvas, new Color(0.03f, 0.05f, 0.1f, 0.62f));
            var safe = UIFactory.SafeArea(canvas);
            var pageRoot = UIFactory.Stretch("Pages", safe).At(0f, 0.085f, 1f, 1f);
            Add(Page.Lobby, new LobbyPage(), pageRoot);
            Add(Page.Heroes, new HeroesPage(), pageRoot);
            Add(Page.Armory, new ArmoryPage(), pageRoot);
            Add(Page.Missions, new MissionsPage(), pageRoot);
            Add(Page.Ranks, new RanksPage(), pageRoot);
            Add(Page.Settings, new SettingsPage(), pageRoot);

            coins = Pill(safe, "icon_coin", UIFactory.Gold, 0.58f, 0.775f);
            gems = Pill(safe, "icon_gem", UIFactory.GemBlue, 0.79f, 0.975f);

            var nav = UIFactory.Image("Nav", safe, new Color(0.04f, 0.065f, 0.12f, 0.98f), true).At(0f, 0f, 1f, 0.085f);
            nav.rectTransform.offsetMin = new Vector2(0f, -200f); // runs under the gesture bar
            var items = new[] { (Page.Lobby, "DUEL", "icon_crosshair"), (Page.Heroes, "HEROES", "icon_hero"), (Page.Armory, "ARMORY", "icon_rifle"), (Page.Missions, "MISSIONS", "icon_mission"), (Page.Ranks, "RANKS", "icon_trophy") };
            for (int i = 0; i < items.Length; i++)
            {
                var (page, label, icon) = items[i];
                var tab = UIFactory.Image("Tab" + label, safe, new Color(1, 1, 1, 0.004f), true).At(i / 5f, 0f, (i + 1) / 5f, 0.085f);
                var b = tab.gameObject.AddComponent<Button>();
                b.transition = Selectable.Transition.None;
                b.onClick.AddListener(() => { Sfx.Ui("ui_click"); Open(page); });
                UIFactory.Icon(icon, tab.transform, UIFactory.Muted).At(0.25f, 0.4f, 0.75f, 0.9f);
                UIFactory.Text("Label", tab.transform, label, 26, TextAnchor.MiddleCenter, UIFactory.Muted).At(0f, 0.08f, 1f, 0.4f);
                tabs[page] = tab;
                if (page == Page.Missions)
                {
                    missionBadge = UIFactory.Panel("Badge", tab.transform, UIFactory.Danger).Box(0.72f, 0.82f, 0f, 0f, 34f, 34f);
                    UIFactory.Text("N", missionBadge.transform, "!", 26);
                }
            }

            toastPanel = UIFactory.Panel("Toast", safe, UIFactory.Navy, true).At(0.1f, 0.8f, 0.9f, 0.85f);
            toast = UIFactory.Text("Text", toastPanel.transform, "", 36);
            toastPanel.gameObject.SetActive(false);

            var overlay = UIFactory.Image("Searching", canvas, new Color(0.03f, 0.05f, 0.1f, 0.86f), true);
            searchPanel = overlay.gameObject;
            var ring = UIFactory.Icon("ring", overlay.transform, UIFactory.Accent).Box(0.5f, 0.6f, 0f, 0f, 420f, 420f);
            searchRing = ring.rectTransform;
            UIFactory.Icon("icon_crosshair", ring.transform, Color.white).At(0.15f, 0.15f, 0.85f, 0.85f);
            searchText = UIFactory.Text("Text", overlay.transform, "", 60).At(0f, 0.42f, 1f, 0.48f);
            searchHint = UIFactory.Text("Hint", overlay.transform, "", 34, TextAnchor.MiddleCenter, UIFactory.Muted).At(0.1f, 0.34f, 0.9f, 0.41f);
            UIFactory.Button("Cancel", overlay.transform, "CANCEL", UIFactory.Slate, () => CancelSearch?.Invoke(), 44, null, true, "ui_back").At(0.3f, 0.22f, 0.7f, 0.28f);
            searchPanel.SetActive(false);
        }

        void Add(Page id, MenuPage page, Transform root)
        {
            var rt = UIFactory.Stretch(id.ToString(), root);
            pages[id] = page;
            page.Init(this, rt);
            rt.gameObject.SetActive(false);
        }

        static Text Pill(Transform root, string icon, Color tint, float x0, float x1)
        {
            var p = UIFactory.Panel(icon, root, UIFactory.Navy).At(x0, 0.947f, x1, 0.985f);
            UIFactory.Icon(icon, p.transform, tint).Box(0f, 0.5f, 36f, 0f, 46f, 46f);
            var t = UIFactory.Text("Value", p.transform, "0", 36, TextAnchor.MiddleRight);
            t.rectTransform.offsetMax = new Vector2(-20f, 0f);
            return t;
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

        public void Open(Page page)
        {
            Current = page;
            Stage?.Show(pages[page].StageShot);
            dim.enabled = page == Page.Missions || page == Page.Ranks || page == Page.Settings; // reading pages
            foreach (var kv in tabs)
            {
                bool on = kv.Key == page;
                kv.Value.color = on ? new Color(1f, 0.58f, 0.1f, 0.16f) : new Color(1, 1, 1, 0.004f);
                foreach (var g in kv.Value.GetComponentsInChildren<Graphic>())
                    if (g != kv.Value && !g.transform.IsChildOf(missionBadge.transform)) g.color = on ? UIFactory.Accent : UIFactory.Muted;
            }
            foreach (var kv in pages) kv.Value.SetOpen(kv.Key == page);
            Refresh();
        }

        void Refresh()
        {
            if (!gameObject.activeInHierarchy || Stage == null) return;
            var p = Meta.Profile;
            coins.text = p.Coins.ToString("N0", System.Globalization.CultureInfo.InvariantCulture);
            gems.text = p.Gems.ToString("N0", System.Globalization.CultureInfo.InvariantCulture);
            missionBadge.gameObject.SetActive(p.DailyReady || p.Missions.Exists(m => !m.Claimed && m.Progress >= m.Target));
            if (Current != Page.Heroes) Stage.SetHero(p.CharacterId, p.SkinId);
            pages[Current].Refresh();
        }

        public void Toast(string text, bool isError = false)
        {
            toast.text = text;
            toastPanel.color = isError ? new Color(0.55f, 0.12f, 0.12f, 0.96f) : UIFactory.Navy;
            toastPanel.gameObject.SetActive(true);
            toastUntil = Time.unscaledTime + 2.6f;
        }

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
            if (toastPanel.gameObject.activeSelf && Time.unscaledTime > toastUntil) toastPanel.gameObject.SetActive(false);
            if (searchPanel.activeSelf) searchRing.localScale = Vector3.one * (1f + Mathf.Sin(Time.unscaledTime * 3f) * 0.05f);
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
            }
        }
    }
}
