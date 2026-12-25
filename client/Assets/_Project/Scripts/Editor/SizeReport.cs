using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEngine;

namespace SniperDuel.EditorTools
{
    /// <summary>What a build is made of, so its size can be worked on with numbers. Written to Logs/size_*.txt.</summary>
    public static class SizeReport
    {
        const float MB = 1024f * 1024f;

        /// <summary>Builds the Android player from scratch: only then does the report list every asset.</summary>
        public static void AndroidClean() => ProjectSetup.BuildApk("SniperDuel.apk", BuildOptions.CleanBuildCache);

        public static void Write(BuildReport report, string label)
        {
            var all = report.packedAssets.SelectMany(p => p.contents).Select(c => (path: c.sourceAssetPath, type: c.type.Name, size: (float)c.packedSize)).ToList();
            if (all.Count == 0) return;
            var s = new StringBuilder();
            s.AppendLine($"{label}: {all.Sum(a => a.size) / MB:0.0} MB of assets before compression");
            s.AppendLine().AppendLine("BY TYPE");
            foreach (var g in all.GroupBy(a => a.type).OrderByDescending(g => g.Sum(a => a.size)).Take(12)) s.AppendLine($"{g.Sum(a => a.size) / MB,8:0.00} MB {g.Count(),6} {g.Key}");
            s.AppendLine().AppendLine("BY FOLDER AND TYPE");
            foreach (var g in all.GroupBy(a => Folder(a.path) + "  " + a.type).OrderByDescending(g => g.Sum(a => a.size)).Take(60)) s.AppendLine($"{g.Sum(a => a.size) / MB,8:0.00} MB {g.Count(),6} {g.Key}");
            s.AppendLine().AppendLine("BIGGEST FILES");
            foreach (var g in all.GroupBy(a => a.path + "  " + a.type).OrderByDescending(g => g.Sum(a => a.size)).Take(120)) s.AppendLine($"{g.Sum(a => a.size) / MB,8:0.00} MB {g.Count(),6} {g.Key}");
            Directory.CreateDirectory("Logs");
            File.WriteAllText($"Logs/size_{label}.txt", s.ToString());
        }

        static string Folder(string path)
        {
            var parts = (path ?? "").Split('/');
            return string.Join("/", parts.Take(Mathf.Min(4, parts.Length - 1)).Select(p => p));
        }

        /// <summary>Vertices, triangles, face shapes and vertex layout of every mesh the heroes and rifles use.</summary>
        public static void Meshes()
        {
            var s = new StringBuilder();
            foreach (string guid in AssetDatabase.FindAssets("t:Mesh", new[] { "Assets/BreaklineAssets", "Assets/_Project/Baked" }).Distinct())
                foreach (var m in AssetDatabase.LoadAllAssetsAtPath(AssetDatabase.GUIDToAssetPath(guid)).OfType<Mesh>())
                {
                    int stride = Enumerable.Range(0, m.vertexBufferCount).Sum(m.GetVertexBufferStride);
                    long tris = Enumerable.Range(0, m.subMeshCount).Sum(i => (long)m.GetIndexCount(i)) / 3;
                    s.AppendLine($"{UnityEngine.Profiling.Profiler.GetRuntimeMemorySizeLong(m) / 1024,7} KB  v {m.vertexCount,6}  t {tris,6}  shapes {m.blendShapeCount,3}  stride {stride,3}  {m.name}  [{string.Join(",", m.GetVertexAttributes().Select(a => a.attribute + ":" + a.format + a.dimension))}]  {AssetDatabase.GUIDToAssetPath(guid)}");
                }
            File.WriteAllLines("Logs/meshes.txt", s.ToString().Split('\n').Select(l => l.TrimEnd()).Distinct());
        }

        /// <summary>Both, for the command line.</summary>
        public static void Study() { Meshes(); AndroidClean(); }
    }
}
