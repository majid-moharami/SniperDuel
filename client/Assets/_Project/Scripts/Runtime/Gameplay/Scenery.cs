using UnityEngine;

namespace SniperDuel.Gameplay
{
    /// <summary>
    /// The places beyond the city, built from MeshKit solids and tiling textures. Local space per side: +Z points
    /// away from the gap, the platform is |x| 8 by z 8.8..20.8 at height 0. Two rules keep it fair and readable:
    /// nothing above knee height inside |x| 8 in front of the back edge, and nothing tall behind it inside |x| 6
    /// before z 24, because the defender's camera moves there.
    /// </summary>
    public sealed partial class ArenaEnvironment
    {
        System.Random dice = new System.Random(5);
        float R(float lo, float hi) => lo + (float)dice.NextDouble() * (hi - lo);

        Transform Side(int side)
        {
            var root = new GameObject("Side_" + side).transform;
            root.SetParent(transform, false);
            root.rotation = Quaternion.Euler(0f, side == 0 ? 180f : 0f, 0f);
            dice = new System.Random(17 + side * 31);
            return root;
        }

        Material Ground => look != null && look.ground != null ? look.ground : content.groundMaterial;
        Material Base => look != null && look.building != null ? look.building : content.buildingMaterial;

        /// <summary>The block everybody stands on, wider than the playable part so the place feels open.</summary>
        void Platform(Transform root, float halfWidth, float back, float depth, Color ground, Color body, float inset = 0f)
        {
            float mid = (Front + back) * 0.5f, len = back - Front;
            if (look != null && look.outer != null)
            {
                const float yard = Back - Front + 0.5f;
                Box(root, "Yard", new Vector3(0f, -0.06f, Front + yard * 0.5f), new Vector3(17f, 0.12f, yard), Ground, ground);
                for (int s = -1; s <= 1; s += 2) Box(root, "Around", new Vector3(s * (halfWidth + 8.5f) * 0.5f, -0.07f, mid), new Vector3(halfWidth - 8.5f, 0.12f, len), look.outer, ground);
                Box(root, "Behind", new Vector3(0f, -0.07f, (Front + yard + back) * 0.5f), new Vector3(17f, 0.12f, back - Front - yard), look.outer, ground);
            }
            else Box(root, "Top", new Vector3(0f, -0.06f, mid), new Vector3(halfWidth * 2f, 0.12f, len), Ground, ground);
            Box(root, "Body", new Vector3(0f, -depth * 0.5f - 0.12f, mid + 0.05f + inset * 0.5f), new Vector3(halfWidth * 2f - 0.1f, depth, len - 0.1f - inset), Base, body);
        }

        void Water(float y, string deep, string shallow, float scale)
        {
            var k = new MeshKit { Use = new Paint(deep, 0f, 0.9f) };
            k.Quad(new Vector3(-260f, y, -260f), new Vector3(260f, y, -260f), new Vector3(260f, y, 260f), new Vector3(-260f, y, 260f), Vector3.down * 100f);
            Material m = far;
            if (content.waterMaterial != null)
            {
                owned.Add(m = new Material(content.waterMaterial));
                m.SetColor("_Deep", new Paint(deep).Color);
                m.SetColor("_Shallow", new Paint(shallow).Color);
                if (look != null) m.SetColor("_Haze", look.haze);
                m.SetFloat("_Scale", scale);
            }
            var surface = k.ToObject("Water", transform, m, false);
            surface.layer = 4; // the built-in Water layer
            PlanarReflection.Add(transform, "Water", y, 0.36f, true);
        }

        /// <summary>Snow, rain, dust or fireflies floating around the whole place.</summary>
        void Drift(Color color, float size, float rate, Vector3 velocity, float life, float stretch = 0f, float wobble = 0f)
        {
            if (content.moteMaterial == null) return;
            var go = new GameObject("Drift");
            PlanarReflection.Hide(go);
            go.transform.SetParent(transform, false);
            go.transform.position = new Vector3(0f, velocity.y < -0.2f ? 9f : 2.5f, 0f);
            var ps = go.AddComponent<ParticleSystem>();
            ps.Stop();
            var main = ps.main;
            main.startLifetime = life;
            main.startSpeed = 0f;
            main.startSize = new ParticleSystem.MinMaxCurve(size * 0.6f, size * 1.4f);
            main.startColor = color;
            main.maxParticles = 1200;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.prewarm = main.loop = true;
            var em = ps.emission;
            em.rateOverTime = rate;
            var shape = ps.shape;
            shape.shapeType = ParticleSystemShapeType.Box;
            shape.scale = new Vector3(26f, velocity.y < -0.2f ? 1f : 7f, 46f);
            var vel = ps.velocityOverLifetime;
            vel.enabled = true;
            vel.space = ParticleSystemSimulationSpace.World;
            vel.x = velocity.x;
            vel.y = velocity.y;
            vel.z = velocity.z;
            if (wobble > 0f)
            {
                var noise = ps.noise;
                noise.enabled = true;
                noise.strength = wobble;
                noise.frequency = 0.4f;
            }
            var fade = ps.colorOverLifetime;
            fade.enabled = true;
            var g = new Gradient();
            g.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(1f, 0.15f), new GradientAlphaKey(1f, 0.8f), new GradientAlphaKey(0f, 1f) });
            fade.color = g;
            var r = go.GetComponent<ParticleSystemRenderer>();
            r.sharedMaterial = color.r > 0.9f && color.b < 0.6f ? content.sparkMaterial : content.moteMaterial;
            if (stretch > 0f)
            {
                r.renderMode = ParticleSystemRenderMode.Stretch;
                r.lengthScale = stretch;
                r.maxParticleSize = 0.08f; // no giant streak when a drop falls past the lens
                r.velocityScale = 0.03f;
            }
            ps.Play();
        }

        // ------------------------------------------------------------------ neon (on top of the rooftop)

        void NeonSigns(Transform root, int side)
        {
            var k = new MeshKit();
            var frame = new Paint("20222E", 0.4f, 0.5f);
            string[] glow = side == 0 ? new[] { "FF3D9A", "31D7FF", "FFD23D" } : new[] { "31D7FF", "FF5A3D", "9DFF5A" };
            Paint G(int i, float power = 1f) => new Paint(glow[i], 0f, 0.3f, power);

            // Light strips along the edge, below the feet so they never hide anybody.
            k.Use = G(0);
            k.Box(new Vector3(0f, -0.2f, Front - 0.3f), new Vector3(HalfWidth * 2f + 0.2f, 0.07f, 0.05f));
            k.Use = G(1);
            for (int s = -1; s <= 1; s += 2) k.Box(new Vector3(s * (HalfWidth + 0.12f), -0.2f, (Front + Back) * 0.5f), new Vector3(0.05f, 0.07f, Back - Front));

            // Big sign on a steel frame behind the roof: ring, crosshair and arrows.
            Vector3 c = new Vector3(-8.6f, 5.1f, Back + 3.5f);
            k.Use = frame;
            k.Box(c + Vector3.forward * 0.25f, new Vector3(5.4f, 5f, 0.3f), 0.08f);
            for (int s = -1; s <= 1; s += 2) k.Rod(c + new Vector3(s * 2f, -2.4f, 0.4f), c + new Vector3(s * 2f, -9f, 0.4f), 0.16f);
            void Ring(float r, float w, Paint p)
            {
                k.Use = p;
                for (int i = 0; i < 28; i++)
                {
                    float a = i * Mathf.PI * 2f / 28f, b = (i + 1) * Mathf.PI * 2f / 28f;
                    Vector3 A = new Vector3(Mathf.Cos(a), Mathf.Sin(a)), B = new Vector3(Mathf.Cos(b), Mathf.Sin(b));
                    k.Quad(c + A * r, c + B * r, c + B * (r - w), c + A * (r - w), c + Vector3.forward * 5f);
                }
            }
            Ring(1.9f, 0.16f, G(0));
            Ring(1.1f, 0.1f, G(1));
            k.Use = G(1);
            for (int i = 0; i < 4; i++)
            {
                var d = Quaternion.Euler(0f, 0f, i * 90f) * Vector3.right;
                k.Rod(c + d * 0.45f, c + d * 2.25f, 0.045f, -1f, 6);
            }

            // Vertical hotel-style sign on the other side.
            Vector3 v = new Vector3(9.3f, 3.2f, Back - 1f);
            k.Use = frame;
            k.Box(v, new Vector3(1.2f, 7.4f, 0.5f), 0.08f);
            for (int i = 0; i < 6; i++)
            {
                k.Use = G(i % 3, 0.95f);
                k.Push(v + new Vector3(0f, 2.9f - i * 1.15f, -0.28f));
                switch (i % 3)
                {
                    case 0: k.Box(Vector3.zero, new Vector3(0.75f, 0.12f, 0.05f)); k.Box(new Vector3(0f, 0.32f, 0f), new Vector3(0.12f, 0.6f, 0.05f)); k.Box(new Vector3(0f, -0.3f, 0f), new Vector3(0.5f, 0.1f, 0.05f)); break;
                    case 1: k.Box(new Vector3(-0.3f, 0f, 0f), new Vector3(0.12f, 0.75f, 0.05f)); k.Box(new Vector3(0.3f, 0f, 0f), new Vector3(0.12f, 0.75f, 0.05f)); k.Box(new Vector3(0f, 0.15f, 0f), new Vector3(0.6f, 0.12f, 0.05f)); break;
                    default: k.Rod(new Vector3(-0.32f, -0.3f, 0f), new Vector3(0f, 0.38f, 0f), 0.06f, -1f, 6); k.Rod(new Vector3(0.32f, -0.3f, 0f), new Vector3(0f, 0.38f, 0f), 0.06f, -1f, 6); k.Box(new Vector3(0f, -0.3f, 0f), new Vector3(0.7f, 0.1f, 0.05f)); break;
                }
                k.Pop();
            }
            // Antennas with a red lamp.
            foreach (float x in new[] { 6.2f, 7.4f })
            {
                k.Use = frame;
                k.Rod(new Vector3(x, 2.8f, Back - 1.6f), new Vector3(x, 7f + x * 0.2f, Back - 1.6f), 0.04f, 0.02f, 6);
                k.Use = new Paint("FF3B30", 0f, 0.3f, 1.4f);
                k.Dome(new Vector3(x, 7.05f + x * 0.2f, Back - 1.6f), Vector3.one * 0.1f, -1f, 1f, 8, 5);
            }
            // Lit strips on the facade opposite the shooter.
            for (int i = 0; i < 3; i++)
            {
                k.Use = G(i, 0.9f);
                k.Box(new Vector3((i - 1) * 5.2f, -4.6f - i * 1.2f, Front - 0.32f), new Vector3(0.5f, 5.2f, 0.12f));
                k.Use = frame;
                k.Box(new Vector3((i - 1) * 5.2f, -4.6f - i * 1.2f, Front - 0.24f), new Vector3(0.9f, 5.8f, 0.16f));
            }
            k.ToObject("Neon", root, near, false);
        }

        // ------------------------------------------------------------------ harbor

        static readonly string[] ContainerColors = { "C8452F", "2E6FA8", "E0A32E", "3C8F62", "8C9AA6", "B5562C" };

        void Container(MeshKit k, Vector3 at, float yaw, Paint p)
        {
            const float L = 6f, W = 2.4f, H = 2.6f;
            k.Push(at, yaw);
            p = p.With(Detail.Chipped, 0.5f).Wear(0.3f);
            k.Use = p.Shade(0.72f);
            k.Box(new Vector3(0f, H * 0.5f, 0f), new Vector3(L - 0.14f, H - 0.14f, W - 0.14f));
            k.Use = p;
            for (int s = -1; s <= 1; s += 2)
            {
                for (int i = 0; i < 14; i++) k.Box(new Vector3(-L * 0.5f + 0.42f + i * 0.4f, H * 0.5f, s * (W * 0.5f - 0.05f)), new Vector3(0.22f, H - 0.36f, 0.07f), 0.02f);
                foreach (float x in new[] { -L * 0.5f + 0.08f, L * 0.5f - 0.08f }) k.Box(new Vector3(x, H * 0.5f, s * (W * 0.5f - 0.08f)), new Vector3(0.18f, H, 0.18f));
                k.Box(new Vector3(0f, H - 0.09f, s * (W * 0.5f - 0.08f)), new Vector3(L, 0.18f, 0.18f));
                k.Box(new Vector3(0f, 0.09f, s * (W * 0.5f - 0.08f)), new Vector3(L, 0.18f, 0.18f));
                k.Box(new Vector3(s * (L * 0.5f - 0.06f), H * 0.5f, 0f), new Vector3(0.1f, H - 0.2f, W - 0.3f));
            }
            k.Use = new Paint("C9CED2", 0.6f, 0.5f);
            for (int i = 0; i < 4; i++) k.Rod(new Vector3(L * 0.5f + 0.02f, 0.15f, -0.75f + i * 0.5f), new Vector3(L * 0.5f + 0.02f, H - 0.15f, -0.75f + i * 0.5f), 0.03f, -1f, 6);
            k.Pop();
        }

        void Harbor()
        {
            Water(-3.4f, "1B5C78", "C9A79C", 0.55f);
            for (int side = 0; side < 2; side++)
            {
                var root = Side(side);
                Platform(root, 16f, 34f, 9f, new Color(0.7f, 0.69f, 0.66f), new Color(0.5f, 0.48f, 0.46f));
                var k = new MeshKit();
                // Yellow quay edge, tyre fenders, bollards.
                k.Use = new Paint("F0B429", 0f, 0.35f);
                k.Box(new Vector3(0f, 0.045f, Front + 0.14f), new Vector3(32f, 0.09f, 0.28f), 0.02f);
                k.Use = new Paint("1E2022", 0f, 0.2f);
                for (float x = -14f; x <= 14f; x += 2.8f) k.Tube(new Vector3(x, -1.15f, Front - 0.28f), new Vector3(x, -1.15f, Front - 0.02f), 0.62f, 0.3f, 16);
                k.Use = new Paint("3A4048", 0.6f, 0.5f);
                for (int s = -1; s <= 1; s += 2)
                    foreach (float x in new[] { 7.3f, 12f })
                    {
                        k.Rod(new Vector3(s * x, 0f, Front + 0.8f), new Vector3(s * x, 0.38f, Front + 0.8f), 0.16f, 0.12f, 12);
                        k.Dome(new Vector3(s * x, 0.4f, Front + 0.8f), new Vector3(0.24f, 0.11f, 0.24f), -1f, 1f, 12, 6);
                    }
                // Quay wall: timber piles, ladders, a pipe outlet, weed at the waterline, painted berth marks.
                for (float x = -15.4f; x <= 15.5f; x += 2.8f)
                {
                    k.Use = new Paint("5F4A3A", 0f, 0.3f).With(Detail.Bark, 0.7f).Shade(R(0.85f, 1.15f)); k.Rod(new Vector3(x, -4f, Front - 0.22f), new Vector3(x + R(-0.03f, 0.03f), 0.02f, Front - 0.2f), 0.23f, 0.2f, 14);
                    k.Use = new Paint("3C4148", 0.7f, 0.45f).Wear(0.4f); foreach (float y in new[] { -0.45f, -2f }) k.Tube(new Vector3(x, y, Front - 0.21f), new Vector3(x, y + 0.16f, Front - 0.21f), 0.245f, 0.2f, 14);
                    k.Use = new Paint("49603A", 0f, 0.5f).With(Detail.Leaves, 1.2f); k.Rod(new Vector3(x, -3.6f, Front - 0.22f), new Vector3(x, -2.85f, Front - 0.22f), 0.27f, 0.235f, 12);
                }
                k.Use = new Paint("56683E", 0f, 0.5f).With(Detail.Leaves, 0.8f); k.Box(new Vector3(0f, -3.3f, Front), new Vector3(32f, 0.8f, 0.12f), 0.05f);
                k.Use = new Paint("8E8A82", 0f, 0.2f).With(Detail.Concrete, 0.6f).Wear(0.3f); k.Box(new Vector3(0f, -0.32f, Front - 0.02f), new Vector3(32f, 0.62f, 0.2f), 0.05f); k.Box(new Vector3(0f, -2.35f, Front), new Vector3(32f, 0.22f, 0.16f), 0.04f);
                foreach (float x in new[] { -5.6f, 5.6f })
                {
                    k.Use = new Paint("E0A326", 0.3f, 0.4f).With(Detail.Chipped, 0.9f); for (int s = -1; s <= 1; s += 2) k.Box(new Vector3(x + s * 0.27f, -1.7f, Front - 0.2f), new Vector3(0.06f, 3.6f, 0.09f), 0.015f); for (float y = -3.3f; y < 0f; y += 0.33f) k.Rod(new Vector3(x - 0.27f, y, Front - 0.2f), new Vector3(x + 0.27f, y, Front - 0.2f), 0.022f, -1f, 6);
                }
                k.Use = new Paint("6A5F58", 0.5f, 0.3f).With(Detail.Chipped, 0.7f); k.Tube(new Vector3(0f, -1.5f, Front - 0.35f), new Vector3(0f, -1.5f, Front + 0.05f), 0.46f, 0.37f, 24); k.Use = new Paint("15181A"); k.Rod(new Vector3(0f, -1.5f, Front - 0.1f), new Vector3(0f, -1.5f, Front), 0.38f, -1f, 22);
                foreach (float x in new[] { -2.8f, 8.4f }) { k.Use = new Paint("EFEBE2", 0f, 0.3f).With(Detail.Chipped, 0.8f); k.Box(new Vector3(x, -1.42f, Front - 0.03f), new Vector3(1.4f, 1.2f, 0.1f), 0.02f); k.Use = new Paint("B63A2A", 0f, 0.3f); k.Box(new Vector3(x, -1.05f, Front - 0.09f), new Vector3(1.4f, 0.22f, 0.02f)); k.Rod(new Vector3(x - 0.3f, -1.75f, Front - 0.09f), new Vector3(x + 0.3f, -1.35f, Front - 0.09f), 0.05f, -1f, 4); k.Rod(new Vector3(x + 0.3f, -1.75f, Front - 0.09f), new Vector3(x - 0.3f, -1.35f, Front - 0.09f), 0.05f, -1f, 4); }
                // Low concrete blocks along the back.
                k.Use = new Paint("A9A7A0", 0f, 0.15f);
                for (int i = 0; i < 8; i++)
                {
                    k.Push(new Vector3(-7f + i * 2f, 0f, Back + 0.1f));
                    k.Use = i % 2 == 0 ? new Paint("C4C1B8", 0f, 0.15f) : new Paint("C9553B", 0f, 0.25f);
                    k.Box(new Vector3(0f, 0.12f, 0f), new Vector3(1.94f, 0.24f, 0.56f), 0.04f);
                    k.Box(new Vector3(0f, 0.55f, 0f), new Vector3(1.94f, 0.74f, 0.26f), 0.05f);
                    k.Pop();
                }
                // Containers beside and behind the yard.
                Paint C() => new Paint(ContainerColors[dice.Next(ContainerColors.Length)], 0.25f, 0.35f);
                for (int s = -1; s <= 1; s += 2)
                    for (int i = 0; i < 3; i++)
                    {
                        int high = i == 0 ? 1 : dice.Next(2, 4);
                        for (int h = 0; h < high; h++) Container(k, new Vector3(s * (10.6f + R(-0.15f, 0.15f)), h * 2.6f, 14f + i * 6.3f), 90f + R(-1.5f, 1.5f), C());
                    }
                for (int i = 0; i < 4; i++)
                {
                    int high = dice.Next(2, 5);
                    for (int h = 0; h < high; h++) Container(k, new Vector3(-9.6f + i * 6.4f, h * 2.6f, 27.5f + R(-0.4f, 0.4f)), R(-2f, 2f), C());
                }
                // Lamp posts.
                for (int s = -1; s <= 1; s += 2)
                {
                    k.Use = new Paint("4B535C", 0.6f, 0.4f);
                    k.Rod(new Vector3(s * 8.7f, 0f, 10.4f), new Vector3(s * 8.7f, 6.2f, 10.4f), 0.09f, 0.06f, 8);
                    k.Rod(new Vector3(s * 8.7f, 6.15f, 10.4f), new Vector3(s * 7.6f, 6.35f, 10.4f), 0.05f, -1f, 8);
                    k.Use = new Paint("FFE1A8", 0f, 0.5f, 1.1f);
                    k.Box(new Vector3(s * 7.4f, 6.3f, 10.4f), new Vector3(0.6f, 0.08f, 0.24f), 0.03f);
                }
                k.ToObject("Quay", root, near);

                var f = new MeshKit();
                Crane(f, new Vector3(-19f, -1f, 46f), 1f, "E2583A");
                Crane(f, new Vector3(20f, -1f, 58f), 1.15f, "2F86B5");
                f.ToObject("Cranes", root, far, false);
            }
            var ship = new MeshKit();
            for (int s = -1; s <= 1; s += 2) Ship(ship, new Vector3(s * 62f, -3.4f, s * 20f), s * 75f);
            for (int i = 0; i < 7; i++) // buoys and small boats
            {
                Vector3 p = new Vector3(R(14f, 40f) * (i % 2 == 0 ? 1f : -1f), -3.4f, R(-5f, 5f));
                ship.Use = new Paint(i % 3 == 0 ? "E8E4DA" : "E2583A", 0f, 0.4f);
                ship.Rod(p, p + Vector3.up * 0.7f, 0.55f, 0.4f, 10);
                ship.Rod(p + Vector3.up * 0.7f, p + Vector3.up * 2f, 0.12f, 0.05f, 8);
            }
            ship.ToObject("Ships", transform, far, false);
            for (int s = -1; s <= 1; s += 2)
            {
                var l = new MeshKit();
                Vector3 at = new Vector3(s * 5.5f, -3.4f, s * 52f);
                for (int i = 0; i < 26; i++) { l.Use = new Paint(i % 2 == 0 ? "7E766E" : "958B80", 0f, 0.2f).With(Detail.Rock, 0.3f); l.Rock(at + new Vector3(R(-7f, 7f), 0.4f, R(-6f, 6f)), new Vector3(R(1.4f, 2.8f), R(1f, 2.4f), R(1.4f, 2.6f)), dice.Next(10000)); }
                for (int i = 0; i < 6; i++) { l.Use = new Paint(i % 2 == 0 ? "F2EEE6" : "D2452F", 0f, 0.35f).With(Detail.Concrete, 0.5f); float a = i / 6f, b = (i + 1) / 6f; Upright(l, at, 24, V(1.5f + a * 15f, 2.3f - a * 0.85f), V(1.5f + b * 15f, 2.3f - b * 0.85f)); }
                l.Use = new Paint("2E343C", 0.5f, 0.5f); Upright(l, at, 24, V(16.4f, 2.1f), V(16.8f, 2.1f)); Upright(l, at, 20, V(19.2f, 1.5f), V(19.4f, 1.6f), V(21f, 0.25f), V(21.6f, 0.1f));
                for (int i = 0; i < 12; i++) { float a = i * Mathf.PI / 6f; var o = new Vector3(Mathf.Sin(a), 0f, Mathf.Cos(a)); l.Rod(at + o * 2f + Vector3.up * 16.8f, at + o * 2f + Vector3.up * 17.8f, 0.04f, -1f, 5); if (i % 2 == 0) l.Rod(at + o * 1.2f + Vector3.up * 16.8f, at + o * 1.2f + Vector3.up * 19.3f, 0.06f, -1f, 5); }
                l.Tube(at + Vector3.up * 17.75f, at + Vector3.up * 17.83f, 2.05f, 1.97f, 24);
                l.Use = new Paint("FFE6A8", 0f, 0.6f, 1.9f); Upright(l, at, 16, V(17f, 0.6f), V(18.6f, 0.75f), V(19f, 0.5f));
                l.Use = new Paint("26384A", 0f, 0.8f); foreach (float y in new[] { 5f, 9f, 13f }) l.Box(at + new Vector3(0f, y, -s * (2.15f - y * 0.05f)), new Vector3(0.6f, 1f, 0.25f), 0.03f);
                l.ToObject("Lighthouse", transform, near, false);
            }
            BuildSkyline(0.12f, 62f);
        }

        void Crane(MeshKit k, Vector3 at, float scale, string color)
        {
            k.Push(at, 0f, scale);
            k.Use = new Paint(color, 0.3f, 0.35f);
            for (int s = -1; s <= 1; s += 2)
                for (int z = -1; z <= 1; z += 2)
                {
                    k.Box(new Vector3(s * 6f, 11f, z * 4f), new Vector3(1.1f, 22f, 1.1f));
                    k.Rod(new Vector3(s * 6f, 3f, z * 4f), new Vector3(-s * 6f, 14f, z * 4f), 0.28f, -1f, 6);
                }
            k.Box(new Vector3(0f, 14f, -4f), new Vector3(13f, 1f, 1f));
            k.Box(new Vector3(0f, 14f, 4f), new Vector3(13f, 1f, 1f));
            for (int s = -1; s <= 1; s += 2) k.Box(new Vector3(s * 1.8f, 22.6f, -8f), new Vector3(0.9f, 1.3f, 44f));
            for (int i = 0; i < 11; i++) k.Box(new Vector3(0f, 22.6f, -28f + i * 4f), new Vector3(4f, 0.5f, 0.5f));
            k.Box(new Vector3(0f, 28f, 1f), new Vector3(1.4f, 11f, 1.4f));
            k.Rod(new Vector3(0f, 33f, 1f), new Vector3(0f, 23f, -27f), 0.18f, -1f, 6);
            k.Rod(new Vector3(0f, 33f, 1f), new Vector3(0f, 23f, 13f), 0.18f, -1f, 6);
            k.Use = new Paint("E9EDF0", 0.1f, 0.5f);
            k.Box(new Vector3(0f, 24.8f, 7f), new Vector3(5f, 3f, 6f), 0.2f);
            k.Pop();
        }

        void Ship(MeshKit k, Vector3 at, float yaw)
        {
            k.Push(at, yaw);
            k.Use = new Paint("2A4A66", 0.1f, 0.35f);
            k.Slab(7f, 0.6f, new Vector2(-34f, 0f), new Vector2(30f, 0f), new Vector2(40f, 8f), new Vector2(-36f, 7f));
            k.Use = new Paint("B8402E", 0.1f, 0.35f);
            k.Slab(7.05f, 0.4f, new Vector2(-34f, 0f), new Vector2(30f, 0f), new Vector2(31.6f, 1.6f), new Vector2(-34.4f, 1.6f));
            k.Use = new Paint("EDEBE4", 0f, 0.4f);
            k.Box(new Vector3(0f, 12f, -27f), new Vector3(12f, 11f, 9f), 0.3f);
            k.Box(new Vector3(0f, 18.4f, -27f), new Vector3(15f, 2f, 7f), 0.3f);
            for (int z = 0; z < 7; z++)
                for (int x = 0; x < 3; x++)
                {
                    int high = dice.Next(1, 4);
                    for (int h = 0; h < high; h++)
                    {
                        k.Use = new Paint(ContainerColors[dice.Next(ContainerColors.Length)], 0.2f, 0.3f);
                        k.Box(new Vector3((x - 1) * 4.2f, 8.6f + h * 2.7f, -18f + z * 6.6f), new Vector3(4f, 2.6f, 6.2f), 0.06f);
                    }
                }
            k.Pop();
        }

        // ------------------------------------------------------------------ canyon

        static readonly string[] Strata = { "C4703C", "D98B50", "B65E34", "E0A066", "A9522F", "CF7E46" };

        /// <summary>Rock tower out of stacked layers.</summary>
        void Mesa(MeshKit k, Vector3 at, float radius, float height, int seed)
        {
            var rng = new System.Random(seed);
            float F(float lo, float hi) => lo + (float)rng.NextDouble() * (hi - lo);
            const int sides = 30;
            var shape = new float[sides];
            float p1 = F(0f, 6f), p2 = F(0f, 6f), p3 = F(0f, 6f);
            for (int i = 0; i < sides; i++) { float a = i * Mathf.PI * 2f / sides; shape[i] = 1f + Mathf.Sin(a * 2f + p1) * 0.12f + Mathf.Sin(a * 5f + p2) * 0.08f + Mathf.Sin(a * 9f + p3) * 0.05f; }
            float y = 0f, r = radius * 1.35f;
            int layer = 0;
            while (y < height)
            {
                float h = Mathf.Min(F(0.05f, 0.12f) * height, height - y + 0.01f), top = r * F(0.9f, 0.99f);
                if (y > height * 0.25f && layer % 3 == 0) top = r * 0.88f;
                k.Use = new Paint(Strata[(layer + seed) % Strata.Length], 0f, 0.08f).With(Detail.Rock, 0.09f);
                Vector3 inside = at + Vector3.up * (y + h * 0.5f);
                Vector3 Ring(int i, float rad, float yy) { float a = i % sides * Mathf.PI * 2f / sides; return at + new Vector3(Mathf.Sin(a) * rad * shape[i % sides], yy, Mathf.Cos(a) * rad * shape[i % sides]); }
                for (int i = 0; i < sides; i++)
                {
                    k.Quad(Ring(i, r, y), Ring(i + 1, r, y), Ring(i + 1, top, y + h), Ring(i, top, y + h), inside);
                    k.Flat(Ring(i, top, y + h), Ring(i + 1, top, y + h), at + Vector3.up * (y + h), inside);
                }
                y += h;
                r = top * F(0.95f, 1.02f);
                layer++;
            }
        }

        void Cactus(MeshKit k, Vector3 at, float h)
        {
            k.Use = new Paint("4F8A47", 0f, 0.3f);
            k.Push(at, R(0f, 360f), h);
            k.Rod(Vector3.zero, new Vector3(0f, 0.9f, 0f), 0.11f, 0.1f, 9, true, false);
            k.Dome(new Vector3(0f, 0.9f, 0f), new Vector3(0.1f, 0.1f, 0.1f), 0f, 1f, 9, 4);
            for (int s = -1; s <= 1; s += 2)
            {
                float y = s < 0 ? 0.38f : 0.52f;
                k.Rod(new Vector3(0f, y, 0f), new Vector3(s * 0.24f, y + 0.04f, 0f), 0.065f, -1f, 8);
                k.Rod(new Vector3(s * 0.24f, y, 0f), new Vector3(s * 0.25f, y + 0.27f, 0f), 0.068f, 0.062f, 8, true, false);
                k.Dome(new Vector3(s * 0.25f, y + 0.27f, 0f), Vector3.one * 0.062f, 0f, 1f, 8, 4);
            }
            k.Pop();
        }

        /// <summary>The rock under the yard, layer by layer, with a broken rim that never blocks a shot.</summary>
        void CliffRocks(MeshKit k, float halfWidth, string[] colors, float smooth)
        {
            int seed = dice.Next(500);
            var paints = System.Array.ConvertAll(colors, c => new Paint(c, 0f, smooth).With(Detail.Rock, 0.3f));
            k.Cliff(halfWidth, 18f, Front + 0.1f, seed, (x, y) => paints[Mathf.Abs(Mathf.FloorToInt(-y * 0.8f + Mathf.Sin(x * 0.4f) * 0.35f + Mathf.Sin(x * 1.3f) * 0.12f)) % paints.Length]);
            for (float x = -halfWidth; x <= halfWidth; x += R(0.5f, 1.5f))
            {
                float r = R(0.22f, 0.6f);
                k.Use = paints[dice.Next(paints.Length)];
                k.Rock(new Vector3(x, -0.06f - r * 0.62f, Front + R(-0.05f, 0.2f)), new Vector3(r * 1.3f, r * 0.7f, r), dice.Next(10000), 0.3f);
            }
        }

        /// <summary>Low natural barrier along the back edge, over the solid strip that ArenaView puts there.</summary>
        void BackRocks(MeshKit k, string[] colors, float smooth)
        {
            for (float x = -HalfWidth; x <= HalfWidth; x += 0.95f)
            {
                k.Use = new Paint(colors[dice.Next(colors.Length)], 0f, smooth).With(Detail.Rock, 0.45f);
                k.Rock(new Vector3(x, 0.3f, Back + 0.25f + R(-0.1f, 0.15f)), new Vector3(R(0.6f, 1.05f), R(0.42f, 0.85f), R(0.4f, 0.65f)), dice.Next(10000));
            }
        }

        void Desert()
        {
            for (int side = 0; side < 2; side++)
            {
                var root = Side(side);
                Platform(root, 15f, 40f, Depth, new Color(0.88f, 0.7f, 0.46f), new Color(0.78f, 0.48f, 0.3f), 1.7f);
                var k = new MeshKit();
                CliffRocks(k, 15f, Strata, 0.08f);
                BackRocks(k, Strata, 0.08f);
                for (int i = 0; i < 9; i++) // scattered stones at the sides
                {
                    float s = i % 2 == 0 ? 1f : -1f, r = R(0.4f, 1.4f);
                    k.Use = new Paint(Strata[dice.Next(Strata.Length)], 0f, 0.08f).With(Detail.Rock, 0.5f);
                    k.Rock(new Vector3(s * R(8.8f, 14f), r * 0.3f, R(10f, 24f)), new Vector3(r, r * R(0.6f, 1f), r), dice.Next(10000));
                }
                Cactus(k, new Vector3(-9.4f, 0f, 12.4f), 2.6f);
                Cactus(k, new Vector3(9.8f, 0f, 16.2f), 3.3f);
                Cactus(k, new Vector3(-11.6f, 0f, 19f), 2.1f);
                Cactus(k, new Vector3(4.4f, 0f, 26f), 2.8f);
                // Outpost tent and its flag.
                k.Push(new Vector3(10.6f, 0f, 21.5f), -18f);
                k.Use = new Paint("D8C49A", 0f, 0.1f).With(Detail.Cloth, 0.8f);
                k.Slab(2.6f, 0f, new Vector2(-1.9f, 0f), new Vector2(1.9f, 0f), new Vector2(1.7f, 1.5f), new Vector2(0f, 2.7f), new Vector2(-1.7f, 1.5f));
                k.Use = new Paint("8E3B2A", 0f, 0.15f);
                k.Box(new Vector3(0f, 1.6f, -1.86f), new Vector3(5.2f, 0.22f, 0.08f));
                k.Use = new Paint("5A3B22", 0f, 0.1f);
                k.Box(new Vector3(0.6f, 0.85f, -1.84f), new Vector3(1.3f, 1.7f, 0.1f));
                k.Pop();
                // Water tower.
                k.Push(new Vector3(-10.5f, 0f, 25f));
                k.Use = new Paint("6E4A2D", 0f, 0.15f).With(Detail.Wood, 0.8f);
                for (int s = -1; s <= 1; s += 2) for (int z = -1; z <= 1; z += 2) k.Rod(new Vector3(s * 1.5f, 0f, z * 1.5f), new Vector3(s * 1.1f, 5f, z * 1.1f), 0.13f, -1f, 6);
                k.Rod(new Vector3(-1.4f, 1.2f, -1.4f), new Vector3(1.2f, 4f, -1.2f), 0.07f, -1f, 6);
                k.Rod(new Vector3(1.4f, 1.2f, -1.4f), new Vector3(-1.2f, 4f, -1.2f), 0.07f, -1f, 6);
                k.Use = new Paint("96683F", 0f, 0.2f).With(Detail.Planks, 0.6f);
                k.Rod(new Vector3(0f, 5f, 0f), new Vector3(0f, 7.8f, 0f), 1.7f, -1f, 16);
                k.Use = new Paint("4B4640", 0.5f, 0.3f);
                k.Rod(new Vector3(0f, 7.8f, 0f), new Vector3(0f, 8.9f, 0f), 1.95f, 0.1f, 16);
                for (int i = 0; i < 3; i++) k.Tube(new Vector3(0f, 5.4f + i * 0.9f, 0f), new Vector3(0f, 5.5f + i * 0.9f, 0f), 1.75f, 1.68f, 16);
                k.Pop();
                k.ToObject("Outpost", root, near);
            }
            var f = new MeshKit();
            for (int i = 0; i < 15; i++)
            {
                float a = i / 15f * Mathf.PI * 2f + R(-0.12f, 0.12f), d = R(75f, 130f);
                var p = new Vector3(Mathf.Sin(a) * d, -Depth, Mathf.Cos(a) * d);
                if (Mathf.Abs(p.x) < 26f) p.x += p.x < 0f ? -14f : 14f;
                Mesa(f, p, R(11f, 22f), Depth + R(8f, 34f), i * 7 + 3);
            }
            for (int s = -1; s <= 1; s += 2) // natural stone arch right behind each outpost
                for (int i = 0; i <= 44; i++)
                {
                    float t = i / 44f, a = t * Mathf.PI, thick = Mathf.Lerp(5.2f, 2.5f, Mathf.Sin(a)) * R(0.9f, 1.12f);
                    f.Use = new Paint(Strata[Mathf.FloorToInt(Mathf.Abs(Mathf.Sin(a)) * 9f) % 3], 0f, 0.08f).With(Detail.Rock, 0.16f);
                    f.Rock(new Vector3(-Mathf.Cos(a) * (12f + Mathf.Sin(a * 3f)) + s * 1.5f, -4f + Mathf.Sin(a) * 17f + Mathf.Sin(a * 2f) * 1.8f, s * 52f), new Vector3(thick * 1.15f, thick, thick * 1.2f), i * 31 + s, 0.3f, 10, 6);
                }
            f.Use = new Paint("D09A62", 0f, 0.05f).With(Detail.Rock, 0.05f);
            f.Quad(new Vector3(-240f, -Depth, -240f), new Vector3(240f, -Depth, -240f), new Vector3(240f, -Depth, 240f), new Vector3(-240f, -Depth, 240f), Vector3.down * 200f);
            f.Use = new Paint("5FA7A0", 0f, 0.8f); // the river that cut the gorge
            f.Quad(new Vector3(-200f, -Depth + 0.1f, -3f), new Vector3(200f, -Depth + 0.1f, -5f), new Vector3(200f, -Depth + 0.1f, 3f), new Vector3(-200f, -Depth + 0.1f, 5f), Vector3.down * 200f);
            f.ToObject("Canyon", transform, far, false);
            Drift(new Color(1f, 0.86f, 0.6f, 0.35f), 0.05f, 40f, new Vector3(1.1f, 0.05f, 0.2f), 6f, 0f, 0.4f);
        }

        // ------------------------------------------------------------------ snow

        static readonly string[] Ice = { "8FA6BE", "A9BDD1", "7890AA", "C3D3E2", "E6EEF6" };

        void Pine(MeshKit k, Vector3 at, float h)
        {
            k.Push(at, R(0f, 360f), h);
            k.Use = new Paint("5B4332", 0f, 0.1f);
            k.Rod(Vector3.zero, new Vector3(0f, 0.3f, 0f), 0.035f, -1f, 7);
            for (int i = 0; i < 4; i++)
            {
                float y = 0.16f + i * 0.19f, r = 0.24f - i * 0.05f;
                k.Use = new Paint("2F5E4C", 0f, 0.15f);
                k.Rod(new Vector3(0f, y, 0f), new Vector3(0f, y + 0.3f, 0f), r, 0.01f, 9);
                k.Use = new Paint("F1F6FC", 0f, 0.25f);
                k.Rod(new Vector3(0f, y + 0.075f, 0f), new Vector3(0f, y + 0.31f, 0f), r * 0.78f, 0.008f, 9, false, false);
            }
            k.Pop();
        }

        void Snow()
        {
            for (int side = 0; side < 2; side++)
            {
                var root = Side(side);
                Platform(root, 15f, 42f, Depth, new Color(0.93f, 0.96f, 1f), new Color(0.6f, 0.68f, 0.78f), 1.7f);
                var k = new MeshKit();
                CliffRocks(k, 15f, Ice, 0.45f);
                k.Use = new Paint("F4F8FE", 0f, 0.3f); // drifts along the back and the sides
                for (float x = -HalfWidth; x <= HalfWidth; x += 1.5f) k.Dome(new Vector3(x + R(-0.2f, 0.2f), 0f, Back + 0.3f), new Vector3(R(1.1f, 1.5f), R(0.85f, 1.05f), 0.65f), 0f, 1f, 14, 5);
                for (int i = 0; i < 8; i++) k.Dome(new Vector3((i % 2 == 0 ? 1f : -1f) * R(9f, 13f), 0f, R(10f, 24f)), new Vector3(R(1.4f, 2.8f), R(0.3f, 0.9f), R(1.2f, 2.4f)), 0f, 1f, 16, 5);
                // Trail posts with red tops.
                for (int i = 0; i < 4; i++)
                    for (int s = -1; s <= 1; s += 2)
                    {
                        k.Use = new Paint("40464F", 0.2f, 0.3f);
                        k.Rod(new Vector3(s * 8.15f, 0f, 10f + i * 3.2f), new Vector3(s * 8.15f, 1.1f, 10f + i * 3.2f), 0.045f, -1f, 6);
                        k.Use = new Paint("F0503C", 0f, 0.4f, 0.15f);
                        k.Rod(new Vector3(s * 8.15f, 1.0f, 10f + i * 3.2f), new Vector3(s * 8.15f, 1.3f, 10f + i * 3.2f), 0.055f, -1f, 6);
                    }
                // Radar station: hut, dome, mast.
                k.Push(new Vector3(11f, 0f, 24f), -10f);
                k.Use = new Paint("5F7488", 0.2f, 0.35f).With(Detail.Panels, 0.5f).Wear(0.3f);
                k.Box(new Vector3(0f, 1.6f, 0f), new Vector3(5.6f, 3.2f, 5f), 0.1f);
                k.Use = new Paint("C9472F", 0.2f, 0.4f);
                k.Box(new Vector3(0f, 2.5f, 0f), new Vector3(5.7f, 0.5f, 5.1f));
                k.Use = new Paint("F4F8FE", 0f, 0.3f);
                k.Box(new Vector3(0f, 3.3f, 0f), new Vector3(6.1f, 0.34f, 5.5f), 0.14f);
                k.Use = new Paint("FFD58A", 0f, 0.5f, 0.8f);
                for (int i = 0; i < 3; i++) k.Box(new Vector3(-1.7f + i * 1.7f, 1.6f, -2.52f), new Vector3(0.9f, 0.7f, 0.06f));
                k.Use = new Paint("E9EFF6", 0.1f, 0.5f);
                k.Rod(new Vector3(0f, 3.4f, 0f), new Vector3(0f, 4.2f, 0f), 1.7f, 1.6f, 16);
                k.Dome(new Vector3(0f, 5.6f, 0f), Vector3.one * 2.3f, -0.75f, 1f, 12, 7);
                k.Pop();
                k.Use = new Paint("7C8895", 0.6f, 0.4f);
                Vector3 mast = new Vector3(-11.5f, 0f, 22f);
                for (int i = 0; i < 3; i++)
                {
                    float a = i * Mathf.PI * 2f / 3f;
                    var o = new Vector3(Mathf.Sin(a), 0f, Mathf.Cos(a));
                    k.Rod(mast + o * 0.9f, mast + o * 0.18f + Vector3.up * 12f, 0.06f, -1f, 6);
                }
                for (int i = 1; i < 9; i++) k.Tube(mast + Vector3.up * (i * 1.3f), mast + Vector3.up * (i * 1.3f + 0.07f), 0.86f - i * 0.078f, 0.78f - i * 0.078f, 6);
                k.Use = new Paint("FF3B30", 0f, 0.4f, 1.6f);
                k.Dome(mast + Vector3.up * 12.2f, Vector3.one * 0.2f, -1f, 1f, 8, 5);
                foreach (var p in new[] { new Vector3(-9.6f, 0f, 13.5f), new Vector3(9.4f, 0f, 14.2f), new Vector3(-13f, 0f, 17f), new Vector3(13.4f, 0f, 18.4f), new Vector3(-6.8f, 0f, 27f), new Vector3(-1.4f, 0f, 30f), new Vector3(3.8f, 0f, 28f), new Vector3(-10f, 0f, 32f) }) Pine(k, p, R(4.2f, 6.6f));
                k.ToObject("Station", root, near);
                var dish = new MeshKit { Use = new Paint("D8E0EA", 0.3f, 0.5f) };
                dish.Push(Vector3.zero, Quaternion.Euler(-14f, 0f, 0f)); dish.Lathe(0f, 0f, 28, false, V(0f, 0.1f), V(0.1f, 0.8f), V(0.45f, 1.7f), V(0.5f, 1.7f), V(0.18f, 0.8f), V(0.1f, 0.05f)); dish.Use = new Paint("C9472F", 0.2f, 0.4f); dish.Rod(new Vector3(0f, 0f, 0.1f), new Vector3(0f, 0f, 1.3f), 0.05f, -1f, 6); dish.Dome(new Vector3(0f, 0f, 1.3f), Vector3.one * 0.14f, -1f, 1f, 10, 6); dish.Pop();
                Moving(dish, "Radar", root, new Vector3(-11.5f, 12.6f, 22f), Quaternion.identity, Vector3.up, 40f);
                Lamp(root, new Vector3(10.2f, 2.2f, 19.8f), "FFC070", 9f, 7f);
            }
            var f = new MeshKit();
            for (int i = 0; i < 18; i++)
            {
                float a = i / 18f * Mathf.PI * 2f + R(-0.1f, 0.1f), d = R(95f, 150f), h = Depth + R(16f, 52f), r = R(26f, 44f);
                var p = new Vector3(Mathf.Sin(a) * d, -Depth, Mathf.Cos(a) * d);
                f.Mountain(p, r * 1.7f, h * 1.15f, i + 5, new Paint(Ice[i % 3], 0f, 0.15f).With(Detail.Rock, 0.05f), new Paint("F3F7FD", 0f, 0.25f), 0.46f);
            }
            f.Use = new Paint("C9D9EA", 0f, 0.2f);
            f.Quad(new Vector3(-240f, -Depth, -240f), new Vector3(240f, -Depth, -240f), new Vector3(240f, -Depth, 240f), new Vector3(-240f, -Depth, 240f), Vector3.down * 200f);
            f.ToObject("Mountains", transform, far, false);
            Drift(new Color(1f, 1f, 1f, 0.9f), 0.06f, 130f, new Vector3(0.7f, -1.9f, 0.3f), 6.5f, 0f, 0.5f);
        }

        // ------------------------------------------------------------------ jungle temple

        static readonly string[] Stone = { "8C8F7E", "A3A48F", "787C6A", "6F8A4C", "93997F" };
        static readonly string[] Leaves = { "3F7A34", "56963F", "2F6230", "6FAE4A", "87BF55" };

        void Tree(MeshKit k, Vector3 at, float h, string[] leaves = null)
        {
            leaves = leaves ?? Leaves;
            k.Push(at, R(0f, 360f), h);
            k.Use = new Paint("6B4B30", 0f, 0.1f).With(Detail.Bark, 0.35f * h);
            Vector3 bend = new Vector3(0.05f, 0.36f, 0f), top = new Vector3(0.01f, 0.6f, 0.03f);
            k.Rod(Vector3.zero, bend, 0.055f, 0.038f, 10);
            k.Rod(bend, top, 0.038f, 0.026f, 10);
            for (int i = 0; i < 6; i++) { float a = i * 1.05f; k.Rod(new Vector3(Mathf.Sin(a) * 0.12f, -0.01f, Mathf.Cos(a) * 0.12f), new Vector3(Mathf.Sin(a) * 0.02f, 0.13f, Mathf.Cos(a) * 0.02f), 0.018f, 0.032f, 7); } // roots
            for (int i = 0; i < 9; i++)
            {
                float a = i * 2.4f, out_ = i == 0 ? 0f : 0.13f + 0.1f * (i % 3) * 0.5f;
                var c = top + new Vector3(Mathf.Sin(a) * out_, 0.02f + (i == 0 ? 0.2f : R(-0.1f, 0.14f)), Mathf.Cos(a) * out_);
                k.Use = new Paint("5E4129", 0f, 0.1f).With(Detail.Bark, 0.35f * h);
                k.Rod(Vector3.Lerp(bend, top, R(0.3f, 0.9f)), c, 0.016f, 0.008f, 6);
                k.Use = new Paint(leaves[dice.Next(leaves.Length)], 0f, 0.18f);
                k.Foliage(c, new Vector3(R(0.13f, 0.18f), R(0.1f, 0.14f), R(0.13f, 0.18f)), dice.Next(10000), 130, 0.043f);
            }
            k.Pop();
        }

        void Fern(MeshKit k, Vector3 at, float size)
        {
            for (int i = 0; i < 8; i++)
            {
                float a = i * 0.785f + R(-0.25f, 0.25f), l = size * R(0.75f, 1.15f);
                Vector3 d = new Vector3(Mathf.Sin(a), 0f, Mathf.Cos(a)), w = Vector3.Cross(d, Vector3.up);
                var p = new Paint(Leaves[dice.Next(Leaves.Length)], 0f, 0.25f);
                Vector3 At(float t) => at + d * l * t + Vector3.up * l * (1.25f * t - 1.05f * t * t);
                for (int q = 1; q <= 11; q++)
                {
                    float t = q / 11f, len = l * 0.3f * Mathf.Sin(Mathf.PI * (0.12f + t * 0.86f));
                    Vector3 o = At(t), f = (At(t) - At(t - 0.05f)).normalized;
                    k.Use = p.Shade(0.75f + t * 0.4f);
                    for (int s = -1; s <= 1; s += 2) k.Leaf(o, (w * s + f * 0.55f).normalized * len + Vector3.down * len * 0.18f, f * len * 0.13f, (Vector3.up + d * 0.2f).normalized, 0.35f);
                }
                k.Use = p.Shade(0.6f);
                k.Leaf(At(0f), At(1f) - At(0f) + Vector3.up * l * 0.05f, w * 0.012f, Vector3.up);
            }
        }

        void Column(MeshKit k, Vector3 at, float h, bool whole)
        {
            k.Push(at, R(0f, 90f));
            k.Use = new Paint(Stone[0], 0f, 0.1f);
            k.Box(new Vector3(0f, 0.2f, 0f), new Vector3(1.4f, 0.4f, 1.4f), 0.06f);
            for (float y = 0.4f; y < h; y += 0.9f)
            {
                k.Use = new Paint(Stone[dice.Next(Stone.Length)], 0f, 0.15f).With(Detail.Rock, 0.6f).Wear(0.25f);
                k.Rod(new Vector3(R(-0.04f, 0.04f), y, 0f), new Vector3(0f, Mathf.Min(h, y + 0.87f), 0f), 0.5f, 0.47f, 10);
            }
            if (whole) { k.Use = new Paint(Stone[1], 0f, 0.1f); k.Box(new Vector3(0f, h + 0.18f, 0f), new Vector3(1.5f, 0.42f, 1.5f), 0.08f); }
            k.Pop();
        }

        void Jungle()
        {
            Water(-16f, "1F6B5A", "9CC7A8", 0.45f);
            for (int side = 0; side < 2; side++)
            {
                var root = Side(side);
                Platform(root, 14f, 38f, 30f, new Color(0.55f, 0.6f, 0.45f), new Color(0.45f, 0.5f, 0.4f), 1.7f);
                var k = new MeshKit();
                k.Cliff(14f, 14f, Front + 0.12f, 60 + side, (x, y) => new Paint(Mathf.Sin(x * 0.9f + y * 0.7f) + Mathf.Sin(x * 2.3f - y * 1.9f) > 0.75f ? "5F7F3A" : y < -3f && Mathf.Sin(x * 1.7f) > 0.2f ? "6E7462" : "868A74", 0f, 0.15f).With(Detail.Rock, 0.4f), 0.75f);
                // Broken edge stones and vines hanging down the front.
                for (float x = -14f; x < 14f; x += 1.55f)
                {
                    k.Use = new Paint(Stone[dice.Next(Stone.Length)], 0f, 0.15f).With(Detail.Rock, 0.6f).Wear(0.25f);
                    k.Box(new Vector3(x, -0.32f + R(-0.06f, 0.05f), Front + 0.02f), new Vector3(1.48f, 0.5f, R(0.7f, 1.1f)), 0.07f);
                    int vines = dice.Next(1, 5);
                    for (int v = 0; v < vines; v++)
                    {
                        float vx = x + R(-0.7f, 0.7f), len = R(1.2f, 5.5f);
                        k.Use = new Paint(Leaves[dice.Next(Leaves.Length)], 0f, 0.15f);
                        k.Rod(new Vector3(vx, -0.1f, Front - 0.65f), new Vector3(vx + R(-0.15f, 0.15f), -len, Front - 0.75f), 0.035f, 0.02f, 5);
                        for (float y = 0.4f; y < len; y += 0.42f) for (int q = 0; q < 3; q++) { float a = R(-1.4f, 1.4f); k.Leaf(new Vector3(vx, -y - q * 0.13f, Front - 0.72f), new Vector3(Mathf.Sin(a), -0.55f, -0.45f).normalized * R(0.16f, 0.3f), new Vector3(Mathf.Cos(a), 0.2f, 0f) * 0.07f, new Vector3(0f, 0.6f, -0.8f)); }
                    }
                }
                // Ruined wall along the back.
                for (float x = -7.4f; x <= 7.5f; x += 1.24f)
                {
                    float h = R(0.72f, 1f);
                    k.Use = new Paint(Stone[dice.Next(Stone.Length)], 0f, 0.15f).With(Detail.Rock, 0.6f).Wear(0.25f);
                    k.Push(new Vector3(x, 0f, Back + 0.15f), R(-3f, 3f));
                    k.Box(new Vector3(0f, h * 0.5f, 0f), new Vector3(1.18f, h, 0.7f), 0.07f);
                    k.Use = new Paint(Leaves[dice.Next(Leaves.Length)], 0f, 0.1f);
                    k.Rock(new Vector3(R(-0.3f, 0.3f), h, 0f), new Vector3(R(0.25f, 0.5f), 0.08f, 0.3f), dice.Next(10000), 0.25f, 8, 4);
                    k.Pop();
                }
                Column(k, new Vector3(-9.4f, 0f, 11.6f), 4.6f, true);
                Column(k, new Vector3(9.4f, 0f, 11.6f), 2.2f, false);
                Column(k, new Vector3(-9.4f, 0f, 17.4f), 3.1f, false);
                Column(k, new Vector3(9.4f, 0f, 17.4f), 4.6f, true);
                foreach (var p in new[] { new Vector3(-12.4f, 0f, 14.6f), new Vector3(12.6f, 0f, 14f), new Vector3(-11.5f, 0f, 23f), new Vector3(11.8f, 0f, 24f), new Vector3(-4.8f, 0f, 30f), new Vector3(5.6f, 0f, 31f) }) Tree(k, p, R(9f, 12f));
                for (int i = 0; i < 16; i++) Fern(k, new Vector3((i % 2 == 0 ? 1f : -1f) * R(8.3f, 12.5f), 0f, R(9.4f, 24f)), R(0.8f, 1.5f));
                k.ToObject("Ruins", root, near);

                // Stepped pyramid with a stair and a shrine, rising out of the trees.
                var f = new MeshKit();
                f.Push(new Vector3(side == 0 ? -7f : 7f, -8f, 66f));
                for (int i = 0; i < 7; i++)
                {
                    float w = 38f - i * 5f;
                    f.Use = new Paint(Stone[i % 3], 0f, 0.08f).With(Detail.Blocks, 0.22f);
                    f.Box(new Vector3(0f, 2.2f + i * 4.4f, 0f), new Vector3(w, 4.4f, w), 0.35f);
                    f.Use = new Paint(Leaves[i % 3], 0f, 0.08f);
                    f.Box(new Vector3(R(-0.3f, 0.3f) * w, 4.42f + i * 4.4f, -w * 0.47f), new Vector3(w * 0.32f, 0.5f, 1.2f), 0.2f);
                }
                f.Use = new Paint("B4B49C", 0f, 0.08f);
                f.Slab(2.6f, 0f, new Vector2(-23.5f, 0f), new Vector2(0f, 0f), new Vector2(0f, 31f), new Vector2(-4.5f, 31f));
                f.Box(new Vector3(0f, 34f, 0f), new Vector3(7f, 6f, 6f), 0.3f);
                f.Use = new Paint("2A2C24", 0f, 0.05f);
                f.Box(new Vector3(0f, 33.4f, -3f), new Vector3(2.4f, 4f, 0.4f));
                f.Pop();
                f.ToObject("Pyramid", root, far, false);
            }
            for (int s = -1; s <= 1; s += 2)
            {
                var c = new MeshKit();
                for (int i = 0; i < 46; i++) { c.Use = new Paint(i % 3 == 0 ? Leaves[2] : Stone[2 + i % 2], 0f, 0.2f).With(i % 3 == 0 ? Detail.Leaves : Detail.Rock, 0.2f); float x = R(-9f, 9f), y = R(-16f, 11f); if (Mathf.Abs(x) < 2.6f) x += x < 0f ? -2f : 2f; c.Rock(new Vector3(-12.5f + x, y, s * (55f + R(0f, 4f))), new Vector3(R(2f, 4.4f), R(1.8f, 3.6f), R(2f, 3.4f)), dice.Next(10000), 0.28f); }
                c.ToObject("Cliff", transform, near, false);
                var w = new MeshKit { Use = new Paint("A9CFCF", 0f, 0.6f, 0.05f).With(Detail.Bark, 0.12f) };
                for (int i = 0; i < 9; i++) { float a = i * 0.45f - 1.8f; w.Rod(new Vector3(-12.5f + a, 11.4f, s * 56f), new Vector3(-12.5f + a * 1.25f, -16f, s * (52.6f + Mathf.Abs(a) * 0.4f)), 0.42f, 0.62f, 8, false, false); }
                w.ToObject("Falls", transform, near, false);
                Plume(transform, new Vector3(-12.5f, -15f, s * 51f), new Color(1f, 1f, 1f, 0.4f), 2.4f, 12f, new Vector3(0.2f, 1.2f, -s * 0.7f), 4f, 2f, 2.4f);
                Plume(transform, new Vector3(-12.5f, 2f, s * 53.4f), new Color(1f, 1f, 1f, 0.35f), 0.9f, 22f, new Vector3(0f, -7f, 0f), 1.7f, 1.3f, 2f);
            }
            var hills = new MeshKit();
            for (int i = 0; i < 30; i++)
            {
                float a = i / 30f * Mathf.PI * 2f, d = R(80f, 135f), r = R(18f, 32f);
                hills.Use = new Paint(Leaves[dice.Next(3)], 0f, 0.05f);
                hills.Rock(new Vector3(Mathf.Sin(a) * d, -16f, Mathf.Cos(a) * d), new Vector3(r, R(16f, 40f), r), dice.Next(10000), 0.16f, 12, 8);
            }
            hills.ToObject("Hills", transform, far, false);
            Drift(new Color(1f, 0.95f, 0.55f, 0.8f), 0.045f, 22f, new Vector3(0.1f, 0.06f, 0f), 6f, 0f, 0.7f);
        }
    }
}
