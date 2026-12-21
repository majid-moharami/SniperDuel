using UnityEngine;

namespace SniperDuel.App
{
    /// <summary>Creates runtime materials compatible with URP (falls back to built-in shaders).</summary>
    public static class MaterialFactory
    {
        static Shader lit;
        static Shader unlit;

        public static Material Lit(Color color, Material template = null)
        {
            Material m;
            if (template != null) m = new Material(template);
            else
            {
                if (lit == null) lit = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
                m = new Material(lit);
            }
            SetColor(m, color);
            return m;
        }

        public static Material Unlit(Color color, Material template = null)
        {
            Material m;
            if (template != null) m = new Material(template);
            else
            {
                if (unlit == null) unlit = Shader.Find("Universal Render Pipeline/Unlit") ?? Shader.Find("Sprites/Default") ?? Shader.Find("Unlit/Color");
                m = new Material(unlit);
            }
            SetColor(m, color);
            return m;
        }

        public static void SetColor(Material m, Color c)
        {
            if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", c);
            if (m.HasProperty("_Color")) m.SetColor("_Color", c);
        }
    }
}
