using System.Collections.Generic;
using SniperDuel.Content;
using UnityEngine;

namespace SniperDuel.Gameplay
{
    /// <summary>
    /// The rifles the art pack doesn't have. Every rifle is its own design: outline, scope, magazine, stock and
    /// extras. Gun space: +Z towards the target, +Y up, the trigger hand at (0, 0, -0.115), the other hand under
    /// z 0.23. Parts marked "skin" take the colour of the equipped rifle skin.
    /// </summary>
    public static class RifleFactory
    {
        public const string PackRifle = "rifle_scout"; // drawn with the art pack's model

        sealed class Built
        {
            public Mesh Mesh;
            public Vector3 Muzzle;
        }

        static readonly Dictionary<string, Built> cache = new Dictionary<string, Built>();

        static readonly Paint Black = new Paint("23262B", 0.35f, 0.45f), Dark = new Paint("33373E", 0.45f, 0.5f), Steel = new Paint("7E8791", 0.85f, 0.62f),
            Bright = new Paint("B9C2CC", 0.9f, 0.75f), Rubber = new Paint("1A1C1F", 0f, 0.15f), Skin = new Paint("FFFFFF", 0.1f, 0.55f, 0f, 1f),
            Wood = new Paint("8A4F2A", 0f, 0.6f), WoodDark = new Paint("5E3319", 0f, 0.5f), Brass = new Paint("D9A441", 0.9f, 0.7f), Leather = new Paint("4A2D1B", 0f, 0.25f),
            Glass = new Paint("4FB9E8", 0.2f, 0.95f, 0.25f), Olive = new Paint("5B6248", 0f, 0.3f), White = new Paint("E8EDF2", 0.1f, 0.6f), Plasma = new Paint("FFFFFF", 0f, 0.5f, 1.1f, 1f);

        /// <summary>The art pack's rifle with a full-length stock, made by ArtBuilder. Painted with the pack's own skins.</summary>
        public const string PackMesh = "Weapons/Scout";

        /// <summary>Adds the rifle under <paramref name="parent"/>; null when the art pack's rifle should be used.</summary>
        public static GameObject Create(string weaponId, Transform parent, Material material, out Vector3 muzzle)
        {
            var built = Get(weaponId);
            muzzle = Vector3.zero;
            if (built == null) return null;
            muzzle = built.Muzzle;
            var go = new GameObject("Rifle_" + weaponId);
            go.transform.SetParent(parent, false);
            go.AddComponent<MeshFilter>().sharedMesh = built.Mesh;
            go.AddComponent<MeshRenderer>().sharedMaterial = material;
            return go;
        }

        /// <summary>A rifle in one of the skins, for menus. Falls back to the default rifle when a mesh is missing.</summary>
        public static GameObject CreatePainted(string weaponId, Transform parent, GameContent content, string skin, string hero)
        {
            Material Paint(string id) => id == PackRifle ? content.GetRifleSkin(skin, hero) : content.GetRifleKit(skin, hero);
            return Create(weaponId, parent, Paint(weaponId), out _) ?? Create("rifle_hawk", parent, Paint("rifle_hawk"), out _);
        }

        static Built Get(string id)
        {
            if (id == null) return null;
            if (cache.TryGetValue(id, out var b) && b.Mesh != null) return b;
            if (id == PackRifle)
            {
                var mesh = Resources.Load<Mesh>(PackMesh);
                return mesh == null ? null : cache[id] = new Built { Mesh = mesh, Muzzle = new Vector3(0f, 0.095f, mesh.bounds.max.z) };
            }
            var k = new MeshKit();
            Vector3 muzzle;
            switch (id)
            {
                case "rifle_viper": muzzle = Viper(k); break;
                case "rifle_breaker": muzzle = Breaker(k); break;
                case "rifle_hawk": muzzle = Hawk(k); break;
                case "rifle_longbow": muzzle = Longbow(k); break;
                case "rifle_arc": muzzle = Arc(k); break;
                default: return null;
            }
            muzzle = Fit(k, id, muzzle);
            return cache[id] = new Built { Mesh = k.ToMesh(id), Muzzle = muzzle };
        }

        /// <summary>Where every butt plate ends: 0.33 m behind the trigger, the length of a real stock. HeroModel holds the rifle this much further out.</summary>
        public const float Butt = -0.375f;

        /// <summary>
        /// Brings a design to real sizes: full stock, barrel cut to the given length, everything a little slimmer.
        /// Heights shrink evenly, so stock, grip, receiver and scope keep their proportions.
        /// </summary>
        static Vector3 Fit(MeshKit k, string id, Vector3 muzzle)
        {
            const float Hand = -0.1f, Fore = 0.24f, Slim = 0.84f, Axis = 0.07f;
            float tip = id == "rifle_viper" ? 0.4f : id == "rifle_breaker" ? 0.72f : id == "rifle_hawk" ? 0.78f : id == "rifle_longbow" ? 0.72f : 0.64f;
            float back = (Hand - Butt) / (Hand - k.Min.z), front = (tip - Fore) / (muzzle.z - Fore);
            Vector3 Map(Vector3 p) => new Vector3(p.x * Slim, Axis + (p.y - Axis) * Slim,
                p.z < Hand ? Hand + (p.z - Hand) * back : p.z > Fore ? Fore + (p.z - Fore) * front : p.z);
            k.Deform(Map);
            return Map(muzzle);
        }

        static Vector2 P(float z, float y) => new Vector2(z, y);
        static Vector3 At(float y, float z) => new Vector3(0f, y, z);

        static void Grip(MeshKit k, Paint paint, float lean = 0.035f)
        {
            k.Use = paint;
            k.Slab(0.019f, 0.006f, P(-0.145f, 0.035f), P(-0.085f, 0.035f), P(-0.095f - lean * 0.6f, -0.085f), P(-0.15f - lean, -0.085f));
        }

        static void Trigger(MeshKit k, float z = -0.05f)
        {
            k.Use = Dark;
            k.Box(At(-0.028f, z), new Vector3(0.012f, 0.006f, 0.085f));
            k.Box(At(-0.008f, z + 0.042f), new Vector3(0.012f, 0.045f, 0.006f));
            k.Use = Steel;
            k.Box(At(-0.004f, z - 0.004f), new Vector3(0.007f, 0.036f, 0.008f), 0.002f);
        }

        /// <summary>Scope with bells at both ends, turrets, rings and coloured glass.</summary>
        static void Scope(MeshKit k, float y, float from, float to, float tube, float bell, Paint body, Paint ring)
        {
            float len = to - from;
            k.Use = body;
            k.Rod(At(y, from + len * 0.2f), At(y, to - len * 0.3f), tube, -1f, 14);
            k.Rod(At(y, to - len * 0.3f), At(y, to - len * 0.16f), tube, bell, 16, false, false);
            k.Tube(At(y, to - len * 0.16f), At(y, to), bell, bell * 0.86f, 16);
            k.Rod(At(y, from + len * 0.2f), At(y, from + len * 0.12f), tube, bell * 0.85f, 16, false, false);
            k.Tube(At(y, from), At(y, from + len * 0.12f), bell * 0.85f, bell * 0.7f, 16);
            k.Use = Glass;
            k.Rod(At(y, to - 0.012f), At(y, to - 0.008f), bell * 0.87f, -1f, 16);
            k.Rod(At(y, from + 0.012f), At(y, from + 0.008f), bell * 0.71f, -1f, 16);
            k.Use = ring;
            float mid = from + len * 0.42f;
            k.Rod(At(y + tube * 0.8f, mid), At(y + tube + 0.018f, mid), 0.013f, -1f, 10);
            k.Rod(new Vector3(tube * 0.8f, y, mid), new Vector3(tube + 0.018f, y, mid), 0.013f, -1f, 10);
            k.Tube(At(y, from + len * 0.28f - 0.008f), At(y, from + len * 0.28f + 0.008f), tube + 0.005f, tube * 0.9f, 14);
            k.Tube(At(y, to - len * 0.36f - 0.008f), At(y, to - len * 0.36f + 0.008f), tube + 0.005f, tube * 0.9f, 14);
        }

        static void Mounts(MeshKit k, float rail, float scope, float a, float b)
        {
            k.Use = Dark;
            foreach (float z in new[] { a, b }) k.Box(At((rail + scope) * 0.5f, z), new Vector3(0.018f, scope - rail, 0.022f), 0.003f);
        }

        static void Rail(MeshKit k, float y, float from, float to)
        {
            k.Use = Black;
            k.Box(At(y, (from + to) * 0.5f), new Vector3(0.022f, 0.008f, to - from));
            for (float z = from + 0.008f; z < to; z += 0.018f) k.Box(At(y + 0.006f, z), new Vector3(0.024f, 0.006f, 0.009f));
        }

        static void Bipod(MeshKit k, float y, float z, bool folded, float length)
        {
            k.Use = Dark;
            k.Box(At(y, z), new Vector3(0.05f, 0.022f, 0.03f), 0.004f);
            for (int s = -1; s <= 1; s += 2)
            {
                Vector3 top = new Vector3(s * 0.026f, y - 0.005f, z), foot = folded ? top + new Vector3(s * 0.006f, -0.012f, length) : top + new Vector3(s * 0.08f, -length, 0.03f);
                k.Use = Steel;
                k.Rod(top, Vector3.Lerp(top, foot, 0.6f), 0.0085f, -1f, 8);
                k.Use = Bright;
                k.Rod(Vector3.Lerp(top, foot, 0.55f), foot, 0.0055f, -1f, 8);
                k.Use = Rubber;
                k.Rod(Vector3.Lerp(top, foot, 0.94f), foot, 0.011f, -1f, 8);
            }
        }

        // ------------------------------------------------------------------ designs

        /// <summary>Compact carbine: curved magazine, short barrel, fore grip, carry handle with a small sight.</summary>
        static Vector3 Viper(MeshKit k)
        {
            k.Use = Skin;
            k.Slab(0.027f, 0.008f, P(-0.43f, 0.105f), P(-0.43f, -0.045f), P(-0.4f, -0.06f), P(-0.3f, -0.035f), P(-0.17f, -0.02f), P(-0.15f, 0.02f), P(-0.07f, 0.022f), P(-0.03f, 0.105f), P(-0.12f, 0.125f), P(-0.36f, 0.125f));
            k.Use = Black;
            k.Slab(0.0245f, 0.006f, P(-0.09f, 0.03f), P(0.04f, 0.005f), P(0.13f, -0.015f), P(0.28f, -0.01f), P(0.315f, 0.03f), P(0.3f, 0.1f), P(-0.06f, 0.105f));
            k.Use = Skin;
            k.Slab(0.0275f, 0.004f, P(0.06f, 0.035f), P(0.25f, 0.035f), P(0.28f, 0.085f), P(0.03f, 0.085f));
            k.Use = Rubber;
            k.Slab(0.03f, 0.006f, P(-0.455f, 0.11f), P(-0.455f, -0.05f), P(-0.425f, -0.052f), P(-0.425f, 0.112f));
            Grip(k, Rubber, 0.02f);
            Trigger(k, -0.045f);
            // Curved magazine.
            k.Use = Dark;
            k.Slab(0.016f, 0.004f, P(0.02f, 0.01f), P(0.085f, 0.01f), P(0.1f, -0.08f), P(0.135f, -0.15f), P(0.072f, -0.172f), P(0.036f, -0.095f));
            k.Use = Brass;
            k.Box(At(-0.075f, 0.066f), new Vector3(0.034f, 0.05f, 0.006f));
            // Vertical fore grip.
            k.Use = Rubber;
            k.Slab(0.016f, 0.005f, P(0.19f, -0.005f), P(0.235f, -0.005f), P(0.228f, -0.095f), P(0.198f, -0.095f));
            // Open carry handle with a stubby sight.
            k.Use = Black;
            k.Slab(0.013f, 0.003f, P(-0.17f, 0.115f), P(-0.14f, 0.115f), P(-0.115f, 0.158f), P(-0.15f, 0.158f));
            k.Slab(0.013f, 0.003f, P(0.09f, 0.095f), P(0.12f, 0.095f), P(0.1f, 0.158f), P(0.065f, 0.158f));
            Rail(k, 0.16f, -0.16f, 0.11f);
            k.Use = Black;
            k.Box(At(0.2f, -0.03f), new Vector3(0.05f, 0.062f, 0.13f), 0.012f);
            k.Use = Skin;
            k.Box(At(0.234f, -0.03f), new Vector3(0.03f, 0.008f, 0.09f), 0.003f);
            k.Use = Glass;
            k.Box(At(0.203f, 0.037f), new Vector3(0.036f, 0.044f, 0.004f));
            k.Box(At(0.203f, -0.097f), new Vector3(0.032f, 0.038f, 0.004f));
            // Short barrel with a slotted flash hider.
            k.Use = Steel;
            k.Rod(At(0.062f, 0.3f), At(0.062f, 0.43f), 0.0135f, -1f, 12);
            k.Use = Black;
            k.Tube(At(0.062f, 0.4f), At(0.062f, 0.5f), 0.0205f, 0.011f, 12);
            k.Use = Skin;
            k.Tube(At(0.062f, 0.415f), At(0.062f, 0.425f), 0.0225f, 0.02f, 12);
            return At(0.062f, 0.5f);
        }

        /// <summary>Anti-materiel cannon: slab-sided, fat fluted barrel, huge muzzle brake, bipod, drum-sized magazine.</summary>
        static Vector3 Breaker(MeshKit k)
        {
            k.Use = Dark;
            k.Slab(0.034f, 0.008f, P(-0.2f, 0.12f), P(-0.2f, 0.02f), P(-0.15f, 0.015f), P(0.24f, 0.0f), P(0.29f, 0.02f), P(0.29f, 0.12f), P(0.25f, 0.135f), P(-0.17f, 0.135f));
            k.Use = Skin;
            k.Slab(0.037f, 0.005f, P(-0.16f, 0.112f), P(-0.13f, 0.05f), P(0.05f, 0.04f), P(0.09f, 0.112f));
            for (int i = 0; i < 4; i++) k.Slab(0.037f, 0.003f, P(0.125f + i * 0.04f, 0.045f), P(0.145f + i * 0.04f, 0.045f), P(0.16f + i * 0.04f, 0.11f), P(0.14f + i * 0.04f, 0.11f));
            // Skeleton stock with a recoil spring.
            k.Use = Black;
            k.Slab(0.02f, 0.005f, P(-0.2f, 0.115f), P(-0.45f, 0.115f), P(-0.45f, 0.085f), P(-0.2f, 0.08f));
            k.Slab(0.016f, 0.005f, P(-0.2f, 0.045f), P(-0.235f, 0.03f), P(-0.45f, -0.045f), P(-0.45f, -0.012f), P(-0.24f, 0.062f), P(-0.2f, 0.072f));
            k.Use = Skin;
            k.Box(At(0.126f, -0.33f), new Vector3(0.036f, 0.022f, 0.14f), 0.008f);
            k.Use = Bright;
            for (int i = 0; i < 6; i++) k.Tube(At(0.03f, -0.44f + i * 0.026f), At(0.03f, -0.428f + i * 0.026f), 0.021f, 0.014f, 12);
            k.Use = Rubber;
            k.Slab(0.028f, 0.008f, P(-0.49f, 0.13f), P(-0.49f, -0.065f), P(-0.445f, -0.065f), P(-0.445f, 0.13f));
            Grip(k, Rubber);
            Trigger(k);
            // Box magazine with visible rounds.
            k.Use = Black;
            k.Slab(0.028f, 0.006f, P(0.02f, 0.01f), P(0.15f, 0.005f), P(0.155f, -0.125f), P(0.03f, -0.13f));
            k.Use = Skin;
            k.Box(At(-0.122f, 0.092f), new Vector3(0.06f, 0.018f, 0.13f), 0.004f);
            k.Use = Brass;
            for (int i = 0; i < 3; i++) k.Rod(new Vector3(0.0285f, -0.03f - i * 0.03f, 0.05f), new Vector3(0.0285f, -0.03f - i * 0.03f, 0.125f), 0.0075f, 0.004f, 8);
            // Bolt.
            k.Use = Bright;
            k.Rod(new Vector3(0.034f, 0.1f, -0.1f), new Vector3(0.075f, 0.085f, -0.105f), 0.0075f, -1f, 8);
            k.Dome(new Vector3(0.08f, 0.083f, -0.105f), Vector3.one * 0.015f, -1f, 1f, 10, 6);
            // Barrel: fat, fluted, with a square three-port brake.
            k.Use = Steel;
            k.Rod(At(0.085f, 0.28f), At(0.085f, 0.72f), 0.024f, 0.021f, 14);
            k.Use = Black;
            for (int i = 0; i < 6; i++)
            {
                float a = i * Mathf.PI / 3f;
                var o = new Vector3(Mathf.Cos(a), Mathf.Sin(a), 0f) * 0.0235f;
                k.Rod(At(0.085f, 0.33f) + o, At(0.085f, 0.62f) + o, 0.0045f, -1f, 6);
            }
            k.Use = Dark;
            for (int i = 0; i < 3; i++) k.Slab(0.05f - i * 0.004f, 0.006f, P(0.72f + i * 0.05f, 0.055f), P(0.745f + i * 0.05f, 0.048f), P(0.757f + i * 0.05f, 0.122f), P(0.732f + i * 0.05f, 0.115f));
            k.Rod(At(0.085f, 0.7f), At(0.085f, 0.87f), 0.026f, -1f, 12);
            Rail(k, 0.139f, -0.17f, 0.24f);
            Mounts(k, 0.14f, 0.186f, 0.0f, 0.1f);
            Scope(k, 0.186f, -0.09f, 0.21f, 0.019f, 0.032f, Black, Skin);
            Bipod(k, 0.05f, 0.35f, true, 0.24f);
            // Carry handle.
            k.Use = Black;
            k.Rod(new Vector3(-0.03f, 0.15f, 0.24f), new Vector3(-0.055f, 0.185f, 0.3f), 0.007f, -1f, 8);
            k.Rod(new Vector3(-0.055f, 0.185f, 0.3f), new Vector3(-0.055f, 0.185f, 0.4f), 0.012f, -1f, 10);
            return At(0.085f, 0.87f);
        }

        /// <summary>Slim marksman rifle: very long suppressed barrel, thumbhole stock, oversized scope with a sunshade.</summary>
        static Vector3 Hawk(MeshKit k)
        {
            // Thumbhole stock in one flowing line.
            k.Use = Skin;
            k.Slab(0.021f, 0.008f, P(-0.47f, 0.085f), P(-0.47f, -0.055f), P(-0.4f, -0.06f), P(-0.31f, -0.02f), P(-0.235f, -0.005f), P(-0.17f, 0.035f), P(-0.05f, 0.03f), P(0.1f, 0.012f), P(0.34f, 0.022f), P(0.4f, 0.045f), P(0.4f, 0.066f), P(-0.14f, 0.075f), P(-0.27f, 0.07f), P(-0.34f, 0.095f));
            k.Use = Black;
            k.Slab(0.018f, 0.006f, P(-0.155f, 0.045f), P(-0.08f, 0.04f), P(-0.11f, -0.075f), P(-0.17f, -0.08f));
            k.Slab(0.014f, 0.004f, P(-0.165f, -0.06f), P(-0.12f, -0.075f), P(-0.27f, -0.045f), P(-0.33f, -0.03f), P(-0.32f, -0.012f));
            k.Use = Rubber;
            k.Slab(0.023f, 0.006f, P(-0.495f, 0.09f), P(-0.495f, -0.06f), P(-0.465f, -0.06f), P(-0.465f, 0.09f));
            k.Use = Dark;
            k.Box(At(0.112f, -0.33f), new Vector3(0.03f, 0.022f, 0.13f), 0.009f);
            k.Rod(At(0.08f, -0.3f), At(0.108f, -0.3f), 0.006f, -1f, 8);
            k.Rod(At(0.08f, -0.36f), At(0.108f, -0.36f), 0.006f, -1f, 8);
            Trigger(k);
            // Round receiver, slim barrel, long suppressor.
            k.Use = Steel;
            k.Rod(At(0.082f, -0.19f), At(0.082f, 0.13f), 0.0205f, -1f, 14);
            k.Use = Bright;
            k.Rod(new Vector3(0.018f, 0.082f, -0.13f), new Vector3(0.062f, 0.055f, -0.14f), 0.006f, -1f, 8);
            k.Dome(new Vector3(0.066f, 0.052f, -0.14f), Vector3.one * 0.012f, -1f, 1f, 10, 6);
            k.Use = Black;
            k.Rod(At(0.082f, 0.13f), At(0.082f, 0.66f), 0.0145f, 0.0115f, 12);
            k.Rod(At(0.082f, 0.62f), At(0.082f, 0.9f), 0.0225f, -1f, 14);
            k.Use = Skin;
            k.Tube(At(0.082f, 0.645f), At(0.082f, 0.66f), 0.0238f, 0.02f, 14);
            k.Tube(At(0.082f, 0.87f), At(0.082f, 0.88f), 0.0238f, 0.02f, 14);
            k.Use = Black;
            k.Slab(0.013f, 0.003f, P(0.0f, 0.03f), P(0.07f, 0.028f), P(0.068f, -0.035f), P(0.008f, -0.035f));
            Rail(k, 0.105f, -0.15f, 0.1f);
            Mounts(k, 0.106f, 0.16f, 0.005f, 0.095f);
            Scope(k, 0.162f, -0.095f, 0.23f, 0.017f, 0.031f, Black, Bright);
            k.Use = Black;
            k.Tube(At(0.162f, 0.225f), At(0.162f, 0.31f), 0.0315f, 0.028f, 16); // sunshade
            k.Use = Skin;
            k.Tube(At(0.162f, 0.29f), At(0.162f, 0.302f), 0.033f, 0.031f, 16);
            Bipod(k, 0.036f, 0.37f, true, 0.2f);
            return At(0.082f, 0.9f);
        }

        /// <summary>Old hunting rifle: carved walnut, blued steel, brass fittings and a leather sling.</summary>
        static Vector3 Longbow(MeshKit k)
        {
            k.Use = Wood;
            k.Slab(0.0225f, 0.01f, P(-0.48f, 0.06f), P(-0.485f, -0.075f), P(-0.45f, -0.085f), P(-0.3f, -0.045f), P(-0.2f, -0.03f), P(-0.14f, -0.02f), P(-0.08f, 0.008f), P(0.1f, 0.002f), P(0.3f, 0.018f), P(0.46f, 0.035f), P(0.5f, 0.048f), P(0.5f, 0.064f), P(-0.08f, 0.072f), P(-0.16f, 0.045f), P(-0.22f, 0.035f), P(-0.3f, 0.062f));
            k.Use = WoodDark;
            k.Slab(0.0245f, 0.004f, P(-0.2f, 0.022f), P(-0.17f, 0.03f), P(-0.125f, -0.002f), P(-0.155f, -0.014f));
            for (int i = 0; i < 7; i++) k.Slab(0.024f, 0.003f, P(0.12f + i * 0.022f, 0.018f), P(0.13f + i * 0.022f, 0.018f), P(0.14f + i * 0.022f, 0.052f), P(0.13f + i * 0.022f, 0.052f));
            k.Use = Skin; // painted band on the stock
            k.Slab(0.024f, 0.004f, P(-0.4f, 0.058f), P(-0.4f, -0.066f), P(-0.36f, -0.055f), P(-0.36f, 0.058f));
            k.Use = Brass;
            k.Slab(0.024f, 0.004f, P(-0.5f, 0.064f), P(-0.505f, -0.08f), P(-0.478f, -0.082f), P(-0.474f, 0.062f));
            k.Tube(At(0.07f, 0.3f), At(0.07f, 0.315f), 0.03f, 0.018f, 12);
            k.Tube(At(0.07f, 0.47f), At(0.07f, 0.485f), 0.027f, 0.016f, 12);
            k.Rod(new Vector3(0.02f, 0.02f, -0.02f), new Vector3(0.026f, 0.02f, -0.02f), 0.012f, -1f, 12);
            // Blued action and tapered barrel with iron sights.
            k.Use = new Paint("2B3240", 0.85f, 0.75f);
            k.Rod(At(0.085f, -0.15f), At(0.085f, 0.1f), 0.02f, -1f, 14);
            k.Rod(At(0.085f, 0.1f), At(0.085f, 0.84f), 0.0175f, 0.011f, 14);
            k.Box(At(0.107f, 0.8f), new Vector3(0.006f, 0.028f, 0.016f), 0.002f);
            k.Box(At(0.108f, 0.22f), new Vector3(0.024f, 0.012f, 0.012f), 0.002f);
            k.Slab(0.013f, 0.003f, P(-0.02f, 0.02f), P(0.08f, 0.012f), P(0.08f, -0.018f), P(-0.02f, -0.012f));
            k.Use = Bright; // turned-down bolt
            k.Rod(At(0.085f, -0.15f), At(0.085f, -0.2f), 0.0125f, -1f, 12);
            k.Rod(new Vector3(0.012f, 0.085f, -0.13f), new Vector3(0.05f, 0.05f, -0.135f), 0.006f, -1f, 8);
            k.Dome(new Vector3(0.054f, 0.046f, -0.135f), Vector3.one * 0.0125f, -1f, 1f, 10, 6);
            Trigger(k);
            // Slim brass-ringed scope.
            Mounts(k, 0.1f, 0.142f, -0.015f, 0.075f);
            Scope(k, 0.145f, -0.09f, 0.17f, 0.0135f, 0.021f, new Paint("2B3240", 0.85f, 0.7f), Brass);
            // Sling hanging in a curve.
            k.Use = Leather;
            Vector3 last = At(-0.07f, -0.4f);
            for (int i = 1; i <= 12; i++)
            {
                float t = i / 12f;
                Vector3 p = At(Mathf.Lerp(-0.07f, 0.03f, t) - Mathf.Sin(t * Mathf.PI) * 0.085f, Mathf.Lerp(-0.4f, 0.42f, t));
                Vector3 mid = (last + p) * 0.5f;
                k.Push(mid, Quaternion.LookRotation(p - last));
                k.Box(Vector3.zero, new Vector3(0.024f, 0.005f, Vector3.Distance(last, p) + 0.004f));
                k.Pop();
                last = p;
            }
            // Three spare rounds on the stock.
            k.Use = Leather;
            k.Box(new Vector3(0.024f, 0.012f, -0.29f), new Vector3(0.006f, 0.04f, 0.08f), 0.002f);
            k.Use = Brass;
            for (int i = 0; i < 3; i++) k.Rod(new Vector3(0.03f, -0.015f, -0.313f + i * 0.023f), new Vector3(0.03f, 0.04f, -0.313f + i * 0.023f), 0.0075f, 0.0045f, 8);
            return At(0.085f, 0.84f);
        }

        /// <summary>Rail gun: two open rails with a glowing core, energy cell, hollow angular stock, holo sight.</summary>
        static Vector3 Arc(MeshKit k)
        {
            k.Use = White;
            k.Slab(0.029f, 0.008f, P(-0.21f, 0.125f), P(-0.23f, 0.045f), P(-0.15f, 0.015f), P(0.12f, 0.0f), P(0.26f, 0.03f), P(0.3f, 0.075f), P(0.25f, 0.13f), P(-0.05f, 0.145f));
            k.Use = Black;
            k.Slab(0.031f, 0.004f, P(-0.13f, 0.105f), P(-0.11f, 0.055f), P(0.09f, 0.04f), P(0.17f, 0.065f), P(0.14f, 0.105f));
            k.Use = Plasma;
            k.Slab(0.0325f, 0.002f, P(-0.1f, 0.086f), P(-0.095f, 0.074f), P(0.11f, 0.066f), P(0.125f, 0.08f));
            // Hollow triangular stock.
            k.Use = White;
            k.Slab(0.02f, 0.006f, P(-0.21f, 0.12f), P(-0.21f, 0.085f), P(-0.45f, 0.095f), P(-0.45f, 0.125f));
            k.Slab(0.02f, 0.006f, P(-0.22f, 0.06f), P(-0.2f, 0.035f), P(-0.45f, -0.06f), P(-0.45f, -0.025f));
            k.Use = Skin;
            k.Slab(0.026f, 0.007f, P(-0.48f, 0.13f), P(-0.49f, -0.065f), P(-0.44f, -0.065f), P(-0.43f, 0.13f));
            Grip(k, Black, 0.045f);
            Trigger(k);
            // Energy cell instead of a magazine.
            k.Use = Black;
            k.Slab(0.024f, 0.005f, P(0.01f, 0.01f), P(0.12f, 0.005f), P(0.1f, -0.09f), P(0.0f, -0.085f));
            k.Use = Plasma;
            k.Slab(0.0255f, 0.003f, P(0.025f, -0.012f), P(0.095f, -0.016f), P(0.085f, -0.064f), P(0.018f, -0.06f));
            // Rails with ribs, and the core between them.
            for (int s = -1; s <= 1; s += 2)
            {
                float y = 0.08f + s * 0.034f;
                k.Use = White;
                k.Slab(0.016f, 0.004f, P(0.24f, y - 0.013f), P(0.78f, y - 0.009f), P(0.82f, y + s * 0.016f), P(0.78f, y + 0.012f), P(0.24f, y + 0.015f));
            }
            k.Use = Black;
            for (int i = 0; i < 6; i++) k.Box(At(0.08f, 0.32f + i * 0.082f), new Vector3(0.04f, 0.098f - i * 0.004f, 0.014f), 0.004f);
            k.Use = Plasma;
            k.Rod(At(0.08f, 0.24f), At(0.08f, 0.77f), 0.0085f, -1f, 8);
            k.Use = Skin;
            k.Slab(0.022f, 0.005f, P(0.17f, 0.01f), P(0.31f, 0.02f), P(0.33f, 0.045f), P(0.19f, 0.04f));
            // Holo sight: an open frame with a glowing pane.
            k.Use = Black;
            k.Box(At(0.153f, 0.02f), new Vector3(0.034f, 0.02f, 0.18f), 0.005f);
            for (int s = -1; s <= 1; s += 2) k.Box(new Vector3(s * 0.026f, 0.194f, 0.03f), new Vector3(0.007f, 0.07f, 0.06f), 0.003f);
            k.Box(At(0.228f, 0.03f), new Vector3(0.058f, 0.007f, 0.06f), 0.003f);
            k.Use = Plasma;
            k.Box(At(0.194f, 0.045f), new Vector3(0.045f, 0.056f, 0.002f));
            k.Use = Black;
            k.Rod(At(0.19f, -0.06f), At(0.19f, 0.0f), 0.018f, -1f, 12);
            k.Use = Glass;
            k.Rod(At(0.19f, -0.065f), At(0.19f, -0.06f), 0.015f, -1f, 12);
            return At(0.08f, 0.82f);
        }
    }
}
