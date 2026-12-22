using UnityEditor;
using UnityEngine;

namespace SniperDuel.EditorTools
{
    /// <summary>Mobile-friendly import defaults for the Breakline art pack, applied before the first import.</summary>
    public sealed class BreaklineImport : AssetPostprocessor
    {
        public const string Root = "Assets/BreaklineAssets";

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
            android.maxTextureSize = fx ? 1024 : secondary ? 512 : outfitOrSkin || hair ? 1024 : 512;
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
