using System;
using System.Collections.Generic;

namespace SniperDuel.Destruction
{
    /// <summary>
    /// 2D micro-grid backing a destructible wall. Cell (0,0) is bottom-left in wall-local space.
    /// All carving maths is integer centimetres so the result is bit-identical on every device.
    /// </summary>
    public sealed class WallGrid
    {
        public readonly int Width;
        public readonly int Height;
        public readonly int CellCm;
        readonly bool[] cells;

        public WallGrid(int width, int height, int cellCm, bool filled = true)
        {
            if (width <= 0 || height <= 0) throw new ArgumentOutOfRangeException(nameof(width));
            if (cellCm <= 0) throw new ArgumentOutOfRangeException(nameof(cellCm));
            Width = width;
            Height = height;
            CellCm = cellCm;
            cells = new bool[width * height];
            if (filled) for (int i = 0; i < cells.Length; i++) cells[i] = true;
        }

        public static WallGrid FromSize(float widthMeters, float heightMeters, int cellCm)
        {
            int w = Math.Max(1, (int)Math.Round(widthMeters * 100.0 / cellCm));
            int h = Math.Max(1, (int)Math.Round(heightMeters * 100.0 / cellCm));
            return new WallGrid(w, h, cellCm);
        }

        public float CellSize => CellCm / 100f;
        public float WidthMeters => Width * CellSize;
        public float HeightMeters => Height * CellSize;
        public int CellCount => cells.Length;

        public bool this[int x, int y]
        {
            get => x >= 0 && y >= 0 && x < Width && y < Height && cells[y * Width + x];
            set { if (x >= 0 && y >= 0 && x < Width && y < Height) cells[y * Width + x] = value; }
        }

        public bool GetIndex(int index) => cells[index];
        public void SetIndex(int index, bool value) => cells[index] = value;

        public int SolidCount
        {
            get { int n = 0; for (int i = 0; i < cells.Length; i++) if (cells[i]) n++; return n; }
        }

        public bool IsEmpty
        {
            get { for (int i = 0; i < cells.Length; i++) if (cells[i]) return false; return true; }
        }

        /// <summary>
        /// Clears cells whose centre lies within a jagged circle. Edge jitter is up to 30% of the radius,
        /// derived from <paramref name="seed"/> per cell so both clients get identical edges.
        /// </summary>
        /// <returns>Number of cells removed.</returns>
        public int Carve(int centerXcm, int centerYcm, int radiusCm, int seed)
        {
            if (radiusCm <= 0) return 0;
            int jitter = Math.Max(1, radiusCm * 3 / 10);
            int reach = radiusCm + jitter;
            int minX = Math.Max(0, (centerXcm - reach) / CellCm - 1);
            int maxX = Math.Min(Width - 1, (centerXcm + reach) / CellCm + 1);
            int minY = Math.Max(0, (centerYcm - reach) / CellCm - 1);
            int maxY = Math.Min(Height - 1, (centerYcm + reach) / CellCm + 1);
            int removed = 0;
            for (int y = minY; y <= maxY; y++)
            {
                long cy = (long)y * CellCm + CellCm / 2 - centerYcm;
                for (int x = minX; x <= maxX; x++)
                {
                    int i = y * Width + x;
                    if (!cells[i]) continue;
                    long cx = (long)x * CellCm + CellCm / 2 - centerXcm;
                    int noise = (int)(DeterministicRandom.Hash(seed, x, y) % (uint)(2 * jitter + 1)) - jitter;
                    long r = radiusCm + noise;
                    if (r <= 0) continue;
                    if (cx * cx + cy * cy <= r * r)
                    {
                        cells[i] = false;
                        removed++;
                    }
                }
            }
            return removed;
        }

        /// <summary>
        /// Flood fill (4-connected BFS) from the grounded bottom row. Every solid cell not reached is detached:
        /// it is removed from this grid and returned grouped into connected components, in a deterministic
        /// order (by lowest cell index). Components smaller than <paramref name="minChunkCells"/> are returned
        /// in <paramref name="crumbs"/> instead (turned into cosmetic debris by the caller).
        /// </summary>
        public List<List<int>> ExtractDetached(int minChunkCells, List<int> crumbs)
        {
            var result = new List<List<int>>();
            var grounded = new bool[cells.Length];
            var queue = new Queue<int>();
            for (int x = 0; x < Width; x++)
            {
                if (cells[x]) { grounded[x] = true; queue.Enqueue(x); }
            }
            Flood(queue, grounded);

            var visited = new bool[cells.Length];
            for (int i = 0; i < cells.Length; i++)
            {
                if (!cells[i] || grounded[i] || visited[i]) continue;
                var component = new List<int>();
                var q = new Queue<int>();
                visited[i] = true;
                q.Enqueue(i);
                while (q.Count > 0)
                {
                    int c = q.Dequeue();
                    component.Add(c);
                    int cx = c % Width, cy = c / Width;
                    TryVisit(cx - 1, cy, visited, q);
                    TryVisit(cx + 1, cy, visited, q);
                    TryVisit(cx, cy - 1, visited, q);
                    TryVisit(cx, cy + 1, visited, q);
                }
                component.Sort();
                if (component.Count >= minChunkCells) result.Add(component);
                else crumbs?.AddRange(component);
            }
            // Remove detached cells after collecting, so component discovery above stays consistent.
            foreach (var comp in result) foreach (int c in comp) cells[c] = false;
            if (crumbs != null) foreach (int c in crumbs) cells[c] = false;
            return result;
        }

        void Flood(Queue<int> queue, bool[] mark)
        {
            while (queue.Count > 0)
            {
                int c = queue.Dequeue();
                int cx = c % Width, cy = c / Width;
                TryMark(cx - 1, cy, mark, queue);
                TryMark(cx + 1, cy, mark, queue);
                TryMark(cx, cy - 1, mark, queue);
                TryMark(cx, cy + 1, mark, queue);
            }
        }

        void TryMark(int x, int y, bool[] mark, Queue<int> queue)
        {
            if (x < 0 || y < 0 || x >= Width || y >= Height) return;
            int i = y * Width + x;
            if (!cells[i] || mark[i]) return;
            mark[i] = true;
            queue.Enqueue(i);
        }

        void TryVisit(int x, int y, bool[] visited, Queue<int> q)
        {
            if (x < 0 || y < 0 || x >= Width || y >= Height) return;
            int i = y * Width + x;
            if (!cells[i] || visited[i]) return;
            visited[i] = true;
            q.Enqueue(i);
        }

        /// <summary>A same-sized empty grid containing only the given cells (used for detached chunks).</summary>
        public WallGrid CreateFromCells(IEnumerable<int> indices)
        {
            var g = new WallGrid(Width, Height, CellCm, false);
            foreach (int i in indices) g.cells[i] = true;
            return g;
        }

        /// <summary>Centre of a cell in wall-local metres (origin bottom-left).</summary>
        public void CellCenter(int index, out float x, out float y)
        {
            x = (index % Width + 0.5f) * CellSize;
            y = (index / Width + 0.5f) * CellSize;
        }
    }
}
