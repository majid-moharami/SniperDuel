using System.Collections.Generic;
using SniperDuel.Content;
using UnityEngine;
using static SniperDuel.Gameplay.GunKit;

namespace SniperDuel.Gameplay
{
    /// <summary>
    /// The rifles. The Scout is the art pack's model; the others are built here from its parts and from detailed solids,
    /// each with its own outline, sight, magazine, stock and extras. Gun space: +Z towards the target, +Y up, bore at
    /// y 0.095, grip around z -0.06, butt plate at z -0.375.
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

        /// <summary>The art pack's rifle with a full-length stock, made by ArtBuilder. Painted with the pack's own skins.</summary>
        public const string PackMesh = "Weapons/Scout";

        /// <summary>Where every butt plate ends: 0.33 m behind the trigger, the length of a real stock. HeroModel holds the rifle this much further out.</summary>
        public const float Butt = -0.375f;

        const float Bore = 0.095f;

        /// <summary>Adds the rifle under <paramref name="parent"/>; null when the hero's own rifle should be used.</summary>
        /// <param name="skin">Rifle skin of the art pack.</param>
        /// <param name="kit">Painted material for the parts built in code.</param>
        public static GameObject Create(string weaponId, Transform parent, Material skin, Material kit, out Vector3 muzzle)
        {
            var built = Get(weaponId);
            muzzle = Vector3.zero;
            if (built == null) return null;
            muzzle = built.Muzzle;
            var go = new GameObject("Rifle_" + weaponId);
            go.transform.SetParent(parent, false);
            go.AddComponent<MeshFilter>().sharedMesh = built.Mesh;
            go.AddComponent<MeshRenderer>();
            Paint(go, weaponId, skin, kit);
            return go;
        }

        public static void Paint(GameObject rifle, string weaponId, Material skin, Material kit) =>
            rifle.GetComponent<Renderer>().sharedMaterials = weaponId == PackRifle ? new[] { skin } : new[] { skin, kit };

        /// <summary>A rifle in one of the skins, for menus. Falls back to another rifle when a mesh is missing.</summary>
        public static GameObject CreatePainted(string weaponId, Transform parent, GameContent content, string skin, string hero)
        {
            Material a = content.GetRifleSkin(skin, hero), b = content.GetRifleKit(skin, hero);
            return Create(weaponId, parent, a, b, out _) ?? Create("rifle_hawk", parent, a, b, out _);
        }

        /// <summary>Where the hands go on a rifle.</summary>
        public static GunHold HoldOf(string id)
        {
            var h = GunHold.Standard;
            (float bottom, float half) = id switch
            {
                "rifle_ranger" => (0.0525f, 0.029f),
                "rifle_viper" => (0.050f, 0.0285f),
                "rifle_breaker" => (0.043f, 0.0345f),
                "rifle_ghost" => (0.050f, 0.027f),
                "rifle_hawk" => (0.040f, 0.024f),
                "rifle_falcon" => (0.047f, 0.027f),
                "rifle_longbow" => (0.034f, 0.023f),
                "rifle_titan" => (0.034f, 0.0355f),
                "rifle_arc" => (0.040f, 0.028f),
                "rifle_glacier" => (0.044f, 0.0305f),
                "rifle_dragon" => (0.044f, 0.029f),
                _ => (h.Fore.y, h.ForeWide),
            };
            h.Fore.y = bottom;
            h.ForeWide = half;
            return h;
        }

        static Built Get(string id)
        {
            if (id == null) return null;
            if (cache.TryGetValue(id, out var b) && b.Mesh != null) return b;
            if (id == PackRifle)
            {
                var mesh = Resources.Load<Mesh>(PackMesh);
                return mesh == null ? null : cache[id] = new Built { Mesh = mesh, Muzzle = new Vector3(0f, Bore, mesh.bounds.max.z) };
            }
            var g = new GunKit();
            float tip;
            switch (id)
            {
                case "rifle_ranger": tip = Ranger(g); break;
                case "rifle_viper": tip = Viper(g); break;
                case "rifle_breaker": tip = Breaker(g); break;
                case "rifle_ghost": tip = Ghost(g); break;
                case "rifle_hawk": tip = Hawk(g); break;
                case "rifle_falcon": tip = Falcon(g); break;
                case "rifle_longbow": tip = Longbow(g); break;
                case "rifle_titan": tip = Titan(g); break;
                case "rifle_arc": tip = Arc(g); break;
                case "rifle_glacier": tip = Glacier(g); break;
                case "rifle_dragon": tip = Dragon(g); break;
                default: return null;
            }
            return cache[id] = new Built { Mesh = g.ToMesh(id), Muzzle = new Vector3(0f, Bore, tip) };
        }

        // ------------------------------------------------------------------ designs

        /// <summary>Marksman rifle: long slotted handguard, sliding stock, short bright scope.</summary>
        static float Ranger(GunKit g)
        {
            g.GripFrame();
            g.Pack(PackPart.Magazine);
            // Receiver with a painted shell, magazine well, ejection port and closing assist.
            g.Slab(Poly, 0.0255f, 0.004f, P(-0.15f, 0.054f), P(0.055f, 0.05f), P(0.062f, 0.03f), P(0.156f, 0.03f), P(0.166f, 0.055f), P(0.166f, 0.12f), P(-0.135f, 0.1235f), P(-0.15f, 0.11f));
            g.Slab(Skin, 0.0282f, 0.0025f, P(-0.128f, 0.064f), P(0.045f, 0.062f), P(0.06f, 0.042f), P(0.148f, 0.042f), P(0.154f, 0.06f), P(0.154f, 0.112f), P(-0.112f, 0.114f), P(-0.128f, 0.102f));
            g.Port(0.0285f, 0.078f, 0.012f, 0.072f, 0.022f);
            g.Knob(new Vector3(0.026f, 0.092f, -0.04f), new Vector3(0.75f, 0f, -0.66f), 0.0085f, 0.017f, Metal, Steel);
            g.Box(Metal, At(0.1275f, -0.138f), new Vector3(0.05f, 0.009f, 0.018f), 0.0025f);
            g.Chevrons(new Paint("F2F4F6", 0f, 0.5f), 0.0283f, 0.085f, 0.1f, 0.022f);
            foreach (float z in new[] { -0.108f, 0.14f }) g.Screw(0.0283f, 0.074f, z);
            // Sliding stock on its tube.
            g.Turn(Metal, 0.092f, 20, P(-0.33f, 0.0145f), P(-0.17f, 0.0145f), P(-0.169f, 0.0185f), P(-0.158f, 0.0185f), P(-0.156f, 0.021f), P(-0.146f, 0.021f));
            for (int i = 0; i < 4; i++) g.Box(Hole, At(0.0775f, -0.19f - i * 0.016f), new Vector3(0.008f, 0.002f, 0.007f), 0.0005f);
            g.Slab(Poly, 0.0215f, 0.005f, P(-0.356f, 0.124f), P(-0.215f, 0.116f), P(-0.2f, 0.108f), P(-0.2f, 0.074f), P(-0.226f, 0.07f), P(-0.258f, 0.056f), P(-0.318f, -0.018f), P(-0.356f, -0.024f));
            g.Slab(Hole, 0.0218f, 0f, P(-0.338f, 0.058f), P(-0.27f, 0.058f), P(-0.318f, 0.002f), P(-0.338f, 0f));
            g.Slab(Skin, 0.0238f, 0.003f, P(-0.348f, 0.13f), P(-0.226f, 0.123f), P(-0.212f, 0.112f), P(-0.232f, 0.096f), P(-0.348f, 0.098f));
            g.ButtPad(-0.375f, -0.026f, 0.127f, 0.021f);
            // Free-floating handguard.
            g.K.Use = Poly;
            g.K.Prism(0.166f, 0.47f, 0.003f, Oct(0.0885f, 0.0275f, 0.036f, 0.011f));
            g.K.Use = Skin;
            g.K.Prism(0.448f, 0.476f, 0.002f, Oct(0.0885f, 0.0288f, 0.0372f, 0.0115f));
            g.Vents(Poly, 0.0275f, 0.0885f, 0.198f, 0.017f, 0.03f, 6, 0.0445f);
            for (int i = 0; i < 5; i++) g.Box(Hole, At(0.0527f, 0.3f + i * 0.032f), new Vector3(0.014f, 0.002f, 0.019f), 0.0004f);
            g.Rail(0.124f, -0.128f, 0.47f, Dark);
            // Barrel, gas block, brake.
            g.Turn(Metal, Bore, 20, P(0.46f, 0.0115f), P(0.51f, 0.0115f), P(0.511f, 0.0175f), P(0.54f, 0.0175f), P(0.541f, 0.0108f), P(0.632f, 0.0102f));
            Brake(g, Dark, Steel, 0.628f, 0.705f, 0.0165f, 4);
            g.Scope(0.178f, -0.095f, 0.14f, 0.0155f, 0.0205f, 0.0215f, Dark, Skin, Glass);
            g.Rings(0.133f, 0.178f, 0.0155f, -0.012f, 0.072f, Dark);
            // Folded front sight.
            g.Slab(Metal, 0.0095f, 0.0015f, P(0.40f, 0.132f), P(0.45f, 0.132f), P(0.446f, 0.143f), P(0.415f, 0.145f), P(0.402f, 0.14f));
            return 0.705f;
        }

        /// <summary>Round muzzle brake with ports on both sides.</summary>
        static void Brake(GunKit g, Paint body, Paint rim, float z0, float z1, float r, int ports)
        {
            g.Turn(body, Bore, 22, P(z0, r * 0.86f), P(z0 + 0.003f, r), P(z1 - 0.003f, r), P(z1, r * 0.86f));
            float step = (z1 - z0 - 0.02f) / ports;
            g.Vents(rim, r * 0.985f, Bore, z0 + 0.012f + step * 0.5f, r * 0.85f, step * 0.42f, ports, step, 0.25f);
            g.Rod(Hole, At(Bore, z1 - 0.001f), At(Bore, z1 + 0.0004f), r * 0.5f, 18);
        }

        /// <summary>Short carbine: snake-green shell with scales, banana magazine, folding stock, low sight.</summary>
        static float Viper(GunKit g)
        {
            g.GripFrame();
            g.Slab(Poly, 0.0245f, 0.004f, P(-0.14f, 0.056f), P(0.05f, 0.05f), P(0.055f, 0.036f), P(0.128f, 0.036f), P(0.14f, 0.05f), P(0.3f, 0.05f), P(0.325f, 0.07f), P(0.32f, 0.112f), P(0.3f, 0.121f), P(-0.12f, 0.123f), P(-0.14f, 0.112f));
            // Shell in two sweeping halves with overlapping scales.
            g.Slab(Skin, 0.0272f, 0.003f, P(-0.13f, 0.066f), P(0.02f, 0.063f), P(0.085f, 0.094f), P(0.05f, 0.118f), P(-0.115f, 0.118f), P(-0.13f, 0.105f));
            g.Slab(Skin, 0.0272f, 0.003f, P(0.045f, 0.063f), P(0.29f, 0.058f), P(0.314f, 0.074f), P(0.309f, 0.108f), P(0.294f, 0.116f), P(0.075f, 0.118f), P(0.108f, 0.094f));
            for (int s = -1; s <= 1; s += 2)
                for (int i = 0; i < 13; i++)
                {
                    float z = 0.135f + i / 2 * 0.026f + i % 2 * 0.013f, y = i % 2 == 0 ? 0.078f : 0.097f;
                    g.K.Push(new Vector3(s * 0.0268f, 0f, 0f), Quaternion.identity);
                    g.Slab(Skin.Shade(i % 2 == 0 ? 0.55f : 0.7f), 0.0018f, 0.0012f, P(z - 0.012f, y), P(z, y - 0.0095f), P(z + 0.012f, y), P(z, y + 0.0095f));
                    g.K.Pop();
                }
            g.Port(0.0275f, 0.082f, -0.045f, 0.06f, 0.02f);
            g.Rod(Bright, new Vector3(-0.024f, 0.108f, 0.02f), new Vector3(-0.044f, 0.108f, 0.02f), 0.0055f, 12);
            foreach (float z in new[] { -0.112f, 0.032f }) g.Screw(0.0273f, 0.078f, z);
            // Curved magazine out of ribbed segments.
            for (int i = 0; i < 6; i++)
            {
                g.K.Push(new Vector3(0f, 0.042f - i * 0.0275f, 0.091f + i * i * 0.0021f), Quaternion.Euler(-i * 7f, 0f, 0f));
                g.Box(Dark, Vector3.zero, new Vector3(0.031f, 0.034f, 0.066f), 0.003f);
                for (int s = -1; s <= 1; s += 2) g.Box(Metal, new Vector3(s * 0.0155f, 0f, 0.004f), new Vector3(0.003f, 0.03f, 0.03f), 0.0012f);
                if (i == 5) g.Box(Skin, new Vector3(0f, -0.019f, 0f), new Vector3(0.037f, 0.011f, 0.076f), 0.003f);
                g.K.Pop();
            }
            // Folding stock: hinge, two bars, padded plate.
            g.Slab(Metal, 0.021f, 0.003f, P(-0.168f, 0.062f), P(-0.136f, 0.058f), P(-0.136f, 0.12f), P(-0.168f, 0.114f));
            g.Screw(0.021f, 0.088f, -0.152f, 0.007f);
            g.K.Use = Metal;
            g.Slab(Metal, 0.0085f, 0.0025f, P(-0.36f, 0.119f), P(-0.16f, 0.112f), P(-0.16f, 0.097f), P(-0.36f, 0.102f));
            g.Slab(Metal, 0.0085f, 0.0025f, P(-0.36f, 0.0f), P(-0.345f, -0.004f), P(-0.16f, 0.066f), P(-0.16f, 0.08f), P(-0.345f, 0.014f), P(-0.36f, 0.016f));
            g.Slab(Skin, 0.017f, 0.005f, P(-0.33f, 0.128f), P(-0.205f, 0.121f), P(-0.2f, 0.108f), P(-0.33f, 0.112f));
            g.Slab(Metal, 0.0115f, 0.002f, P(-0.36f, 0.118f), P(-0.344f, 0.118f), P(-0.344f, 0f), P(-0.36f, 0f));
            g.ButtPad(-0.375f, -0.014f, 0.128f, 0.0185f);
            // Hand stop, short barrel, three-pronged flash hider.
            g.Slab(Rubber, 0.013f, 0.004f, P(0.292f, 0.052f), P(0.318f, 0.052f), P(0.322f, 0.03f), P(0.312f, 0.022f), P(0.303f, 0.03f));
            g.Turn(Metal, Bore, 20, P(0.32f, 0.0185f), P(0.335f, 0.0185f), P(0.336f, 0.0125f), P(0.42f, 0.0115f));
            g.Turn(Dark, Bore, 20, P(0.405f, 0.013f), P(0.408f, 0.017f), P(0.428f, 0.017f), P(0.43f, 0.0145f), P(0.44f, 0.0145f));
            for (int i = 0; i < 3; i++)
            {
                g.K.Push(At(Bore, 0.44f), Quaternion.Euler(0f, 0f, 90f + i * 120f));
                g.Box(Dark, new Vector3(0.0115f, 0f, 0.03f), new Vector3(0.0065f, 0.015f, 0.064f), 0.002f);
                g.K.Pop();
            }
            g.Rail(0.1225f, -0.125f, 0.3f, Dark);
            // Low sight in a protective cage.
            g.Slab(Dark, 0.021f, 0.004f, P(-0.075f, 0.132f), P(0.055f, 0.132f), P(0.05f, 0.146f), P(-0.07f, 0.146f));
            g.K.Use = Dark;
            g.K.Prism(-0.07f, 0.05f, 0.004f, Oct(0.171f, 0.0265f, 0.0255f, 0.009f));
            g.K.Use = Skin;
            g.K.Prism(0.03f, 0.042f, 0.001f, Oct(0.171f, 0.0275f, 0.0265f, 0.0095f));
            foreach (float z in new[] { -0.0705f, 0.0498f })
            {
                g.K.Use = Hole;
                g.K.Prism(z, z + 0.0008f, 0f, Oct(0.171f, 0.0215f, 0.0205f, 0.007f));
                g.K.Use = new Paint("49E07A", 0.2f, 0.96f, 0.35f);
                g.K.Prism(z - 0.0006f, z + 0.0014f, 0f, Oct(0.171f, 0.0195f, 0.0185f, 0.006f));
            }
            g.Knob(new Vector3(0f, 0.196f, -0.02f), Vector3.up, 0.011f, 0.011f, Dark, Skin);
            g.Knob(new Vector3(0.026f, 0.171f, -0.02f), Vector3.right, 0.011f, 0.011f, Dark, Skin);
            return 0.504f;
        }

        /// <summary>Anti-materiel rifle: wide receiver, fluted barrel, arrow-head brake, spring stock, stand.</summary>
        static float Breaker(GunKit g)
        {
            g.GripFrame();
            g.Slab(Metal, 0.031f, 0.005f, P(-0.155f, 0.058f), P(0.05f, 0.052f), P(0.056f, 0.034f), P(0.176f, 0.034f), P(0.184f, 0.044f), P(0.325f, 0.044f), P(0.345f, 0.062f), P(0.345f, 0.122f), P(0.325f, 0.136f), P(-0.13f, 0.138f), P(-0.155f, 0.12f));
            g.Slab(Skin, 0.0335f, 0.0035f, P(-0.14f, 0.074f), P(-0.02f, 0.07f), P(0.008f, 0.095f), P(0.165f, 0.095f), P(0.19f, 0.128f), P(-0.12f, 0.13f), P(-0.14f, 0.116f));
            g.Slab(Skin, 0.0335f, 0.003f, P(0.2f, 0.058f), P(0.318f, 0.055f), P(0.332f, 0.068f), P(0.332f, 0.117f), P(0.318f, 0.128f), P(0.232f, 0.128f), P(0.2f, 0.088f));
            g.Vents(Skin, 0.0335f, 0.094f, 0.242f, 0.034f, 0.011f, 4, 0.022f, 0.5f);
            g.Port(0.0338f, 0.1f, 0.03f, 0.105f, 0.024f);
            g.BoltHandle(0.0335f, 0.112f, -0.015f, Skin, 0.04f);
            foreach (var (y, z) in new[] { (0.09f, -0.118f), (0.12f, -0.09f), (0.066f, 0.215f), (0.118f, 0.312f) }) g.Screw(0.0336f, y, z, 0.0065f);
            // Magazine for hand-sized rounds.
            g.Magazine(0.066f, 0.17f, 0.045f, -0.105f, 0.012f, 0.026f, Dark, Skin);
            // Shock-absorbing stock: rails, spring, cheek piece, big pad.
            g.Slab(Metal, 0.0165f, 0.003f, P(-0.36f, 0.124f), P(-0.15f, 0.124f), P(-0.15f, 0.102f), P(-0.36f, 0.106f));
            g.Slab(Metal, 0.0125f, 0.003f, P(-0.36f, -0.02f), P(-0.345f, -0.026f), P(-0.15f, 0.062f), P(-0.15f, 0.08f), P(-0.345f, -0.002f), P(-0.36f, 0.002f));
            g.Turn(Steel, 0.0815f, 14, P(-0.35f, 0.0052f), P(-0.15f, 0.0052f));
            for (int i = 0; i < 10; i++) g.Turn(Bright, 0.0815f, 16, P(-0.335f + i * 0.017f, 0.0085f), P(-0.333f + i * 0.017f, 0.0125f), P(-0.327f + i * 0.017f, 0.0125f), P(-0.325f + i * 0.017f, 0.0085f));
            g.Slab(Skin, 0.0235f, 0.006f, P(-0.335f, 0.142f), P(-0.215f, 0.142f), P(-0.195f, 0.128f), P(-0.2f, 0.112f), P(-0.335f, 0.112f));
            g.Slab(Dark, 0.0185f, 0.003f, P(-0.36f, 0.13f), P(-0.342f, 0.13f), P(-0.342f, -0.028f), P(-0.36f, -0.028f));
            g.ButtPad(-0.375f, -0.036f, 0.136f, 0.027f);
            // Barrel: nut, flutes, arrow-head brake.
            g.Turn(Metal, Bore, 26, P(0.34f, 0.027f), P(0.36f, 0.027f), P(0.362f, 0.0235f), P(0.385f, 0.0235f), P(0.387f, 0.0195f), P(0.62f, 0.0175f), P(0.624f, 0.0225f), P(0.64f, 0.0225f));
            g.Flutes(Dark, Bore, 0.0182f, 0.4f, 0.6f, 8, 0.0036f);
            for (int i = 0; i < 3; i++)
            {
                float z = 0.636f + i * 0.04f, w = 0.044f - i * 0.004f;
                g.K.Use = Dark;
                g.K.Prism(z, z + 0.03f, 0.003f, Oct(Bore, w, 0.026f, 0.008f), 0.8f, Bore);
                for (int s = -1; s <= 1; s += 2) g.Box(Skin, new Vector3(s * (w - 0.006f), Bore, z + 0.0045f), new Vector3(0.009f, 0.036f, 0.0045f), 0.0015f);
            }
            g.Turn(Metal, Bore, 22, P(0.63f, 0.02f), P(0.752f, 0.02f), P(0.755f, 0.0175f));
            g.Rod(Hole, At(Bore, 0.754f), At(Bore, 0.7556f), 0.0095f, 18);
            g.Rail(0.137f, -0.125f, 0.33f, Dark);
            g.Pack(PackPart.Scope, At(0.17f, 0.07f), new Vector3(1.14f, 1.14f, 1.08f), At(0.017f, 0.01f));
            g.Bipod(0.05f, 0.375f, 0.215f, Dark, 0.0235f);
            return 0.755f;
        }

        /// <summary>Night rifle: the whole barrel is a silencer, matt black, folding frame stock, red-eyed night scope.</summary>
        static float Ghost(GunKit g)
        {
            var matt = new Paint("1E2126", 0f, 0.28f).Wear(0.22f);
            var red = new Paint("FF3326", 0.1f, 0.9f, 0.9f);
            g.GripFrame();
            g.Pack(PackPart.Magazine, new Vector3(0f, 0.05f, 0.1f), new Vector3(1f, 0.82f, 0.95f), Vector3.zero);
            g.Slab(matt, 0.0255f, 0.005f, P(-0.145f, 0.056f), P(0.055f, 0.05f), P(0.06f, 0.034f), P(0.155f, 0.034f), P(0.17f, 0.052f), P(0.195f, 0.06f), P(0.195f, 0.112f), P(0.17f, 0.122f), P(-0.12f, 0.124f), P(-0.145f, 0.108f));
            g.Slab(Skin, 0.0272f, 0.002f, P(-0.128f, 0.0655f), P(0.02f, 0.0625f), P(0.032f, 0.072f), P(-0.122f, 0.076f));
            g.Slab(matt.Shade(1.5f), 0.0275f, 0.0025f, P(-0.12f, 0.082f), P(0.03f, 0.079f), P(0.05f, 0.062f), P(0.155f, 0.06f), P(0.18f, 0.07f), P(0.18f, 0.104f), P(0.162f, 0.115f), P(-0.108f, 0.117f), P(-0.12f, 0.105f));
            g.Port(0.0278f, 0.085f, 0.03f, 0.065f, 0.02f);
            g.BoltHandle(0.0275f, 0.1f, 0.004f, matt, 0.03f);
            foreach (float z in new[] { -0.105f, 0.165f }) g.Screw(0.0276f, 0.095f, z);
            // Silencer: long body with rings and cooling slots near the receiver.
            g.Turn(matt, Bore - 0.002f, 28, P(0.19f, 0.024f), P(0.2f, 0.027f), P(0.36f, 0.027f), P(0.362f, 0.0245f), P(0.37f, 0.0245f), P(0.372f, 0.027f), P(0.60f, 0.027f), P(0.602f, 0.0245f), P(0.61f, 0.0245f), P(0.612f, 0.027f), P(0.655f, 0.027f), P(0.668f, 0.0215f));
            g.K.Use = Skin;
            g.K.Lathe(0f, Bore - 0.002f, 28, false, P(0.3625f, 0.0245f), P(0.3626f, 0.0262f), P(0.3695f, 0.0262f), P(0.3696f, 0.0245f));
            g.K.Lathe(0f, Bore - 0.002f, 28, false, P(0.6025f, 0.0245f), P(0.6026f, 0.0262f), P(0.6095f, 0.0262f), P(0.6096f, 0.0245f));
            for (int ring = 0; ring < 5; ring++)
                for (int i = 0; i < 8; i++)
                {
                    g.K.Push(At(Bore - 0.002f, 0.405f + ring * 0.032f), Quaternion.Euler(0f, 0f, i * 45f + ring % 2 * 22.5f));
                    g.Box(Hole, new Vector3(0.0268f, 0f, 0f), new Vector3(0.0012f, 0.0055f, 0.018f), 0.0005f);
                    g.K.Pop();
                }
            g.Rod(Hole, At(Bore - 0.002f, 0.6675f), At(Bore - 0.002f, 0.6685f), 0.008f, 18);
            // Soft wrap where the hand lies.
            for (int i = 0; i < 8; i++) g.Turn(Rubber, Bore - 0.002f, 26, P(0.2f + i * 0.019f, 0.0262f), P(0.202f + i * 0.019f, 0.0285f), P(0.2155f + i * 0.019f, 0.0285f), P(0.2175f + i * 0.019f, 0.0262f));
            g.Slab(matt, 0.02f, 0.004f, P(0.17f, 0.052f), P(0.355f, 0.052f), P(0.35f, 0.07f), P(0.17f, 0.075f));
            // Frame stock.
            g.Slab(Metal, 0.02f, 0.003f, P(-0.172f, 0.064f), P(-0.142f, 0.06f), P(-0.142f, 0.118f), P(-0.172f, 0.114f));
            g.Screw(0.02f, 0.09f, -0.157f, 0.0068f);
            g.Slab(matt, 0.0105f, 0.0035f, P(-0.358f, 0.122f), P(-0.165f, 0.112f), P(-0.165f, 0.094f), P(-0.33f, 0.1f), P(-0.335f, 0.03f), P(-0.165f, 0.084f), P(-0.165f, 0.068f), P(-0.32f, 0.006f), P(-0.345f, -0.022f), P(-0.358f, -0.022f));
            g.Slab(Rubber, 0.0165f, 0.005f, P(-0.33f, 0.13f), P(-0.2f, 0.123f), P(-0.196f, 0.108f), P(-0.33f, 0.112f));
            g.ButtPad(-0.375f, -0.026f, 0.126f, 0.0165f);
            g.Rail(0.1225f, -0.125f, 0.185f, matt);
            // Night scope: main tube with a boxy intensifier in front, red glass and battery cap.
            g.Scope(0.178f, -0.115f, 0.09f, 0.0165f, 0.0225f, 0.022f, matt, red.Shade(0.8f), red);
            g.Rings(0.132f, 0.178f, 0.0165f, -0.045f, 0.03f, matt);
            g.Slab(matt, 0.0275f, 0.006f, P(0.085f, 0.132f), P(0.178f, 0.132f), P(0.186f, 0.145f), P(0.186f, 0.2f), P(0.174f, 0.212f), P(0.1f, 0.212f), P(0.085f, 0.2f));
            g.Turn(matt, 0.176f, 26, P(0.18f, 0.0255f), P(0.21f, 0.0255f), P(0.212f, 0.024f));
            g.Rod(Hole, At(0.176f, 0.211f), At(0.176f, 0.2126f), 0.0215f, 26);
            g.Rod(red, At(0.176f, 0.2115f), At(0.176f, 0.2134f), 0.0185f, 26);
            g.Knob(new Vector3(-0.0275f, 0.186f, 0.135f), Vector3.left, 0.0105f, 0.012f, matt, red);
            g.Vents(matt, 0.0275f, 0.164f, 0.115f, 0.016f, 0.008f, 4, 0.0145f, 0.3f);
            return 0.668f;
        }

        /// <summary>Target rifle: laminated thumbhole stock, very long slim barrel, tall long-range scope.</summary>
        static float Hawk(GunKit g)
        {
            var wood = new Paint("8E5B34", 0f, 0.6f).With(Detail.Wood, 3f).Wear(0.12f);
            var woodDark = new Paint("4E2C19", 0f, 0.55f).With(Detail.Wood, 3f).Wear(0.12f);
            g.Slice(-0.036f, 0.056f, -1f, 0.06f); // guard and trigger
            // One flowing stock: layers of light and dark wood, the grip grown out of it.
            g.Slab(wood, 0.0235f, 0.0075f, P(-0.115f, 0.05f), P(-0.02f, 0.046f), P(0.06f, 0.04f), P(0.38f, 0.04f), P(0.43f, 0.058f), P(0.435f, 0.072f), P(0.42f, 0.082f), P(-0.115f, 0.082f));
            g.Slab(woodDark, 0.0242f, 0.0045f, P(-0.115f, 0.06f), P(0.422f, 0.06f), P(0.43f, 0.07f), P(-0.115f, 0.07f));
            g.Slab(woodDark, 0.0128f, 0.006f, P(-0.079f, 0.052f), P(-0.036f, 0.052f), P(-0.0375f, -0.05f), P(-0.05f, -0.066f), P(-0.078f, -0.064f), P(-0.0785f, -0.02f));
            for (int i = 0; i < 7; i++) g.Slab(wood.Shade(0.8f), 0.0134f, 0.0007f, P(-0.073f, -0.048f + i * 0.0105f), P(-0.041f, -0.044f + i * 0.0105f), P(-0.041f, -0.0385f + i * 0.0105f), P(-0.073f, -0.0425f + i * 0.0105f));
            g.Slab(wood, 0.0195f, 0.008f, P(-0.11f, 0.082f), P(-0.11f, 0.05f), P(-0.165f, 0.052f), P(-0.21f, 0.046f), P(-0.25f, 0.018f), P(-0.3f, -0.024f), P(-0.345f, -0.034f), P(-0.356f, -0.034f), P(-0.356f, 0.09f), P(-0.32f, 0.098f), P(-0.2f, 0.096f), P(-0.15f, 0.082f));
            g.Slab(woodDark, 0.0203f, 0.004f, P(-0.356f, 0.02f), P(-0.29f, 0.024f), P(-0.215f, 0.066f), P(-0.11f, 0.07f), P(-0.11f, 0.06f), P(-0.208f, 0.056f), P(-0.285f, 0.012f), P(-0.356f, 0.004f));
            // Adjustable cheek piece on two pins, target pad with spacers.
            g.Slab(Skin, 0.0195f, 0.007f, P(-0.33f, 0.112f), P(-0.215f, 0.112f), P(-0.2f, 0.122f), P(-0.215f, 0.134f), P(-0.33f, 0.134f), P(-0.34f, 0.122f));
            foreach (float z in new[] { -0.305f, -0.235f }) g.Rod(Bright, At(0.09f, z), At(0.115f, z), 0.0055f, 12);
            g.Slab(Bright, 0.018f, 0.001f, P(-0.36f, -0.034f), P(-0.355f, -0.034f), P(-0.355f, 0.1f), P(-0.36f, 0.1f));
            g.ButtPad(-0.377f, -0.04f, 0.108f, 0.02f);
            // Round polished action with a fluted bolt.
            g.Turn(Metal, Bore, 28, P(-0.13f, 0.017f), P(-0.127f, 0.021f), P(0.15f, 0.021f), P(0.153f, 0.0185f), P(0.17f, 0.0185f));
            g.Turn(Bright, Bore, 22, P(-0.172f, 0.009f), P(-0.168f, 0.0135f), P(-0.13f, 0.0135f));
            g.Port(0.0215f, 0.088f, 0.0f, 0.085f, 0.02f);
            g.BoltHandle(0.02f, 0.094f, -0.075f, Skin, 0.04f);
            g.Slab(Metal, 0.0165f, 0.002f, P(0.066f, 0.045f), P(0.132f, 0.045f), P(0.13f, 0.005f), P(0.07f, 0.003f));
            g.Slab(Skin, 0.0185f, 0.002f, P(0.065f, 0.008f), P(0.133f, 0.01f), P(0.132f, -0.002f), P(0.067f, -0.004f));
            foreach (float z in new[] { 0.03f, 0.165f, 0.355f }) g.Screw(0.0242f, 0.065f, z, 0.005f);
            g.Slab(Metal, 0.009f, 0.001f, P(0.2f, 0.0375f), P(0.375f, 0.0375f), P(0.375f, 0.042f), P(0.2f, 0.042f)); // accessory rail
            // Barrel with long flutes and a tuner on the end.
            g.Turn(Metal, Bore, 24, P(0.165f, 0.0165f), P(0.2f, 0.0165f), P(0.26f, 0.014f), P(0.71f, 0.0115f));
            g.Flutes(Dark, Bore, 0.0122f, 0.29f, 0.6f, 6, 0.003f);
            g.Turn(Skin, Bore, 26, P(0.68f, 0.013f), P(0.682f, 0.0195f), P(0.715f, 0.0195f), P(0.717f, 0.017f), P(0.721f, 0.017f), P(0.723f, 0.0195f), P(0.77f, 0.0195f), P(0.776f, 0.016f));
            for (int i = 0; i < 3; i++) g.Turn(Bright, Bore, 26, P(0.732f + i * 0.011f, 0.0192f), P(0.733f + i * 0.011f, 0.0201f), P(0.737f + i * 0.011f, 0.0201f), P(0.738f + i * 0.011f, 0.0192f));
            g.Rod(Hole, At(Bore, 0.7755f), At(Bore, 0.7765f), 0.0075f, 18);
            // Long scope with a sunshade.
            g.Rail(0.116f, -0.12f, 0.14f, Dark);
            g.Scope(0.176f, -0.135f, 0.215f, 0.0158f, 0.0285f, 0.0215f, Dark, Skin, Glass);
            g.K.Use = Dark;
            g.K.Tube(At(0.176f, 0.21f), At(0.176f, 0.275f), 0.0292f, 0.0265f, 28);
            g.Rings(0.125f, 0.176f, 0.0158f, -0.02f, 0.085f, Metal);
            return 0.776f;
        }

        /// <summary>Straight-pull hunter of drones: skeleton chassis with a carry handle, side drum, twin-port brake.</summary>
        static float Falcon(GunKit g)
        {
            g.GripFrame();
            var sand = new Paint("B79C6B", 0f, 0.38f).Wear(0.3f);
            g.Slab(sand, 0.0245f, 0.004f, P(-0.16f, 0.058f), P(0.05f, 0.05f), P(0.16f, 0.047f), P(0.36f, 0.047f), P(0.4f, 0.062f), P(0.4f, 0.074f), P(0.17f, 0.078f), P(0.155f, 0.118f), P(0.12f, 0.124f), P(-0.14f, 0.124f), P(-0.16f, 0.11f));
            g.Slab(Skin, 0.0268f, 0.003f, P(-0.145f, 0.07f), P(-0.03f, 0.066f), P(0.0f, 0.1f), P(0.14f, 0.1f), P(0.132f, 0.116f), P(-0.13f, 0.117f), P(-0.145f, 0.104f));
            g.Slab(sand.Shade(0.75f), 0.0262f, 0.002f, P(0.18f, 0.054f), P(0.352f, 0.053f), P(0.385f, 0.066f), P(0.19f, 0.071f));
            g.Vents(sand.Shade(0.75f), 0.0262f, 0.0615f, 0.215f, 0.0075f, 0.024f, 4, 0.04f, 0.6f);
            g.Port(0.0265f, 0.074f, 0.02f, 0.09f, 0.02f);
            // Straight-pull handle.
            g.Box(Bright, new Vector3(0.03f, 0.106f, -0.035f), new Vector3(0.014f, 0.01f, 0.07f), 0.002f);
            g.Slab(Metal, 0.0265f, 0.001f, P(-0.075f, 0.1f), P(0.01f, 0.1f), P(0.01f, 0.1115f), P(-0.075f, 0.1115f));
            g.Rod(Skin, new Vector3(0.034f, 0.106f, -0.062f), new Vector3(0.062f, 0.1f, -0.066f), 0.0075f, 14, 0.0092f);
            foreach (var (y, z) in new[] { (0.085f, -0.132f), (0.11f, 0.12f), (0.0615f, 0.365f) }) g.Screw(0.0268f, y, z);
            // Drum magazine with a round lid.
            g.Slab(Dark, 0.0185f, 0.003f, P(0.062f, 0.05f), P(0.135f, 0.05f), P(0.13f, -0.01f), P(0.068f, -0.01f));
            for (int s = -1; s <= 1; s += 2)
            {
                g.Rod(Dark, new Vector3(0f, -0.045f, 0.099f), new Vector3(s * 0.027f, -0.045f, 0.099f), 0.05f, 30);
                g.Rod(Skin, new Vector3(s * 0.026f, -0.045f, 0.099f), new Vector3(s * 0.0295f, -0.045f, 0.099f), 0.041f, 30, 0.038f);
                g.Rod(Metal, new Vector3(s * 0.029f, -0.045f, 0.099f), new Vector3(s * 0.0315f, -0.045f, 0.099f), 0.014f, 20);
                for (int i = 0; i < 6; i++)
                {
                    float a = i * Mathf.PI / 3f;
                    g.Rod(Hole, new Vector3(s * 0.0285f, -0.045f + Mathf.Sin(a) * 0.027f, 0.099f + Mathf.Cos(a) * 0.027f), new Vector3(s * 0.0301f, -0.045f + Mathf.Sin(a) * 0.027f, 0.099f + Mathf.Cos(a) * 0.027f), 0.0062f, 14);
                }
            }
            // Skeleton stock cut out of plate, with adjustable hook.
            g.Slab(sand, 0.0125f, 0.003f, P(-0.358f, 0.122f), P(-0.155f, 0.118f), P(-0.155f, 0.095f), P(-0.325f, 0.1f), P(-0.33f, 0.052f), P(-0.155f, 0.088f), P(-0.155f, 0.068f), P(-0.26f, 0.04f), P(-0.328f, -0.03f), P(-0.358f, -0.03f));
            g.Slab(Skin, 0.0205f, 0.006f, P(-0.322f, 0.136f), P(-0.205f, 0.134f), P(-0.198f, 0.116f), P(-0.322f, 0.116f));
            g.Knob(new Vector3(0.0125f, 0.112f, -0.27f), Vector3.right, 0.01f, 0.01f, Metal, Steel);
            g.ButtPad(-0.375f, -0.036f, 0.13f, 0.019f);
            // Open bridge over the barrel that doubles as a carry handle.
            g.Slab(sand, 0.0115f, 0.003f, P(0.15f, 0.118f), P(0.175f, 0.11f), P(0.26f, 0.152f), P(0.37f, 0.152f), P(0.392f, 0.118f), P(0.408f, 0.118f), P(0.385f, 0.166f), P(0.25f, 0.166f));
            g.Slab(Rubber, 0.0128f, 0.004f, P(0.272f, 0.15f), P(0.362f, 0.15f), P(0.358f, 0.17f), P(0.268f, 0.17f));
            g.Turn(Metal, Bore, 24, P(0.15f, 0.0215f), P(0.19f, 0.0215f), P(0.192f, 0.017f), P(0.385f, 0.0165f), P(0.387f, 0.0225f), P(0.412f, 0.0225f), P(0.414f, 0.0145f), P(0.65f, 0.0125f));
            g.Flutes(Dark, Bore, 0.0135f, 0.43f, 0.62f, 6, 0.0032f);
            // Two big side ports.
            g.K.Use = Dark;
            g.K.Prism(0.64f, 0.735f, 0.004f, Oct(Bore, 0.0235f, 0.021f, 0.008f));
            g.Vents(Skin, 0.0236f, Bore, 0.6635f, 0.024f, 0.02f, 2, 0.044f, 0.45f);
            g.Rod(Hole, At(Bore, 0.734f), At(Bore, 0.7356f), 0.009f, 18);
            g.Rail(0.1225f, -0.135f, 0.12f, Dark);
            g.Pack(PackPart.Scope, At(0.14f, 0.05f), new Vector3(0.98f, 0.98f, 0.92f), At(0f, -0.012f));
            g.Bipod(0.052f, 0.335f, 0.2f, Dark, 0.0195f);
            return 0.735f;
        }

        /// <summary>Old hunting rifle: carved walnut, engraved blued steel, brass and a leather sling.</summary>
        static float Longbow(GunKit g)
        {
            var wood = new Paint("8A4B22", 0f, 0.68f).With(Detail.Wood, 2.6f).Wear(0.18f);
            var dark = new Paint("4A2411", 0f, 0.6f).With(Detail.Wood, 2.6f).Wear(0.1f);
            var blued = new Paint("222A3C", 0.9f, 0.82f).Wear(0.45f);
            var leather = new Paint("5A341C", 0f, 0.3f).With(Detail.Cloth, 6f).Wear(0.25f);
            // Stock from butt to fore-end cap, the wrist swelling into a carved pistol grip.
            g.Slab(wood, 0.0225f, 0.0095f, P(-0.115f, 0.076f), P(-0.105f, 0.044f), P(-0.03f, 0.044f), P(0.05f, 0.036f), P(0.14f, 0.034f), P(0.36f, 0.036f), P(0.47f, 0.05f), P(0.485f, 0.066f), P(0.48f, 0.082f), P(0.1f, 0.086f));
            g.Slab(wood, 0.0205f, 0.0095f, P(-0.1f, 0.078f), P(-0.095f, 0.045f), P(-0.165f, 0.036f), P(-0.24f, 0.012f), P(-0.34f, -0.034f), P(-0.36f, -0.036f), P(-0.36f, 0.084f), P(-0.33f, 0.094f), P(-0.22f, 0.092f), P(-0.17f, 0.076f));
            g.Slab(wood, 0.0135f, 0.0065f, P(-0.084f, 0.056f), P(-0.034f, 0.056f), P(-0.0365f, -0.046f), P(-0.046f, -0.06f), P(-0.076f, -0.062f), P(-0.0785f, -0.02f));
            g.Slab(Brass, 0.0145f, 0.003f, P(-0.0385f, -0.054f), P(-0.0785f, -0.058f), P(-0.0785f, -0.068f), P(-0.042f, -0.066f));
            // Chequering on grip and fore-end, framed by a dark line.
            for (int i = 0; i < 9; i++) g.Slab(dark, 0.0141f, 0.0006f, P(-0.073f, -0.045f + i * 0.0085f), P(-0.041f, -0.037f + i * 0.0085f), P(-0.041f, -0.034f + i * 0.0085f), P(-0.073f, -0.042f + i * 0.0085f));
            g.Slab(dark.With(Detail.Checker, 16f), 0.0232f, 0.0008f, P(0.165f, 0.048f), P(0.33f, 0.048f), P(0.345f, 0.06f), P(0.33f, 0.072f), P(0.165f, 0.072f), P(0.15f, 0.06f));
            g.Slab(Skin, 0.0215f, 0.002f, P(-0.315f, 0.078f), P(-0.315f, -0.016f), P(-0.295f, -0.008f), P(-0.295f, 0.078f)); // painted band
            g.Slab(Brass, 0.0215f, 0.0025f, P(-0.375f, 0.088f), P(-0.375f, -0.044f), P(-0.355f, -0.042f), P(-0.355f, 0.086f));
            Guard(g, Brass, Steel);
            // Side plate with engraving.
            for (int s = -1; s <= 1; s += 2)
            {
                g.K.Push(new Vector3(s * 0.0218f, 0f, 0f), Quaternion.identity);
                g.Slab(Brass, 0.0022f, 0.0009f, P(-0.07f, 0.058f), P(0.04f, 0.052f), P(0.062f, 0.062f), P(0.04f, 0.072f), P(-0.07f, 0.074f), P(-0.085f, 0.066f));
                for (int i = 0; i < 6; i++) g.Slab(Brass.Shade(0.45f), 0.0026f, 0f, P(-0.066f + i * 0.018f, 0.062f), P(-0.063f + i * 0.018f, 0.0615f), P(-0.052f + i * 0.018f, 0.069f), P(-0.055f + i * 0.018f, 0.0695f));
                g.K.Pop();
            }
            // Blued action and a long tapering barrel with bands and iron sights.
            g.Turn(blued, Bore, 26, P(-0.135f, 0.015f), P(-0.13f, 0.019f), P(0.12f, 0.019f), P(0.125f, 0.021f), P(0.145f, 0.021f), P(0.15f, 0.0175f), P(0.42f, 0.0135f), P(0.7f, 0.0105f), P(0.702f, 0.0125f), P(0.72f, 0.0125f));
            g.Port(0.0195f, 0.09f, -0.02f, 0.085f, 0.018f);
            g.Turn(Bright, Bore, 22, P(-0.175f, 0.008f), P(-0.17f, 0.0125f), P(-0.135f, 0.0125f));
            g.BoltHandle(0.018f, 0.09f, -0.088f, Brass, 0.036f);
            foreach (float z in new[] { 0.3f, 0.455f })
            {
                g.K.Use = Brass;
                g.K.Prism(z, z + 0.016f, 0.002f, Oct(0.0735f, 0.0245f, 0.036f - (z - 0.3f) * 0.05f, 0.013f));
                g.Screw(0.0247f, 0.07f, z + 0.008f, 0.004f);
            }
            g.Slab(blued, 0.0035f, 0.001f, P(0.665f, 0.105f), P(0.695f, 0.105f), P(0.688f, 0.128f), P(0.683f, 0.128f));
            g.Slab(blued, 0.0095f, 0.0015f, P(0.2f, 0.108f), P(0.25f, 0.108f), P(0.225f, 0.122f), P(0.2f, 0.124f));
            g.Rod(Hole, At(Bore, 0.7195f), At(Bore, 0.7206f), 0.0068f, 18);
            // Slim brass scope.
            g.Scope(0.158f, -0.12f, 0.17f, 0.0118f, 0.0185f, 0.0165f, blued, Brass, Glass);
            g.Rings(0.112f, 0.158f, 0.0118f, -0.03f, 0.075f, Brass);
            // Spare rounds in a leather cuff, and the sling.
            g.Slab(leather, 0.0225f, 0.003f, P(-0.285f, 0.072f), P(-0.285f, -0.006f), P(-0.215f, 0.02f), P(-0.215f, 0.072f));
            for (int i = 0; i < 4; i++)
            {
                float z = -0.275f + i * 0.0165f;
                g.Rod(Brass, new Vector3(0.0265f, 0.012f, z), new Vector3(0.0265f, 0.055f, z), 0.0062f, 14);
                g.Rod(new Paint("B5683B", 0.8f, 0.75f), new Vector3(0.0265f, 0.055f, z), new Vector3(0.0265f, 0.072f, z), 0.0052f, 14, 0.0014f);
                g.Rod(leather.Shade(0.7f), new Vector3(0.0265f, 0.026f, z), new Vector3(0.0265f, 0.044f, z), 0.0074f, 14);
            }
            Vector3 last = At(-0.03f, -0.325f);
            for (int i = 1; i <= 22; i++)
            {
                float t = i / 22f;
                Vector3 p = At(Mathf.Lerp(-0.03f, 0.04f, t) - Mathf.Sin(t * Mathf.PI) * 0.12f, Mathf.Lerp(-0.325f, 0.462f, t));
                g.K.Push((last + p) * 0.5f, Quaternion.LookRotation(p - last));
                g.Box(leather, Vector3.zero, new Vector3(0.024f, 0.0042f, Vector3.Distance(last, p) + 0.003f), 0.0012f);
                for (int s = -1; s <= 1; s += 2) g.Box(new Paint("D9C39A", 0f, 0.3f), new Vector3(s * 0.0095f, -0.0018f, 0f), new Vector3(0.0012f, 0.0012f, Vector3.Distance(last, p) * 0.6f), 0.0003f);
                g.K.Pop();
                last = p;
            }
            foreach (var at in new[] { At(-0.03f, -0.325f), At(0.042f, 0.46f) }) g.Rod(Brass, at + new Vector3(-0.0145f, 0f, 0f), at + new Vector3(0.0145f, 0f, 0f), 0.0045f, 12);
            return 0.7205f;
        }

        /// <summary>Bent trigger guard with a curved trigger.</summary>
        static void Guard(GunKit g, Paint guard, Paint trigger)
        {
            var path = new[] { P(-0.034f, 0.046f), P(-0.031f, 0.006f), P(-0.024f, -0.002f), P(0.036f, -0.002f), P(0.047f, 0.008f), P(0.053f, 0.046f) };
            for (int i = 0; i < path.Length - 1; i++)
            {
                Vector3 a = At(path[i].y, path[i].x), b = At(path[i + 1].y, path[i + 1].x);
                g.K.Push((a + b) * 0.5f, Quaternion.LookRotation(b - a));
                g.Box(guard, Vector3.zero, new Vector3(0.0105f, 0.0042f, Vector3.Distance(a, b) + 0.0035f), 0.0012f);
                g.K.Pop();
            }
            g.Slab(trigger, 0.0036f, 0.0012f, P(-0.015f, 0.046f), P(-0.005f, 0.046f), P(-0.006f, 0.032f), P(-0.002f, 0.015f), P(-0.008f, 0.0135f), P(-0.014f, 0.029f));
        }

        /// <summary>Hand cannon on a stock: revolving cylinder, two stacked barrels, brass and riveted armour.</summary>
        static float Titan(GunKit g)
        {
            var iron = new Paint("4A4F57", 0.75f, 0.5f).With(Detail.Chipped, 2.4f).Wear(0.55f);
            g.GripFrame();
            g.Slab(iron, 0.0315f, 0.006f, P(-0.16f, 0.056f), P(0.052f, 0.05f), P(0.052f, 0.128f), P(0.03f, 0.142f), P(-0.12f, 0.142f), P(-0.16f, 0.118f));
            g.Slab(Skin, 0.0342f, 0.0035f, P(-0.14f, 0.072f), P(0.036f, 0.066f), P(0.036f, 0.12f), P(0.02f, 0.132f), P(-0.112f, 0.132f), P(-0.14f, 0.112f));
            for (int i = 0; i < 6; i++) foreach (float y in new[] { 0.078f, 0.124f })
                for (int s = -1; s <= 1; s += 2) { g.K.Use = Steel; g.K.Dome(new Vector3(s * 0.034f, y, -0.112f + i * 0.026f), new Vector3(0.0028f, 0.0045f, 0.0045f), -1f, 1f, 12, 8); }
            // Cylinder with six chambers under a strap.
            g.Turn(Metal, 0.078f, 30, P(0.054f, 0.038f), P(0.058f, 0.046f), P(0.168f, 0.046f), P(0.174f, 0.041f));
            for (int i = 0; i < 6; i++)
            {
                float a = (i + 0.5f) * Mathf.PI / 3f;
                Vector3 o = new Vector3(Mathf.Cos(a), Mathf.Sin(a), 0f);
                g.Rod(Dark, At(0.078f, 0.085f) + o * 0.0515f, At(0.078f, 0.176f) + o * 0.0515f, 0.0115f, 16);
                g.Rod(Brass, At(0.078f, 0.05f) + o * 0.029f, At(0.078f, 0.0565f) + o * 0.029f, 0.0125f, 18);
                a += Mathf.PI / 6f;
                o = new Vector3(Mathf.Cos(a), Mathf.Sin(a), 0f);
                g.Rod(Skin, At(0.078f, 0.066f) + o * 0.0425f, At(0.078f, 0.078f) + o * 0.0425f, 0.0055f, 12);
            }
            g.Slab(iron, 0.0145f, 0.003f, P(0.03f, 0.128f), P(0.2f, 0.124f), P(0.2f, 0.138f), P(0.03f, 0.142f));
            // Fore-end block carrying both barrels.
            g.Slab(iron, 0.0315f, 0.006f, P(0.178f, 0.046f), P(0.19f, 0.034f), P(0.36f, 0.034f), P(0.382f, 0.05f), P(0.382f, 0.118f), P(0.36f, 0.13f), P(0.178f, 0.13f));
            g.Slab(Skin, 0.034f, 0.0035f, P(0.215f, 0.046f), P(0.35f, 0.046f), P(0.37f, 0.058f), P(0.37f, 0.11f), P(0.352f, 0.12f), P(0.245f, 0.12f), P(0.215f, 0.09f));
            g.Vents(Skin, 0.034f, 0.083f, 0.262f, 0.036f, 0.0125f, 4, 0.026f, 0.45f);
            for (int i = 0; i < 9; i++) g.Box(Rubber, At(0.0335f, 0.198f + i * 0.0185f), new Vector3(0.05f, 0.005f, 0.0095f), 0.0015f);
            g.Turn(Metal, Bore + 0.012f, 26, P(0.375f, 0.0225f), P(0.4f, 0.0225f), P(0.402f, 0.0185f), P(0.6f, 0.0175f));
            g.Turn(Metal, Bore - 0.031f, 22, P(0.375f, 0.0165f), P(0.395f, 0.0165f), P(0.397f, 0.0135f), P(0.565f, 0.013f));
            foreach (float z in new[] { 0.44f, 0.53f })
            {
                g.K.Use = Brass;
                g.K.Prism(z, z + 0.014f, 0.002f, Oct(Bore - 0.007f, 0.0205f, 0.045f, 0.012f));
            }
            // Bell-mouthed brake with teeth.
            g.K.Use = iron;
            g.K.Lathe(0f, Bore + 0.012f, 28, true, P(0.585f, 0.021f), P(0.588f, 0.026f), P(0.625f, 0.026f), P(0.63f, 0.023f), P(0.638f, 0.023f), P(0.675f, 0.034f), P(0.692f, 0.034f), P(0.694f, 0.031f));
            for (int i = 0; i < 10; i++)
            {
                g.K.Push(At(Bore + 0.012f, 0.684f), Quaternion.Euler(0f, 0f, i * 36f));
                g.Box(Skin, new Vector3(0.0335f, 0f, 0f), new Vector3(0.005f, 0.0095f, 0.017f), 0.0015f);
                g.K.Pop();
            }
            g.Rod(Hole, At(Bore + 0.012f, 0.693f), At(Bore + 0.012f, 0.6952f), 0.0195f, 24);
            g.Rod(Hole, At(Bore - 0.031f, 0.564f), At(Bore - 0.031f, 0.5658f), 0.0085f, 18);
            // Heavy stock with a leather pad and brass corners.
            g.Slab(iron, 0.022f, 0.006f, P(-0.355f, 0.128f), P(-0.2f, 0.132f), P(-0.15f, 0.118f), P(-0.15f, 0.06f), P(-0.215f, 0.052f), P(-0.27f, 0.026f), P(-0.325f, -0.034f), P(-0.355f, -0.036f));
            g.Slab(Hole, 0.0223f, 0f, P(-0.32f, 0.062f), P(-0.235f, 0.076f), P(-0.27f, 0.045f), P(-0.32f, 0.004f));
            g.Slab(new Paint("6B3A1E", 0f, 0.35f).With(Detail.Cloth, 5f).Wear(0.2f), 0.0245f, 0.007f, P(-0.33f, 0.14f), P(-0.205f, 0.143f), P(-0.19f, 0.126f), P(-0.205f, 0.108f), P(-0.33f, 0.104f));
            foreach (float z in new[] { -0.318f, -0.222f }) g.Slab(Brass, 0.0255f, 0.002f, P(z, 0.142f), P(z + 0.01f, 0.142f), P(z + 0.01f, 0.102f), P(z, 0.102f));
            g.ButtPad(-0.375f, -0.044f, 0.136f, 0.0265f);
            g.Rail(0.141f, -0.12f, 0.03f, Dark);
            g.Scope(0.192f, -0.125f, 0.09f, 0.0185f, 0.0275f, 0.024f, Dark, Brass, new Paint("F2A33A", 0.3f, 0.97f, 0.35f));
            g.Rings(0.15f, 0.192f, 0.0185f, -0.06f, 0.006f, Dark);
            return 0.695f;
        }

        /// <summary>Rail gun: two armoured rails around a glowing core, coils, energy cell, glass sight.</summary>
        static float Arc(GunKit g)
        {
            var white = new Paint("DDE3EA", 0.15f, 0.62f).With(Detail.Panels, 4f).Wear(0.2f);
            var core = new Paint("5FD8FF", 0f, 0.8f, 1.25f);
            var copper = new Paint("C8743A", 0.95f, 0.75f).Wear(0.3f);
            g.GripFrame();
            g.Slab(Dark, 0.0245f, 0.004f, P(-0.15f, 0.058f), P(0.05f, 0.05f), P(0.3f, 0.044f), P(0.345f, 0.06f), P(0.345f, 0.12f), P(0.3f, 0.135f), P(-0.12f, 0.135f), P(-0.15f, 0.115f));
            // White armour in separate plates with a gap of light between them.
            g.Slab(white, 0.0285f, 0.0045f, P(-0.142f, 0.07f), P(-0.02f, 0.066f), P(0.03f, 0.1f), P(0.01f, 0.136f), P(-0.112f, 0.136f), P(-0.142f, 0.114f));
            g.Slab(white, 0.0285f, 0.0045f, P(0.05f, 0.1f), P(0.2f, 0.1f), P(0.225f, 0.118f), P(0.21f, 0.14f), P(0.03f, 0.14f));
            g.Slab(white, 0.0285f, 0.0045f, P(0.03f, 0.062f), P(0.3f, 0.042f), P(0.35f, 0.056f), P(0.33f, 0.076f), P(0.055f, 0.086f));
            g.Slab(core, 0.0262f, 0f, P(-0.01f, 0.07f), P(0.012f, 0.068f), P(0.05f, 0.093f), P(0.22f, 0.092f), P(0.24f, 0.097f), P(0.045f, 0.0985f));
            g.Slab(Skin, 0.0295f, 0.0025f, P(-0.125f, 0.08f), P(-0.045f, 0.077f), P(-0.02f, 0.094f), P(-0.03f, 0.104f), P(-0.125f, 0.106f));
            foreach (var (y, z) in new[] { (0.121f, -0.095f), (0.12f, 0.19f), (0.062f, 0.305f), (0.0705f, 0.085f) }) g.Screw(0.0287f, y, z, 0.0048f);
            // Energy cell in a cradle.
            g.Slab(Dark, 0.02f, 0.003f, P(0.066f, 0.056f), P(0.165f, 0.05f), P(0.158f, 0.02f), P(0.075f, 0.022f));
            g.K.Push(At(-0.022f, 0.116f), Quaternion.Euler(90f, 0f, 0f));
            g.K.Use = core; g.K.Lathe(0f, 0f, 22, true, P(-0.05f, 0.0195f), P(0.05f, 0.0195f));
            g.K.Use = Dark; g.K.Lathe(0f, 0f, 22, true, P(0.046f, 0.022f), P(0.049f, 0.026f), P(0.066f, 0.026f), P(0.07f, 0.021f));
            g.K.Lathe(0f, 0f, 22, true, P(-0.066f, 0.024f), P(-0.045f, 0.024f));
            g.K.Pop();
            for (int i = 0; i < 6; i++)
            {
                float a = i * Mathf.PI / 3f;
                Vector3 o = new Vector3(Mathf.Cos(a) * 0.0215f, -0.022f, 0.116f + Mathf.Sin(a) * 0.0215f);
                g.Rod(Metal, o + Vector3.up * 0.05f, o - Vector3.up * 0.05f, 0.0032f, 10);
            }
            // The rails, held apart by copper coils.
            for (int s = -1; s <= 1; s += 2)
            {
                g.K.Push(new Vector3(0f, Bore, 0f), Quaternion.Euler(0f, 0f, s > 0 ? 0f : 180f));
                g.Slab(white, 0.0165f, 0.004f, P(0.33f, 0.018f), P(0.7f, 0.0165f), P(0.735f, 0.026f), P(0.7f, 0.034f), P(0.52f, 0.037f), P(0.36f, 0.042f), P(0.33f, 0.04f));
                g.Slab(Skin, 0.0178f, 0.002f, P(0.55f, 0.024f), P(0.685f, 0.0225f), P(0.7f, 0.027f), P(0.55f, 0.0315f));
                g.Slab(Dark, 0.0085f, 0.001f, P(0.33f, 0.0125f), P(0.715f, 0.0125f), P(0.715f, 0.018f), P(0.33f, 0.018f));
                g.K.Pop();
            }
            g.Rod(core, At(Bore, 0.32f), At(Bore, 0.725f), 0.0068f, 14);
            for (int i = 0; i < 7; i++)
            {
                float z = 0.372f + i * 0.05f;
                g.K.Use = copper;
                g.K.Lathe(0f, Bore, 24, true, P(z, 0.0095f), P(z + 0.001f, 0.0135f), P(z + 0.017f, 0.0135f), P(z + 0.018f, 0.0095f));
                for (int k = 0; k < 4; k++) g.Turn(copper.Shade(0.55f), Bore, 24, P(z + 0.003f + k * 0.0035f, 0.0133f), P(z + 0.0045f + k * 0.0035f, 0.0139f));
                g.K.Use = Dark;
                g.K.Prism(z + 0.021f, z + 0.03f, 0.0015f, Oct(Bore, 0.0185f, 0.0265f, 0.007f));
            }
            // Stock: one swept frame with a cushion of light at the back.
            g.Slab(white, 0.0185f, 0.005f, P(-0.356f, 0.126f), P(-0.145f, 0.128f), P(-0.145f, 0.098f), P(-0.315f, 0.094f), P(-0.32f, 0.03f), P(-0.145f, 0.084f), P(-0.145f, 0.064f), P(-0.3f, -0.002f), P(-0.335f, -0.034f), P(-0.356f, -0.034f));
            g.Slab(core, 0.0125f, 0f, P(-0.312f, 0.09f), P(-0.3f, 0.09f), P(-0.3f, 0.04f), P(-0.312f, 0.036f));
            g.Slab(Skin, 0.0205f, 0.003f, P(-0.34f, 0.132f), P(-0.215f, 0.133f), P(-0.2f, 0.118f), P(-0.34f, 0.112f));
            g.ButtPad(-0.375f, -0.04f, 0.13f, 0.0205f);
            // Glass sight with a glowing reticle, and cables.
            g.Rail(0.137f, -0.1f, 0.2f, Dark);
            g.Slab(Dark, 0.0195f, 0.003f, P(-0.075f, 0.146f), P(0.07f, 0.146f), P(0.062f, 0.16f), P(-0.055f, 0.164f), P(-0.075f, 0.158f));
            foreach (float z in new[] { -0.05f, 0.03f })
            {
                g.Slab(white, 0.0245f, 0.003f, P(z, 0.158f), P(z + 0.026f, 0.158f), P(z + 0.018f, 0.215f), P(z + 0.004f, 0.215f));
                g.Slab(Hole, 0.0195f, 0f, P(z - 0.0015f, 0.166f), P(z + 0.0275f, 0.166f), P(z + 0.0195f, 0.208f), P(z + 0.0025f, 0.208f));
                g.Slab(new Paint("58CFFF", 0.2f, 0.97f, 0.55f), 0.0185f, 0f, P(z - 0.0022f, 0.168f), P(z + 0.0282f, 0.168f), P(z + 0.0202f, 0.206f), P(z + 0.0018f, 0.206f));
            }
            for (int s = -1; s <= 1; s += 2)
            {
                Vector3 a = new Vector3(s * 0.027f, 0.13f, 0.215f), last = a;
                for (int i = 1; i <= 10; i++)
                {
                    float t = i / 10f;
                    Vector3 p = new Vector3(s * (0.027f + Mathf.Sin(t * Mathf.PI) * 0.008f - t * 0.01f), Mathf.Lerp(0.13f, 0.125f, t) + Mathf.Sin(t * Mathf.PI) * 0.014f, Mathf.Lerp(0.215f, 0.375f, t));
                    g.Rod(s > 0 ? Rubber : copper, last, p, 0.0038f, 10);
                    last = p;
                }
            }
            return 0.735f;
        }

        /// <summary>Frozen rifle: pale armour, a barrel jacket of ice crystals, cooling tanks, furred cheek rest.</summary>
        static float Glacier(GunKit g)
        {
            var frost = new Paint("DCEBF5", 0.05f, 0.66f).With(Detail.Snow, 3f).Wear(0.15f);
            var ice = new Paint("7FCBF0", 0.15f, 0.97f, 0.22f).Wear(0.8f);
            var deep = new Paint("2A6FA8", 0.2f, 0.95f, 0.18f).Wear(0.7f);
            var navy = new Paint("1E3550", 0.35f, 0.6f).Wear(0.4f);
            g.GripFrame();
            g.Pack(PackPart.Magazine);
            g.Slab(navy, 0.0255f, 0.004f, P(-0.155f, 0.056f), P(0.055f, 0.05f), P(0.06f, 0.034f), P(0.158f, 0.034f), P(0.17f, 0.044f), P(0.345f, 0.044f), P(0.375f, 0.06f), P(0.36f, 0.12f), P(0.33f, 0.13f), P(-0.13f, 0.126f), P(-0.155f, 0.11f));
            g.Slab(frost, 0.0288f, 0.004f, P(-0.142f, 0.066f), P(0.03f, 0.061f), P(0.062f, 0.085f), P(0.035f, 0.119f), P(-0.122f, 0.12f), P(-0.142f, 0.106f));
            g.Slab(frost, 0.0288f, 0.004f, P(0.085f, 0.044f), P(0.33f, 0.05f), P(0.358f, 0.064f), P(0.347f, 0.112f), P(0.32f, 0.122f), P(0.175f, 0.122f), P(0.06f, 0.118f), P(0.085f, 0.085f));
            g.Slab(Skin, 0.0296f, 0.002f, P(-0.128f, 0.074f), P(-0.03f, 0.071f), P(-0.008f, 0.083f), P(-0.128f, 0.088f));
            g.Slab(Skin, 0.0296f, 0.002f, P(0.19f, 0.098f), P(0.325f, 0.098f), P(0.318f, 0.112f), P(0.176f, 0.112f));
            g.Port(0.0291f, 0.092f, -0.05f, 0.075f, 0.02f);
            g.BoltHandle(0.0285f, 0.105f, -0.085f, ice, 0.034f);
            g.Vents(frost, 0.0288f, 0.073f, 0.205f, 0.021f, 0.013f, 5, 0.026f, 0.5f);
            foreach (var (y, z) in new[] { (0.1f, -0.122f), (0.098f, 0.11f), (0.066f, 0.34f) }) g.Screw(0.0289f, y, z);
            // Ice grown around the barrel: rings of leaning crystals, longer towards the receiver.
            g.Turn(navy, Bore, 24, P(0.35f, 0.021f), P(0.375f, 0.021f), P(0.377f, 0.0145f), P(0.64f, 0.0125f));
            var rng = new System.Random(11);
            for (int ring = 0; ring < 7; ring++)
                for (int i = 0; i < 6; i++)
                {
                    float k = ring / 6f, len = Mathf.Lerp(0.075f, 0.04f, k) * (0.75f + (float)rng.NextDouble() * 0.5f), r = Mathf.Lerp(0.0085f, 0.0055f, k);
                    g.K.Push(At(Bore, 0.372f + ring * 0.034f), Quaternion.Euler(0f, 0f, i * 60f + ring * 27f + rng.Next(-8, 9)) * Quaternion.Euler(0f, 9f + rng.Next(0, 9), 0f));
                    Crystal(g, rng.Next(3) == 0 ? deep : ice, new Vector3(0.0135f, 0f, 0f), len, r);
                    g.K.Pop();
                }
            Brake(g, frost, navy, 0.62f, 0.71f, 0.0215f, 3);
            for (int i = 0; i < 8; i++)
            {
                g.K.Push(At(Bore, 0.704f), Quaternion.Euler(0f, 0f, i * 45f + 22f) * Quaternion.Euler(0f, 14f, 0f));
                Crystal(g, ice, new Vector3(0.0165f, 0f, 0f), 0.03f, 0.0052f);
                g.K.Pop();
            }
            // Two cooling tanks beside the receiver.
            for (int s = -1; s <= 1; s += 2)
            {
                g.K.Use = s > 0 ? Steel : ice;
                g.K.Push(new Vector3(-0.036f, 0.105f + s * 0.0125f, 0f), Quaternion.identity);
                g.K.Lathe(0f, 0f, 18, true, P(0.12f, 0.005f), P(0.126f, 0.0105f), P(0.235f, 0.0105f), P(0.241f, 0.005f));
                g.K.Use = navy;
                foreach (float z in new[] { 0.145f, 0.21f }) g.K.Lathe(0f, 0f, 18, true, P(z, 0.0104f), P(z + 0.001f, 0.0122f), P(z + 0.009f, 0.0122f), P(z + 0.01f, 0.0104f));
                g.K.Pop();
            }
            // Stock with a furred cheek rest.
            g.Slab(frost, 0.0215f, 0.0055f, P(-0.357f, 0.122f), P(-0.15f, 0.12f), P(-0.15f, 0.064f), P(-0.215f, 0.058f), P(-0.28f, 0.03f), P(-0.325f, -0.028f), P(-0.357f, -0.03f));
            g.Slab(navy, 0.0221f, 0.002f, P(-0.335f, 0.072f), P(-0.235f, 0.086f), P(-0.215f, 0.074f), P(-0.285f, 0.05f), P(-0.32f, 0.006f), P(-0.335f, 0.004f));
            g.Slab(Skin, 0.0226f, 0.002f, P(-0.2f, 0.108f), P(-0.165f, 0.108f), P(-0.165f, 0.074f), P(-0.2f, 0.07f));
            for (int i = 0; i < 90; i++)
            {
                float z = -0.332f + (float)rng.NextDouble() * 0.115f, x = ((float)rng.NextDouble() * 2f - 1f) * 0.021f;
                Vector3 p = new Vector3(x, 0.122f - Mathf.Abs(x) * 0.35f, z);
                g.Rod(new Paint(i % 3 == 0 ? "C9D6DF" : "F3F8FB", 0f, 0.15f), p, p + new Vector3(x * 0.45f, 0.013f + (float)rng.NextDouble() * 0.007f, -0.011f), 0.0036f, 5, 0.0004f);
            }
            g.ButtPad(-0.375f, -0.036f, 0.126f, 0.021f);
            g.Rail(0.1265f, -0.125f, 0.33f, navy);
            g.Scope(0.18f, -0.12f, 0.17f, 0.0155f, 0.0265f, 0.021f, frost, Skin, new Paint("8FE3FF", 0.3f, 0.98f, 0.5f));
            g.Rings(0.136f, 0.18f, 0.0155f, -0.02f, 0.072f, navy);
            return 0.711f;
        }

        /// <summary>Six-sided crystal pointing along +Z.</summary>
        static void Crystal(GunKit g, Paint p, Vector3 at, float length, float r)
        {
            g.K.Use = p;
            var o = new Vector2[6];
            for (int i = 0; i < 6; i++) o[i] = new Vector2(at.x + Mathf.Cos(i * Mathf.PI / 3f) * r, at.y + Mathf.Sin(i * Mathf.PI / 3f) * r);
            g.K.Push(at, Quaternion.identity);
            Vector3 tip = new Vector3(0f, 0f, length), inside = new Vector3(0f, 0f, length * 0.4f);
            for (int i = 0; i < 6; i++)
            {
                Vector3 a = new Vector3(o[i].x - at.x, o[i].y - at.y, 0f), b = new Vector3(o[(i + 1) % 6].x - at.x, o[(i + 1) % 6].y - at.y, 0f), up = new Vector3(0f, 0f, length * (i % 2 == 0 ? 0.62f : 0.7f));
                g.K.Quad(a * 0.8f, b * 0.8f, b + up, a + up, inside);
                g.K.Flat(a + up, b + up, tip, inside);
            }
            g.K.Pop();
        }

        /// <summary>The legend: black and gold, a dragon's head swallowing the barrel, scales, wings and a fiery core.</summary>
        static float Dragon(GunKit g)
        {
            var gold = new Paint("E0A62E", 0.95f, 0.8f).Wear(0.5f);
            var black = new Paint("17151A", 0.35f, 0.68f).Wear(0.3f);
            var fire = new Paint("FF5A1E", 0f, 0.8f, 1.2f);
            g.GripFrame();
            g.Pack(PackPart.Magazine);
            g.Slab(black, 0.0262f, 0.0045f, P(-0.155f, 0.057f), P(0.055f, 0.05f), P(0.06f, 0.034f), P(0.158f, 0.034f), P(0.172f, 0.044f), P(0.38f, 0.044f), P(0.41f, 0.06f), P(0.4f, 0.115f), P(0.37f, 0.128f), P(-0.13f, 0.128f), P(-0.155f, 0.112f));
            // Flame-shaped inlay with a gold edge.
            var flame = new[] { P(-0.14f, 0.072f), P(-0.02f, 0.066f), P(0.03f, 0.08f), P(0.012f, 0.088f), P(0.075f, 0.094f), P(0.045f, 0.102f), P(0.12f, 0.112f), P(0.03f, 0.121f), P(-0.122f, 0.121f), P(-0.14f, 0.108f) };
            g.Slab(gold, 0.0282f, 0.002f, flame);
            var inner = new Vector2[flame.Length];
            for (int i = 0; i < inner.Length; i++) inner[i] = Vector2.Lerp(flame[i], P(-0.04f, 0.095f), 0.1f);
            g.Slab(Skin, 0.0294f, 0.0015f, inner);
            g.Port(0.0297f, 0.092f, -0.062f, 0.07f, 0.02f);
            g.BoltHandle(0.0285f, 0.106f, -0.092f, fire.Shade(0.8f), 0.036f);
            foreach (float z in new[] { -0.118f, 0.0f }) g.Screw(0.0295f, 0.081f, z, 0.0045f);
            // Scales over the fore-end, row over row.
            for (int s = -1; s <= 1; s += 2)
                for (int row = 0; row < 4; row++)
                    for (int i = 0; i < 12; i++)
                    {
                        float z = 0.392f - i * 0.0205f - row % 2 * 0.01f, y = 0.057f + row * 0.0165f;
                        if (z < 0.155f) continue;
                        g.K.Push(new Vector3(s * 0.0262f, y, z), Quaternion.Euler(0f, s * 7f, 0f));
                        g.Slab((i + row) % 5 == 0 ? gold : Skin.Shade(0.75f + 0.25f * ((i * 7 + row * 3) % 4) / 3f), 0.0026f, 0.0014f, P(-0.013f, 0f), P(-0.004f, -0.0098f), P(0.01f, -0.0085f), P(0.01f, 0.0085f), P(-0.004f, 0.0098f));
                        g.K.Pop();
                    }
            for (int i = 0; i < 9; i++) g.Slab(gold, 0.0035f, 0.001f, P(0.385f - i * 0.024f, 0.126f), P(0.365f - i * 0.024f, 0.126f), P(0.36f - i * 0.024f, 0.145f - i * 0.0008f)); // spines
            // Barrel: twisted gold bands with fire showing between them.
            g.Turn(fire, Bore, 22, P(0.4f, 0.0125f), P(0.6f, 0.0125f));
            for (int band = 0; band < 3; band++)
            {
                Vector3 last = Vector3.zero;
                for (int i = 0; i <= 34; i++)
                {
                    float a = band * Mathf.PI * 2f / 3f + i * 0.26f;
                    Vector3 p = new Vector3(Mathf.Cos(a) * 0.0142f, Bore + Mathf.Sin(a) * 0.0142f, 0.4f + i * 0.006f);
                    if (i > 0) g.Rod(band == 0 ? gold : black, last, p, 0.0052f, 8);
                    last = p;
                }
            }
            g.Turn(gold, Bore, 24, P(0.396f, 0.022f), P(0.4f, 0.026f), P(0.414f, 0.026f), P(0.418f, 0.02f));
            // The head: skull, brow, jaws around the muzzle, horns, teeth and burning eyes.
            g.Slab(Skin, 0.027f, 0.009f, P(0.585f, 0.078f), P(0.62f, 0.1f), P(0.735f, 0.1035f), P(0.742f, 0.115f), P(0.725f, 0.127f), P(0.68f, 0.129f), P(0.648f, 0.147f), P(0.605f, 0.143f), P(0.582f, 0.118f));
            g.Slab(Skin, 0.0225f, 0.007f, P(0.585f, 0.09f), P(0.58f, 0.066f), P(0.61f, 0.052f), P(0.7f, 0.0585f), P(0.72f, 0.07f), P(0.7f, 0.0775f), P(0.625f, 0.077f));
            g.Turn(black, Bore - 0.004f, 20, P(0.59f, 0.0165f), P(0.718f, 0.0145f));
            g.Rod(fire, At(Bore - 0.004f, 0.7175f), At(Bore - 0.004f, 0.7192f), 0.0092f, 18);
            for (int s = -1; s <= 1; s += 2)
            {
                g.Slab(gold, 0f + 0.0275f, 0.003f, P(0.628f, 0.1345f), P(0.676f, 0.1235f), P(0.673f, 0.1295f), P(0.638f, 0.1445f));
                g.K.Use = fire;
                g.K.Dome(new Vector3(s * 0.0255f, 0.1205f, 0.652f), new Vector3(0.004f, 0.0052f, 0.0085f), -1f, 1f, 14, 10);
                g.K.Use = Hole;
                g.K.Dome(new Vector3(s * 0.0288f, 0.1205f, 0.654f), new Vector3(0.0014f, 0.0046f, 0.0018f), -1f, 1f, 10, 8);
                g.K.Dome(new Vector3(s * 0.0125f, 0.121f, 0.734f), new Vector3(0.0045f, 0.004f, 0.006f), -1f, 1f, 12, 8);
                // Horns sweeping back.
                Vector3 last = new Vector3(s * 0.018f, 0.14f, 0.612f);
                for (int i = 1; i <= 8; i++)
                {
                    float t = i / 8f;
                    Vector3 p = new Vector3(s * (0.018f + t * 0.022f), 0.14f + Mathf.Sin(t * 1.9f) * 0.03f, 0.612f - t * 0.085f);
                    g.Rod(gold, last, p, 0.0075f * (1.05f - (t - 0.125f)), 12, 0.0075f * (1.05f - t));
                    last = p;
                }
                for (int i = 0; i < 6; i++)
                {
                    float z = 0.722f - i * 0.0145f, h = i == 0 ? 0.017f : 0.0105f;
                    Rod2(g, new Vector3(s * 0.019f, 0.103f, z), new Vector3(s * 0.0185f, 0.103f - h, z + 0.001f), 0.0036f);
                    Rod2(g, new Vector3(s * 0.0155f, 0.0745f, z - 0.007f), new Vector3(s * 0.0155f, 0.0745f + h * 0.8f, z - 0.007f), 0.0032f);
                }
                // Cheek fins.
                for (int i = 0; i < 3; i++)
                {
                    g.K.Push(new Vector3(s * 0.0245f, 0f, 0f), Quaternion.identity);
                    g.Slab(gold, 0.0022f, 0.0008f, P(0.606f, 0.106f - i * 0.0125f), P(0.606f, 0.098f - i * 0.0125f), P(0.562f - i * 0.006f, 0.107f - i * 0.018f));
                    g.K.Pop();
                }
            }
            // Winged stock.
            g.Slab(black, 0.0205f, 0.0055f, P(-0.357f, 0.12f), P(-0.15f, 0.12f), P(-0.15f, 0.062f), P(-0.215f, 0.056f), P(-0.285f, 0.026f), P(-0.325f, -0.03f), P(-0.357f, -0.032f));
            for (int i = 0; i < 4; i++)
            {
                float y = 0.112f - i * 0.03f, back = -0.345f, front = -0.17f - i * 0.036f;
                g.Slab(Skin.Shade(1f - i * 0.12f), 0.0232f - i * 0.0004f, 0.0022f, P(front, y), P(front - 0.03f, y - 0.013f), P(back, y - 0.0235f), P(back, y - 0.002f));
                g.Slab(gold, 0.0238f - i * 0.0004f, 0.0008f, P(front, y + 0.001f), P(front - 0.004f, y - 0.0025f), P(back, y - 0.0045f), P(back, y - 0.001f));
            }
            g.Slab(gold, 0.0225f, 0.003f, P(-0.358f, 0.127f), P(-0.348f, 0.127f), P(-0.348f, -0.034f), P(-0.358f, -0.034f));
            g.ButtPad(-0.376f, -0.038f, 0.13f, 0.0205f);
            g.Rail(0.128f, -0.125f, 0.15f, black);
            g.Scope(0.18f, -0.125f, 0.165f, 0.0155f, 0.0265f, 0.0215f, black, gold, new Paint("FF8A2A", 0.3f, 0.97f, 0.5f));
            g.Rings(0.137f, 0.18f, 0.0155f, -0.02f, 0.07f, gold);
            return 0.742f;
        }

        static void Rod2(GunKit g, Vector3 root, Vector3 tip, float r) => g.Rod(new Paint("F4EBD2", 0f, 0.7f), root, tip, r, 9, 0.0003f);
    }
}
