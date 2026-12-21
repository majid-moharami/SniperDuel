using System.Collections.Generic;
using NUnit.Framework;
using SniperDuel.Destruction;
using UnityEngine;

namespace SniperDuel.Tests
{
    public class WallGridTests
    {
        [Test]
        public void FromSize_UsesCentimetreCells()
        {
            var g = WallGrid.FromSize(2.4f, 2.3f, 10);
            Assert.AreEqual(24, g.Width);
            Assert.AreEqual(23, g.Height);
            Assert.AreEqual(g.CellCount, g.SolidCount);
        }

        [Test]
        public void Carve_IsDeterministicForSameSeed()
        {
            var a = new WallGrid(40, 20, 10);
            var b = new WallGrid(40, 20, 10);
            a.Carve(200, 100, 45, 12345);
            b.Carve(200, 100, 45, 12345);
            for (int i = 0; i < a.CellCount; i++) Assert.AreEqual(a.GetIndex(i), b.GetIndex(i), "cell " + i);
        }

        [Test]
        public void Carve_DifferentSeedsGiveDifferentEdges()
        {
            var a = new WallGrid(40, 20, 10);
            var b = new WallGrid(40, 20, 10);
            a.Carve(200, 100, 60, 1);
            b.Carve(200, 100, 60, 999);
            bool differs = false;
            for (int i = 0; i < a.CellCount; i++) differs |= a.GetIndex(i) != b.GetIndex(i);
            Assert.IsTrue(differs);
        }

        [Test]
        public void Carve_RemovesCentreAndKeepsFarCells()
        {
            var g = new WallGrid(40, 20, 10);
            int removed = g.Carve(200, 100, 40, 7);
            Assert.Greater(removed, 0);
            Assert.IsFalse(g[20, 10], "centre should be gone");
            Assert.IsTrue(g[0, 0], "far corner should remain");
        }

        [Test]
        public void ExtractDetached_SplitsTopWhenBaseIsCutThrough()
        {
            var g = new WallGrid(10, 10, 10);
            for (int x = 0; x < 10; x++) { g[x, 2] = false; g[x, 3] = false; } // cut a horizontal band
            var crumbs = new List<int>();
            var chunks = g.ExtractDetached(5, crumbs);
            Assert.AreEqual(1, chunks.Count);
            Assert.AreEqual(60, chunks[0].Count);      // rows 4..9
            Assert.AreEqual(20, g.SolidCount);         // rows 0..1 stay grounded
            Assert.IsFalse(g[5, 8]);
        }

        [Test]
        public void ExtractDetached_SmallIslandsBecomeCrumbs()
        {
            var g = new WallGrid(10, 10, 10, false);
            for (int x = 0; x < 10; x++) g[x, 0] = true; // grounded strip
            g[5, 5] = true;                               // floating single cell
            var crumbs = new List<int>();
            var chunks = g.ExtractDetached(5, crumbs);
            Assert.AreEqual(0, chunks.Count);
            Assert.AreEqual(1, crumbs.Count);
            Assert.IsFalse(g[5, 5]);
            Assert.AreEqual(10, g.SolidCount);
        }

        [Test]
        public void ExtractDetached_IsDeterministicAndOrdered()
        {
            var g = new WallGrid(20, 10, 10);
            for (int x = 0; x < 20; x++) g[x, 1] = false;  // detach everything above row 1
            for (int y = 2; y < 10; y++) g[10, y] = false; // split it into left/right halves
            var chunks = g.ExtractDetached(5, null);
            Assert.AreEqual(2, chunks.Count);
            Assert.Less(chunks[0][0], chunks[1][0], "components are ordered by lowest cell index");
        }

        [Test]
        public void Mesher_FullWallOutlineMatchesRectangle()
        {
            var g = new WallGrid(24, 23, 10);
            var buf = new MeshBuffers();
            MarchingSquaresMesher.Build(g, 0.3f, -1.2f, buf);
            Assert.Greater(buf.Triangles.Count, 0);
            Vector3 min = Vector3.positiveInfinity, max = Vector3.negativeInfinity;
            foreach (var v in buf.Vertices) { min = Vector3.Min(min, v); max = Vector3.Max(max, v); }
            Assert.AreEqual(-1.2f, min.x, 1e-4f);
            Assert.AreEqual(1.2f, max.x, 1e-4f);
            Assert.AreEqual(0f, min.y, 1e-4f);
            Assert.AreEqual(2.3f, max.y, 1e-4f);
            Assert.AreEqual(-0.15f, min.z, 1e-4f);
            Assert.AreEqual(0.15f, max.z, 1e-4f);
        }

        [Test]
        public void Mesher_TrianglesFaceOutwardOnFrontAndBack()
        {
            var g = new WallGrid(4, 4, 10);
            var buf = new MeshBuffers();
            MarchingSquaresMesher.Build(g, 0.2f, 0f, buf);
            for (int t = 0; t < buf.Triangles.Count; t += 3)
            {
                Vector3 a = buf.Vertices[buf.Triangles[t]], b = buf.Vertices[buf.Triangles[t + 1]], c = buf.Vertices[buf.Triangles[t + 2]];
                Vector3 n = Vector3.Cross(b - a, c - a);
                Vector3 expected = buf.Normals[buf.Triangles[t]];
                Assert.Greater(Vector3.Dot(n, expected), 0f, "triangle " + t / 3 + " winding disagrees with its normal");
            }
        }

        [Test]
        public void Mesher_EmptyGridProducesNothing()
        {
            var buf = new MeshBuffers();
            MarchingSquaresMesher.Build(new WallGrid(5, 5, 10, false), 0.2f, 0f, buf);
            Assert.AreEqual(0, buf.Triangles.Count);
        }
    }
}
