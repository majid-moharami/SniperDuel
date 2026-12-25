using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

namespace SniperDuel.EditorTools
{
    /// <summary>Mobile-friendly import defaults for the Breakline art pack, applied before the first import.</summary>
    public sealed class BreaklineImport : AssetPostprocessor
    {
        public const string Root = "Assets/BreaklineAssets";

        /// <summary>The faces the game makes; the pack's other nine shapes would only cost space.</summary>
        static readonly HashSet<string> Faces = new HashSet<string> { "Blink_L", "Blink_R", "Smile", "Pain", "Angry" };

        public override uint GetVersion() => 1;

        void OnPreprocessTexture()
        {
            if (!assetPath.StartsWith(Root + "/")) return;
            var t = (TextureImporter)assetImporter;
            string n = System.IO.Path.GetFileNameWithoutExtension(assetPath);
            bool fx = assetPath.Contains("/Effects/");
            bool secondary = n.EndsWith("_N") || n.EndsWith("_M");
            bool hair = n.EndsWith("_Hair_C");
            bool outfitOrSkin = n.EndsWith("_Outfit_C") || n.EndsWith("_Skin_C");
            var android = t.GetPlatformTextureSettings("Android");
            android.overridden = true;
            // Shine and dirt masks are smooth: half the size looks the same.
            bool hero = assetPath.Contains("/Characters/"), small = assetPath.Contains("/Ammo/");
            android.maxTextureSize = small ? 256 : !n.EndsWith("_M") && (fx || hero && secondary || outfitOrSkin || hair) ? 1024 : 512;
            android.format = hair ? TextureImporterFormat.ASTC_5x5 : TextureImporterFormat.ASTC_6x6;
            t.SetPlatformTextureSettings(android);
        }

        void OnPreprocessModel()
        {
            if (!assetPath.StartsWith(Root + "/")) return;
            var m = (ModelImporter)assetImporter;
            m.isReadable = false;
            m.meshCompression = ModelImporterMeshCompression.Low;
        }

        void OnPostprocessModel(GameObject model)
        {
            if (!assetPath.StartsWith(Root + "/Characters/")) return;
            foreach (var r in model.GetComponentsInChildren<SkinnedMeshRenderer>(true)) if (r.sharedMesh != null) TrimFaces(r.sharedMesh);
        }

        /// <summary>
        /// Every face shape came with a movement for every vertex, half of all the space the heroes took. Keeps the shapes
        /// the game uses and only what moves more than a twentieth of a millimetre.
        /// </summary>
        static void TrimFaces(Mesh mesh)
        {
            if (mesh.blendShapeCount == 0) return;
            int n = mesh.vertexCount;
            var keep = new List<(string name, float weight, Vector3[] move)>();
            for (int i = 0; i < mesh.blendShapeCount; i++)
            {
                if (!Faces.Contains(mesh.GetBlendShapeName(i))) continue;
                int last = mesh.GetBlendShapeFrameCount(i) - 1;
                var move = new Vector3[n];
                mesh.GetBlendShapeFrameVertices(i, last, move, null, null);
                for (int v = 0; v < n; v++) if (move[v].sqrMagnitude < 2.5e-9f) move[v] = Vector3.zero;
                keep.Add((mesh.GetBlendShapeName(i), mesh.GetBlendShapeFrameWeight(i, last), move));
            }
            mesh.ClearBlendShapes();
            foreach (var (name, weight, move) in keep) mesh.AddBlendShapeFrame(name, weight, move, null, null);
        }
    }

    public static class BreaklineBatch
    {
        public static void Run()
        {
            BreaklineAssetSetupBridge();
            EditorApplication.Exit(0);
        }

        // The pack's script lives in Assembly-CSharp-Editor, which asmdef assemblies can't reference.
        static void BreaklineAssetSetupBridge()
        {
            var type = System.Type.GetType("BreaklineAssetSetup, Assembly-CSharp-Editor");
            if (type == null) { Debug.LogError("BreaklineAssetSetup not found"); EditorApplication.Exit(2); return; }
            type.GetMethod("BuildAll").Invoke(null, null);
        }
    }
}
