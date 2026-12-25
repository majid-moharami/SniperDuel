using UnityEngine;
using UnityEngine.Rendering;

namespace SniperDuel.Gameplay
{
    /// <summary>
    /// The later maps: farm, castle, train station, forge, funfair and moon base. Same rules as Scenery.cs (local space
    /// per side, nothing tall in the lanes). What the enemy side shows across the gap is the front (-Z faces), the space
    /// above it up to |x| 7, and the set piece behind the yard from z 26 on: that is where the effort goes.
    /// </summary>
    public sealed partial class ArenaEnvironment
    {
        // ------------------------------------------------------------------ shared pieces

        /// <summary>Turned part standing upright; points are (height, radius).</summary>
        static void Upright(MeshKit k, Vector3 at, int sides, params Vector2[] p)
        {
            k.Push(at, Quaternion.Euler(-90f, 0f, 0f));
            k.Lathe(0f, 0f, sides, true, p);
            k.Pop();
        }

        static Vector2 V(float a, float b) => new Vector2(a, b);

        Light Lamp(Transform root, Vector3 at, string color, float range, float power)
        {
            var l = new GameObject("Lamp").AddComponent<Light>();
            l.transform.SetParent(root, false);
            l.transform.localPosition = at;
            l.type = LightType.Point;
            l.color = new Paint(color).Color;
            l.range = range;
            l.intensity = power;
            l.shadows = LightShadows.None;
            return l;
        }

        /// <summary>Something that moves, with its own mesh around the origin.</summary>
        Turning Moving(MeshKit k, string name, Transform root, Vector3 at, Quaternion rot, Vector3 axis, float speed, float swing = 0f, Material material = null)
        {
            var go = k.ToObject(name, root, material != null ? material : near, false);
            go.transform.localPosition = at;
            go.transform.localRotation = rot;
            var t = go.AddComponent<Turning>();
            t.axis = axis;
            t.speed = speed;
            t.swing = swing;
            return t;
        }

        /// <summary>Smoke, steam, sparks or mist from one spot.</summary>
        void Plume(Transform root, Vector3 at, Color color, float size, float rate, Vector3 rise, float life, float spread, float grow = 2.5f)
        {
            bool sparks = size < 0.2f;
            var material = sparks ? content.sparkMaterial : content.puffMaterial;
            if (material == null) return;
            var go = new GameObject("Plume");
            PlanarReflection.Hide(go);
            go.transform.SetParent(root, false);
            go.transform.localPosition = at;
            var ps = go.AddComponent<ParticleSystem>();
            ps.Stop();
            var main = ps.main;
            main.startLifetime = new ParticleSystem.MinMaxCurve(life * 0.7f, life * 1.2f);
            main.startSpeed = 0f;
            main.startSize = new ParticleSystem.MinMaxCurve(size * 0.6f, size * 1.3f);
            main.startRotation = new ParticleSystem.MinMaxCurve(0f, 6.28f);
            main.startColor = color;
            main.maxParticles = 160;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.prewarm = main.loop = true;
            var em = ps.emission;
            em.rateOverTime = rate;
            var shape = ps.shape;
            shape.shapeType = ParticleSystemShapeType.Sphere;
            shape.radius = spread;
            var vel = ps.velocityOverLifetime;
            vel.enabled = true;
            vel.space = ParticleSystemSimulationSpace.World;
            vel.x = new ParticleSystem.MinMaxCurve(rise.x * 0.6f, rise.x * 1.4f);
            vel.y = new ParticleSystem.MinMaxCurve(rise.y * 0.7f, rise.y * 1.3f);
            vel.z = new ParticleSystem.MinMaxCurve(rise.z * 0.6f, rise.z * 1.4f);
            var big = ps.sizeOverLifetime;
            big.enabled = true;
            big.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.EaseInOut(0f, 1f / grow, 1f, 1f));
            main.startSizeMultiplier = size * grow;
            var fade = ps.colorOverLifetime;
            fade.enabled = true;
            var g = new Gradient();
            g.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(1f, 0.12f), new GradientAlphaKey(0.5f, 0.6f), new GradientAlphaKey(0f, 1f) });
            fade.color = g;
            go.GetComponent<ParticleSystemRenderer>().sharedMaterial = material;
            ps.Play();
        }

        /// <summary>Window in a wall that faces -Z.</summary>
        static void Window(MeshKit k, Vector3 c, float w, float h, Paint frame, Paint glass, int bars = 1)
        {
            k.Use = frame;
            k.Box(c + new Vector3(0f, h * 0.5f + 0.06f, -0.05f), new Vector3(w + 0.26f, 0.13f, 0.2f), 0.02f);
            k.Box(c + new Vector3(0f, -h * 0.5f - 0.07f, -0.09f), new Vector3(w + 0.34f, 0.13f, 0.3f), 0.02f);
            for (int s = -1; s <= 1; s += 2) k.Box(c + new Vector3(s * (w * 0.5f + 0.05f), 0f, -0.05f), new Vector3(0.12f, h, 0.18f), 0.02f);
            for (int i = 1; i <= bars; i++) k.Box(c + new Vector3(-w * 0.5f + w * i / (bars + 1f), 0f, -0.03f), new Vector3(0.05f, h, 0.08f));
            k.Box(c + new Vector3(0f, h * 0.12f, -0.03f), new Vector3(w, 0.05f, 0.08f));
            k.Use = glass;
            k.Box(c, new Vector3(w, h, 0.05f));
        }

        /// <summary>Gable-roofed house; the gable faces -Z, the origin is on the ground in the middle of the front.</summary>
        static void House(MeshKit k, float w, float h, float peak, float len, Paint wall, Paint roof, float eave = 0.5f)
        {
            k.Use = wall;
            k.Prism(0f, len, 0f, new[] { V(-w / 2f, 0f), V(w / 2f, 0f), V(w / 2f, h), V(0f, peak), V(-w / 2f, h) });
            k.Use = roof;
            float slope = Mathf.Atan2(peak - h, w * 0.5f) * Mathf.Rad2Deg, side = Vector2.Distance(V(w * 0.5f, h), V(0f, peak));
            for (int s = -1; s <= 1; s += 2)
            {
                k.Push(new Vector3(s * w * 0.25f, (h + peak) * 0.5f, len * 0.5f), Quaternion.Euler(0f, 0f, -s * slope));
                k.Box(new Vector3(s * eave * 0.5f, 0.1f, 0f), new Vector3(side + eave, 0.2f, len + eave * 1.6f), 0.03f);
                k.Pop();
            }
        }

        void LavaPool(string name, Transform root, MeshKit k, Vector2 flow, float scale, float power)
        {
            Material m = far;
            if (content.lavaMaterial != null)
            {
                owned.Add(m = new Material(content.lavaMaterial));
                m.SetVector("_Flow", flow);
                m.SetFloat("_Scale", scale);
                m.SetFloat("_Power", power);
                if (look != null) m.SetColor("_Haze", look.haze);
            }
            k.ToObject(name, root, m, false).GetComponent<Renderer>().receiveShadows = false;
        }

        // ------------------------------------------------------------------ farm

        void Wheat(MeshKit k, Vector3 at, float h)
        {
            int n = dice.Next(3, 6);
            for (int i = 0; i < n; i++)
            {
                float a = R(0f, 6.28f);
                Vector3 lean = new Vector3(Mathf.Sin(a) * 0.2f, 1f, Mathf.Cos(a) * 0.2f) * h * R(0.8f, 1.15f), w = new Vector3(Mathf.Cos(a), 0f, -Mathf.Sin(a)) * 0.022f;
                Vector3 p = at + new Vector3(R(-0.12f, 0.12f), 0f, R(-0.12f, 0.12f));
                k.Use = new Paint(i % 2 == 0 ? "C99A3E" : "B98A36", 0f, 0.2f);
                k.Leaf(p, lean, w * 0.7f, Vector3.up, 0.3f);
                k.Use = new Paint(i % 2 == 0 ? "EFC565" : "E2B251", 0f, 0.25f);
                k.Leaf(p + lean * 0.72f, lean * 0.42f, w * 2.4f, (Vector3.up + Vector3.back * 0.4f).normalized);
            }
        }

        void Grass(MeshKit k, Vector3 at, float h, int blades = 6)
        {
            for (int i = 0; i < blades; i++)
            {
                float a = R(0f, 6.28f);
                Vector3 d = new Vector3(Mathf.Sin(a), 0f, Mathf.Cos(a));
                k.Use = new Paint(i % 3 == 0 ? "8FB04A" : i % 3 == 1 ? "6E9638" : "A8BE5A", 0f, 0.2f);
                k.Leaf(at + d * 0.03f, (Vector3.up + d * R(0.25f, 0.7f)).normalized * h * R(0.7f, 1.2f), Vector3.Cross(d, Vector3.up) * 0.025f, Vector3.up, 0.35f);
            }
        }

        static readonly string[] AutumnLeaves = { "5F8A32", "7FA23C", "A6A43C", "4F7A30", "C08A34" };

        void Farm()
        {
            var red = new Paint("9E3426", 0f, 0.2f).With(Detail.Planks, 0.45f);
            var white = new Paint("EFE8D8", 0f, 0.3f).With(Detail.Wood, 0.7f);
            var timber = new Paint("8A6A48", 0f, 0.18f).With(Detail.Wood, 1f);
            var shingle = new Paint("5B4A44", 0f, 0.15f).With(Detail.Blocks, 0.5f);
            var stone = new Paint("A79C88", 0f, 0.12f).With(Detail.Blocks, 0.55f);
            var dark = new Paint("2A211C", 0f, 0.1f);
            var glass = new Paint("FFD98A", 0f, 0.85f, 0.35f);
            for (int side = 0; side < 2; side++)
            {
                var root = Side(side);
                Platform(root, 24f, 60f, 6f, new Color(0.6f, 0.48f, 0.32f), new Color(0.6f, 0.55f, 0.45f));
                var k = new MeshKit();
                // Field-stone wall towards the lane, capped with turf that hangs over.
                for (float x = -24f; x < 24f; x += 1.1f)
                    for (int row = 0; row < 3; row++)
                    {
                        k.Use = new Paint(row % 2 == 0 ? "A69A84" : "8F8674", 0f, 0.12f).With(Detail.Rock, 0.7f).Shade(R(0.85f, 1.12f));
                        k.Rock(new Vector3(x + row % 2 * 0.55f + R(-0.06f, 0.06f), -0.5f - row * 0.62f, Front + 0.12f), new Vector3(0.62f, 0.37f, R(0.3f, 0.42f)), dice.Next(10000), 0.2f, 7, 4);
                    }
                for (float x = -16f; x < 16f; x += 0.16f) Grass(k, new Vector3(x, -0.04f, Front + R(-0.06f, 0.22f)), R(0.12f, 0.24f), 4);
                // Grass along the sides and the back, never in the lane.
                for (int i = 0; i < 420; i++) Grass(k, new Vector3((i % 2 == 0 ? 1f : -1f) * R(8.1f, 15f), 0f, R(9.2f, 27f)), R(0.2f, 0.45f), 5);
                for (float x = -8f; x < 8f; x += 0.14f) Grass(k, new Vector3(x, 0f, Back + R(0.4f, 1.1f)), R(0.25f, 0.5f), 4);
                // Post-and-rail fence at the back and down both sides.
                void Fence(Vector3 a, Vector3 b)
                {
                    int n = Mathf.RoundToInt(Vector3.Distance(a, b) / 1.9f);
                    for (int i = 0; i <= n; i++)
                    {
                        Vector3 p = Vector3.Lerp(a, b, i / (float)n);
                        k.Use = timber.Shade(R(0.8f, 1.1f));
                        k.Box(p + Vector3.up * 0.52f, new Vector3(0.15f, 1.04f, 0.15f), 0.02f);
                        if (i == n) break;
                        Vector3 q = Vector3.Lerp(a, b, (i + 1) / (float)n);
                        foreach (float y in new[] { 0.42f, 0.82f }) k.Rod(p + new Vector3(0f, y + R(-0.03f, 0.03f), 0f), q + new Vector3(0f, y + R(-0.03f, 0.03f), 0f), 0.05f, 0.045f, 7);
                    }
                }
                Fence(new Vector3(-8.2f, 0f, Back + 0.2f), new Vector3(8.2f, 0f, Back + 0.2f));
                for (int s = -1; s <= 1; s += 2) Fence(new Vector3(s * 8.25f, 0f, Front + 0.8f), new Vector3(s * 8.25f, 0f, Back + 0.2f));
                // Wheat behind the fence, thick enough to read as a field.
                for (int i = 0; i < 1500; i++)
                {
                    float z = 23f + Mathf.Pow((float)dice.NextDouble(), 1.4f) * 22f, x = R(-15f, 15f);
                    if (x < -5.5f && z > 28.5f || x > 5.6f && z > 30f) continue;
                    Wheat(k, new Vector3(x, 0f, z), R(0.75f, 1.05f));
                }
                k.Use = new Paint("C99C42", 0f, 0.12f).With(Detail.Straw, 0.5f);
                k.Box(new Vector3(0f, 0.2f, 42f), new Vector3(48f, 0.4f, 34f));
                // Round bales.
                foreach (var (x, z, yaw) in new[] { (-10.2f, 12.6f, 20f), (10.6f, 17.6f, -35f), (11.6f, 11.4f, 80f), (3.4f, 26.6f, 12f) })
                {
                    k.Push(new Vector3(x, 0.72f, z), yaw);
                    k.Use = new Paint("D9B056", 0f, 0.15f).With(Detail.Straw, 1.1f);
                    k.Rod(Vector3.left * 0.62f, Vector3.right * 0.62f, 0.74f, 0.74f, 22);
                    k.Use = new Paint("B98F3E", 0f, 0.15f);
                    for (int i = -1; i <= 1; i++) k.Tube(new Vector3(i * 0.4f - 0.03f, 0f, 0f), new Vector3(i * 0.4f + 0.03f, 0f, 0f), 0.755f, 0.7f, 22);
                    k.Pop();
                }
                // Barn: red boards, white trim, cross-braced doors, hayloft.
                k.Push(new Vector3(-11.4f, 0f, 29f), 14f);
                House(k, 9.6f, 5.4f, 9.2f, 13f, red, shingle, 0.7f);
                k.Use = stone; k.Box(new Vector3(0f, 0.35f, 6.4f), new Vector3(9.8f, 0.7f, 13.2f), 0.04f);
                k.Use = white;
                for (int s = -1; s <= 1; s += 2)
                {
                    k.Box(new Vector3(s * 4.72f, 2.8f, -0.05f), new Vector3(0.3f, 5.2f, 0.16f), 0.02f);
                    k.Rod(new Vector3(s * 4.95f, 5.35f, -0.25f), new Vector3(0f, 9.25f, -0.25f), 0.15f, -1f, 4);
                    k.Push(new Vector3(s * 1.35f, 1.95f, -0.1f));
                    k.Use = red.Shade(0.8f); k.Box(Vector3.zero, new Vector3(2.5f, 3.6f, 0.12f), 0.02f);
                    k.Use = white;
                    foreach (float y in new[] { -1.72f, 0f, 1.72f }) k.Box(new Vector3(0f, y, -0.09f), new Vector3(2.56f, 0.2f, 0.1f), 0.02f);
                    foreach (float x in new[] { -1.2f, 1.2f }) k.Box(new Vector3(x, 0f, -0.09f), new Vector3(0.2f, 3.6f, 0.1f), 0.02f);
                    k.Rod(new Vector3(-1.1f, -1.65f, -0.1f), new Vector3(1.1f, -0.05f, -0.1f), 0.07f, -1f, 4);
                    k.Rod(new Vector3(1.1f, 0.05f, -0.1f), new Vector3(-1.1f, 1.65f, -0.1f), 0.07f, -1f, 4);
                    k.Pop();
                }
                k.Use = dark; k.Box(new Vector3(0f, 6.2f, -0.03f), new Vector3(1.7f, 1.7f, 0.12f));
                k.Use = white;
                foreach (float y in new[] { 5.3f, 7.1f }) k.Box(new Vector3(0f, y, -0.1f), new Vector3(2.1f, 0.18f, 0.14f), 0.02f);
                foreach (float x in new[] { -0.95f, 0.95f }) k.Box(new Vector3(x, 6.2f, -0.1f), new Vector3(0.18f, 1.9f, 0.14f), 0.02f);
                k.Use = timber; k.Box(new Vector3(0f, 8.35f, -0.9f), new Vector3(0.2f, 0.2f, 2f), 0.02f); // hoist beam
                k.Rod(new Vector3(0f, 8.3f, -1.7f), new Vector3(0f, 6.9f, -1.7f), 0.02f, -1f, 5);
                k.Use = new Paint("D9B056", 0f, 0.15f).With(Detail.Straw, 1.1f); k.Box(new Vector3(0.1f, 5.75f, -0.08f), new Vector3(1.3f, 0.7f, 0.5f), 0.12f);
                k.Pop();
                // Grain silo.
                Upright(k, new Vector3(-4.6f, 0f, 36f), 26, V(0f, 1.9f), V(8.4f, 1.9f), V(8.5f, 2f), V(10f, 0.9f), V(10.3f, 0.25f), V(10.5f, 0.2f));
                k.Use = new Paint("8E979E", 0.7f, 0.5f);
                for (int i = 0; i < 8; i++) k.Tube(new Vector3(-4.6f, 0.9f + i, 36f), new Vector3(-4.6f, 1f + i, 36f), 1.96f, 1.86f, 26);
                // Windmill: stone foot, boarded cap, sails that turn.
                Vector3 mill = new Vector3(7.6f, 0f, 35f);
                k.Use = new Paint("E8DEC8", 0f, 0.2f).With(Detail.Concrete, 0.6f);
                Upright(k, mill, 12, V(0f, 3.1f), V(4f, 2.65f), V(9.4f, 2.05f));
                k.Use = stone; Upright(k, mill, 12, V(0f, 3.25f), V(1.1f, 3.14f), V(1.2f, 2.9f));
                k.Use = timber; Upright(k, mill, 12, V(3.9f, 3.5f), V(4.05f, 3.5f), V(4.06f, 2.6f));
                for (int i = 0; i < 12; i++) { float a = i * Mathf.PI / 6f; var o = new Vector3(Mathf.Sin(a), 0f, Mathf.Cos(a)) * 3.45f; k.Rod(mill + o + Vector3.up * 4f, mill + o + Vector3.up * 4.8f, 0.05f, -1f, 5); }
                k.Use = shingle; Upright(k, mill, 12, V(9.3f, 2.35f), V(9.6f, 2.4f), V(11f, 1.6f), V(11.9f, 0.2f));
                foreach (float y in new[] { 2.2f, 6.2f }) Window(k, mill + new Vector3(0f, y, y > 4f ? -2.5f : -3f), 0.7f, 1f, white, glass);
                k.Use = dark; k.Rod(mill + new Vector3(0f, 9.6f, -1.6f), mill + new Vector3(0f, 9.6f, -3.1f), 0.16f, -1f, 10);
                // Trees around the yard.
                foreach (var p in new[] { new Vector3(-13.6f, 0f, 19f), new Vector3(13.4f, 0f, 23.4f), new Vector3(2f, 0f, 49f), new Vector3(16f, 0f, 41f), new Vector3(-19f, 0f, 40f) }) Tree(k, p, R(6.5f, 8.5f), AutumnLeaves);
                // Tractor at the edge of the yard.
                k.Push(new Vector3(10.8f, 0f, 14.4f), 205f);
                var green = new Paint("2F7D3A", 0.3f, 0.6f).With(Detail.Chipped, 0.8f);
                k.Use = green; k.Box(new Vector3(0f, 1.2f, 0.9f), new Vector3(0.85f, 0.7f, 1.7f), 0.1f); k.Box(new Vector3(0f, 0.95f, -0.5f), new Vector3(1f, 0.55f, 1.2f), 0.06f);
                for (int s = -1; s <= 1; s += 2) k.Slab(0.13f, 0.03f, V(-1.25f, 1.35f), V(0.05f, 1.35f), V(-0.1f, 1.62f), V(-1.1f, 1.62f));
                k.Use = new Paint("222428", 0f, 0.2f).With(Detail.Rubber, 1.5f);
                for (int s = -1; s <= 1; s += 2)
                {
                    k.Rod(new Vector3(s * 0.55f, 0.78f, -0.6f), new Vector3(s * 0.95f, 0.78f, -0.6f), 0.78f, -1f, 22);
                    k.Rod(new Vector3(s * 0.45f, 0.45f, 1.35f), new Vector3(s * 0.7f, 0.45f, 1.35f), 0.45f, -1f, 18);
                }
                k.Use = new Paint("F0C93A", 0.2f, 0.5f);
                for (int s = -1; s <= 1; s += 2) { k.Rod(new Vector3(s * 0.9f, 0.78f, -0.6f), new Vector3(s * 0.98f, 0.78f, -0.6f), 0.42f, -1f, 18); k.Rod(new Vector3(s * 0.66f, 0.45f, 1.35f), new Vector3(s * 0.72f, 0.45f, 1.35f), 0.24f, -1f, 14); }
                k.Use = new Paint("3A3E44", 0.6f, 0.4f); k.Rod(new Vector3(0.28f, 1.5f, 1.2f), new Vector3(0.28f, 2.3f, 1.2f), 0.045f, -1f, 8); k.Box(new Vector3(0f, 1.2f, 1.78f), new Vector3(0.7f, 0.55f, 0.06f), 0.02f);
                k.Box(new Vector3(0f, 1.5f, -0.75f), new Vector3(0.5f, 0.1f, 0.5f), 0.03f); k.Box(new Vector3(0f, 1.8f, -1f), new Vector3(0.5f, 0.5f, 0.08f), 0.03f);
                k.Tube(new Vector3(0f, 1.95f, -0.12f), new Vector3(0f, 1.98f, -0.08f), 0.2f, 0.16f, 14);
                k.Pop();
                k.ToObject("Farm", root, near);

                var sails = new MeshKit();
                sails.Use = dark; sails.Rod(Vector3.back * 0.2f, Vector3.forward * 0.3f, 0.3f, -1f, 12);
                for (int i = 0; i < 4; i++)
                {
                    sails.Push(Vector3.zero, Quaternion.Euler(0f, 0f, i * 90f));
                    sails.Use = timber; sails.Box(new Vector3(0f, 3.1f, 0f), new Vector3(0.18f, 6.2f, 0.14f), 0.02f);
                    for (int b = 0; b < 9; b++) sails.Box(new Vector3(0.5f, 1.3f + b * 0.58f, 0f), new Vector3(1.1f, 0.07f, 0.07f));
                    sails.Box(new Vector3(1.03f, 3.6f, 0f), new Vector3(0.08f, 4.8f, 0.07f));
                    sails.Use = new Paint("F1E8D2", 0f, 0.1f).With(Detail.Cloth, 1.2f); sails.Box(new Vector3(0.56f, 3.6f, 0.05f), new Vector3(0.9f, 4.7f, 0.025f));
                    sails.Pop();
                }
                Moving(sails, "Sails", root, mill + new Vector3(0f, 9.6f, -3.1f), Quaternion.Euler(4f, 0f, 10f), Vector3.forward, 14f);
            }

            // The lane between the yards: a brook with reeds, stubble and a wagon track.
            Water(-2.35f, "3E6B62", "E6C48E", 1.5f);
            var g = new MeshKit();
            g.Use = new Paint("8E9A48", 0f, 0.1f).With(Detail.Leaves, 0.35f);
            for (int s = -1; s <= 1; s += 2)
            {
                g.Quad(new Vector3(-90f, -2f, s * 8.7f), new Vector3(90f, -2f, s * 8.7f), new Vector3(90f, -2.1f, s * 4.6f), new Vector3(-90f, -2.1f, s * 4.6f), Vector3.down * 50f);
                g.Quad(new Vector3(-90f, -2.1f, s * 4.6f), new Vector3(90f, -2.1f, s * 4.6f), new Vector3(90f, -2.9f, s * 3.4f), new Vector3(-90f, -2.9f, s * 3.4f), Vector3.down * 50f);
                for (int i = 0; i < 260; i++) Grass(g, new Vector3(R(-13f, 13f), -2.08f, s * R(4.3f, 8.3f)), R(0.25f, 0.6f), 5);
                for (int i = 0; i < 26; i++) { g.Use = new Paint("9A9078", 0f, 0.3f).With(Detail.Rock, 0.8f); g.Rock(new Vector3(R(-14f, 14f), -2.3f, s * R(3.5f, 4.5f)), new Vector3(R(0.2f, 0.5f), R(0.14f, 0.3f), R(0.2f, 0.45f)), dice.Next(10000)); }
            }
            g.ToObject("Lane", transform, near);
            // Hills quilted with fields, far woods and a village church.
            var f = new MeshKit();
            string[] fields = { "D2A84C", "9DAF4C", "C7913E", "7E9C46", "DDBE68" };
            for (int i = 0; i < 26; i++)
            {
                float a = i / 26f * Mathf.PI * 2f + R(-0.08f, 0.08f), d = R(85f, 150f), r = R(26f, 46f);
                f.Use = new Paint(fields[dice.Next(fields.Length)], 0f, 0.05f).With(Detail.Straw, 0.05f);
                f.Rock(new Vector3(Mathf.Sin(a) * d, -9f, Mathf.Cos(a) * d), new Vector3(r, R(10f, 24f), r), dice.Next(10000), 0.08f, 12, 6);
            }
            for (int i = 0; i < 90; i++)
            {
                float a = R(0f, 6.28f), d = R(66f, 100f), r = R(1.6f, 3.4f);
                var p = new Vector3(Mathf.Sin(a) * d, R(-1f, 5f), Mathf.Cos(a) * d);
                if (Mathf.Abs(p.z) < 20f) continue;
                f.Use = new Paint(AutumnLeaves[dice.Next(AutumnLeaves.Length)], 0f, 0.08f).With(Detail.Leaves, 0.3f);
                f.Rock(p, new Vector3(r, r * 1.2f, r), dice.Next(10000), 0.2f, 7, 4);
            }
            f.Use = new Paint("B9A050", 0f, 0.05f).With(Detail.Straw, 0.06f);
            for (int s = -1; s <= 1; s += 2) f.Quad(new Vector3(-240f, -0.4f, s * 58f), new Vector3(240f, -0.4f, s * 58f), new Vector3(240f, -3f, s * 240f), new Vector3(-240f, -3f, s * 240f), Vector3.down * 200f);
            f.Push(new Vector3(24f, 6f, 92f)); House(f, 7f, 5f, 9f, 12f, new Paint("EFE6D4"), new Paint("8C4A34")); f.Box(new Vector3(0f, 6f, -2f), new Vector3(3.4f, 12f, 3.4f)); f.Use = new Paint("5C5F66"); f.Rod(new Vector3(0f, 12f, -2f), new Vector3(0f, 19f, -2f), 2.6f, 0.05f, 4); f.Pop();
            f.ToObject("Hills", transform, far, false);
            Drift(new Color(1f, 0.9f, 0.55f, 0.55f), 0.035f, 45f, new Vector3(0.5f, 0.04f, 0.1f), 7f, 0f, 0.5f);
        }

        // ------------------------------------------------------------------ castle by night

        void Torch(MeshKit k, Transform root, Vector3 at, bool light)
        {
            k.Use = new Paint("2C2A2C", 0.7f, 0.4f);
            k.Rod(at + new Vector3(0f, -0.35f, 0.22f), at, 0.03f, -1f, 6);
            k.Rod(at + new Vector3(0f, -0.05f, 0f), at + new Vector3(0f, 0.16f, 0f), 0.06f, 0.13f, 10);
            for (int i = 0; i < 5; i++)
            {
                float a = i * 1.256f;
                k.Use = new Paint(i % 2 == 0 ? "FF8A22" : "FFC24A", 0f, 0.2f, 1.5f);
                k.Leaf(at + new Vector3(Mathf.Sin(a) * 0.05f, 0.1f, Mathf.Cos(a) * 0.05f), new Vector3(Mathf.Sin(a) * 0.05f, R(0.34f, 0.5f), Mathf.Cos(a) * 0.05f), new Vector3(Mathf.Cos(a), 0f, -Mathf.Sin(a)) * 0.08f, Vector3.up, 0.3f);
            }
            Plume(root, at + Vector3.up * 0.35f, new Color(1f, 0.55f, 0.16f, 0.55f), 0.12f, 9f, new Vector3(0.05f, 0.9f, 0f), 0.7f, 0.05f, 1.4f);
            if (light) Lamp(root, at + new Vector3(0f, 0.5f, -0.3f), "FF9A45", 11f, 9f);
        }

        void Tower(MeshKit k, Vector3 at, float r, float h, Paint stone, Paint roof, Paint lit, bool pointed)
        {
            k.Use = stone;
            Upright(k, at, 18, V(-10f, r * 1.12f), V(0.5f, r * 1.02f), V(h, r), V(h + 0.1f, r * 1.16f), V(h + 0.9f, r * 1.18f));
            for (int i = 0; i < 12; i++) // brackets under the walk and battlements on it
            {
                float a = i * Mathf.PI / 6f;
                k.Push(at + new Vector3(Mathf.Sin(a) * r * 1.09f, h + 1.25f, Mathf.Cos(a) * r * 1.09f), i * 30f);
                k.Use = stone.Shade(1.08f); k.Box(Vector3.zero, new Vector3(r * 0.33f, 0.75f, 0.32f), 0.04f);
                k.Use = stone.Shade(0.8f); k.Box(new Vector3(0f, -1.5f, -0.02f), new Vector3(r * 0.12f, 0.5f, 0.3f), 0.04f);
                k.Pop();
            }
            if (pointed)
            {
                k.Use = stone; Upright(k, at, 16, V(h + 0.8f, r * 0.86f), V(h + 2.6f, r * 0.86f));
                k.Use = roof; Upright(k, at, 16, V(h + 2.5f, r * 1.12f), V(h + 2.62f, r * 1.14f), V(h + 4.4f, r * 0.62f), V(h + 2.6f + r * 2.7f, 0.04f));
                k.Use = new Paint("D8A840", 0.9f, 0.7f); k.Rod(at + Vector3.up * (h + 2.5f + r * 2.7f), at + Vector3.up * (h + 4.4f + r * 2.7f), 0.05f, -1f, 6); k.Dome(at + Vector3.up * (h + 3.1f + r * 2.7f), Vector3.one * 0.16f, -1f, 1f, 10, 6);
            }
            for (int i = 0; i < 4; i++) // lit slits
            {
                float a = Mathf.PI + (i - 1.5f) * 0.55f, y = h * (0.28f + 0.2f * i);
                k.Push(at + new Vector3(Mathf.Sin(a) * r * 1.0f, y, Mathf.Cos(a) * r * 1.0f), a * Mathf.Rad2Deg + 180f);
                k.Use = stone.Shade(1.15f); k.Box(new Vector3(0f, 0f, 0f), new Vector3(0.62f, 1.35f, 0.2f), 0.05f);
                k.Use = lit; k.Box(new Vector3(0f, 0f, -0.08f), new Vector3(0.24f, 1f, 0.12f));
                k.Pop();
            }
        }

        void Castle()
        {
            Water(-7.5f, "0C1B33", "5E7FB8", 0.7f);
            var stone = new Paint("7C8294", 0f, 0.2f).With(Detail.Blocks, 0.42f).Wear(0.2f);
            var slate = new Paint("35405E", 0.1f, 0.45f).With(Detail.Blocks, 0.6f);
            var lit = new Paint("FFB648", 0f, 0.5f, 1.05f);
            var gold = new Paint("D8A840", 0.9f, 0.7f);
            for (int side = 0; side < 2; side++)
            {
                var root = Side(side);
                Platform(root, 15f, 23f, 14f, new Color(0.45f, 0.47f, 0.52f), new Color(0.4f, 0.42f, 0.48f));
                var cloth = new Paint(side == 0 ? "8E1F2C" : "1F4E8E", 0f, 0.25f).With(Detail.Cloth, 1.2f);
                var k = new MeshKit();
                // Rampart front: overhanging course on brackets, arches with lit rooms, long banners, a gate chain wheel.
                k.Use = stone.Shade(1.12f);
                k.Box(new Vector3(0f, -0.22f, Front - 0.12f), new Vector3(30f, 0.5f, 0.75f), 0.06f);
                k.Box(new Vector3(0f, 0.09f, Front + 0.02f), new Vector3(30f, 0.16f, 0.5f), 0.04f);
                for (float x = -14.5f; x <= 14.5f; x += 1f)
                {
                    k.Use = stone.Shade(R(0.85f, 1.05f));
                    k.Push(new Vector3(x, 0f, 0f));
                    k.Slab(0.17f, 0.04f, V(Front + 0.05f, -1.25f), V(Front + 0.05f, -0.45f), V(Front - 0.42f, -0.45f), V(Front - 0.38f, -0.72f));
                    k.Pop();
                }
                for (int i = 0; i < 7; i++)
                {
                    float x = (i - 3f) * 3.6f;
                    if (i % 2 == 0)
                    {
                        // Banner with a gold crosshair.
                        k.Use = gold; k.Rod(new Vector3(x - 0.75f, -1.35f, Front - 0.3f), new Vector3(x + 0.75f, -1.35f, Front - 0.3f), 0.04f, -1f, 8);
                        k.Use = cloth; k.Prism(Front - 0.3f, Front - 0.25f, 0f, new[] { V(x - 0.62f, -1.38f), V(x - 0.62f, -5.1f), V(x, -4.5f), V(x + 0.62f, -5.1f), V(x + 0.62f, -1.38f) });
                        k.Use = gold; k.Tube(new Vector3(x, -2.7f, Front - 0.33f), new Vector3(x, -2.7f, Front - 0.29f), 0.36f, 0.29f, 24);
                        for (int q = 0; q < 4; q++) { var d = Quaternion.Euler(0f, 0f, q * 90f) * Vector3.right; k.Rod(new Vector3(x, -2.7f, Front - 0.31f) + d * 0.16f, new Vector3(x, -2.7f, Front - 0.31f) + d * 0.5f, 0.025f, -1f, 6); }
                    }
                    else
                    {
                        // Pointed window with a deep stone frame.
                        k.Use = stone.Shade(1.2f);
                        k.Prism(Front - 0.16f, Front + 0.1f, 0.04f, new[] { V(x - 0.75f, -4.2f), V(x + 0.75f, -4.2f), V(x + 0.75f, -2.5f), V(x + 0.45f, -1.85f), V(x, -1.5f), V(x - 0.45f, -1.85f), V(x - 0.75f, -2.5f) });
                        k.Use = lit;
                        k.Prism(Front - 0.18f, Front + 0.1f, 0f, new[] { V(x - 0.5f, -4f), V(x + 0.5f, -4f), V(x + 0.5f, -2.55f), V(x + 0.3f, -2.1f), V(x, -1.85f), V(x - 0.3f, -2.1f), V(x - 0.5f, -2.55f) });
                        k.Use = new Paint("22242C", 0.6f, 0.4f);
                        k.Box(new Vector3(x, -3f, Front - 0.2f), new Vector3(0.05f, 2.2f, 0.05f)); foreach (float y in new[] { -3.5f, -2.8f }) k.Box(new Vector3(x, y, Front - 0.2f), new Vector3(1f, 0.05f, 0.05f));
                    }
                }
                for (float y = -6.6f; y < -5f; y += 0.8f) for (float x = -14f; x < 14f; x += 1.3f) { k.Use = new Paint("5A6354", 0f, 0.35f).With(Detail.Rock, 0.8f).Shade(R(0.7f, 1.1f)); k.Rock(new Vector3(x + R(-0.3f, 0.3f), y - 0.6f, Front - 0.1f), new Vector3(0.8f, 0.5f, 0.55f), dice.Next(10000), 0.25f, 7, 4); }
                // Battlements at the back and the sides.
                for (float x = -7.6f; x <= 7.7f; x += 1.52f)
                {
                    k.Use = stone.Shade(R(0.92f, 1.08f));
                    k.Box(new Vector3(x, 0.32f, Back + 0.2f), new Vector3(1.5f, 0.64f, 0.6f), 0.04f);
                    if (Mathf.RoundToInt((x + 7.6f) / 1.52f) % 2 == 0) k.Box(new Vector3(x, 0.92f, Back + 0.2f), new Vector3(0.95f, 0.6f, 0.6f), 0.06f);
                }
                for (int s = -1; s <= 1; s += 2)
                {
                    for (float z = Front + 0.6f; z < Back; z += 1.52f)
                    {
                        k.Use = stone.Shade(R(0.92f, 1.08f));
                        k.Box(new Vector3(s * 8.4f, 0.4f, z), new Vector3(0.6f, 0.8f, 1.5f), 0.04f);
                        if (Mathf.RoundToInt((z - Front) / 1.52f) % 2 == 0) k.Box(new Vector3(s * 8.4f, 1.1f, z), new Vector3(0.6f, 0.7f, 0.95f), 0.06f);
                    }
                    Tower(k, new Vector3(s * 11.6f, 0f, 12.2f), 2.3f, s < 0 ? 7.5f : 5f, stone, slate, lit, s < 0);
                    Torch(k, root, new Vector3(s * 8.05f, 1.75f, 13.6f), true);
                    k.Use = stone; k.Box(new Vector3(s * 8.4f, 1.1f, 13.6f), new Vector3(0.7f, 1.9f, 0.7f), 0.06f);
                    Torch(k, root, new Vector3(s * 5.8f, 1.65f, Back + 0.3f), false);
                    k.Use = new Paint("2C2A2C", 0.7f, 0.4f); k.Rod(new Vector3(s * 5.8f, 0.6f, Back + 0.4f), new Vector3(s * 5.8f, 1.6f, Back + 0.4f), 0.04f, -1f, 6);
                }
                k.ToObject("Rampart", root, near);

                // The keep: a hall between round towers, windows lit, roofs of blue slate, flags.
                var c = new MeshKit();
                c.Push(new Vector3(side == 0 ? -1.5f : 1.5f, -6f, 36f));
                c.Use = stone.Shade(0.6f);
                c.Box(new Vector3(0f, 7f, 7f), new Vector3(19f, 14f, 14f), 0.1f);
                for (float x = -9f; x <= 9f; x += 1.5f) { c.Use = stone.Shade(0.75f); c.Box(new Vector3(x, 14.4f, 0.2f), new Vector3(0.9f, 1f, 0.7f), 0.08f); }
                c.Push(new Vector3(0f, 14f, 3f)); House(c, 11f, 4.5f, 12f, 11f, stone.Shade(0.65f), slate, 0.6f);
                c.Use = stone.Shade(1.2f); c.Tube(new Vector3(0f, 6.3f, -0.25f), new Vector3(0f, 6.3f, 0.1f), 1.75f, 1.35f, 28);
                c.Use = lit; c.Rod(new Vector3(0f, 6.3f, -0.12f), new Vector3(0f, 6.3f, 0.05f), 1.36f, -1f, 28);
                c.Use = new Paint("22242C", 0.5f, 0.4f); for (int i = 0; i < 6; i++) { var d = Quaternion.Euler(0f, 0f, i * 30f) * Vector3.right; c.Rod(new Vector3(0f, 6.3f, -0.18f) - d * 1.35f, new Vector3(0f, 6.3f, -0.18f) + d * 1.35f, 0.05f, -1f, 5); }
                foreach (float x in new[] { -3.4f, 3.4f }) { c.Use = stone.Shade(1.2f); c.Prism(-0.15f, 0.1f, 0.03f, new[] { V(x - 0.6f, 1f), V(x + 0.6f, 1f), V(x + 0.6f, 3.4f), V(x, 4.2f), V(x - 0.6f, 3.4f) }); c.Use = lit; c.Prism(-0.18f, 0.1f, 0f, new[] { V(x - 0.36f, 1.2f), V(x + 0.36f, 1.2f), V(x + 0.36f, 3.3f), V(x, 3.8f), V(x - 0.36f, 3.3f) }); }
                c.Pop();
                for (int i = 0; i < 5; i++) for (int row = 0; row < 2; row++)
                {
                    float x = (i - 2f) * 3.4f, y = 8.2f + row * 3.4f;
                    c.Use = stone.Shade(1.2f); c.Prism(-0.12f, 0.1f, 0.03f, new[] { V(x - 0.5f, y - 0.9f), V(x + 0.5f, y - 0.9f), V(x + 0.5f, y + 0.4f), V(x, y + 1f), V(x - 0.5f, y + 0.4f) });
                    c.Use = (i + row * 2) % 3 == 1 ? new Paint("131A2C", 0f, 0.8f) : lit; c.Prism(-0.15f, 0.1f, 0f, new[] { V(x - 0.3f, y - 0.75f), V(x + 0.3f, y - 0.75f), V(x + 0.3f, y + 0.35f), V(x, y + 0.75f), V(x - 0.3f, y + 0.35f) });
                }
                var back = stone.Shade(0.62f);
                Tower(c, new Vector3(-10f, 6f, 1f), 3f, 14f, back, slate, lit, true);
                Tower(c, new Vector3(10f, 6f, 1f), 3f, 11f, back, slate, lit, true);
                Tower(c, new Vector3(5.5f, 6f, 13f), 2.6f, 24f, back, slate, lit, true);
                c.Pop();
                c.ToObject("Keep", root, near, false);

                foreach (var (x, y, z) in new[] { (side == 0 ? -11.5f : -8.5f, 24.6f, 37f), (side == 0 ? 8.5f : 11.5f, 21.6f, 37f) })
                {
                    var flagMesh = new MeshKit { Use = cloth.Shade(1.2f) };
                    for (int i = 0; i < 6; i++) { float a = i * 0.36f, b = (i + 1) * 0.36f, w0 = Mathf.Sin(i * 1.1f) * 0.12f, w1 = Mathf.Sin((i + 1) * 1.1f) * 0.12f; foreach (float u in new[] { -60f, 60f }) flagMesh.Quad(new Vector3(a, 0f, w0), new Vector3(b, 0.06f, w1), new Vector3(b, 1.1f - i * 0.1f, w1), new Vector3(a, 1.2f - i * 0.1f, w0), new Vector3(0f, 0f, u)); }
                    Moving(flagMesh, "Flag", root, new Vector3(x, y, z), Quaternion.identity, Vector3.up, 0.23f, 16f);
                }
            }
            // Woods, crags and a village with lights along the shore.
            var f = new MeshKit();
            for (int i = 0; i < 24; i++)
            {
                float a = i / 24f * Mathf.PI * 2f + R(-0.1f, 0.1f), d = R(105f, 150f), r = R(24f, 40f);
                f.Use = new Paint(i % 2 == 0 ? "2E3A56" : "3A4664", 0f, 0.15f).With(Detail.Rock, 0.05f);
                f.Rock(new Vector3(Mathf.Sin(a) * d, -14f, Mathf.Cos(a) * d), new Vector3(r, R(22f, 58f), r), dice.Next(10000), 0.35f, 12, 7);
            }
            for (int i = 0; i < 150; i++)
            {
                float a = R(0f, 6.28f), d = R(52f, 92f), h = R(5f, 11f);
                var p = new Vector3(Mathf.Sin(a) * d, -7.6f, Mathf.Cos(a) * d);
                if (Mathf.Abs(p.z) < 16f && i % 4 != 0) continue;
                f.Use = new Paint(i % 2 == 0 ? "1D3338" : "24403E", 0f, 0.1f);
                for (int q = 0; q < 3; q++) f.Rod(p + Vector3.up * h * (0.12f + q * 0.26f), p + Vector3.up * h * (0.52f + q * 0.26f), h * (0.24f - q * 0.06f), 0.02f, 7);
            }
            for (int i = 0; i < 16; i++)
            {
                float s = i % 2 == 0 ? 1f : -1f;
                f.Push(new Vector3(s * R(40f, 62f), -7.4f, R(-22f, 22f)), -s * 90f + R(-25f, 25f));
                House(f, 4f, 2.6f, 5f, 6f, new Paint("6A6470"), new Paint("3B3040"));
                f.Use = lit; f.Box(new Vector3(-0.9f, 1.4f, -0.05f), new Vector3(0.7f, 0.8f, 0.1f)); f.Box(new Vector3(0.9f, 1.4f, -0.05f), new Vector3(0.7f, 0.8f, 0.1f));
                f.Pop();
            }
            f.ToObject("Shore", transform, far, false);
            Drift(new Color(1f, 0.75f, 0.35f, 0.8f), 0.035f, 30f, new Vector3(0.25f, 0.5f, 0.1f), 5f, 0f, 0.8f);
        }

        // ------------------------------------------------------------------ train station

        void Track(MeshKit k, float z, float y, float half)
        {
            for (float x = -half; x < half; x += 0.62f) { k.Use = new Paint("4A3A2E", 0f, 0.15f).With(Detail.Wood, 1f).Shade(R(0.8f, 1.15f)); k.Box(new Vector3(x, y + 0.04f, z), new Vector3(0.24f, 0.14f, 2.3f), 0.015f); }
            for (int s = -1; s <= 1; s += 2)
            {
                k.Use = new Paint("7A6A60", 0.7f, 0.5f); k.Box(new Vector3(0f, y + 0.16f, z + s * 0.72f), new Vector3(half * 2f, 0.12f, 0.05f)); k.Box(new Vector3(0f, y + 0.115f, z + s * 0.72f), new Vector3(half * 2f, 0.03f, 0.15f));
                k.Use = new Paint("D5DADF", 0.95f, 0.85f); k.Box(new Vector3(0f, y + 0.235f, z + s * 0.72f), new Vector3(half * 2f, 0.04f, 0.08f));
            }
        }

        void Wheels(MeshKit k, float x, float r, float z, Paint tyre, Paint disc)
        {
            for (int s = -1; s <= 1; s += 2)
            {
                k.Use = tyre; k.Tube(new Vector3(x, r, z + s * 0.68f), new Vector3(x, r, z + s * 0.8f), r, r * 0.84f, 26);
                k.Use = disc; k.Rod(new Vector3(x, r, z + s * 0.68f), new Vector3(x, r, z + s * 0.84f), r * 0.2f, -1f, 12);
                for (int i = 0; i < 8; i++) { float a = i * Mathf.PI / 4f; k.Rod(new Vector3(x, r, z + s * 0.75f), new Vector3(x + Mathf.Sin(a) * r * 0.88f, r + Mathf.Cos(a) * r * 0.88f, z + s * 0.75f), r * 0.07f, -1f, 6); }
            }
        }

        /// <summary>Steam engine along X, nose towards +X, standing on rails at y 0.</summary>
        void Engine(MeshKit k, Vector3 at, float yaw)
        {
            var black = new Paint("23272E", 0.55f, 0.6f).With(Detail.Metal, 0.6f).Wear(0.3f);
            var red = new Paint("A32A22", 0.2f, 0.5f);
            var brass = new Paint("D9A441", 0.95f, 0.8f);
            var steel = new Paint("C2C8CE", 0.9f, 0.75f);
            k.Push(at, yaw);
            for (int i = 0; i < 3; i++) Wheels(k, -1.4f + i * 1.75f, 0.8f, 0f, steel, red);
            foreach (float x in new[] { 3.9f, 5f }) Wheels(k, x, 0.45f, 0f, steel, red);
            k.Use = red; k.Box(new Vector3(0.7f, 1.05f, 0f), new Vector3(9.6f, 0.34f, 1.25f), 0.03f); k.Box(new Vector3(5.6f, 0.95f, 0f), new Vector3(0.2f, 0.5f, 2.6f), 0.04f);
            for (int s = -1; s <= 1; s += 2)
            {
                k.Use = steel; k.Rod(new Vector3(-1.4f, 0.62f, s * 0.92f), new Vector3(2.1f, 0.62f, s * 0.92f), 0.06f, -1f, 8); k.Rod(new Vector3(2.1f, 0.62f, s * 0.98f), new Vector3(4.2f, 0.95f, s * 0.98f), 0.05f, -1f, 8);
                k.Use = black; k.Rod(new Vector3(3.9f, 0.98f, s * 1.02f), new Vector3(5.1f, 0.98f, s * 1.02f), 0.34f, -1f, 18); k.Box(new Vector3(1f, 1.5f, s * 1.02f), new Vector3(7.6f, 0.07f, 0.5f), 0.01f);
                k.Use = brass; k.Rod(new Vector3(5.75f, 0.95f, s * 0.85f), new Vector3(5.95f, 0.95f, s * 0.85f), 0.2f, -1f, 14);
            }
            // Boiler, bands, smokebox with its door, funnel, domes.
            void Along(float x0, float x1, float r, Paint p) { k.Use = p; k.Rod(new Vector3(x0, 2.35f, 0f), new Vector3(x1, 2.35f, 0f), r, -1f, 26); }
            Along(-1.6f, 4.2f, 0.85f, new Paint("1F4D3A", 0.35f, 0.65f).Wear(0.2f)); Along(4.2f, 5.6f, 0.9f, black);
            for (int i = 0; i < 6; i++) Along(-1.4f + i * 1.12f, -1.32f + i * 1.12f, 0.875f, brass);
            k.Use = steel; k.Rod(new Vector3(5.6f, 2.35f, 0f), new Vector3(5.68f, 2.35f, 0f), 0.74f, -1f, 26);
            k.Use = black; k.Rod(new Vector3(5.66f, 2.35f, 0f), new Vector3(5.76f, 2.35f, 0f), 0.66f, 0.5f, 26);
            k.Use = brass; k.Rod(new Vector3(5.76f, 2.35f, 0f), new Vector3(5.86f, 2.35f, 0f), 0.12f, -1f, 12);
            k.Use = black; Upright(k, new Vector3(4.9f, 3.15f, 0f), 20, V(0f, 0.36f), V(0.15f, 0.27f), V(0.85f, 0.25f), V(0.95f, 0.38f), V(1.1f, 0.4f), V(1.12f, 0.3f));
            k.Use = brass; Upright(k, new Vector3(2.4f, 3.05f, 0f), 20, V(0f, 0.42f), V(0.3f, 0.36f), V(0.6f, 0.3f), V(0.78f, 0.08f)); Upright(k, new Vector3(0.4f, 3.1f, 0f), 16, V(0f, 0.2f), V(0.35f, 0.16f), V(0.36f, 0.06f), V(0.6f, 0.05f));
            // Lamp.
            k.Use = black; k.Box(new Vector3(5.5f, 3.5f, 0f), new Vector3(0.4f, 0.45f, 0.42f), 0.05f); k.Use = new Paint("FFF0C2", 0f, 0.8f, 1.6f); k.Rod(new Vector3(5.7f, 3.5f, 0f), new Vector3(5.74f, 3.5f, 0f), 0.17f, -1f, 18);
            // Cab.
            k.Use = new Paint("1F4D3A", 0.35f, 0.6f).Wear(0.2f);
            k.Box(new Vector3(-2.6f, 1.95f, 0f), new Vector3(2.1f, 1.5f, 2.5f), 0.04f);
            foreach (float x in new[] { -3.55f, -1.65f }) for (int s = -1; s <= 1; s += 2) k.Box(new Vector3(x, 3.15f, s * 1.16f), new Vector3(0.2f, 1.1f, 0.18f));
            k.Use = black; k.Prism(-1.45f, 1.45f, 0.02f, new[] { V(-3.9f, 3.7f), V(-1.3f, 3.7f), V(-1.3f, 3.8f), V(-2f, 4.02f), V(-3.2f, 4.02f), V(-3.9f, 3.8f) });
            k.Use = new Paint("FF9A3A", 0f, 0.4f, 0.9f); k.Box(new Vector3(-1.7f, 2.4f, 0f), new Vector3(0.1f, 0.6f, 1f));
            // Cow-catcher.
            k.Use = red; for (int i = -4; i <= 4; i++) k.Rod(new Vector3(5.7f, 0.85f, i * 0.26f), new Vector3(6.6f - Mathf.Abs(i) * 0.14f, 0.18f, i * 0.2f), 0.045f, -1f, 6);
            k.Pop();
        }

        void Wagon(MeshKit k, Vector3 at, int kind, Paint paint)
        {
            var iron = new Paint("2C3036", 0.6f, 0.4f);
            k.Push(at);
            foreach (float x in new[] { -2.6f, -1.7f, 1.7f, 2.6f }) Wheels(k, x, 0.42f, 0f, new Paint("B8BEC4", 0.9f, 0.7f), iron);
            k.Use = iron; k.Box(new Vector3(0f, 0.92f, 0f), new Vector3(7f, 0.26f, 2.3f), 0.03f); for (int s = -1; s <= 1; s += 2) k.Rod(new Vector3(s * 3.5f, 0.9f, 0f), new Vector3(s * 3.85f, 0.9f, 0f), 0.12f, -1f, 10);
            switch (kind)
            {
                case 0: // box car
                    k.Use = paint.With(Detail.Planks, 0.5f); k.Box(new Vector3(0f, 2.3f, 0f), new Vector3(6.9f, 2.5f, 2.4f), 0.04f);
                    k.Use = iron; k.Prism(-1.3f, 1.3f, 0.02f, new[] { V(-3.6f, 3.52f), V(3.6f, 3.52f), V(3.6f, 3.66f), V(2.4f, 3.86f), V(-2.4f, 3.86f), V(-3.6f, 3.66f) });
                    for (int i = -3; i <= 3; i++) if (i != 0) k.Box(new Vector3(i * 1.1f, 2.3f, -1.22f), new Vector3(0.1f, 2.5f, 0.08f));
                    k.Use = paint.Shade(0.75f).With(Detail.Planks, 0.5f); k.Box(new Vector3(0.1f, 2.25f, -1.25f), new Vector3(1.7f, 2.2f, 0.12f), 0.03f);
                    k.Use = iron; k.Box(new Vector3(0f, 3.42f, -1.3f), new Vector3(4f, 0.08f, 0.1f)); k.Rod(new Vector3(0.75f, 1.6f, -1.36f), new Vector3(0.75f, 2.7f, -1.36f), 0.03f, -1f, 6);
                    break;
                case 1: // tank car
                    k.Use = paint; k.Rod(new Vector3(-3.1f, 2.15f, 0f), new Vector3(3.1f, 2.15f, 0f), 1.08f, -1f, 28); for (int s = -1; s <= 1; s += 2) k.Dome(new Vector3(s * 3.1f, 2.15f, 0f), new Vector3(0.35f, 1.08f, 1.08f), -1f, 1f, 24, 10);
                    k.Use = iron; for (int i = -1; i <= 1; i++) k.Rod(new Vector3(i * 2.2f - 0.05f, 2.15f, 0f), new Vector3(i * 2.2f + 0.05f, 2.15f, 0f), 1.12f, -1f, 28); Upright(k, new Vector3(0f, 3.15f, 0f), 16, V(0f, 0.4f), V(0.35f, 0.4f), V(0.42f, 0.3f));
                    k.Use = new Paint("F0B429", 0f, 0.4f); k.Box(new Vector3(0.9f, 2.15f, -1.09f), new Vector3(0.8f, 0.8f, 0.04f));
                    break;
                default: // coal car
                    k.Use = paint.With(Detail.Chipped, 0.6f); for (int s = -1; s <= 1; s += 2) { k.Box(new Vector3(0f, 1.75f, s * 1.13f), new Vector3(6.8f, 1.4f, 0.12f), 0.02f); k.Box(new Vector3(s * 3.36f, 1.75f, 0f), new Vector3(0.12f, 1.4f, 2.3f), 0.02f); }
                    k.Use = iron; for (int i = -3; i <= 3; i++) k.Box(new Vector3(i * 1.05f, 1.75f, -1.22f), new Vector3(0.12f, 1.4f, 0.08f));
                    for (int i = 0; i < 26; i++) { k.Use = new Paint("1A1B1E", 0.1f, 0.6f).With(Detail.Rock, 1.4f); k.Rock(new Vector3(R(-3.1f, 3.1f), R(2.3f, 2.6f), R(-0.9f, 0.9f)), Vector3.one * R(0.3f, 0.5f), dice.Next(10000), 0.35f, 6, 4); }
                    break;
            }
            k.Pop();
        }

        void Train()
        {
            var brick = new Paint("8E4B39", 0f, 0.2f).With(Detail.Blocks, 0.7f);
            var cream = new Paint("E2D6BC", 0f, 0.3f);
            var iron = new Paint("24453E", 0.45f, 0.5f).Wear(0.3f);
            var glow = new Paint("FFD48A", 0f, 0.6f, 1.1f);
            for (int side = 0; side < 2; side++)
            {
                var root = Side(side);
                Platform(root, 26f, 23.4f, 1.6f, new Color(0.6f, 0.58f, 0.55f), new Color(0.5f, 0.36f, 0.3f));
                var k = new MeshKit();
                // Platform edge: stone lip, yellow line, brick face with arches.
                k.Use = new Paint("C9C2B4", 0f, 0.3f).With(Detail.Concrete, 0.8f); for (float x = -26f; x < 26f; x += 1.6f) k.Box(new Vector3(x + 0.8f, -0.03f, Front + 0.2f), new Vector3(1.57f, 0.2f, 0.62f), 0.03f);
                k.Use = new Paint("F0B92E", 0f, 0.4f); k.Box(new Vector3(0f, 0.02f, Front + 0.74f), new Vector3(52f, 0.03f, 0.14f));
                for (float x = -25f; x < 25f; x += 2.4f) { k.Use = brick.Shade(1.15f); k.Box(new Vector3(x, -0.85f, Front - 0.03f), new Vector3(0.4f, 1.4f, 0.16f), 0.03f); k.Use = new Paint("1A1614"); k.Prism(Front - 0.02f, Front + 0.1f, 0f, new[] { V(x + 0.6f, -1.5f), V(x + 1.8f, -1.5f), V(x + 1.8f, -0.8f), V(x + 1.5f, -0.5f), V(x + 0.9f, -0.5f), V(x + 0.6f, -0.8f) }); }
                // Low iron fence along the back, benches and luggage at the sides.
                for (float x = -8f; x <= 8f; x += 0.22f) { k.Use = iron; k.Rod(new Vector3(x, 0f, Back + 0.2f), new Vector3(x, 0.86f, Back + 0.2f), 0.016f, -1f, 5); }
                foreach (float y in new[] { 0.14f, 0.8f }) k.Box(new Vector3(0f, y, Back + 0.2f), new Vector3(16.2f, 0.05f, 0.05f));
                for (float x = -8f; x <= 8.1f; x += 2.667f) { Upright(k, new Vector3(x, 0f, Back + 0.2f), 8, V(0f, 0.08f), V(0.96f, 0.06f), V(1.04f, 0.09f), V(1.1f, 0.02f)); }
                for (int s = -1; s <= 1; s += 2)
                {
                    // Canopy columns with curled brackets and lamps, outside the lanes.
                    foreach (float z in new[] { 11.2f, 16.2f, 21.2f })
                    {
                        var p = new Vector3(s * 9f, 0f, z);
                        k.Use = iron; Upright(k, p, 12, V(0f, 0.28f), V(0.3f, 0.26f), V(0.45f, 0.13f), V(3.9f, 0.1f), V(4f, 0.18f), V(4.2f, 0.18f));
                        for (int q = 0; q < 6; q++) { float a = q * 0.26f, b = a + 0.26f; k.Rod(p + new Vector3(s * (1.3f - Mathf.Cos(a) * 1.3f), 2.8f + Mathf.Sin(a) * 1.35f, 0f), p + new Vector3(s * (1.3f - Mathf.Cos(b) * 1.3f), 2.8f + Mathf.Sin(b) * 1.35f, 0f), 0.05f, -1f, 6); }
                        k.Use = glow; k.Dome(p + new Vector3(-s * 0.5f, 3.35f, 0f), Vector3.one * 0.17f, -1f, 1f, 14, 8); k.Use = iron; k.Rod(p + new Vector3(0f, 3.75f, 0f), p + new Vector3(-s * 0.5f, 3.55f, 0f), 0.03f, -1f, 6);
                    }
                    k.Use = iron; k.Box(new Vector3(s * 10.4f, 4.3f, 16.2f), new Vector3(3.4f, 0.22f, 13f), 0.03f);
                    k.Use = new Paint("6E7F86", 0.2f, 0.8f); k.Push(new Vector3(s * 10.5f, 4.75f, 16.2f), Quaternion.Euler(0f, 0f, s * 9f)); k.Box(Vector3.zero, new Vector3(3.9f, 0.1f, 13.4f), 0.02f); k.Pop();
                    k.Use = cream; for (float z = 10f; z < 22.6f; z += 0.4f) k.Prism(z, z + 0.36f, 0f, new[] { V(s * 8.62f - 0.03f, 4.3f), V(s * 8.62f + 0.03f, 4.3f), V(s * 8.62f, 3.95f) });
                    Lamp(root, new Vector3(s * 7.9f, 3.2f, 14.5f), "FFC878", 9f, 5f);
                    // Bench and trunks.
                    k.Push(new Vector3(s * 9.9f, 0f, 13.6f), s * 90f);
                    k.Use = iron; foreach (float x in new[] { -0.75f, 0.75f }) { k.Box(new Vector3(x, 0.24f, 0f), new Vector3(0.07f, 0.48f, 0.45f)); k.Box(new Vector3(x, 0.72f, 0.24f), new Vector3(0.07f, 0.6f, 0.06f)); }
                    k.Use = new Paint("8A5A33", 0f, 0.4f).With(Detail.Wood, 1.4f); for (int i = 0; i < 4; i++) k.Box(new Vector3(0f, 0.5f, -0.2f + i * 0.12f), new Vector3(1.8f, 0.04f, 0.09f), 0.01f); for (int i = 0; i < 3; i++) k.Box(new Vector3(0f, 0.68f + i * 0.14f, 0.21f), new Vector3(1.8f, 0.1f, 0.035f), 0.01f);
                    k.Pop();
                    string[] cases = { "7B4A2C", "35506B", "6B2F2F" };
                    for (int i = 0; i < 3; i++) { k.Push(new Vector3(s * 9.7f, 0.18f + i * 0.34f, 18.8f), s * (70f + i * 13f)); k.Use = new Paint(cases[i], 0f, 0.4f).With(Detail.Cloth, 1.4f); k.Box(Vector3.zero, new Vector3(0.95f - i * 0.12f, 0.33f, 0.55f), 0.04f); k.Use = new Paint("D9A441", 0.9f, 0.7f); foreach (float x in new[] { -0.28f, 0.28f }) k.Box(new Vector3(x, 0f, 0f), new Vector3(0.05f, 0.345f, 0.565f), 0.01f); k.Pop(); }
                }
                // Our own train right behind the yard, on its track.
                k.Use = new Paint("6D665F", 0f, 0.1f).With(Detail.Rock, 0.5f); k.Box(new Vector3(0f, -1.55f, 60f), new Vector3(60f, 0.5f, 73f));
                Track(k, 26.5f, -1.3f, 28f); Track(k, 31f, -1.3f, 28f);
                k.ToObject("Platform", root, near);
                var t = new MeshKit();
                float way = side == 0 ? 1f : -1f, on = -1.02f;
                Engine(t, new Vector3(way * 2.4f, on, 26.5f), way > 0f ? 0f : 180f);
                string[] cars = { "8C3B2A", "4F6B86", "5E6B3A", "C08A2E" };
                for (int i = 0; i < 3; i++) Wagon(t, new Vector3(way * (-6.2f - i * 7.8f), on, 26.5f), i == 0 ? 2 : i % 2, new Paint(cars[(i + side) % 4], 0.15f, 0.35f));
                for (int i = 0; i < 6; i++) Wagon(t, new Vector3(-20f + i * 7.8f, on, 31f), (i + side) % 3 == 1 ? 1 : 0, new Paint(cars[(i + 1 + side) % 4], 0.15f, 0.35f));
                t.ToObject("Trains", root, near);
                Plume(root, new Vector3(way * 7.3f, 3.6f, 26.5f), new Color(0.93f, 0.93f, 0.95f, 0.42f), 1.1f, 9f, new Vector3(-0.8f, 1.9f, 0.2f), 4.5f, 0.2f, 3.4f);
                Plume(root, new Vector3(way * 7f, 0.2f, 25.6f), new Color(1f, 1f, 1f, 0.3f), 0.6f, 5f, new Vector3(0.7f, 0.5f, -0.4f), 1.8f, 0.2f, 2.6f);

                // Station hall: brick, tall arched windows, a glass barrel roof and the clock tower.
                var h = new MeshKit();
                h.Push(new Vector3(0f, -1.3f, 41f));
                h.Use = brick; h.Box(new Vector3(0f, 5f, 6f), new Vector3(34f, 10f, 12f));
                h.Use = cream; foreach (float y in new[] { 1.2f, 9.9f }) h.Box(new Vector3(0f, y, -0.1f), new Vector3(34.4f, 0.45f, 0.5f), 0.06f);
                for (int i = -4; i <= 4; i++)
                {
                    float x = i * 3.6f;
                    h.Use = cream; var arch = new Vector2[11]; var hole = new Vector2[11];
                    for (int q = 0; q < 9; q++) { float a = q * Mathf.PI / 8f; arch[q] = V(x + Mathf.Cos(a) * 1.25f, 6.6f + Mathf.Sin(a) * 1.25f); hole[q] = V(x + Mathf.Cos(a) * 0.95f, 6.6f + Mathf.Sin(a) * 0.95f); }
                    arch[9] = V(x - 1.25f, 2.2f); arch[10] = V(x + 1.25f, 2.2f); hole[9] = V(x - 0.95f, 2.5f); hole[10] = V(x + 0.95f, 2.5f);
                    h.Prism(-0.22f, 0f, 0.04f, arch); h.Use = glow.Shade(0.85f); h.Prism(-0.25f, 0f, 0f, hole);
                    h.Use = iron; h.Box(new Vector3(x, 5f, -0.28f), new Vector3(0.08f, 5f, 0.06f)); foreach (float y in new[] { 3.7f, 5f, 6.4f }) h.Box(new Vector3(x, y, -0.28f), new Vector3(1.9f, 0.07f, 0.06f));
                    h.Use = brick.Shade(1.12f); h.Box(new Vector3(x + 1.8f, 5f, -0.12f), new Vector3(0.55f, 9.6f, 0.4f), 0.05f);
                }
                for (int q = 0; q < 10; q++) // glass vault
                {
                    float a = q * Mathf.PI / 10f, b = (q + 1) * Mathf.PI / 10f;
                    h.Use = new Paint("7FA0AE", 0.1f, 0.9f, 0.14f); h.Quad(new Vector3(-17f, 10f + Mathf.Sin(a) * 6f, 6f - Mathf.Cos(a) * 6f), new Vector3(17f, 10f + Mathf.Sin(a) * 6f, 6f - Mathf.Cos(a) * 6f), new Vector3(17f, 10f + Mathf.Sin(b) * 6f, 6f - Mathf.Cos(b) * 6f), new Vector3(-17f, 10f + Mathf.Sin(b) * 6f, 6f - Mathf.Cos(b) * 6f), new Vector3(0f, 8f, 6f));
                    h.Use = iron; h.Rod(new Vector3(-17f, 10f + Mathf.Sin(a) * 6.05f, 6f - Mathf.Cos(a) * 6.05f), new Vector3(17f, 10f + Mathf.Sin(a) * 6.05f, 6f - Mathf.Cos(a) * 6.05f), 0.07f, -1f, 5);
                    for (int x = -17; x <= 17; x += 2) h.Rod(new Vector3(x, 10f + Mathf.Sin(a) * 6.05f, 6f - Mathf.Cos(a) * 6.05f), new Vector3(x, 10f + Mathf.Sin(b) * 6.05f, 6f - Mathf.Cos(b) * 6.05f), 0.07f, -1f, 5);
                }
                float tx = side == 0 ? -4.5f : 4.5f;
                h.Use = brick; h.Box(new Vector3(tx, 10f, -1.2f), new Vector3(4.6f, 20f, 4.6f), 0.05f); h.Use = cream; foreach (float y in new[] { 10.2f, 15.2f, 20f }) h.Box(new Vector3(tx, y, -1.2f), new Vector3(5.1f, 0.4f, 5.1f), 0.08f);
                h.Use = new Paint("4F6E68", 0.3f, 0.4f).With(Detail.Blocks, 0.7f); h.Rod(new Vector3(tx, 20.2f, -1.2f), new Vector3(tx, 25f, -1.2f), 3.4f, 0.1f, 4);
                h.Use = iron; h.Tube(new Vector3(tx, 17.6f, -3.75f), new Vector3(tx, 17.6f, -3.5f), 1.75f, 1.5f, 32); h.Use = new Paint("FFF3D2", 0f, 0.5f, 0.75f); h.Rod(new Vector3(tx, 17.6f, -3.62f), new Vector3(tx, 17.6f, -3.45f), 1.52f, -1f, 32);
                h.Use = new Paint("1A1A1C"); for (int i = 0; i < 12; i++) { h.Push(new Vector3(tx, 17.6f, -3.66f), Quaternion.Euler(0f, 0f, i * 30f)); h.Box(new Vector3(0f, 1.25f, 0f), new Vector3(i % 3 == 0 ? 0.13f : 0.07f, 0.28f, 0.04f)); h.Pop(); }
                h.Push(new Vector3(tx, 17.6f, -3.7f), Quaternion.Euler(0f, 0f, 58f)); h.Box(new Vector3(0f, 0.4f, 0f), new Vector3(0.13f, 0.95f, 0.04f)); h.Pop(); h.Push(new Vector3(tx, 17.6f, -3.72f), Quaternion.Euler(0f, 0f, -62f)); h.Box(new Vector3(0f, 0.55f, 0f), new Vector3(0.09f, 1.3f, 0.04f)); h.Pop();
                h.Pop();
                h.ToObject("Station", root, near, false);
            }
            // Tracks between the platforms, signals beside them, the city behind.
            var g = new MeshKit();
            g.Use = new Paint("6D665F", 0f, 0.1f).With(Detail.Rock, 0.6f); g.Box(new Vector3(0f, -1.55f, 0f), new Vector3(200f, 0.5f, 17.8f));
            for (int i = 0; i < 260; i++) { g.Use = new Paint(i % 2 == 0 ? "827A72" : "5F5953", 0f, 0.15f); g.Rock(new Vector3(R(-13f, 13f), -1.27f, R(-8.5f, 8.5f)), Vector3.one * R(0.05f, 0.13f), dice.Next(10000), 0.3f, 5, 3); }
            foreach (float z in new[] { -5.6f, 0f, 5.6f }) Track(g, z, -1.3f, 46f);
            g.Use = new Paint("20242A", 0.6f, 0.4f);
            for (int s = -1; s <= 1; s += 2)
            {
                Vector3 p = new Vector3(s * 9.6f, -1.3f, s * 2.8f);
                g.Use = new Paint("20242A", 0.6f, 0.4f); g.Rod(p, p + Vector3.up * 5.4f, 0.09f, 0.07f, 8);
                g.Box(p + Vector3.up * 5f, new Vector3(0.5f, 1.3f, 0.3f), 0.05f);
                for (int i = 0; i < 3; i++) for (int z = -1; z <= 1; z += 2) { g.Use = i == 0 ? new Paint("FF3B30", 0f, 0.6f, 1.7f) : new Paint(i == 1 ? "4A3A14" : "123A1C", 0f, 0.6f); g.Rod(p + new Vector3(0f, 5.4f - i * 0.4f, z * 0.15f), p + new Vector3(0f, 5.4f - i * 0.4f, z * 0.18f), 0.13f, -1f, 14); }
            }
            g.ToObject("Tracks", transform, near);
            BuildSkyline(0.22f, 34f);
            Drift(new Color(1f, 0.9f, 0.75f, 0.35f), 0.04f, 30f, new Vector3(0.4f, 0.03f, 0.1f), 6f, 0f, 0.4f);
        }

        // ------------------------------------------------------------------ forge

        static void Gear(MeshKit k, float r, int teeth, float thick, Paint p)
        {
            k.Use = p;
            k.Tube(Vector3.back * thick * 0.5f, Vector3.forward * thick * 0.5f, r, r * 0.74f, teeth * 2);
            for (int i = 0; i < teeth; i++) { k.Push(Vector3.zero, Quaternion.Euler(0f, 0f, i * 360f / teeth)); k.Box(new Vector3(0f, r * 1.05f, 0f), new Vector3(r * 2.6f / teeth, r * 0.2f, thick), 0.03f); k.Pop(); }
            for (int i = 0; i < 6; i++) { k.Push(Vector3.zero, Quaternion.Euler(0f, 0f, i * 60f)); k.Box(new Vector3(0f, r * 0.42f, 0f), new Vector3(r * 0.13f, r * 0.75f, thick * 0.6f), 0.03f); k.Pop(); }
            k.Rod(Vector3.back * thick * 0.75f, Vector3.forward * thick * 0.75f, r * 0.2f, -1f, 18);
        }

        void Forge()
        {
            var iron = new Paint("4B4A4E", 0.65f, 0.45f).With(Detail.Chipped, 0.6f).Wear(0.4f);
            var steel = new Paint("6A6B70", 0.8f, 0.5f).With(Detail.Metal, 0.6f).Wear(0.4f);
            var copper = new Paint("B0653A", 0.9f, 0.6f).Wear(0.3f);
            var hot = new Paint("FF7A22", 0f, 0.4f, 1.6f);
            var warn = new Paint("E0A326", 0.1f, 0.4f).With(Detail.Chipped, 0.8f);
            var lake = new MeshKit();
            lake.Quad(new Vector3(-150f, -5.5f, -150f), new Vector3(150f, -5.5f, -150f), new Vector3(150f, -5.5f, 150f), new Vector3(-150f, -5.5f, 150f), Vector3.down * 100f);
            LavaPool("Lava", transform, lake, new Vector2(0.35f, 0.06f), 0.32f, 2f);
            for (int i = 0; i < 4; i++) Lamp(transform, new Vector3((i % 2 == 0 ? -1f : 1f) * 4.5f, -3f, (i < 2 ? -1f : 1f) * 5f), "FF6A1E", 12f, 16f);
            for (int side = 0; side < 2; side++)
            {
                var root = Side(side);
                Platform(root, 15f, 23f, 1.1f, new Color(0.35f, 0.33f, 0.33f), new Color(0.25f, 0.23f, 0.23f));
                var k = new MeshKit();
                // Edge beam with hazard marks, rivets, trusses and pipes below, glowing vents.
                k.Use = iron; k.Box(new Vector3(0f, -0.3f, Front - 0.05f), new Vector3(30f, 0.62f, 0.3f), 0.03f); foreach (float y in new[] { -0.02f, -0.6f }) k.Box(new Vector3(0f, y, Front - 0.1f), new Vector3(30f, 0.09f, 0.45f), 0.02f);
                for (float x = -14.8f; x < 15f; x += 0.5f) { k.Use = steel; k.Dome(new Vector3(x, -0.3f, Front - 0.2f), new Vector3(0.05f, 0.05f, 0.03f), -1f, 1f, 8, 5); }
                for (float x = -15f; x < 15f; x += 0.9f) { k.Use = warn; k.Prism(Front - 0.215f, Front - 0.2f, 0f, new[] { V(x, -0.12f), V(x + 0.45f, -0.12f), V(x + 0.75f, -0.48f), V(x + 0.3f, -0.48f) }); }
                for (int i = 0; i < 8; i++)
                {
                    float x = -14f + i * 4f;
                    k.Use = iron; k.Box(new Vector3(x, -3.6f, Front + 0.4f), new Vector3(0.6f, 6f, 0.6f), 0.04f);
                    if (i == 7) break;
                    k.Rod(new Vector3(x, -1.2f, Front + 0.3f), new Vector3(x + 4f, -5f, Front + 0.3f), 0.1f, -1f, 6); k.Rod(new Vector3(x + 4f, -1.2f, Front + 0.3f), new Vector3(x, -5f, Front + 0.3f), 0.1f, -1f, 6);
                    k.Use = steel.Shade(0.7f); k.Box(new Vector3(x + 2f, -3.1f, Front + 1.4f), new Vector3(3.6f, 5f, 0.3f));
                    k.Use = i % 2 == 0 ? hot : new Paint("241C1A", 0.3f, 0.3f); for (int q = 0; q < 4; q++) k.Box(new Vector3(x + 2f, -2.2f - q * 0.42f, Front + 1.22f), new Vector3(1.9f, 0.2f, 0.1f), 0.02f);
                }
                for (int i = 0; i < 3; i++) { k.Use = i == 1 ? copper : steel; k.Rod(new Vector3(-15f, -1.05f - i * 0.42f, Front - 0.1f), new Vector3(15f, -1.05f - i * 0.42f, Front - 0.1f), 0.15f, -1f, 12); for (float x = -13f; x < 15f; x += 4f) k.Rod(new Vector3(x + i * 0.6f, -1.05f - i * 0.42f, Front - 0.1f), new Vector3(x + i * 0.6f + 0.16f, -1.05f - i * 0.42f, Front - 0.1f), 0.21f, -1f, 12); }
                // Low rail at the back, machinery at the sides.
                k.Use = warn; foreach (float y in new[] { 0.45f, 0.9f }) k.Rod(new Vector3(-8.1f, y, Back + 0.2f), new Vector3(8.1f, y, Back + 0.2f), 0.035f, -1f, 8); for (float x = -8.1f; x < 8.3f; x += 2.02f) k.Rod(new Vector3(x, 0f, Back + 0.2f), new Vector3(x, 0.92f, Back + 0.2f), 0.04f, -1f, 8);
                k.Use = iron; k.Box(new Vector3(0f, 0.1f, Back + 0.2f), new Vector3(16.4f, 0.2f, 0.06f));
                for (int s = -1; s <= 1; s += 2)
                {
                    // Boilers with gauges and pipes.
                    foreach (float z in new[] { 12f, 16.6f })
                    {
                        var p = new Vector3(s * 10f, 0f, z);
                        k.Use = z < 13f ? copper : steel; Upright(k, p, 24, V(0f, 1.15f), V(0.12f, 1.25f), V(2.9f, 1.25f), V(3.5f, 0.95f), V(3.8f, 0.35f), V(4.3f, 0.3f));
                        k.Use = iron; foreach (float y in new[] { 0.5f, 1.5f, 2.6f }) Upright(k, p, 24, V(y, 1.25f), V(y + 0.01f, 1.31f), V(y + 0.13f, 1.31f), V(y + 0.14f, 1.25f));
                        k.Use = hot; k.Push(p + new Vector3(-s * 1.24f, 1f, 0f), -s * 90f); k.Box(Vector3.zero, new Vector3(0.6f, 0.4f, 0.1f), 0.02f); k.Use = iron; for (int q = -2; q <= 2; q++) k.Box(new Vector3(q * 0.12f, 0f, 0.06f), new Vector3(0.05f, 0.46f, 0.05f)); k.Pop();
                        k.Use = steel; k.Rod(p + Vector3.up * 4.2f, p + Vector3.up * 7f, 0.28f, -1f, 14); k.Rod(p + Vector3.up * 5.4f, p + new Vector3(s * 3f, 5.4f, 0f), 0.22f, -1f, 12);
                    }
                    Lamp(root, new Vector3(s * 7.4f, 2.6f, 14.2f), "FFA04A", 10f, 7f);
                    k.Use = iron; k.Box(new Vector3(s * 8.4f, 3.1f, 14.3f), new Vector3(0.24f, 6.2f, 0.24f), 0.02f); k.Rod(new Vector3(s * 8.4f, 5.6f, 14.3f), new Vector3(s * 7.4f, 5.6f, 14.3f), 0.05f, -1f, 6); k.Rod(new Vector3(s * 7.4f, 5.6f, 14.3f), new Vector3(s * 7.4f, 3.3f, 14.3f), 0.02f, -1f, 5);
                    k.Rod(new Vector3(s * 7.4f, 3f, 14.3f), new Vector3(s * 7.4f, 3.3f, 14.3f), 0.32f, 0.08f, 16, false, true); k.Use = new Paint("FFD59A", 0f, 0.4f, 1.8f); k.Dome(new Vector3(s * 7.4f, 3.02f, 14.3f), Vector3.one * 0.13f, -1f, 1f, 12, 8);
                }
                k.ToObject("Deck", root, near);

                // Blast furnace, tapped: a stream of iron falls from its lip into the lake; pipes, gantry, chimneys.
                float fx = side == 0 ? -3f : 3f;
                var b = new MeshKit();
                b.Push(new Vector3(fx, -5.5f, 38f));
                b.Use = iron; Upright(b, Vector3.zero, 28, V(0f, 6.2f), V(5f, 6f), V(9f, 6.6f), V(17f, 4.4f), V(18f, 4.6f), V(20f, 3f), V(24f, 2.8f), V(24.3f, 3.1f), V(25f, 3.1f));
                b.Use = steel; foreach (float y in new[] { 3f, 6.5f, 9f, 12f, 15f }) { float r = y < 9f ? 6.25f + (y > 5f ? (y - 5f) * 0.15f : 0f) : 6.7f - (y - 9f) * 0.275f; Upright(b, Vector3.zero, 28, V(y, r), V(y + 0.02f, r + 0.25f), V(y + 0.4f, r + 0.25f), V(y + 0.42f, r)); }
                for (int i = 0; i < 9; i++) { float a = Mathf.PI + (i - 4f) * 0.32f; b.Push(new Vector3(Mathf.Sin(a) * 6.45f, 10.6f - 0f, Mathf.Cos(a) * 6.15f), a * Mathf.Rad2Deg + 180f); b.Use = iron.Shade(1.2f); b.Tube(new Vector3(0f, 0f, -0.25f), new Vector3(0f, 0f, 0.4f), 0.5f, 0.34f, 16); b.Use = hot; b.Rod(new Vector3(0f, 0f, -0.08f), new Vector3(0f, 0f, 0.2f), 0.36f, -1f, 16); b.Pop(); }
                b.Use = iron.Shade(1.1f); b.Box(new Vector3(0f, 7.4f, -7f), new Vector3(3f, 0.6f, 3f), 0.05f); for (int s = -1; s <= 1; s += 2) b.Box(new Vector3(s * 1.35f, 8f, -7f), new Vector3(0.35f, 0.9f, 3.2f), 0.05f);
                b.Use = hot; b.Box(new Vector3(0f, 8.6f, -5.9f), new Vector3(2.4f, 1.8f, 0.6f), 0.2f);
                foreach (var (x, h, r) in new[] { (-11f, 30f, 1.5f), (12f, 36f, 1.8f), (17f, 27f, 1.4f) })
                {
                    b.Use = new Paint("7A4A3C", 0f, 0.15f).With(Detail.Blocks, 0.5f); Upright(b, new Vector3(x, 0f, 6f), 20, V(0f, r * 1.4f), V(h, r * 0.85f), V(h + 0.1f, r), V(h + 0.8f, r));
                    b.Use = new Paint("D9D2C6", 0f, 0.2f); Upright(b, new Vector3(x, 0f, 6f), 20, V(h * 0.8f, r * 0.975f), V(h * 0.8f + 1.4f, r * 0.96f));
                    b.Use = new Paint("FF3B30", 0f, 0.4f, 1.8f); b.Dome(new Vector3(x, h + 1f, 6f - r), Vector3.one * 0.22f, -1f, 1f, 8, 6);
                }
                b.Use = copper; b.Rod(new Vector3(4f, 21f, 0f), new Vector3(12f, 14f, 3f), 0.8f, -1f, 16); b.Rod(new Vector3(-4f, 18f, 0f), new Vector3(-11f, 18f, 5f), 0.7f, -1f, 16); b.Rod(new Vector3(-11f, 18f, 5f), new Vector3(-11f, 2f, 5f), 0.7f, -1f, 16);
                // Gantry crane with a ladle.
                b.Use = warn; for (int s = -1; s <= 1; s += 2) b.Box(new Vector3(0f, 16.5f, -11f + s * 0.6f), new Vector3(34f, 0.9f, 0.3f), 0.03f); for (float x = -16f; x < 17f; x += 2f) b.Rod(new Vector3(x, 16.2f, -11.5f), new Vector3(x + 1f, 16.9f, -10.5f), 0.07f, -1f, 5); foreach (float x in new[] { -16f, 16f }) b.Box(new Vector3(x, 8f, -11f), new Vector3(1f, 17f, 1.4f), 0.05f);
                b.Pop();
                b.ToObject("Furnace", root, near, false);
                var pour = new MeshKit();
                pour.Push(new Vector3(fx, -5.5f, 38f)); pour.Prism(-8.75f, -8.45f, 0f, new[] { V(-0.75f, 0f), V(0.75f, 0f), V(0.62f, 7.9f), V(-0.62f, 7.9f) }); pour.Box(new Vector3(0f, 7.85f, -7f), new Vector3(2.2f, 0.2f, 3.4f)); pour.Pop();
                LavaPool("Pour", root, pour, new Vector2(0f, 0f), 0.6f, 3f);
                Lamp(root, new Vector3(fx, 0.5f, 28f), "FF7A2A", 20f, 22f);
                Plume(root, new Vector3(fx, -4.6f, 29.4f), new Color(1f, 0.55f, 0.15f, 0.9f), 0.09f, 40f, new Vector3(0.6f, 2.6f, -0.3f), 1.3f, 0.5f, 1f);
                Plume(root, new Vector3(fx + 12f, 31.5f, 44f), new Color(0.2f, 0.16f, 0.16f, 0.5f), 3f, 4f, new Vector3(2.4f, 2f, 0.4f), 9f, 0.6f, 3f);
                Plume(root, new Vector3(fx - 11f, 25.5f, 44f), new Color(0.24f, 0.18f, 0.17f, 0.5f), 2.6f, 4f, new Vector3(2.2f, 1.8f, 0.4f), 8f, 0.6f, 3f);

                var ladle = new MeshKit();
                ladle.Use = iron; for (int s = -1; s <= 1; s += 2) ladle.Rod(new Vector3(s * 1.1f, 0f, 0f), new Vector3(s * 1.1f, -4.6f, 0f), 0.05f, -1f, 6); ladle.Box(new Vector3(0f, 0f, 0f), new Vector3(2.8f, 0.7f, 1.4f), 0.05f);
                Upright(ladle, new Vector3(0f, -6.6f, 0f), 22, V(0f, 0.8f), V(0.2f, 1f), V(2.2f, 1.35f), V(2.35f, 1.45f), V(2.5f, 1.35f)); ladle.Use = hot; ladle.Rod(new Vector3(0f, -4.2f, 0f), new Vector3(0f, -4.08f, 0f), 1.2f, -1f, 20);
                Moving(ladle, "Ladle", root, new Vector3(fx + (side == 0 ? 9f : -9f), 10.7f, 27f), Quaternion.identity, Vector3.forward, 0.11f, 3.5f);
                // Drive gears on the side wall of the furnace house.
                float gx = fx + (side == 0 ? 8.6f : -8.6f);
                var wall = new MeshKit { Use = steel.Shade(0.55f).With(Detail.Panels, 0.3f) }; wall.Box(new Vector3(gx, 1.5f, 33.6f), new Vector3(8f, 14f, 1f), 0.05f); wall.Use = iron; foreach (float x in new[] { -4f, 4f }) wall.Box(new Vector3(gx + x, 1.5f, 33.3f), new Vector3(0.5f, 14f, 1.2f), 0.04f); wall.ToObject("GearHouse", root, near, false);
                foreach (var (x, y, r, n, v) in new[] { (-1.1f, 4.1f, 2f, 16, 12f), (1.55f, 2.05f, 1.25f, 10, -19.2f), (-0.9f, 0.6f, 1.25f, 10, -19.2f) }) { var gk = new MeshKit(); Gear(gk, r, n, 0.4f, n > 12 ? copper : steel); Moving(gk, "Gear", root, new Vector3(gx + x, y, 32.8f), Quaternion.identity, Vector3.forward, v); }
            }
            // Foundry town in the smoke.
            var f = new MeshKit();
            for (int i = 0; i < 34; i++)
            {
                float a = R(0f, 6.28f), d = R(62f, 120f); var p = new Vector3(Mathf.Sin(a) * d, -5.5f, Mathf.Cos(a) * d); float h = R(8f, 24f);
                if (Mathf.Abs(p.z) < 12f) continue;
                f.Use = new Paint("2E2426", 0.2f, 0.2f).With(Detail.Panels, 0.08f); f.Push(p, R(0f, 90f)); f.Box(new Vector3(0f, h * 0.5f, 0f), new Vector3(R(8f, 16f), h, R(8f, 16f)));
                if (i % 2 == 0) f.Rod(new Vector3(2f, h, 0f), new Vector3(2f, h + R(8f, 18f), 0f), 1.1f, 0.8f, 12);
                f.Use = new Paint("FF8A2E", 0f, 0.3f, 1f); for (int q = 0; q < 4; q++) f.Box(new Vector3(R(-3f, 3f), R(2f, h - 2f), 0f), new Vector3(1.2f, 0.7f, 17f)); f.Pop();
            }
            f.ToObject("Town", transform, far, false);
            Drift(new Color(1f, 0.5f, 0.15f, 0.95f), 0.035f, 90f, new Vector3(0.4f, 1.1f, 0.1f), 4f, 0f, 0.9f);
        }

        // ------------------------------------------------------------------ funfair

        static readonly string[] Bulbs = { "FF4D6D", "FFD23D", "4DE1FF", "8CFF6B", "FF8A3D" };

        /// <summary>A sagging string of light bulbs.</summary>
        void Bunting(MeshKit k, Vector3 a, Vector3 b, float sag, int n)
        {
            Vector3 last = a;
            for (int i = 1; i <= n; i++)
            {
                float t = i / (float)n;
                Vector3 p = Vector3.Lerp(a, b, t) + Vector3.down * Mathf.Sin(t * Mathf.PI) * sag;
                k.Use = new Paint("1E1A20", 0f, 0.3f); k.Rod(last, p, 0.012f, -1f, 4);
                if (i < n) { k.Use = new Paint(Bulbs[i % Bulbs.Length], 0f, 0.5f, 1.5f); k.Dome(p + Vector3.down * 0.07f, new Vector3(0.05f, 0.075f, 0.05f), -1f, 1f, 8, 6); }
                last = p;
            }
        }

        void Tent(MeshKit k, Vector3 at, float r, float wall, float top, string a, string b)
        {
            const int n = 16;
            for (int i = 0; i < n; i++)
            {
                float u = i * Mathf.PI * 2f / n, w = (i + 1) * Mathf.PI * 2f / n;
                Vector3 A = new Vector3(Mathf.Sin(u), 0f, Mathf.Cos(u)) * r, B = new Vector3(Mathf.Sin(w), 0f, Mathf.Cos(w)) * r;
                k.Use = new Paint(i % 2 == 0 ? a : b, 0f, 0.25f, 0.12f).With(Detail.Cloth, 0.8f);
                k.Quad(at + A, at + B, at + B + Vector3.up * wall, at + A + Vector3.up * wall, at + Vector3.up);
                Vector3 mA = A * 0.5f + Vector3.up * Mathf.Lerp(wall, top, 0.38f), mB = B * 0.5f + Vector3.up * Mathf.Lerp(wall, top, 0.38f);
                k.Quad(at + A * 1.08f + Vector3.up * wall, at + B * 1.08f + Vector3.up * wall, at + mB, at + mA, at); k.Flat(at + mA, at + mB, at + Vector3.up * top, at);
                k.Use = new Paint(i % 2 == 0 ? b : a, 0f, 0.25f, 0.1f); k.Flat(at + A * 1.08f + Vector3.up * wall, at + B * 1.08f + Vector3.up * wall, at + (A + B) * 0.545f + Vector3.up * (wall - 0.4f), at);
            }
            k.Use = new Paint("D9A441", 0.9f, 0.7f); k.Rod(at + Vector3.up * top, at + Vector3.up * (top + 1.1f), 0.04f, -1f, 6); k.Use = new Paint(a, 0f, 0.3f, 0.3f); k.Leaf(at + Vector3.up * (top + 1.05f), new Vector3(0.9f, -0.15f, 0f), Vector3.up * 0.2f, Vector3.back);
        }

        void Fair()
        {
            Water(-2.6f, "141433", "8B6BC4", 1.3f);
            var steel = new Paint("D8DCE6", 0.5f, 0.6f);
            var gold = new Paint("E2AE45", 0.9f, 0.75f);
            for (int side = 0; side < 2; side++)
            {
                var root = Side(side);
                Platform(root, 18f, 60f, 5f, new Color(0.5f, 0.36f, 0.26f), new Color(0.35f, 0.25f, 0.3f));
                string main = side == 0 ? "D6344E" : "2E62C9";
                var k = new MeshKit();
                // Boardwalk edge: striped panels between gilded posts, bulbs all along, reflected in the canal.
                k.Use = new Paint("6B4630", 0f, 0.3f).With(Detail.Wood, 0.9f); k.Box(new Vector3(0f, -0.08f, Front + 0.05f), new Vector3(36f, 0.2f, 0.4f), 0.03f);
                for (int i = 0; i < 90; i++) { float x = -18f + i * 0.4f; k.Use = new Paint(i % 2 == 0 ? main : "F3E6CC", 0f, 0.35f, 0.06f); k.Box(new Vector3(x + 0.2f, -1.35f, Front - 0.02f), new Vector3(0.395f, 2.2f, 0.12f)); }
                for (float x = -18f; x <= 18f; x += 3f) { k.Use = gold; Upright(k, new Vector3(x, -2.6f, Front - 0.12f), 12, V(0f, 0.2f), V(2.2f, 0.16f), V(2.3f, 0.24f), V(2.45f, 0.24f)); k.Dome(new Vector3(x, 0.02f, Front - 0.12f), Vector3.one * 0.17f, -1f, 1f, 12, 8); }
                for (int i = 0; i <= 80; i++) { k.Use = new Paint(Bulbs[i % 5], 0f, 0.5f, 1.4f); k.Dome(new Vector3(-16f + i * 0.4f, -0.32f, Front - 0.2f), Vector3.one * 0.055f, -1f, 1f, 8, 5); }
                k.Use = gold; foreach (float y in new[] { -0.22f, -0.44f, -2.4f }) k.Box(new Vector3(0f, y, Front - 0.12f), new Vector3(36f, 0.05f, 0.14f), 0.015f);
                // Picket fence and lamp posts with strings of light around the yard.
                for (float x = -8f; x <= 8f; x += 0.3f) { k.Use = new Paint("F3E6CC", 0f, 0.35f); k.Prism(Back + 0.18f, Back + 0.24f, 0.01f, new[] { V(x - 0.1f, 0f), V(x + 0.1f, 0f), V(x + 0.1f, 0.74f), V(x, 0.9f), V(x - 0.1f, 0.74f) }); }
                k.Use = new Paint(main, 0f, 0.4f); foreach (float y in new[] { 0.25f, 0.6f }) k.Box(new Vector3(0f, y, Back + 0.28f), new Vector3(16.2f, 0.09f, 0.06f), 0.01f);
                for (int s = -1; s <= 1; s += 2)
                {
                    var posts = new[] { new Vector3(s * 8.5f, 0f, 9.8f), new Vector3(s * 8.5f, 0f, 15.3f), new Vector3(s * 8.5f, 0f, 20.8f) };
                    foreach (var p in posts)
                    {
                        k.Use = new Paint("2B2440", 0.4f, 0.5f); Upright(k, p, 12, V(0f, 0.2f), V(0.4f, 0.16f), V(0.5f, 0.07f), V(4.3f, 0.055f), V(4.35f, 0.14f), V(4.45f, 0.14f));
                        k.Use = new Paint("FFE0A0", 0f, 0.5f, 1.4f); k.Dome(p + Vector3.up * 4.65f, Vector3.one * 0.22f, -1f, 1f, 16, 10);
                    }
                    Bunting(k, posts[0] + Vector3.up * 4.4f, posts[1] + Vector3.up * 4.4f, 0.7f, 16); Bunting(k, posts[1] + Vector3.up * 4.4f, posts[2] + Vector3.up * 4.4f, 0.7f, 16);
                    Lamp(root, new Vector3(s * 7.6f, 3.6f, 14f), side == 0 ? "FFB070" : "C9A0FF", 10f, 7f);
                }
                Bunting(k, new Vector3(-8.5f, 4.4f, 20.8f), new Vector3(8.5f, 4.4f, 20.8f), 0.9f, 40);
                // Tents, a ticket booth and a strongman bell.
                Tent(k, new Vector3(-13f, 0f, 21f), 3.6f, 2.6f, 6.2f, main, "F3E6CC"); Tent(k, new Vector3(13.6f, 0f, 14f), 2.6f, 2.2f, 4.8f, "E9A32B", "F3E6CC"); Tent(k, new Vector3(11f, 0f, 31f), 5f, 3.4f, 8.6f, "7A3DB8", "F3E6CC");
                k.Push(new Vector3(-10.6f, 0f, 13.2f), 60f); k.Use = new Paint(main, 0f, 0.4f).With(Detail.Planks, 0.6f); k.Box(new Vector3(0f, 0.6f, 0f), new Vector3(1.7f, 1.2f, 1.5f), 0.04f); k.Use = gold; foreach (float x in new[] { -0.8f, 0.8f }) k.Rod(new Vector3(x, 1.2f, -0.68f), new Vector3(x, 2.4f, -0.68f), 0.05f, -1f, 8); k.Use = new Paint("FFE0A0", 0f, 0.5f, 0.9f); k.Box(new Vector3(0f, 1.8f, 0.3f), new Vector3(1.5f, 1.1f, 0.1f)); k.Use = new Paint("F3E6CC", 0f, 0.35f); k.Prism(-1f, 1f, 0.02f, new[] { V(-1.1f, 2.4f), V(1.1f, 2.4f), V(0.6f, 3f), V(0f, 3.25f), V(-0.6f, 3f) }); k.Pop();
                k.Use = new Paint(main, 0f, 0.4f); k.Box(new Vector3(10.4f, 2.2f, 19.4f), new Vector3(0.55f, 4.4f, 0.3f), 0.04f); for (int i = 0; i < 9; i++) { k.Use = new Paint(Bulbs[i % 5], 0f, 0.4f, 1.2f); k.Box(new Vector3(10.4f, 0.8f + i * 0.4f, 19.22f), new Vector3(0.3f, 0.16f, 0.06f)); } k.Use = gold; k.Dome(new Vector3(10.4f, 4.6f, 19.4f), new Vector3(0.34f, 0.34f, 0.34f), 0f, 1f, 18, 8);
                k.ToObject("Midway", root, near);

                // Ferris wheel.
                float wx = side == 0 ? 3.2f : -3.2f; Vector3 hub = new Vector3(wx, 14.6f, 40f); const float WR = 12.4f;
                var stand = new MeshKit { Use = steel }; for (int z = -1; z <= 1; z += 2) for (int s = -1; s <= 1; s += 2) stand.Rod(hub + new Vector3(0f, 0f, z * 1.8f), new Vector3(wx + s * 6.4f, 0f, 40f + z * 2.8f), 0.24f, 0.34f, 10); stand.Rod(hub + Vector3.back * 2.2f, hub + Vector3.forward * 2.2f, 0.5f, -1f, 16);
                stand.Use = new Paint(main, 0f, 0.4f, 0.2f); stand.Box(new Vector3(wx, 0.7f, 38f), new Vector3(9f, 1.4f, 4f), 0.1f); stand.ToObject("WheelStand", root, near, false);
                var wheel = new MeshKit();
                for (int z = -1; z <= 1; z += 2)
                {
                    foreach (float r in new[] { WR, WR * 0.62f }) for (int i = 0; i < 40; i++) { float a = i * Mathf.PI / 20f, b = a + Mathf.PI / 20f; wheel.Use = steel; wheel.Rod(new Vector3(Mathf.Sin(a) * r, Mathf.Cos(a) * r, z * 1.1f), new Vector3(Mathf.Sin(b) * r, Mathf.Cos(b) * r, z * 1.1f), 0.1f, -1f, 6); }
                    for (int i = 0; i < 12; i++)
                    {
                        float a = i * Mathf.PI / 6f; Vector3 o = new Vector3(Mathf.Sin(a), Mathf.Cos(a), 0f); wheel.Use = steel; wheel.Rod(new Vector3(0f, 0f, z * 1.1f), o * WR + Vector3.forward * z * 1.1f, 0.08f, -1f, 6);
                        for (int q = 1; q < 10; q++) { wheel.Use = new Paint(Bulbs[(i + q / 3) % 5], 0f, 0.5f, 1.7f); wheel.Dome(o * (WR * q / 10f) + Vector3.forward * z * 1.25f, Vector3.one * 0.13f, -1f, 1f, 6, 4); }
                    }
                    for (int i = 0; i < 60; i++) { float a = i * Mathf.PI / 30f; wheel.Use = new Paint(i % 2 == 0 ? "FFD23D" : "FF4D9D", 0f, 0.5f, 1.8f); wheel.Dome(new Vector3(Mathf.Sin(a) * WR, Mathf.Cos(a) * WR, z * 1.26f), Vector3.one * 0.16f, -1f, 1f, 6, 4); }
                }
                wheel.Use = gold; wheel.Rod(Vector3.back * 1.5f, Vector3.forward * 1.5f, 1.1f, -1f, 20);
                var turn = Moving(wheel, "Wheel", root, hub, Quaternion.identity, Vector3.forward, 5f);
                turn.upright = new Transform[12];
                for (int i = 0; i < 12; i++)
                {
                    float a = i * Mathf.PI / 6f; var c = new MeshKit(); c.Use = new Paint(Bulbs[i % 5], 0f, 0.5f, 0.15f); c.Box(new Vector3(0f, -1.5f, 0f), new Vector3(1.5f, 0.8f, 1.5f), 0.12f); c.Use = new Paint("F3E6CC", 0f, 0.4f, 0.15f); c.Prism(-0.85f, 0.85f, 0.02f, new[] { V(-0.9f, -0.35f), V(0.9f, -0.35f), V(0f, 0.1f) }); c.Use = steel; for (int x = -1; x <= 1; x += 2) c.Rod(new Vector3(x * 0.65f, -1.2f, 0f), new Vector3(x * 0.65f, -0.35f, 0f), 0.04f, -1f, 5);
                    var car = c.ToObject("Gondola", turn.transform, near, false); car.transform.localPosition = new Vector3(Mathf.Sin(a) * WR, Mathf.Cos(a) * WR, 0f); turn.upright[i] = car.transform;
                }
                // Carousel.
                Vector3 cc = new Vector3(side == 0 ? -7.4f : 7.4f, 0f, 29f);
                var baseMesh = new MeshKit { Use = new Paint(main, 0f, 0.4f) }; Upright(baseMesh, cc, 28, V(0f, 3.6f), V(0.35f, 3.6f), V(0.4f, 3.4f)); baseMesh.ToObject("CarouselBase", root, near, false);
                var car2 = new MeshKit(); car2.Use = gold; Upright(car2, Vector3.zero, 20, V(0.4f, 0.8f), V(3.4f, 0.7f));
                for (int i = 0; i < 16; i++) { float u = i * Mathf.PI / 8f, w = u + Mathf.PI / 8f; Vector3 A = new Vector3(Mathf.Sin(u), 0f, Mathf.Cos(u)) * 3.7f, B = new Vector3(Mathf.Sin(w), 0f, Mathf.Cos(w)) * 3.7f; car2.Use = new Paint(i % 2 == 0 ? main : "F3E6CC", 0f, 0.35f, 0.25f); car2.Flat(A + Vector3.up * 3.6f, B + Vector3.up * 3.6f, Vector3.up * 5.6f, Vector3.up * 2f); car2.Quad(A + Vector3.up * 3.05f, B + Vector3.up * 3.05f, B + Vector3.up * 3.6f, A + Vector3.up * 3.6f, Vector3.up * 3f); car2.Use = new Paint(Bulbs[i % 5], 0f, 0.5f, 1.7f); car2.Dome(A * 1.02f + Vector3.up * 3.05f, Vector3.one * 0.11f, -1f, 1f, 8, 5); car2.Use = new Paint("FFE3A6", 0f, 0.4f, 0.8f); car2.Flat(A * 0.95f + Vector3.up * 3.2f, B * 0.95f + Vector3.up * 3.2f, Vector3.up * 3.3f, Vector3.up * 6f); }
                for (int i = 0; i < 8; i++)
                {
                    float a = i * Mathf.PI / 4f, up = 1.15f + (i % 2) * 0.4f; car2.Push(new Vector3(Mathf.Sin(a) * 2.7f, up, Mathf.Cos(a) * 2.7f), a * Mathf.Rad2Deg + 90f); car2.Use = gold; car2.Rod(new Vector3(0f, -up + 0.4f, 0f), new Vector3(0f, 3.2f - up, 0f), 0.04f, -1f, 6);
                    car2.Use = new Paint(i % 2 == 0 ? "F6F0E4" : "5B3A2A", 0f, 0.5f); car2.Dome(Vector3.zero, new Vector3(0.22f, 0.26f, 0.52f), -1f, 1f, 14, 8); car2.Rod(new Vector3(0f, 0.12f, 0.35f), new Vector3(0f, 0.62f, 0.62f), 0.15f, 0.1f, 10); car2.Rod(new Vector3(0f, 0.62f, 0.56f), new Vector3(0f, 0.46f, 0.92f), 0.11f, 0.07f, 10); for (int x = -1; x <= 1; x += 2) { car2.Rod(new Vector3(x * 0.12f, -0.1f, 0.32f), new Vector3(x * 0.12f, -0.55f, 0.55f), 0.06f, 0.04f, 7); car2.Rod(new Vector3(x * 0.12f, -0.1f, -0.32f), new Vector3(x * 0.12f, -0.6f, -0.5f), 0.07f, 0.04f, 7); }
                    car2.Use = new Paint(Bulbs[i % 5], 0f, 0.5f, 0.2f); car2.Box(new Vector3(0f, 0.24f, 0f), new Vector3(0.36f, 0.08f, 0.4f), 0.03f); car2.Pop();
                }
                Moving(car2, "Carousel", root, cc, Quaternion.identity, Vector3.up, 16f);
                Lamp(root, cc + new Vector3(0f, 2.6f, -2f), "FFC878", 10f, 8f);
            }
            // Swan boats on the canal, roller coaster and town beyond.
            var g = new MeshKit();
            foreach (var (x, z, yaw) in new[] { (-3.6f, 2.4f, 70f), (3.1f, -3f, 250f), (9f, 3.5f, 110f) })
            {
                g.Push(new Vector3(x, -2.6f, z), yaw); g.Use = new Paint("F7F3EA", 0f, 0.6f, 0.12f); g.Dome(new Vector3(0f, 0.12f, 0f), new Vector3(0.62f, 0.5f, 1.15f), -0.6f, 0.45f, 20, 8);
                Vector3 last = new Vector3(0f, 0.4f, 0.95f); for (int i = 1; i <= 8; i++) { float t = i / 8f; Vector3 p = new Vector3(0f, 0.4f + t * 0.95f, 0.95f + Mathf.Sin(t * 5f) * 0.2f); g.Rod(last, p, 0.13f - t * 0.04f, 0.125f - t * 0.04f, 10); last = p; }
                g.Dome(last + new Vector3(0f, 0.04f, 0.08f), new Vector3(0.12f, 0.12f, 0.18f), -1f, 1f, 12, 8); g.Use = new Paint("F08A2E", 0f, 0.5f, 0.2f); g.Rod(last + new Vector3(0f, 0.02f, 0.22f), last + new Vector3(0f, -0.03f, 0.42f), 0.06f, 0.02f, 8); g.Use = new Paint("D6344E", 0f, 0.4f); g.Box(new Vector3(0f, 0.38f, -0.1f), new Vector3(0.8f, 0.1f, 0.5f), 0.03f); g.Pop();
            }
            g.ToObject("Swans", transform, near);
            var f = new MeshKit(); Vector3 prev = Vector3.zero;
            for (int s = -1; s <= 1; s += 2)
                for (int i = 0; i <= 70; i++)
                {
                    float t = i / 70f, x = Mathf.Lerp(-60f, 60f, t); Vector3 p = new Vector3(x, 12f + Mathf.Sin(x * 0.13f + s) * 9f + Mathf.Sin(x * 0.29f) * 4f, s * (66f + Mathf.Cos(x * 0.05f) * 6f));
                    if (i > 0) { f.Use = new Paint("F0F2FA", 0.2f, 0.5f, 0.12f); f.Rod(prev, p, 0.28f, -1f, 6); f.Rod(prev + Vector3.forward * 1.4f, p + Vector3.forward * 1.4f, 0.28f, -1f, 6); if (i % 2 == 0) { f.Use = new Paint("5A5478", 0.2f, 0.3f); f.Rod(p + Vector3.forward * 0.7f, new Vector3(p.x, -2f, p.z + 0.7f), 0.2f, -1f, 5); } f.Use = new Paint(Bulbs[i % 5], 0f, 0.5f, 1.8f); f.Dome(p + Vector3.up * 0.5f, Vector3.one * 0.3f, -1f, 1f, 6, 4); }
                    prev = p;
                }
            f.ToObject("Coaster", transform, far, false);
            BuildSkyline(0.35f, 56f);
            Drift(new Color(1f, 0.8f, 0.5f, 0.7f), 0.03f, 26f, new Vector3(0.1f, 0.2f, 0f), 6f, 0f, 0.6f);
        }

        // ------------------------------------------------------------------ moon base

        void Luna()
        {
            var hull = new Paint("D9DDE3", 0.2f, 0.5f).With(Detail.Panels, 0.35f).Wear(0.2f);
            var dark = new Paint("2B3038", 0.6f, 0.45f).Wear(0.4f);
            var orange = new Paint("E8762C", 0.1f, 0.5f).With(Detail.Chipped, 0.7f);
            var light = new Paint("8FE4FF", 0f, 0.6f, 1.5f);
            var gold = new Paint("D9A03A", 0.95f, 0.75f).With(Detail.Cloth, 1.4f);
            string[] dust = { "8E8F95", "A2A3A8", "7C7E86" };
            for (int side = 0; side < 2; side++)
            {
                var root = Side(side);
                Platform(root, 15f, 70f, Depth, new Color(0.62f, 0.62f, 0.65f), new Color(0.4f, 0.4f, 0.43f), 1.7f);
                var k = new MeshKit();
                // Landing-deck edge: hull plates, light strips, thruster housings; bare rock below.
                k.Use = hull; for (float x = -15f; x < 15f; x += 2.5f) { k.Box(new Vector3(x + 1.25f, -0.75f, Front - 0.05f), new Vector3(2.44f, 1.5f, 0.5f), 0.06f); }
                k.Use = dark; k.Box(new Vector3(0f, -0.02f, Front + 0.1f), new Vector3(30f, 0.1f, 0.6f), 0.03f); k.Box(new Vector3(0f, -1.6f, Front), new Vector3(30f, 0.3f, 0.75f), 0.05f);
                k.Use = light; for (float x = -15f; x < 15f; x += 2.5f) k.Box(new Vector3(x + 1.25f, -0.3f, Front - 0.31f), new Vector3(1.7f, 0.08f, 0.04f), 0.01f);
                for (float x = -13.75f; x < 15f; x += 5f) { k.Use = orange; k.Box(new Vector3(x, -0.95f, Front - 0.32f), new Vector3(1.2f, 0.5f, 0.1f), 0.03f); k.Use = dark; for (int i = 0; i < 4; i++) k.Box(new Vector3(x - 0.42f + i * 0.28f, -0.95f, Front - 0.38f), new Vector3(0.14f, 0.36f, 0.04f)); }
                k.Cliff(15f, 18f, Front + 0.3f, 80 + side, (x, y) => new Paint(dust[Mathf.Abs(Mathf.FloorToInt(-y * 0.6f + Mathf.Sin(x * 0.5f) * 0.5f)) % 3], 0f, 0.08f).With(Detail.Concrete, 0.4f), 1.2f);
                // Low barrier with lamps, boulders and craters at the sides.
                for (float x = -7.6f; x <= 7.7f; x += 1.9f) { k.Use = hull; k.Push(new Vector3(x, 0f, Back + 0.2f)); k.Prism(-0.25f, 0.25f, 0.04f, new[] { V(-0.92f, 0f), V(0.92f, 0f), V(0.82f, 0.8f), V(-0.82f, 0.8f) }); k.Use = light; k.Box(new Vector3(0f, 0.55f, -0.27f), new Vector3(1.1f, 0.05f, 0.03f)); k.Pop(); }
                for (int i = 0; i < 26; i++) { float s = i % 2 == 0 ? 1f : -1f, r = R(0.2f, 0.9f); k.Use = new Paint(dust[dice.Next(3)], 0f, 0.06f).With(Detail.Concrete, 0.6f); k.Rock(new Vector3(s * R(9f, 14.5f), r * 0.25f, R(9.6f, 28f)), new Vector3(r, r * R(0.6f, 0.9f), r), dice.Next(10000)); }
                for (int s = -1; s <= 1; s += 2)
                {
                    foreach (float z in new[] { 10.2f, 15f, 19.8f }) { k.Use = dark; Upright(k, new Vector3(s * 8.4f, 0f, z), 10, V(0f, 0.18f), V(0.1f, 0.1f), V(0.9f, 0.08f)); k.Use = z == 15f ? new Paint("FF7A3A", 0f, 0.5f, 1.5f) : light; Upright(k, new Vector3(s * 8.4f, 0f, z), 12, V(0.9f, 0.11f), V(1.15f, 0.11f)); k.Use = dark; Upright(k, new Vector3(s * 8.4f, 0f, z), 12, V(1.15f, 0.14f), V(1.2f, 0.14f)); }
                    Lamp(root, new Vector3(s * 7.4f, 2.4f, 14.4f), "9FDCFF", 9f, 5f);
                    // Solar wings.
                    k.Push(new Vector3(s * 12f, 0f, 17.5f), Quaternion.Euler(0f, s * 25f, 0f)); k.Use = dark; k.Rod(Vector3.zero, Vector3.up * 1.7f, 0.09f, -1f, 8); k.Push(new Vector3(0f, 1.9f, 0f), Quaternion.Euler(-38f, 0f, 0f)); k.Use = new Paint("D9DDE3", 0.4f, 0.5f); k.Box(Vector3.zero, new Vector3(3.6f, 1.9f, 0.08f), 0.02f); k.Use = new Paint("1B3F8F", 0.5f, 0.9f, 0.05f); for (int x = 0; x < 6; x++) for (int y = 0; y < 3; y++) k.Box(new Vector3(-1.45f + x * 0.58f, -0.6f + y * 0.6f, -0.045f), new Vector3(0.53f, 0.55f, 0.02f)); k.Pop(); k.Pop();
                }
                // Rover.
                k.Push(new Vector3(-10.6f, 0f, 12.4f), 150f); k.Use = gold; k.Box(new Vector3(0f, 0.75f, 0f), new Vector3(1.3f, 0.3f, 2.4f), 0.05f); k.Use = hull; k.Box(new Vector3(0f, 1.1f, 0.5f), new Vector3(1.1f, 0.5f, 0.9f), 0.12f); k.Box(new Vector3(0f, 1.3f, -0.5f), new Vector3(0.9f, 0.8f, 0.12f), 0.05f); k.Use = new Paint("3C4048", 0.3f, 0.3f).With(Detail.Rubber, 1.4f); for (int s = -1; s <= 1; s += 2) foreach (float z in new[] { -0.95f, 0f, 0.95f }) k.Rod(new Vector3(s * 0.68f, 0.38f, z), new Vector3(s * 1f, 0.38f, z), 0.38f, -1f, 18); k.Use = dark; k.Rod(new Vector3(0.3f, 1.3f, 0.7f), new Vector3(0.3f, 2.3f, 0.7f), 0.03f, -1f, 6); k.Use = hull; k.Push(new Vector3(0.3f, 2.4f, 0.7f), Quaternion.Euler(-50f, 0f, 0f)); k.Lathe(0f, 0f, 20, true, V(0f, 0.05f), V(0.02f, 0.2f), V(0.14f, 0.42f), V(0.15f, 0.4f), V(0.05f, 0.1f)); k.Pop(); k.Pop();
                k.ToObject("Deck", root, near);

                // Habitat: glass garden dome between two modules, joined by tubes.
                float hx = side == 0 ? -4.4f : 4.4f, d = side == 0 ? 1f : -1f;
                var b = new MeshKit();
                b.Push(new Vector3(hx, 0f, 34f));
                b.Use = hull; Upright(b, Vector3.zero, 32, V(0f, 6.2f), V(1.2f, 6f), V(1.35f, 5.7f)); b.Use = dark; Upright(b, Vector3.zero, 32, V(1.3f, 5.75f), V(1.32f, 5.95f), V(1.6f, 5.95f), V(1.62f, 5.6f));
                b.Use = new Paint("5FB6C9", 0.1f, 0.95f, 0.28f); b.Dome(new Vector3(0f, 1.5f, 0f), Vector3.one * 5.6f, 0f, 1f, 32, 12);
                b.Use = hull.Shade(1.05f); for (int i = 0; i < 10; i++) { float a = i * Mathf.PI / 5f; for (int q = 0; q < 6; q++) { float u = q * Mathf.PI / 12f, w = u + Mathf.PI / 12f; b.Rod(new Vector3(Mathf.Sin(a) * Mathf.Cos(u) * 5.65f, 1.5f + Mathf.Sin(u) * 5.65f, Mathf.Cos(a) * Mathf.Cos(u) * 5.65f), new Vector3(Mathf.Sin(a) * Mathf.Cos(w) * 5.65f, 1.5f + Mathf.Sin(w) * 5.65f, Mathf.Cos(a) * Mathf.Cos(w) * 5.65f), 0.1f, -1f, 6); } }
                foreach (float u in new[] { 0.42f, 0.85f }) for (int i = 0; i < 30; i++) { float a = i * Mathf.PI / 15f, c2 = a + Mathf.PI / 15f, r = Mathf.Cos(u) * 5.65f, y = 1.5f + Mathf.Sin(u) * 5.65f; b.Rod(new Vector3(Mathf.Sin(a) * r, y, Mathf.Cos(a) * r), new Vector3(Mathf.Sin(c2) * r, y, Mathf.Cos(c2) * r), 0.08f, -1f, 5); }
                b.Pop();
                foreach (var (x, z, r, h) in new[] { (hx + d * 10.4f, 32f, 3f, 3.4f), (hx - d * 8.6f, 38f, 3.4f, 4.4f) })
                {
                    b.Push(new Vector3(x, 0f, z)); b.Use = hull; Upright(b, Vector3.zero, 24, V(0f, r * 1.05f), V(0.4f, r), V(h, r), V(h + 0.8f, r * 0.82f), V(h + 1.2f, r * 0.4f), V(h + 1.25f, 0.1f)); b.Use = orange; Upright(b, Vector3.zero, 24, V(h * 0.72f, r), V(h * 0.72f + 0.02f, r + 0.05f), V(h * 0.72f + 0.4f, r + 0.05f), V(h * 0.72f + 0.42f, r));
                    for (int i = 0; i < 7; i++) { float a = Mathf.PI + (i - 3f) * 0.38f; b.Push(new Vector3(Mathf.Sin(a) * r, h * 0.45f, Mathf.Cos(a) * r), a * Mathf.Rad2Deg + 180f); b.Use = dark; b.Tube(new Vector3(0f, 0f, -0.1f), new Vector3(0f, 0f, 0.1f), 0.42f, 0.3f, 18); b.Use = new Paint("FFE2A0", 0f, 0.7f, 1.1f); b.Rod(new Vector3(0f, 0f, -0.05f), new Vector3(0f, 0f, 0.05f), 0.31f, -1f, 18); b.Pop(); }
                    b.Pop();
                }
                b.Use = hull; b.Rod(new Vector3(hx + d * 5.5f, 1.6f, 33.6f), new Vector3(hx + d * 8.2f, 1.6f, 32.6f), 1.1f, -1f, 20); b.Rod(new Vector3(hx - d * 5.2f, 1.6f, 35.6f), new Vector3(hx - d * 6.2f, 1.6f, 36.6f), 1.1f, -1f, 20);
                // Rocket on its pad.
                Vector3 pad = new Vector3(hx + d * 9f, 0f, 52f); b.Push(pad); b.Use = dark; Upright(b, Vector3.zero, 24, V(0f, 5f), V(0.6f, 4.6f)); b.Use = hull; Upright(b, Vector3.zero, 28, V(2.6f, 1.3f), V(3.4f, 2f), V(14f, 2f), V(17.5f, 1.5f), V(20f, 0.7f), V(21.4f, 0.05f)); b.Use = orange; Upright(b, Vector3.zero, 28, V(9f, 2.02f), V(10.2f, 2.02f)); Upright(b, Vector3.zero, 28, V(17.4f, 1.55f), V(20f, 0.74f), V(21.6f, 0.05f));
                b.Use = dark; Upright(b, Vector3.zero, 20, V(1f, 1.2f), V(2.7f, 0.7f)); for (int i = 0; i < 4; i++) { b.Push(Vector3.zero, i * 90f + 45f); b.Use = orange; b.Slab(0.12f, 0.03f, V(1.8f, 7f), V(1.8f, 2.6f), V(4.2f, 0.6f), V(4.4f, 0.6f), V(4.1f, 3f)); b.Pop(); }
                b.Use = new Paint("8FE4FF", 0.1f, 0.9f, 0.7f); for (int i = 0; i < 3; i++) b.Rod(new Vector3(0f, 12f + i * 1.7f, -1.99f), new Vector3(0f, 12f + i * 1.7f, -2.03f), 0.4f, -1f, 18);
                b.Use = dark; for (int i = 0; i < 2; i++) for (int q = 0; q < 2; q++) b.Rod(new Vector3(d * (3.6f + i * 1.5f), 0f, q * 1.5f), new Vector3(d * (3.6f + i * 1.5f), 17f, q * 1.5f), 0.11f, -1f, 6); for (float y = 1f; y < 17f; y += 1.6f) { b.Rod(new Vector3(d * 3.6f, y, 0f), new Vector3(d * 5.1f, y + 1.6f, 0f), 0.07f, -1f, 5); b.Rod(new Vector3(d * 3.6f, y, 0f), new Vector3(d * 5.1f, y, 0f), 0.07f, -1f, 5); } b.Box(new Vector3(d * 2.8f, 13f, 0f), new Vector3(1.8f, 0.3f, 1f), 0.04f); b.Pop();
                b.ToObject("Habitat", root, near, false);
                Lamp(root, new Vector3(hx, 3f, 27f), "8FE4FF", 14f, 9f);
                var dish = new MeshKit { Use = hull }; dish.Push(Vector3.zero, Quaternion.Euler(-40f, 0f, 0f)); dish.Lathe(0f, 0f, 30, false, V(0f, 0.1f), V(0.12f, 0.8f), V(0.5f, 1.7f), V(1.1f, 2.5f), V(1.16f, 2.5f), V(0.6f, 1.68f), V(0.22f, 0.78f), V(0.12f, 0.05f)); dish.Use = dark; for (int i = 0; i < 3; i++) { var o = Quaternion.Euler(0f, 0f, i * 120f) * Vector3.up; dish.Rod(o * 2f + Vector3.forward * 0.8f, Vector3.forward * 2.2f, 0.04f, -1f, 5); } dish.Use = orange; dish.Rod(Vector3.forward * 2.05f, Vector3.forward * 2.4f, 0.14f, -1f, 10); dish.Pop(); dish.Use = dark; dish.Rod(Vector3.down * 1.6f, Vector3.zero, 0.25f, 0.16f, 12);
                Moving(dish, "Dish", root, new Vector3(hx - d * 8.6f, 7f, 38f), Quaternion.identity, Vector3.up, 9f);
            }
            // Crater rims and a lander far out.
            var f = new MeshKit();
            for (int i = 0; i < 26; i++) { float a = i / 26f * Mathf.PI * 2f + R(-0.1f, 0.1f), dd = R(95f, 160f), r = R(22f, 42f); f.Use = new Paint(dust[i % 3], 0f, 0.05f).With(Detail.Concrete, 0.05f); f.Rock(new Vector3(Mathf.Sin(a) * dd, -10f, Mathf.Cos(a) * dd), new Vector3(r, R(14f, 34f), r), dice.Next(10000), 0.3f, 14, 7); }
            f.Use = new Paint("83848A", 0f, 0.05f).With(Detail.Concrete, 0.06f); f.Quad(new Vector3(-260f, -Depth * 0.5f, -260f), new Vector3(260f, -Depth * 0.5f, -260f), new Vector3(260f, -Depth * 0.5f, 260f), new Vector3(-260f, -Depth * 0.5f, 260f), Vector3.down * 200f);
            for (int s = -1; s <= 1; s += 2) f.Quad(new Vector3(-200f, -0.3f, s * 50f), new Vector3(200f, -0.3f, s * 50f), new Vector3(200f, -4f, s * 200f), new Vector3(-200f, -4f, s * 200f), Vector3.down * 200f);
            f.ToObject("Craters", transform, far, false);
        }
    }
}
