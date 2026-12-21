using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace TopCorner.Game
{
    /// <summary>
    /// Materials made at runtime. Lit ones copy the render pipeline's own default material (URP Lit),
    /// so they always have a shader that ships in builds; unlit ones use Sprites/Default, which the
    /// project always includes, and read vertex colours and HDR tints (for glow).
    /// </summary>
    public static class Mats
    {
        static Material _litBase;
        static Shader _unlit;
        static readonly Dictionary<long, Material> _lit = new Dictionary<long, Material>();
        static readonly Dictionary<long, Material> _flat = new Dictionary<long, Material>();

        static Material LitBase
        {
            get
            {
                if (_litBase != null) return _litBase;
                RenderPipelineAsset rp = GraphicsSettings.currentRenderPipeline;
                if (rp != null && rp.defaultMaterial != null)
                {
                    _litBase = rp.defaultMaterial;
                }
                else
                {
                    GameObject probe = GameObject.CreatePrimitive(PrimitiveType.Cube);
                    _litBase = probe.GetComponent<Renderer>().sharedMaterial;
                    Object.Destroy(probe);
                }
                return _litBase;
            }
        }

        static Shader UnlitShader
        {
            get
            {
                if (_unlit == null) _unlit = Shader.Find("Sprites/Default");
                return _unlit;
            }
        }

        public static Material Lit(Color c, float smoothness = 0.15f)
        {
            long key = Key(c, smoothness);
            if (_lit.TryGetValue(key, out Material m) && m != null) return m;
            m = NewLit(c, smoothness);
            _lit[key] = m;
            return m;
        }

        public static Material LitTextured(Texture tex, Color tint, float smoothness = 0.2f)
        {
            Material m = NewLit(tint, smoothness);
            m.mainTexture = tex;
            return m;
        }

        public static Material Unlit(Color c)
        {
            long key = Key(c, -1f);
            if (_flat.TryGetValue(key, out Material m) && m != null) return m;
            m = new Material(UnlitShader) { color = c, name = "Unlit " + ColorUtility.ToHtmlStringRGBA(c) };
            _flat[key] = m;
            return m;
        }

        public static Material UnlitTextured(Texture tex, Color c)
        {
            return new Material(UnlitShader) { color = c, mainTexture = tex, name = "Unlit textured" };
        }

        /// <summary>An unlit vertex-coloured material drawn before everything else, for the sky.</summary>
        public static Material UnlitBackground()
        {
            return new Material(UnlitShader) { color = Color.white, renderQueue = 1000, name = "Sky" };
        }

        static Material NewLit(Color c, float smoothness)
        {
            var m = new Material(LitBase) { color = c, enableInstancing = true, name = "Lit " + ColorUtility.ToHtmlStringRGB(c) };
            if (m.HasProperty("_Smoothness")) m.SetFloat("_Smoothness", smoothness);
            if (m.HasProperty("_Glossiness")) m.SetFloat("_Glossiness", smoothness);
            return m;
        }

        static long Key(Color c, float extra)
        {
            unchecked
            {
                long h = 17;
                h = h * 31 + Mathf.RoundToInt(c.r * 1000f);
                h = h * 31 + Mathf.RoundToInt(c.g * 1000f);
                h = h * 31 + Mathf.RoundToInt(c.b * 1000f);
                h = h * 31 + Mathf.RoundToInt(c.a * 1000f);
                h = h * 31 + Mathf.RoundToInt(extra * 1000f);
                return h;
            }
        }
    }
}
