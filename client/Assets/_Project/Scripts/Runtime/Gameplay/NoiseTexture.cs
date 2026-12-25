using UnityEngine;

namespace SniperDuel.Gameplay
{
    /// <summary>
    /// The grid of random numbers behind clouds, puddles, dirt, lava and smoke. The shaders used to work it out for every
    /// pixel of every frame, which was most of the work of a phone's graphics chip.
    /// </summary>
    public static class NoiseTexture
    {
        const int Size = 256; // the shaders divide by it
        static Texture2D texture;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
#if UNITY_EDITOR
        [UnityEditor.InitializeOnLoadMethod]
#endif
        static void Set()
        {
            if (texture == null)
            {
                bool half = SystemInfo.SupportsTextureFormat(TextureFormat.RHalf);
                texture = new Texture2D(Size, Size, half ? TextureFormat.RHalf : TextureFormat.R8, false, true)
                {
                    name = "Noise", wrapMode = TextureWrapMode.Repeat, filterMode = FilterMode.Bilinear, hideFlags = HideFlags.HideAndDontSave
                };
                var random = new System.Random(5);
                var values = new Color[Size * Size];
                for (int i = 0; i < values.Length; i++) values[i] = new Color((float)random.NextDouble(), 0f, 0f, 1f);
                texture.SetPixels(values);
                texture.Apply(false, true);
            }
            Shader.SetGlobalTexture("_SdNoise", texture);
        }
    }
}
