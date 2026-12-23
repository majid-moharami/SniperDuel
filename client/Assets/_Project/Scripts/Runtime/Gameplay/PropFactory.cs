using SniperDuel.App;
using SniperDuel.Arena;
using UnityEngine;

namespace SniperDuel.Gameplay
{
    /// <summary>Armoured cover. Steel, rivets and hazard stripes, so players can tell at a glance what stops a bullet.</summary>
    public static class PropFactory
    {
        static readonly Paint Steel = new Paint("5E6874", 0.75f, 0.55f), Dark = new Paint("2C3138", 0.6f, 0.4f), Bolt = new Paint("AEB8C2", 0.9f, 0.7f),
            Yellow = new Paint("FFC21F", 0.1f, 0.45f), Black = new Paint("1B1D20", 0.1f, 0.35f), Concrete = new Paint("9DA09E", 0f, 0.12f), Glass = new Paint("3FA7D9", 0.2f, 0.9f, 0.15f);

        /// <summary>Model that fills the prop's collision box exactly; null for kinds the art pack draws.</summary>
        public static GameObject Create(string kind, Transform parent, Material kit)
        {
            if (!ArenaLayouts.PropKinds.TryGetValue(kind, out var p) || !p.Heavy) return null;
            var k = new MeshKit();
            if (kind == "bunker") Bunker(k, p.Width, p.Height, p.Depth);
            else Plate(k, p.Width, p.Height, p.Depth);
            return k.ToObject("Armour", parent, kit);
        }

        /// <summary>Diagonal warning stripes on both faces of a band.</summary>
        static void Stripes(MeshKit k, float width, float y0, float y1, float z)
        {
            float h = y1 - y0, step = h * 0.8f;
            for (int face = -1; face <= 1; face += 2)
            {
                k.Use = Yellow;
                k.Box(new Vector3(0f, (y0 + y1) * 0.5f, face * z), new Vector3(width, h, 0.012f));
                k.Use = Black;
                Vector3 inside = new Vector3(0f, 0f, 0f);
                float off = face * (z + 0.0075f);
                for (float x = -width * 0.5f; x < width * 0.5f; x += step * 2f)
                {
                    float C(float v) => Mathf.Min(v, width * 0.5f);
                    k.Quad(new Vector3(x, y0, off), new Vector3(C(x + step), y0, off), new Vector3(C(x + step + h * 0.6f), y1, off), new Vector3(C(x + h * 0.6f), y1, off), inside);
                }
            }
        }

        static void Bolts(MeshKit k, float x, float y, float z, int count, float gap)
        {
            k.Use = Bolt;
            for (int face = -1; face <= 1; face += 2)
                for (int i = 0; i < count; i++)
                    k.Rod(new Vector3(x, y + i * gap, face * z), new Vector3(x, y + i * gap, face * (z + 0.016f)), 0.022f, 0.017f, 6);
        }

        /// <summary>Thick riot plate on feet with a narrow window.</summary>
        static void Plate(MeshKit k, float w, float h, float d)
        {
            float t = d * 0.32f;
            k.Use = Steel;
            k.Box(new Vector3(0f, h * 0.3f + 0.03f, 0f), new Vector3(w * 0.94f, h * 0.6f, t), 0.02f);
            k.Box(new Vector3(0f, h * 0.93f, 0f), new Vector3(w * 0.94f, h * 0.13f, t), 0.02f);
            for (int s = -1; s <= 1; s += 2)
            {
                k.Use = Steel;
                k.Box(new Vector3(s * w * 0.35f, h * 0.76f, 0f), new Vector3(w * 0.24f, h * 0.26f, t), 0.012f);
                k.Use = Dark;
                k.Box(new Vector3(s * w * 0.475f, h * 0.5f, 0f), new Vector3(w * 0.05f, h, t * 1.7f), 0.012f);
                k.Slab(0.03f, 0.008f, new Vector2(-d * 0.5f, 0f), new Vector2(d * 0.5f, 0f), new Vector2(d * 0.5f, 0.05f), new Vector2(t * 0.6f, h * 0.36f), new Vector2(-t * 0.6f, h * 0.36f), new Vector2(-d * 0.5f, 0.05f));
                Bolts(k, s * w * 0.475f, h * 0.14f, t * 0.85f, 5, h * 0.17f);
            }
            k.Use = Glass;
            k.Box(new Vector3(0f, h * 0.76f, 0f), new Vector3(w * 0.47f, h * 0.22f, t * 0.4f));
            Stripes(k, w * 0.9f, h * 0.44f, h * 0.58f, t * 0.5f + 0.004f);
            k.Use = Dark;
            k.Box(new Vector3(0f, h * 0.2f, 0f), new Vector3(w * 0.5f, 0.05f, t + 0.05f), 0.01f);
        }

        /// <summary>Concrete block in a steel frame.</summary>
        static void Bunker(MeshKit k, float w, float h, float d)
        {
            k.Use = Concrete;
            k.Slab(w * 0.46f, 0.03f, new Vector2(-d * 0.47f, 0.05f), new Vector2(d * 0.47f, 0.05f), new Vector2(d * 0.38f, h * 0.95f), new Vector2(-d * 0.38f, h * 0.95f));
            for (int s = -1; s <= 1; s += 2)
            {
                k.Push(new Vector3(s * w * 0.42f, 0f, 0f));
                k.Use = Steel;
                k.Slab(w * 0.08f, 0.015f, new Vector2(-d * 0.5f, 0f), new Vector2(d * 0.5f, 0f), new Vector2(d * 0.42f, h), new Vector2(-d * 0.42f, h));
                Bolts(k, 0f, h * 0.18f, d * 0.455f, 4, h * 0.22f);
                k.Pop();
            }
            k.Use = Steel;
            k.Box(new Vector3(0f, h * 0.955f, 0f), new Vector3(w * 0.72f, h * 0.09f, d * 0.84f), 0.02f);
            k.Use = Dark;
            k.Box(new Vector3(0f, 0.04f, 0f), new Vector3(w * 0.98f, 0.08f, d * 0.98f), 0.02f);
            Stripes(k, w * 0.68f, h * 0.55f, h * 0.72f, d * 0.425f);
            k.Use = Bolt;
            k.Tube(new Vector3(-0.09f, h * 0.99f, 0f), new Vector3(0.09f, h * 0.99f, 0f), 0.05f, 0.032f, 10); // lifting eye
        }

        /// <summary>Loose steel pieces thrown out when armour finally gives way.</summary>
        public static void Wreck(Transform at, float width, float height, Material kit)
        {
            for (int i = 0; i < 7; i++)
            {
                var k = new MeshKit { Use = i % 3 == 0 ? Yellow : i % 3 == 1 ? Steel : Dark };
                var size = new Vector3(Random.Range(0.18f, 0.42f), Random.Range(0.12f, 0.36f), Random.Range(0.05f, 0.12f));
                k.Box(Vector3.zero, size, 0.02f);
                var go = k.ToObject("Scrap", at, kit);
                go.layer = Layers.Character;
                go.transform.localPosition = new Vector3(Random.Range(-0.45f, 0.45f) * width, Random.Range(0.2f, 0.9f) * height, 0f);
                go.transform.localRotation = Random.rotation;
                go.AddComponent<BoxCollider>().size = size;
                var body = go.AddComponent<Rigidbody>();
                body.mass = 4f;
                body.linearVelocity = new Vector3(Random.Range(-1.6f, 1.6f), Random.Range(1f, 3f), Random.Range(-2f, 2f));
                body.angularVelocity = Random.insideUnitSphere * 6f;
                Object.Destroy(go, 9f);
            }
        }
    }
}
