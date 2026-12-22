using System;
using System.Collections.Generic;
using SniperDuel.App;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.UI;
using UnityEngine.UI;

namespace SniperDuel.UI
{
    /// <summary>
    /// The game's look in code: dark navy slanted panels, an orange accent and one bold condensed font.
    /// Portrait reference resolution 1080x1920. Icons and shapes come from Resources/UI (made by tools/media).
    /// </summary>
    public static class UIFactory
    {
        public static readonly Color Navy = new Color(0.055f, 0.09f, 0.165f, 0.94f);
        public static readonly Color NavyLight = new Color(0.13f, 0.2f, 0.33f, 0.96f);
        public static readonly Color Slate = new Color(0.24f, 0.33f, 0.48f, 1f);
        public static readonly Color Accent = new Color(1f, 0.58f, 0.1f);
        public static readonly Color Danger = new Color(0.93f, 0.24f, 0.2f);
        public static readonly Color Friendly = new Color(0.27f, 0.8f, 0.42f);
        public static readonly Color Gold = new Color(1f, 0.8f, 0.25f);
        public static readonly Color GemBlue = new Color(0.35f, 0.85f, 1f);
        public static readonly Color Muted = new Color(0.68f, 0.76f, 0.88f);

        static Font font;
        public static Font Font => font != null ? font
            : font = Resources.Load<Font>("Fonts/Oswald-Bold") ?? Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");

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
            go.AddComponent<EventSystem>();
            go.AddComponent<InputSystemUIInputModule>();
            UnityEngine.Object.DontDestroyOnLoad(go);
        }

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
            scaler.matchWidthOrHeight = 0.5f;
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

        /// <summary>Anchors a rect to a fraction of its parent: left, bottom, right, top in 0..1.</summary>
        public static T At<T>(this T c, float x0, float y0, float x1, float y1) where T : Component
        {
            var rt = (RectTransform)c.transform;
            rt.anchorMin = new Vector2(x0, y0);
            rt.anchorMax = new Vector2(x1, y1);
            rt.offsetMin = rt.offsetMax = Vector2.zero;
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

        // ---------------------------------------------------------------- elements

        public static Image Image(string name, Transform parent, Color color, bool raycast = false)
        {
            var img = Stretch(name, parent).gameObject.AddComponent<Image>();
            img.color = color;
            img.raycastTarget = raycast;
            return img;
        }

        public static Image Panel(string name, Transform parent, Color color, bool slant = false, bool raycast = false)
        {
            var img = Image(name, parent, color, raycast);
            img.sprite = Sprite(slant ? "panel_slant" : "panel_round");
            img.type = UnityEngine.UI.Image.Type.Sliced;
            img.pixelsPerUnitMultiplier = 1.3f;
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

        public static Text Text(string name, Transform parent, string text, int size, TextAnchor anchor = TextAnchor.MiddleCenter, Color? color = null)
        {
            var t = Stretch(name, parent).gameObject.AddComponent<Text>();
            t.font = Font;
            t.text = text;
            t.fontSize = size;
            t.alignment = anchor;
            t.color = color ?? Color.white;
            t.raycastTarget = false;
            t.horizontalOverflow = HorizontalWrapMode.Wrap;
            t.verticalOverflow = VerticalWrapMode.Overflow;
            var shadow = t.gameObject.AddComponent<Shadow>();
            shadow.effectColor = new Color(0f, 0f, 0f, 0.55f);
            shadow.effectDistance = new Vector2(2f, -3f);
            return t;
        }

        public static Button Button(string name, Transform parent, string label, Color color, Action onClick, int fontSize = 44, string icon = null, bool slant = true, string sound = "ui_click")
        {
            var img = Panel(name, parent, color, slant, true);
            var b = img.gameObject.AddComponent<GameButton>();
            b.BaseColor = color;
            var colors = b.colors;
            colors.highlightedColor = Color.white;
            colors.selectedColor = Color.white;
            colors.pressedColor = new Color(0.78f, 0.78f, 0.78f);
            colors.disabledColor = Color.white; // GameButton turns grey instead of dimming its own colour
            colors.fadeDuration = 0.05f;
            b.colors = colors;
            b.navigation = new Navigation { mode = Navigation.Mode.None };
            b.onClick.AddListener(() => { if (sound != null) Sfx.Ui(sound); onClick?.Invoke(); });
            img.gameObject.AddComponent<PressScale>();
            if (icon != null)
            {
                var i = Icon(icon, img.transform, Color.white);
                if (string.IsNullOrEmpty(label)) i.At(0.2f, 0.2f, 0.8f, 0.8f);
                else i.Box(0f, 0.5f, fontSize * 1.35f, 0f, fontSize * 1.25f, fontSize * 1.25f);
            }
            var t = Text("Label", img.transform, label, fontSize);
            if (icon != null && !string.IsNullOrEmpty(label)) t.rectTransform.offsetMin = new Vector2(fontSize * 1.7f, 0f);
            return b;
        }

        public static void SetColor(Button b, Color color)
        {
            if (b is GameButton g) g.BaseColor = color;
            b.image.color = color;
        }

        public static void SetLabel(Button b, string label) => b.GetComponentInChildren<Text>().text = label;

        public static InputField InputField(string name, Transform parent, string value, string placeholder)
        {
            var bg = Panel(name, parent, new Color(1f, 1f, 1f, 0.94f), false, true);
            var field = bg.gameObject.AddComponent<InputField>();
            var text = Text("Text", bg.transform, value, 38, TextAnchor.MiddleLeft, new Color(0.06f, 0.1f, 0.18f));
            text.supportRichText = false;
            text.rectTransform.offsetMin = new Vector2(28, 0);
            UnityEngine.Object.Destroy(text.GetComponent<Shadow>());
            var ph = Text("Placeholder", bg.transform, placeholder, 38, TextAnchor.MiddleLeft, new Color(0f, 0f, 0f, 0.35f));
            ph.rectTransform.offsetMin = new Vector2(28, 0);
            UnityEngine.Object.Destroy(ph.GetComponent<Shadow>());
            field.textComponent = text;
            field.placeholder = ph;
            field.text = value;
            return field;
        }

        public static Slider Slider(string name, Transform parent, float value, Action<float> changed)
        {
            var root = Stretch(name, parent);
            var track = Panel("Track", root, new Color(0f, 0f, 0f, 0.45f), false, true).At(0f, 0.36f, 1f, 0.64f);
            var fillArea = Stretch("FillArea", root).At(0f, 0.36f, 1f, 0.64f);
            var fill = Panel("Fill", fillArea, Accent);
            var handleArea = Stretch("HandleArea", root);
            handleArea.offsetMin = new Vector2(28f, 0f);
            handleArea.offsetMax = new Vector2(-28f, 0f);
            var handle = Panel("Handle", handleArea, Color.white, false, true);
            handle.rectTransform.sizeDelta = new Vector2(56f, 0f);
            var s = root.gameObject.AddComponent<Slider>();
            s.fillRect = fill.rectTransform;
            s.handleRect = handle.rectTransform;
            s.targetGraphic = handle;
            s.navigation = new Navigation { mode = Navigation.Mode.None };
            s.SetValueWithoutNotify(value);
            s.onValueChanged.AddListener(v => changed(v));
            return s;
        }

        /// <summary>Horizontal meter; set with <see cref="SetFill"/>.</summary>
        public static Image Meter(string name, Transform parent, Color color)
        {
            var bg = Panel(name, parent, new Color(0f, 0f, 0f, 0.5f));
            bg.pixelsPerUnitMultiplier = 3f;
            var fill = Panel("Fill", bg.transform, color);
            fill.pixelsPerUnitMultiplier = 3f;
            return fill;
        }

        public static void SetFill(Image fill, float t)
        {
            t = Mathf.Clamp01(t);
            fill.enabled = t > 0.001f;
            fill.rectTransform.anchorMax = new Vector2(Mathf.Max(t, 0.05f), 1f);
            fill.rectTransform.offsetMin = Vector2.one * 3f;
            fill.rectTransform.offsetMax = Vector2.one * -3f;
        }

        /// <summary>Vertical scroll area. Returns the content; children stack from the top with a fixed cell size.</summary>
        public static RectTransform ScrollGrid(string name, Transform parent, int columns, Vector2 cell, float gap)
        {
            var view = Image(name, parent, new Color(0f, 0f, 0f, 0.004f), true);
            view.gameObject.AddComponent<RectMask2D>();
            var content = Stretch("Content", view.transform);
            content.anchorMin = new Vector2(0f, 1f);
            content.pivot = new Vector2(0.5f, 1f);
            var grid = content.gameObject.AddComponent<GridLayoutGroup>();
            grid.cellSize = cell;
            grid.spacing = Vector2.one * gap;
            grid.padding = new RectOffset(0, 0, 8, 40);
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

    public sealed class SafeAreaFitter : MonoBehaviour
    {
        Rect applied;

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
        static readonly Color Off = new Color(0.27f, 0.32f, 0.41f, 0.9f);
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
        public void OnPointerDown(PointerEventData e) => wanted = 0.94f;
        public void OnPointerUp(PointerEventData e) => wanted = 1f;
        void OnDisable() { wanted = 1f; transform.localScale = Vector3.one; }
        void Update() => transform.localScale = Vector3.one * Mathf.MoveTowards(transform.localScale.x, wanted, Time.unscaledDeltaTime * 1.2f);
    }

    /// <summary>Full-screen transparent drag surface. Gameplay reads and consumes the accumulated delta.</summary>
    public sealed class DragSurface : MonoBehaviour, IPointerDownHandler, IDragHandler, IPointerUpHandler
    {
        Vector2 accumulated;
        public bool IsHeld { get; private set; }

        public void OnPointerDown(PointerEventData e) => IsHeld = true;
        public void OnPointerUp(PointerEventData e) => IsHeld = false;
        public void OnDrag(PointerEventData e) => accumulated += e.delta;

        public Vector2 Consume()
        {
            var d = accumulated;
            accumulated = Vector2.zero;
            return d;
        }

        void OnDisable()
        {
            accumulated = Vector2.zero;
            IsHeld = false;
        }
    }
}
