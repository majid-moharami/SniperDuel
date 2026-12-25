using UnityEngine;

namespace SniperDuel.Gameplay
{
    /// <summary>
    /// Holes and cracks on one piece of cover, drawn by the Cover and Kit shaders. Each piece has its own material.
    /// Works in world space, so pieces must not move while they carry holes.
    /// </summary>
    public sealed class CoverDamage
    {
        const int Max = 4;
        static readonly int Holes = Shader.PropertyToID("_Holes"), Dirs = Shader.PropertyToID("_HoleDirs");

        readonly Vector4[] holes = new Vector4[Max], dirs = new Vector4[Max];
        readonly Material material;
        int count;

        public Material Material => material;

        /// <param name="source">Pack or tiled material; anything textured is redrawn with the Cover shader.</param>
        public CoverDamage(Material source, Shader cover)
        {
            if (source != null && source.HasProperty("_DetailOn"))
            {
                material = new Material(source);
                material.EnableKeyword("_HOLES");
                material.SetFloat("_Cull", 0f);
            }
            else if (source != null && cover != null)
            {
                material = new Material(cover);
                Texture(source, "_BaseMap");
                Texture(source, "_BumpMap");
                Texture(source, "_MetallicGlossMap");
                if (source.HasProperty("_BaseColor")) material.SetColor("_BaseColor", source.GetColor("_BaseColor"));
                if (source.HasProperty("_Smoothness")) material.SetFloat("_Smoothness", source.GetFloat("_Smoothness"));
                if (source.HasProperty("_MetallicGlossMap") && source.GetTexture("_MetallicGlossMap") != null) material.SetFloat("_MaskOn", 1f);
            }
            else material = source != null ? new Material(source) : null;
            Apply();
        }

        void Texture(Material source, string name)
        {
            if (!source.HasProperty(name) || source.GetTexture(name) == null) return;
            material.SetTexture(name, source.GetTexture(name));
            if (name != "_BaseMap") return;
            material.SetTextureScale(name, source.GetTextureScale(name));
            material.SetTextureOffset(name, source.GetTextureOffset(name));
        }

        /// <param name="radius">Hole you can see through; 0 for cracks only.</param>
        public void Hit(Vector3 at, Vector3 dir, float radius, float cracks)
        {
            int i = count++ % Max;
            holes[i] = new Vector4(at.x, at.y, at.z, radius);
            dir = dir.sqrMagnitude > 0.01f ? dir.normalized : Vector3.forward;
            dirs[i] = new Vector4(dir.x, dir.y, dir.z, cracks);
            for (int k = 0; k < Max; k++) if (k != i && dirs[k].w > 0f) dirs[k].w *= 1.25f; // old cracks spread
            Apply();
        }

        void Apply()
        {
            if (material == null) return;
            material.SetVectorArray(Holes, holes);
            material.SetVectorArray(Dirs, dirs);
        }

        public void Release() { if (material != null) Object.Destroy(material); }
    }
}
