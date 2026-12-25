using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace SniperDuel.UI
{
    /// <summary>
    /// Movement stick. It appears under the thumb anywhere in its area (the whole screen in a duel) and follows when the
    /// thumb runs past the rim, so nobody has to look down for it.
    /// </summary>
    public sealed class VirtualStick : MonoBehaviour, IPointerDownHandler, IDragHandler, IPointerUpHandler
    {
        const float DeadZone = 0.14f;

        RectTransform area, ring, knob;
        CanvasGroup group;
        Vector2 home, corner;
        float radius;
        int pointer = int.MinValue;

        /// <summary>Right and up, length 0..1.</summary>
        public Vector2 Value { get; private set; }
        public bool Held => pointer != int.MinValue;

        public static VirtualStick Create(string name, Transform parent, float radius, Color color, Vector2 rest)
        {
            var hit = UIFactory.Image(name, parent, new Color(0f, 0f, 0f, 0f), true);
            var s = hit.gameObject.AddComponent<VirtualStick>();
            s.area = hit.rectTransform;
            s.radius = radius;
            s.corner = rest;
            var ring = UIFactory.Image("Ring", hit.transform, new Color(1f, 1f, 1f, 0.9f));
            ring.sprite = UIFactory.Sprite("stick_ring");
            ring.Box(0.5f, 0.5f, 0f, 0f, radius * 2.3f, radius * 2.3f);
            s.ring = ring.rectTransform;
            s.group = ring.gameObject.AddComponent<CanvasGroup>();
            var knob = UIFactory.Image("Knob", ring.transform, color);
            knob.sprite = UIFactory.Sprite("stick_knob");
            knob.Box(0.5f, 0.5f, 0f, 0f, radius * 1.05f, radius * 1.05f);
            s.knob = knob.rectTransform;
            s.Release();
            return s;
        }

        /// <summary>Where the ring waits: measured from the right and bottom edge of the area.</summary>
        Vector2 Rest => new Vector2(area.rect.width * 0.5f + corner.x, -area.rect.height * 0.5f + corner.y);

        void OnRectTransformDimensionsChange() { if (ring != null && !Held) ring.anchoredPosition = home = Rest; }
        void OnEnable() { if (ring != null && !Held) ring.anchoredPosition = home = Rest; }

        Vector2 Local(PointerEventData e)
        {
            RectTransformUtility.ScreenPointToLocalPointInRectangle(area, e.position, e.pressEventCamera, out var p);
            return p - area.rect.center;
        }

        public void OnPointerDown(PointerEventData e)
        {
            if (Held) return;
            pointer = e.pointerId;
            home = Local(e);
            Set(home);
        }

        public void OnDrag(PointerEventData e)
        {
            if (e.pointerId == pointer) Set(Local(e));
        }

        public void OnPointerUp(PointerEventData e)
        {
            if (e.pointerId == pointer) Release();
        }

        void Set(Vector2 at)
        {
            Vector2 d = at - home;
            if (d.magnitude > radius) { home = at - d.normalized * radius; d = at - home; }
            ring.anchoredPosition = home;
            knob.anchoredPosition = d;
            group.alpha = 1f;
            float m = d.magnitude / radius;
            Value = m < DeadZone ? Vector2.zero : d.normalized * Mathf.InverseLerp(DeadZone, 0.95f, m);
        }

        void Release()
        {
            pointer = int.MinValue;
            Value = Vector2.zero;
            home = Rest;
            ring.anchoredPosition = home;
            knob.anchoredPosition = Vector2.zero;
            group.alpha = 0.55f;
        }

        void OnDisable() { if (ring != null) Release(); }
    }
}
