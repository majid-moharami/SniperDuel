using System;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.UI;
using UnityEngine.UI;

namespace SniperDuel.UI
{
    /// <summary>Minimal code-built uGUI toolkit. Portrait reference resolution 1080x1920.</summary>
    public static class UIFactory
    {
        static Font font;
        public static Font Font => font != null ? font : (font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf"));

        public static readonly Color Panel = new Color(0.05f, 0.07f, 0.1f, 0.85f);
        public static readonly Color Accent = new Color(1f, 0.62f, 0.12f);
        public static readonly Color Danger = new Color(0.9f, 0.2f, 0.18f);
        public static readonly Color Friendly = new Color(0.25f, 0.75f, 0.35f);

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

        public static RectTransform Rect(string name, Transform parent, Vector2 anchorMin, Vector2 anchorMax, Vector2 offsetMin = default, Vector2 offsetMax = default)
        {
            var go = new GameObject(name, typeof(RectTransform));
            var rt = (RectTransform)go.transform;
            rt.SetParent(parent, false);
            rt.anchorMin = anchorMin;
            rt.anchorMax = anchorMax;
            rt.offsetMin = offsetMin;
            rt.offsetMax = offsetMax;
            return rt;
        }

        public static RectTransform Stretch(string name, Transform parent) => Rect(name, parent, Vector2.zero, Vector2.one);

        public static Image Image(string name, Transform parent, Color color, bool raycast = false)
        {
            var rt = Stretch(name, parent);
            var img = rt.gameObject.AddComponent<Image>();
            img.color = color;
            img.raycastTarget = raycast;
            return img;
        }

        public static Text Text(string name, Transform parent, string text, int size, TextAnchor anchor = TextAnchor.MiddleCenter, Color? color = null)
        {
            var rt = Stretch(name, parent);
            var t = rt.gameObject.AddComponent<Text>();
            t.font = Font;
            t.text = text;
            t.fontSize = size;
            t.alignment = anchor;
            t.color = color ?? Color.white;
            t.raycastTarget = false;
            t.horizontalOverflow = HorizontalWrapMode.Wrap;
            t.verticalOverflow = VerticalWrapMode.Overflow;
            var outline = rt.gameObject.AddComponent<Outline>();
            outline.effectColor = new Color(0f, 0f, 0f, 0.6f);
            outline.effectDistance = new Vector2(2f, -2f);
            return t;
        }

        public static Button Button(string name, Transform parent, string label, Color color, Action onClick, int fontSize = 44)
        {
            var img = Image(name, parent, color, true);
            var b = img.gameObject.AddComponent<Button>();
            var colors = b.colors;
            colors.pressedColor = new Color(0.75f, 0.75f, 0.75f);
            colors.disabledColor = new Color(0.5f, 0.5f, 0.5f, 0.5f);
            b.colors = colors;
            b.onClick.AddListener(() => onClick?.Invoke());
            Text(name + "_Label", img.transform, label, fontSize);
            return b;
        }

        public static void SetLabel(Button b, string label) => b.GetComponentInChildren<Text>().text = label;

        public static InputField InputField(string name, Transform parent, string value, string placeholder)
        {
            var bg = Image(name, parent, new Color(1f, 1f, 1f, 0.92f), true);
            var field = bg.gameObject.AddComponent<InputField>();
            var text = Text(name + "_Text", bg.transform, value, 36, TextAnchor.MiddleLeft, Color.black);
            text.supportRichText = false;
            ((RectTransform)text.transform).offsetMin = new Vector2(20, 0);
            UnityEngine.Object.Destroy(text.GetComponent<Outline>());
            var ph = Text(name + "_Placeholder", bg.transform, placeholder, 36, TextAnchor.MiddleLeft, new Color(0f, 0f, 0f, 0.4f));
            ((RectTransform)ph.transform).offsetMin = new Vector2(20, 0);
            UnityEngine.Object.Destroy(ph.GetComponent<Outline>());
            field.textComponent = text;
            field.placeholder = ph;
            field.text = value;
            return field;
        }

        /// <summary>Procedural scope vignette: transparent circle in the middle, black outside.</summary>
        public static Sprite ScopeMask(int size = 512)
        {
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
            float r = size * 0.47f, edge = size * 0.012f, c = size * 0.5f;
            var px = new Color32[size * size];
            for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
            {
                float d = Mathf.Sqrt((x - c) * (x - c) + (y - c) * (y - c));
                float a = Mathf.Clamp01((d - r) / edge);
                px[y * size + x] = new Color32(0, 0, 0, (byte)(a * 255));
            }
            tex.SetPixels32(px);
            tex.Apply();
            return Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f));
        }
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
