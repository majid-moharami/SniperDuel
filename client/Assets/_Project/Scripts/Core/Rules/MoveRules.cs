using System;
using System.Collections.Generic;
using SniperDuel.Arena;
using SniperDuel.Protocol;

namespace SniperDuel.Rules
{
    /// <summary>
    /// Where a hiding player may walk: anywhere in the zone on their own side, but not through cover. Used by the
    /// authority, the player's own movement and the bot. Mirrors resolveMove in server/src/arena.ts.
    /// </summary>
    public static class MoveRules
    {
        public const float Radius = 0.32f;
        const float BarrelHalf = 0.3f;

        /// <summary>Walking speed in metres per second.</summary>
        public static float Speed(string stance) => stance == Stances.Prone ? 1.1f : stance == Stances.Crouching ? 2.1f : 3.8f;

        /// <summary>Moves a wanted position to the nearest free spot in the zone.</summary>
        public static void Resolve(DuelConfig cfg, int side, ref float x, ref float z, List<WallSpec> walls, List<PropState> props, List<BarrelState> barrels)
        {
            float s = side == 0 ? -1f : 1f;
            x = Math.Min(cfg.LaneHalfWidth, Math.Max(-cfg.LaneHalfWidth, x));
            z = s * Math.Min(cfg.MoveFarZ, Math.Max(cfg.MoveNearZ, z * s));
            Collect(side, walls, props, barrels);
            if (Free(x, z)) return;

            // The nearest free spot is on an edge of some box, or where the edges of two boxes cross.
            float best = float.MaxValue, bx = x, bz = z, x0 = x, z0 = z;
            void Try(float px, float pz)
            {
                float d = (px - x0) * (px - x0) + (pz - z0) * (pz - z0);
                if (d >= best || Math.Abs(px) > cfg.LaneHalfWidth || pz * s < cfg.MoveNearZ || pz * s > cfg.MoveFarZ || !Free(px, pz)) return;
                best = d;
                bx = px;
                bz = pz;
            }
            for (int a = 0; a < boxes.Count; a++)
                for (int e = -1; e <= 1; e += 2)
                {
                    float edge = boxes[a].X + e * boxes[a].Hx;
                    Try(edge, z0);
                    Try(x0, boxes[a].Z + e * boxes[a].Hz);
                    for (int b = 0; b < boxes.Count; b++)
                    {
                        Try(edge, boxes[b].Z - boxes[b].Hz);
                        Try(edge, boxes[b].Z + boxes[b].Hz);
                    }
                }
            x = bx;
            z = bz;
        }

        static void Collect(int side, List<WallSpec> walls, List<PropState> props, List<BarrelState> barrels)
        {
            float s = side == 0 ? -1f : 1f;
            boxes ??= new List<Box>();
            boxes.Clear();
            foreach (var w in walls) if (w.Side == side && w.Hp > 0) boxes.Add(new Box { X = w.X, Z = w.Z, Hx = w.Width * 0.5f + Radius, Hz = w.Thickness * 0.5f + Radius });
            foreach (var p in props)
                if (p.Side == side && !p.Broken) { var k = ArenaLayouts.PropKinds[p.Kind]; boxes.Add(new Box { X = p.X, Z = p.Z, Hx = k.Width * 0.5f + Radius, Hz = k.Depth * 0.5f + Radius }); }
            foreach (var b in barrels) if (!b.Exploded && b.Z * s > 0f) boxes.Add(new Box { X = b.X, Z = b.Z, Hx = BarrelHalf + Radius, Hz = BarrelHalf + Radius });
        }

        static bool Free(float x, float z)
        {
            foreach (var b in boxes) if (Math.Abs(x - b.X) < b.Hx - 0.001f && Math.Abs(z - b.Z) < b.Hz - 0.001f) return false;
            return true;
        }

        struct Box { public float X, Z, Hx, Hz; }

        [ThreadStatic] static List<Box> boxes;
        [ThreadStatic] static List<(float x, float z)> nodes;
        [ThreadStatic] static float[] cost;
        [ThreadStatic] static int[] from;
        [ThreadStatic] static bool[] done;

        /// <summary>
        /// Next point to walk to: the target itself when the way is clear, otherwise the first corner of the shortest
        /// way around the cover in between.
        /// </summary>
        public static void Detour(DuelConfig cfg, int side, float x, float z, ref float tx, ref float tz, List<WallSpec> walls, List<PropState> props, List<BarrelState> barrels)
        {
            float s = side == 0 ? -1f : 1f;
            Collect(side, walls, props, barrels);
            if (Clear(x, z, tx, tz)) return;

            // Corners a little outside each box, where a player may stand. 0 = here, 1 = the target.
            nodes ??= new List<(float, float)>();
            nodes.Clear();
            nodes.Add((x, z));
            nodes.Add((tx, tz));
            foreach (var b in boxes)
                for (int c = 0; c < 4; c++)
                {
                    float nx = b.X + ((c & 1) == 0 ? -1f : 1f) * (b.Hx + 0.03f), nz = b.Z + ((c & 2) == 0 ? -1f : 1f) * (b.Hz + 0.03f);
                    if (Math.Abs(nx) > cfg.LaneHalfWidth || nz * s < cfg.MoveNearZ || nz * s > cfg.MoveFarZ) continue;
                    if (Free(nx, nz)) nodes.Add((nx, nz));
                }

            int n = nodes.Count;
            if (cost == null || cost.Length < n) { cost = new float[n + 16]; from = new int[n + 16]; done = new bool[n + 16]; }
            for (int i = 0; i < n; i++) { cost[i] = float.MaxValue; from[i] = -1; done[i] = false; }
            cost[0] = 0f;
            while (true)
            {
                int at = -1;
                for (int i = 0; i < n; i++) if (!done[i] && cost[i] < float.MaxValue && (at < 0 || cost[i] < cost[at])) at = i;
                if (at < 0) return; // shut in: walk straight and slide along
                if (at == 1) break;
                done[at] = true;
                for (int i = 1; i < n; i++)
                {
                    if (done[i]) continue;
                    float dx = nodes[i].x - nodes[at].x, dz = nodes[i].z - nodes[at].z, c = cost[at] + (float)Math.Sqrt(dx * dx + dz * dz);
                    if (c < cost[i] && Clear(nodes[at].x, nodes[at].z, nodes[i].x, nodes[i].z)) { cost[i] = c; from[i] = at; }
                }
            }
            int step = 1;
            while (from[step] > 0) step = from[step];
            tx = nodes[step].x;
            tz = nodes[step].z;
        }

        static bool Clear(float ax, float az, float bx, float bz)
        {
            foreach (var b in boxes) if (Enter(ax - b.X, az - b.Z, bx - b.X, bz - b.Z, b.Hx - 0.02f, b.Hz - 0.02f) >= 0f) return false;
            return true;
        }

        /// <summary>How far along a-b (0..1) the line enters a box around the origin, or -1.</summary>
        static float Enter(float ax, float az, float bx, float bz, float hx, float hz)
        {
            float t0 = 0f, t1 = 1f;
            if (!Clip(ax, bx - ax, hx, ref t0, ref t1) || !Clip(az, bz - az, hz, ref t0, ref t1)) return -1f;
            return t0;
        }

        static bool Clip(float a, float d, float h, ref float t0, ref float t1)
        {
            if (Math.Abs(d) < 1e-5f) return Math.Abs(a) < h;
            float u = (-h - a) / d, v = (h - a) / d;
            if (u > v) (u, v) = (v, u);
            t0 = Math.Max(t0, u);
            t1 = Math.Min(t1, v);
            return t0 < t1;
        }
    }
}
