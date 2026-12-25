using System;
using System.Collections.Generic;
using SniperDuel.App;
using SniperDuel.Meta;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.UI;
using UnityEngine.UI;

namespace SniperDuel.UI
{
    /// <summary>
    /// The game's design system: colours, type, layout helpers and components. Rules are in docs/DESIGN_SYSTEM.md; the
    /// short version: sunny yellow is only for the one main action of a screen, blue is for choices, green is for
    /// buying and claiming, everything you can press has a dark outline and a lip, and every size is a reference
    /// pixel on a 1080 wide portrait screen. Shapes and icons come from Resources/UI (made by tools/media).
    /// </summary>
    public static class UIFactory
    {
        // Surfaces, dark to light.
        public static readonly Color Ink = Hex("0B1322");
        public static readonly Color Night = Hex("132445");
        public static readonly Color Deep = Hex("1C3A6E");
        public static readonly Color Surface = Hex("2C5596");
        public static readonly Color SurfaceHi = Hex("3E74C4");
        public static readonly Color Well = new Color(0.03f, 0.06f, 0.13f, 0.62f);
        public static readonly Color Slate = Hex("6C82A8");
        // Meaning.
        public static readonly Color Accent = Hex("FFC629");
        public static readonly Color Sky = Hex("2FA0FF");
        public static readonly Color Friendly = Hex("43CF56");
        public static readonly Color Danger = Hex("FF4B4B");
        public static readonly Color Gold = Hex("FFD24A");
        public static readonly Color GemBlue = Hex("5FE0FF");
        public static readonly Color Muted = Hex("B9CDEE");
        /// <summary>Captions on a yellow card.</summary>
        public static readonly Color OnAccent = Hex("4A2C00");

        public const float Edge = 28f;      // side margin of every screen
        public const float Gap = 14f;       // between cards

        public static Color Hex(string hex) => ColorUtility.TryParseHtmlString("#" + hex, out var c) ? c : Color.white;
        public static Color Alpha(Color c, float a) => new Color(c.r, c.g, c.b, a);

        public static Color Tier(HeroTier t) => t switch
        {
            HeroTier.Common => Hex("5B9BD8"),
            HeroTier.Rare => Hex("2FBF71"),
            HeroTier.Epic => Hex("A45CFF"),
            HeroTier.Legendary => Hex("FF9A2E"),
            _ => Hex("7C8FB0"),
        };

        static Font display, body;
        /// <summary>Titles, buttons, numbers. Always outlined.</summary>
        public static Font Display => display != null ? display : display = Load("Roboto-BlackItalic");
        /// <summary>Sentences and small print.</summary>
        public static Font Body => body != null ? body : body = Load("Roboto-Bold");
        static Font Load(string name) => Resources.Load<Font>("Fonts/" + name) ?? Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");

        static readonly Dictionary<string, Sprite> sprites = new Dictionary<string, Sprite>();
        public static Sprite Sprite(string name)
        {
            if (!sprites.TryGetValue(name, out var s) || s == null) sprites[name] = s = Resources.Load<Sprite>("UI/" + name);
            return s;
        }

        public static void EnsureEventSystem()
        {
            if (EventSystem.current != null) return;
            var go = new GameObject("EventSystem");
            // On dense phone screens a tap wanders many pixels; without this it would count as scrolling.
            go.AddComponent<EventSystem>().pixelDragThreshold = Mathf.Max(10, Mathf.RoundToInt(Screen.dpi * 0.07f));
            go.AddComponent<InputSystemUIInputModule>();
            UnityEngine.Object.DontDestroyOnLoad(go);
        }

        /// <summary>1080 reference pixels wide on phones, at least 1920 high; tablets get extra width.</summary>
        public static Canvas Canvas(string name, int order, Transform parent = null)
        {
            var go = new GameObject(name, typeof(RectTransform));
            if (parent != null) go.transform.SetParent(parent, false);
            var c = go.AddComponent<Canvas>();
            c.renderMode = RenderMode.ScreenSpaceOverlay;
            c.sortingOrder = order;
            var scaler = go.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1080, 1920);
            scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.Expand;
            go.AddComponent<GraphicRaycaster>();
            return c;
        }

        /// <summary>Child of a canvas that stays clear of notches and rounded corners.</summary>
        public static RectTransform SafeArea(Transform canvas)
        {
            var rt = Stretch("SafeArea", canvas);
            rt.gameObject.AddComponent<SafeAreaFitter>();
            return rt;
        }

        // ---------------------------------------------------------------- layout

        public static RectTransform Stretch(string name, Transform parent)
        {
            var rt = (RectTransform)new GameObject(name, typeof(RectTransform)).transform;
            rt.SetParent(parent, false);
            return Fill(rt);
        }

        public static RectTransform Fill(RectTransform rt, float pad = 0f)
        {
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.offsetMin = Vector2.one * pad;
            rt.offsetMax = -Vector2.one * pad;
            return rt;
        }

        /// <summary>Fills the parent, leaving these margins.</summary>
        public static T Inset<T>(this T c, float left, float bottom, float right, float top) where T : Component
        {
            var rt = Fill((RectTransform)c.transform);
            rt.offsetMin = new Vector2(left, bottom);
            rt.offsetMax = new Vector2(-right, -top);
            return c;
        }

        /// <summary>Anchors a rect to a fraction of its parent: left, bottom, right, top in 0..1.</summary>
        public static T At<T>(this T c, float x0, float y0, float x1, float y1) where T : Component
        {
            var rt = (RectTransform)c.transform;
            rt.anchorMin = new Vector2(x0, y0);
            rt.anchorMax = new Vector2(x1, y1);
            rt.offsetMin = rt.offsetMax = Vector2.zero;
            return c;
        }

        /// <summary>A row <paramref name="y"/> below the top edge, between x0 and x1 of the width, with side margins.</summary>
        public static T Top<T>(this T c, float y, float h, float left = 0f, float right = 0f, float x0 = 0f, float x1 = 1f) where T : Component
        {
            var rt = (RectTransform)c.transform;
            rt.anchorMin = new Vector2(x0, 1f);
            rt.anchorMax = new Vector2(x1, 1f);
            rt.offsetMin = new Vector2(left, -y - h);
            rt.offsetMax = new Vector2(-right, -y);
            return c;
        }

        /// <summary>Same as <see cref="Top{T}"/>, measured from the bottom edge.</summary>
        public static T Bottom<T>(this T c, float y, float h, float left = 0f, float right = 0f, float x0 = 0f, float x1 = 1f) where T : Component
        {
            var rt = (RectTransform)c.transform;
            rt.anchorMin = new Vector2(x0, 0f);
            rt.anchorMax = new Vector2(x1, 0f);
            rt.offsetMin = new Vector2(left, y);
            rt.offsetMax = new Vector2(-right, y + h);
            return c;
        }

        /// <summary>Fixed-size rect around an anchor point, in reference pixels.</summary>
        public static T Box<T>(this T c, float ax, float ay, float x, float y, float w, float h) where T : Component
        {
            var rt = (RectTransform)c.transform;
            rt.anchorMin = rt.anchorMax = new Vector2(ax, ay);
            rt.anchoredPosition = new Vector2(x, y);
            rt.sizeDelta = new Vector2(w, h);
            return c;
        }

        // ---------------------------------------------------------------- shapes

        public static Image Image(string name, Transform parent, Color color, bool raycast = false)
        {
            var img = Stretch(name, parent).gameObject.AddComponent<Image>();
            img.color = color;
            img.raycastTarget = raycast;
            return img;
        }

        static Image Sliced(string name, Transform parent, string sprite, Color color, bool raycast)
        {
            var img = Image(name, parent, color, raycast);
            img.sprite = Sprite(sprite);
            img.type = UnityEngine.UI.Image.Type.Sliced;
            return img;
        }

        /// <summary>Plain rounded area without an outline.</summary>
        public static Image Panel(string name, Transform parent, Color color, bool raycast = false) => Sliced(name, parent, "panel_round", color, raycast);
        /// <summary>Outlined surface that holds content.</summary>
        public static Image Card(string name, Transform parent, Color color, bool raycast = false) => Sliced(name, parent, "card", color, raycast);
        public static Image Ribbon(string name, Transform parent, Color color) => Sliced(name, parent, "ribbon", color, false);

        /// <summary>Bar with round ends at any height.</summary>
        public static Image Pill(string name, Transform parent, Color color, bool shine = false, bool raycast = false)
        {
            var img = Sliced(name, parent, shine ? "pill_shine" : "pill", color, raycast);
            img.gameObject.AddComponent<PillFit>();
            return img;
        }

        /// <summary>Area with rounded corners that cuts off its children.</summary>
        public static Image Window(string name, Transform parent, Color color, float corner = 1f)
        {
            var img = Panel(name, parent, color);
            img.pixelsPerUnitMultiplier = corner;
            img.gameObject.AddComponent<Mask>();
            return img;
        }

        public static Image Icon(string icon, Transform parent, Color color)
        {
            var img = Image(icon, parent, color);
            img.sprite = Sprite(icon);
            img.preserveAspect = true;
            if (img.sprite == null) img.enabled = false;
            return img;
        }

        public static string Money(bool gems) => gems ? "color_gem" : "color_coin";

        /// <summary>Top-to-bottom gradient on any image; the image's own colour is multiplied in.</summary>
        public static Image Gradient(Image img, Color top, Color bottom)
        {
            if (!img.TryGetComponent<VerticalGradient>(out var g)) g = img.gameObject.AddComponent<VerticalGradient>();
            g.Set(top, bottom);
            img.color = Color.white;
            return img;
        }

        /// <summary>Background of pages that hide the 3D scene.</summary>
        public static Image Backdrop(Transform parent, Color top, Color bottom)
        {
            var back = Gradient(Image("Backdrop", parent, Color.white, true), top, bottom);
            var lines = Image("Marks", back.transform, new Color(1f, 1f, 1f, 0.045f));
            lines.sprite = Sprite("marks");
            lines.type = UnityEngine.UI.Image.Type.Tiled;
            lines.pixelsPerUnitMultiplier = 0.55f;
            // A soft light behind the content and darker corners give the flat colour some depth.
            var light = Image("Light", back.transform, new Color(0.45f, 0.75f, 1f, 0.34f)).Box(0.5f, 0.78f, 0f, 0f, 1900f, 1700f);
            light.sprite = Sprite("glow");
            var rim = Image("Rim", back.transform, Alpha(Ink, 0.5f)).Inset(-60f, -60f, -60f, -60f);
            rim.sprite = Sprite("edge");
            return back;
        }

        // ---------------------------------------------------------------- type

        /// <summary>Display text: heavy, slanted, outlined. For titles, labels on buttons and numbers.</summary>
        public static Text Text(string name, Transform parent, string text, int size, TextAnchor anchor = TextAnchor.MiddleCenter, Color? color = null)
        {
            var t = MakeText(name, parent, text, size, anchor, color ?? Color.white, Display);
            t.gameObject.AddComponent<InkOutline>().Width = Mathf.Clamp(size * 0.065f, 2f, 7f);
            return t;
        }

        /// <summary>Reading text: sentences, captions, small labels.</summary>
        public static Text Note(string name, Transform parent, string text, int size, TextAnchor anchor = TextAnchor.MiddleLeft, Color? color = null) =>
            MakeText(name, parent, text, size, anchor, color ?? Muted, Body);

        static Text MakeText(string name, Transform parent, string text, int size, TextAnchor anchor, Color color, Font font)
        {
            var t = Stretch(name, parent).gameObject.AddComponent<Text>();
            t.font = font;
            t.text = text;
            t.fontSize = size;
            t.alignment = anchor;
            t.color = color;
            t.raycastTarget = false;
            t.horizontalOverflow = HorizontalWrapMode.Wrap;
            t.verticalOverflow = VerticalWrapMode.Overflow;
            return t;
        }

        /// <summary>One line that shrinks when it would run out of its box.</summary>
        public static Text Fit(this Text t, int min = 18)
        {
            t.resizeTextForBestFit = true;
            t.resizeTextMaxSize = t.fontSize;
            t.resizeTextMinSize = Mathf.Min(min, t.fontSize);
            t.verticalOverflow = VerticalWrapMode.Truncate;
            t.horizontalOverflow = HorizontalWrapMode.Wrap;
            return t;
        }

        // ---------------------------------------------------------------- controls

        public static Button Button(string name, Transform parent, string label, Color color, Action onClick, int fontSize = 44, string icon = null, string sound = "ui_click")
        {
            var b = Pressable(Sliced(name, parent, "btn", color, true), color, onClick, sound);
            float s = fontSize * 1.45f;
            if (icon != null)
            {
                var i = Icon(icon, b.transform, Color.white);
                if (string.IsNullOrEmpty(label)) i.Inset(16f, 24f, 16f, 14f);
                else i.Box(0f, 0.5f, s * 0.5f + 26f, 5f, s, s);
            }
            var t = Text("Label", b.transform, label, fontSize).Fit();
            bool both = icon != null && !string.IsNullOrEmpty(label);
            t.Inset(both ? s + 34f : 20f, 18f, 20f, 8f);
            return b;
        }

        public static Button RoundButton(string name, Transform parent, Color color, string icon, Action onClick, string sound = "ui_click")
        {
            var img = Image(name, parent, color, true);
            img.sprite = Sprite("btn_round");
            var b = Pressable(img, color, onClick, sound);
            Icon(icon, b.transform, Color.white).At(0.22f, 0.27f, 0.78f, 0.83f);
            return b;
        }

        /// <summary>Card that works as a button. Its colour is set by whoever owns it.</summary>
        public static Button CardButton(string name, Transform parent, Color color, Action onClick, string sound = "ui_click") =>
            Pressable(Card(name, parent, color, true), color, onClick, sound);

        static Button Pressable(Image img, Color color, Action onClick, string sound)
        {
            var b = img.gameObject.AddComponent<GameButton>();
            b.BaseColor = color;
            var colors = b.colors;
            colors.highlightedColor = Color.white;
            colors.selectedColor = Color.white;
            colors.pressedColor = new Color(0.82f, 0.82f, 0.82f);
            colors.disabledColor = Color.white; // GameButton turns grey instead of dimming its own colour
            colors.fadeDuration = 0.05f;
            b.colors = colors;
            b.navigation = new Navigation { mode = Navigation.Mode.None };
            b.onClick.AddListener(() => { if (sound != null) Sfx.Ui(sound); onClick?.Invoke(); });
            img.gameObject.AddComponent<PressScale>();
            return b;
        }

        public static void SetColor(Button b, Color color)
        {
            if (b is GameButton g) g.BaseColor = color;
            b.image.color = b.interactable || !(b is GameButton) ? color : GameButton.Off;
            // Muted captions vanish on yellow.
            Color from = color == Accent ? Muted : OnAccent, to = color == Accent ? OnAccent : Muted;
            foreach (var t in b.GetComponentsInChildren<Text>(true)) if (t.color == from) t.color = to;
        }

        public static void SetLabel(Button b, string label) => b.transform.Find("Label").GetComponent<Text>().text = label;

        /// <summary>Small price or reward: icon and number.</summary>
        public static Text Amount(Transform parent, string icon, string text, int size, out Image image)
        {
            var row = Stretch("Amount", parent);
            var layout = row.gameObject.AddComponent<HorizontalLayoutGroup>();
            layout.childAlignment = TextAnchor.MiddleCenter;
            layout.spacing = size * 0.18f;
            layout.childForceExpandWidth = layout.childForceExpandHeight = false;
            layout.childControlHeight = layout.childControlWidth = true;
            image = Icon(icon, row, Color.white);
            var e = image.gameObject.AddComponent<LayoutElement>();
            e.preferredWidth = e.preferredHeight = size * 1.25f;
            return Text("Value", row, text, size);
        }

        /// <summary>Row of choices of which one is active.</summary>
        public static Tabs Tabs(Transform parent, string[] labels, Action<int> pick, int fontSize = 32) => UI.Tabs.Create(parent, labels, pick, fontSize);

        public static InputField InputField(string name, Transform parent, string value, string placeholder, int size = 42)
        {
            var bg = Card(name, parent, Color.white, true);
            var field = bg.gameObject.AddComponent<InputField>();
            var text = Note("Text", bg.transform, value, size, TextAnchor.MiddleLeft, Ink).Inset(30f, 10f, 30f, 6f);
            text.supportRichText = false;
            text.verticalOverflow = VerticalWrapMode.Truncate;
            var ph = Note("Placeholder", bg.transform, placeholder, size, TextAnchor.MiddleLeft, new Color(0f, 0f, 0f, 0.35f)).Inset(30f, 10f, 30f, 6f);
            field.textComponent = text;
            field.placeholder = ph;
            field.text = value;
            return field;
        }

        public static Slider Slider(string name, Transform parent, float value, Action<float> changed)
        {
            var root = Stretch(name, parent);
            Pill("Track", root, Ink, false, true).At(0f, 0.5f, 1f, 0.5f).rectTransform.sizeDelta = new Vector2(0f, 36f);
            var fillArea = Stretch("FillArea", root).At(0f, 0.5f, 1f, 0.5f);
            fillArea.offsetMin = new Vector2(6f, -12f);
            fillArea.offsetMax = new Vector2(-6f, 12f);
            var fill = Pill("Fill", fillArea, Sky, true);
            var handleArea = Stretch("HandleArea", root);
            handleArea.offsetMin = new Vector2(34f, 0f);
            handleArea.offsetMax = new Vector2(-34f, 0f);
            var handle = Image("Handle", handleArea, Color.white, true);
            handle.sprite = Sprite("btn_round");
            handle.preserveAspect = true;
            handle.rectTransform.sizeDelta = new Vector2(78f, 0f);
            var s = root.gameObject.AddComponent<Slider>();
            s.fillRect = fill.rectTransform;
            s.handleRect = handle.rectTransform;
            s.targetGraphic = handle;
            s.navigation = new Navigation { mode = Navigation.Mode.None };
            s.SetValueWithoutNotify(value);
            s.onValueChanged.AddListener(v => changed(v));
            return s;
        }

        /// <summary>Horizontal meter; place <c>transform.parent</c>, set with <see cref="SetFill"/>.</summary>
        public static Image Meter(string name, Transform parent, Color color)
        {
            var bg = Pill(name, parent, Ink);
            return Pill("Fill", bg.transform, color, true);
        }

        public static RectTransform Track(Image fill) => (RectTransform)fill.transform.parent;

        public static void SetFill(Image fill, float t)
        {
            t = Mathf.Clamp01(t);
            fill.enabled = t > 0.001f;
            var rt = fill.rectTransform;
            var track = Track(fill).rect;
            float least = track.width > 1f ? Mathf.Clamp01(track.height / track.width) : 0.08f; // round ends need some length
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = new Vector2(Mathf.Max(t, least), 1f);
            rt.offsetMin = Vector2.one * 5f;
            rt.offsetMax = Vector2.one * -5f;
        }

        /// <summary>Vertical scroll area. Returns the content; children stack from the top with a fixed cell size.</summary>
        public static RectTransform ScrollGrid(string name, Transform parent, int columns, Vector2 cell, float gap = Gap, float top = 10f, float bottom = 40f)
        {
            var view = Image(name, parent, new Color(0f, 0f, 0f, 0.004f), true);
            view.gameObject.AddComponent<RectMask2D>();
            var content = Stretch("Content", view.transform);
            content.anchorMin = new Vector2(0f, 1f);
            content.pivot = new Vector2(0.5f, 1f);
            var grid = content.gameObject.AddComponent<GridLayoutGroup>();
            grid.cellSize = cell;
            grid.spacing = Vector2.one * gap;
            grid.padding = new RectOffset(0, 0, (int)top, (int)bottom);
            grid.childAlignment = TextAnchor.UpperCenter;
            grid.constraint = GridLayoutGroup.Constraint.FixedColumnCount;
            grid.constraintCount = columns;
            content.gameObject.AddComponent<ContentSizeFitter>().verticalFit = ContentSizeFitter.FitMode.PreferredSize;
            var scroll = view.gameObject.AddComponent<ScrollRect>();
            scroll.content = content;
            scroll.viewport = view.rectTransform;
            scroll.horizontal = false;
            scroll.scrollSensitivity = 40f;
            return content;
        }

        /// <summary>Scrolls a list so that one of its cards is in view.</summary>
        public static void ScrollTo(RectTransform item)
        {
            var scroll = item.GetComponentInParent<ScrollRect>();
            if (scroll == null) return;
            UnityEngine.UI.LayoutRebuilder.ForceRebuildLayoutImmediate(scroll.content);
            float room = scroll.content.rect.height - scroll.viewport.rect.height;
            scroll.StopMovement();
            if (room <= 0f) { scroll.verticalNormalizedPosition = 1f; return; }
            float middle = -item.anchoredPosition.y + (item.pivot.y - 0.5f) * item.rect.height;
            scroll.verticalNormalizedPosition = 1f - Mathf.Clamp01((middle - scroll.viewport.rect.height * 0.5f) / room);
        }

        /// <summary>Red dot that says "something to collect".</summary>
        public static GameObject Badge(Transform parent, string text = "!")
        {
            var b = Image("Badge", parent, Danger).Box(1f, 1f, -14f, -14f, 54f, 54f);
            b.sprite = Sprite("btn_round");
            Text("N", b.transform, text, 28).Inset(0f, 4f, 2f, 0f);
            return b.gameObject;
        }

        public static void Clear(Transform t)
        {
            for (int i = t.childCount - 1; i >= 0; i--)
            {
                var c = t.GetChild(i).gameObject;
                c.SetActive(false);
                UnityEngine.Object.Destroy(c);
            }
        }

        /// <summary>Procedural scope vignette: transparent circle in the middle, black outside.</summary>
        public static Sprite ScopeMask(int size = 1024)
        {
            var tex = new Texture2D(size, size, TextureFormat.Alpha8, false) { wrapMode = TextureWrapMode.Clamp };
            float r = size * 0.47f, edge = size * 0.006f, c = size * 0.5f;
            var px = new Color32[size * size];
            for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
            {
                float d = Mathf.Sqrt((x - c) * (x - c) + (y - c) * (y - c));
                float soft = Mathf.Clamp01((d - r * 0.82f) / (r * 0.18f));
                px[y * size + x] = new Color32(0, 0, 0, (byte)(Mathf.Max(Mathf.Clamp01((d - r) / edge), soft * soft * 0.55f) * 255));
            }
            tex.SetPixels32(px);
            tex.Apply(false, true);
            return UnityEngine.Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f));
        }
    }

    /// <summary>Segmented choice: one well, equal cells, the active one raised.</summary>
    public sealed class Tabs : MonoBehaviour
    {
        readonly List<Image> cells = new List<Image>();
        RectTransform marker;
        float shown;
        readonly List<Text> labels = new List<Text>();
        Action<int> pick;
        public int Current { get; private set; }
        public int Count => cells.Count;

        internal static Tabs Create(Transform parent, string[] names, Action<int> pick, int size)
        {
            var well = UIFactory.Panel("Tabs", parent, UIFactory.Ink);
            var tabs = well.gameObject.AddComponent<Tabs>();
            tabs.pick = pick;
            tabs.marker = UIFactory.Card("Marker", well.transform, UIFactory.Sky).rectTransform;
            for (int i = 0; i < names.Length; i++)
            {
                int n = i;
                var cell = UIFactory.Image(names[i], well.transform, Color.clear, true);
                cell.At(i / (float)names.Length, 0f, (i + 1) / (float)names.Length, 1f);
                var b = cell.gameObject.AddComponent<Button>();
                b.transition = Selectable.Transition.None;
                b.onClick.AddListener(() => { Sfx.Ui("ui_click"); tabs.Select(n); });
                tabs.cells.Add(cell);
                tabs.labels.Add(UIFactory.Text("Label", cell.transform, names[i], size).Fit().Inset(12f, 12f, 12f, 6f));
            }
            tabs.Paint();
            return tabs;
        }

        public void Select(int i, bool notify = true)
        {
            Current = i;
            Paint();
            if (notify) pick?.Invoke(i);
        }

        void Paint()
        {
            for (int i = 0; i < cells.Count; i++) labels[i].color = i == Current ? Color.white : UIFactory.Muted;
            if (!isActiveAndEnabled) shown = Current;
            Slide();
        }

        void OnEnable() { shown = Current; Slide(); }

        void Update()
        {
            if (shown == Current) return;
            shown = Mathf.Lerp(shown, Current, 1f - Mathf.Exp(-18f * Time.unscaledDeltaTime));
            if (Mathf.Abs(shown - Current) < 0.004f) shown = Current;
            Slide();
        }

        void Slide() { if (marker != null && cells.Count > 0) marker.At(shown / cells.Count, 0f, (shown + 1f) / cells.Count, 1f); }
    }

    /// <summary>A page comes in from the side its button is on.</summary>
    public sealed class PageMotion : MonoBehaviour
    {
        const float Time0 = 0.2f, Way = 130f;
        CanvasGroup group;
        float left, side;

        public void Play(int from)
        {
            if (group == null) group = gameObject.AddComponent<CanvasGroup>();
            side = from;
            left = Time0;
            Apply();
        }

        void OnDisable() { left = 0f; if (group != null) Apply(); }

        void Update()
        {
            if (left <= 0f) return;
            left = Mathf.Max(0f, left - Mathf.Min(UnityEngine.Time.unscaledDeltaTime, 0.034f));
            Apply();
        }

        void Apply()
        {
            float t = left / Time0;
            group.alpha = 1f - t * t;
            var rt = (RectTransform)transform;
            rt.anchoredPosition = new Vector2(side * Way * t * t, rt.anchoredPosition.y);
        }
    }

    public sealed class SafeAreaFitter : MonoBehaviour
    {
        Rect applied;

        void OnEnable() => Update();

        void Update()
        {
            var safe = Screen.safeArea;
            if (safe == applied || Screen.width <= 0) return;
            applied = safe;
            var rt = (RectTransform)transform;
            rt.anchorMin = new Vector2(safe.xMin / Screen.width, safe.yMin / Screen.height);
            rt.anchorMax = new Vector2(safe.xMax / Screen.width, safe.yMax / Screen.height);
            rt.offsetMin = rt.offsetMax = Vector2.zero;
        }
    }

    /// <summary>Button that goes slate grey when it can't be used, whatever its normal colour is.</summary>
    public sealed class GameButton : Button
    {
        public static readonly Color Off = UIFactory.Hex("5C6B86");
        public Color BaseColor = Color.white;

        protected override void DoStateTransition(SelectionState state, bool instant)
        {
            if (image != null) image.color = state == SelectionState.Disabled ? Off : BaseColor;
            base.DoStateTransition(state, instant);
        }
    }

    /// <summary>Buttons sink a little while held.</summary>
    public sealed class PressScale : MonoBehaviour, IPointerDownHandler, IPointerUpHandler
    {
        float wanted = 1f;
        public void OnPointerDown(PointerEventData e) => wanted = 0.93f;
        public void OnPointerUp(PointerEventData e) => wanted = 1f;
        void OnDisable() { wanted = 1f; transform.localScale = Vector3.one; }
        void Update()
        {
            if (transform.localScale.x != wanted) transform.localScale = Vector3.one * Mathf.MoveTowards(transform.localScale.x, wanted, Time.unscaledDeltaTime * 1.4f);
        }
    }

    /// <summary>Slides and fades content in whenever it is shown.</summary>
    public sealed class Reveal : MonoBehaviour
    {
        public float Delay, Rise = 46f;
        CanvasGroup group;
        Vector2 home;
        float time;
        bool ready;

        public static T On<T>(T c, float delay = 0f, float rise = 46f) where T : Component
        {
            var r = c.gameObject.AddComponent<Reveal>();
            r.Delay = delay;
            r.Rise = rise;
            return c;
        }

        void OnEnable() { time = 0f; if (ready) Apply(0f); }

        void Start()
        {
            group = gameObject.AddComponent<CanvasGroup>();
            home = ((RectTransform)transform).anchoredPosition;
            ready = true;
            Apply(0f);
        }

        void OnDisable() { if (ready) Apply(1f); }

        void Update()
        {
            if (time > Delay + 0.3f) return;
            time += Mathf.Min(Time.unscaledDeltaTime, 0.05f);
            Apply(1f - Mathf.Pow(1f - Mathf.Clamp01((time - Delay) / 0.26f), 3f));
        }

        void Apply(float t)
        {
            group.alpha = t;
            ((RectTransform)transform).anchoredPosition = home - new Vector2(0f, Rise * (1f - t));
        }
    }

    /// <summary>Keeps the round ends of a bar exactly half as big as its height.</summary>
    [RequireComponent(typeof(Image))]
    public sealed class PillFit : UIBehaviour
    {
        protected override void OnEnable() { base.OnEnable(); Fit(); }
        protected override void OnRectTransformDimensionsChange() => Fit();
        void Fit()
        {
            float h = ((RectTransform)transform).rect.height;
            if (h > 0.5f && TryGetComponent<Image>(out var img)) img.pixelsPerUnitMultiplier = 64f / h;
        }
    }

    public sealed class VerticalGradient : BaseMeshEffect
    {
        Color top = Color.white, bottom = Color.white;

        public void Set(Color t, Color b)
        {
            top = t;
            bottom = b;
            if (graphic != null) graphic.SetVerticesDirty();
        }

        public override void ModifyMesh(VertexHelper vh)
        {
            if (!IsActive()) return;
            var r = ((RectTransform)transform).rect;
            var v = new UIVertex();
            for (int i = 0; i < vh.currentVertCount; i++)
            {
                vh.PopulateUIVertex(ref v, i);
                v.color = (Color)v.color * Color.Lerp(bottom, top, Mathf.InverseLerp(r.yMin, r.yMax, v.position.y));
                vh.SetUIVertex(v, i);
            }
        }
    }

    /// <summary>Dark outline with a little extra weight below, drawn as copies of the letters.</summary>
    public sealed class InkOutline : BaseMeshEffect
    {
        public float Width = 3f;
        static readonly List<UIVertex> source = new List<UIVertex>(), result = new List<UIVertex>();

        public override void ModifyMesh(VertexHelper vh)
        {
            if (!IsActive()) return;
            source.Clear();
            result.Clear();
            vh.GetUIVertexStream(source);
            for (int k = 0; k < 9; k++)
            {
                float a = k * Mathf.PI / 4f;
                var off = k == 8 ? new Vector3(0f, -Width * 1.9f) : new Vector3(Mathf.Cos(a) * Width, Mathf.Sin(a) * Width - Width * 0.25f);
                for (int i = 0; i < source.Count; i++)
                {
                    var v = source[i];
                    var ink = (Color32)UIFactory.Ink;
                    ink.a = v.color.a;
                    v.color = ink;
                    v.position += off;
                    result.Add(v);
                }
            }
            result.AddRange(source);
            vh.Clear();
            vh.AddUIVertexTriangleStream(result);
        }
    }

    /// <summary>Full-screen transparent drag surface. Gameplay reads and consumes the accumulated delta.</summary>
    public sealed class DragSurface : MonoBehaviour, IInitializePotentialDragHandler, IPointerDownHandler, IDragHandler, IPointerUpHandler
    {
        int finger = int.MinValue;      // the one that aims; a second one resting on the glass must not pull along

        Vector2 accumulated, from;
        float since;
        bool tapped;
        public bool IsHeld { get; private set; }

        /// <summary>Small corrections count from the first pixel.</summary>
        public void OnInitializePotentialDrag(PointerEventData e) => e.useDragThreshold = false;
        public void OnPointerDown(PointerEventData e) { if (IsHeld) return; finger = e.pointerId; IsHeld = true; from = e.position; since = Time.unscaledTime; }
        public void OnPointerUp(PointerEventData e)
        {
            if (e.pointerId != finger) return;
            IsHeld = false;
            tapped = Time.unscaledTime - since < 0.3f && (e.position - from).magnitude < Mathf.Max(12f, Screen.dpi * 0.08f);
        }

        /// <summary>True once after a short touch that didn't move.</summary>
        public bool Tapped() { bool t = tapped; tapped = false; return t; }
        public void OnDrag(PointerEventData e) { if (e.pointerId == finger) accumulated += e.delta; }

        /// <summary>Aim with the thumb that just fired, as long as no other finger is aiming.</summary>
        public void Add(Vector2 delta) { if (!IsHeld) accumulated += delta; }

        public Vector2 Consume()
        {
            var d = accumulated;
            accumulated = Vector2.zero;
            return d;
        }

        void OnDisable()
        {
            accumulated = Vector2.zero;
            IsHeld = tapped = false;
        }
    }
}
