using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace TopCorner.Game
{
    /// <summary>
    /// Glowing LED advertising strips that scroll. Each channel is one texture; its quads share a
    /// mesh whose UVs are shifted every frame (the sprite shader has no texture offset).
    /// </summary>
    public sealed class LedBoards : MonoBehaviour
    {
        const float Brightness = 1.9f;

        sealed class Channel
        {
            public MeshBuilder Builder = new MeshBuilder();
            public Material Material;
            public Mesh Mesh;
            public Vector2[] BaseUv;
            public Vector2[] Uv;
            public float Speed;
            public Color Tint;
        }

        readonly List<Channel> _channels = new List<Channel>();
        float _flash;
        Color _flashColor;
        float _offset;

        public static LedBoards Create(Transform parent)
        {
            var go = new GameObject("LED boards");
            go.transform.SetParent(parent, false);
            return go.AddComponent<LedBoards>();
        }

        /// <summary>Adds a texture channel; returns its index.</summary>
        public int AddChannel(Texture2D texture, Color tint, float speed)
        {
            Material m = Mats.UnlitTextured(texture, Palette.Glow(tint, Brightness));
            _channels.Add(new Channel { Material = m, Speed = speed, Tint = tint });
            return _channels.Count - 1;
        }

        /// <summary>One strip from bottomLeft along `along` (metres), facing `facing`.</summary>
        public void AddStrip(int channel, Vector3 bottomLeft, Vector3 along, float height, Vector3 facing, float tiltBack = 0f)
        {
            float t = tiltBack * Mathf.Deg2Rad;
            Vector3 up = (Vector3.up * Mathf.Cos(t) - facing.normalized * Mathf.Sin(t)).normalized;
            float length = along.magnitude;
            float u = length / (height * 8f);
            Vector3 a = bottomLeft, b = bottomLeft + along, c = b + up * height, d = a + up * height;
            _channels[channel].Builder.Quad(a, b, c, d, facing, Color.white,
                new Vector2(0f, 0f), new Vector2(u, 0f), new Vector2(u, 1f), new Vector2(0f, 1f));
        }

        public void Finish()
        {
            foreach (Channel ch in _channels)
            {
                GameObject go = ch.Builder.Spawn("Strip", transform, ch.Material, castShadows: false);
                go.GetComponent<MeshRenderer>().receiveShadows = false;
                ch.Mesh = go.GetComponent<MeshFilter>().sharedMesh;
                ch.Mesh.MarkDynamic();
                ch.BaseUv = ch.Mesh.uv;
                ch.Uv = new Vector2[ch.BaseUv.Length];
                ch.Builder = null;
            }
        }

        /// <summary>All boards flash a colour for a moment (goals).</summary>
        public void Flash(Color color, float seconds)
        {
            _flashColor = color;
            _flash = Mathf.Max(_flash, seconds);
        }

        void Update()
        {
            float dt = Time.unscaledDeltaTime;
            _offset += dt * (_flash > 0f ? 4f : 1f);
            _flash = Mathf.Max(0f, _flash - dt);
            bool strobe = _flash > 0f && Mathf.Repeat(Time.unscaledTime * 8f, 1f) < 0.6f;
            foreach (Channel ch in _channels)
            {
                if (ch.Mesh == null) continue;
                float shift = Mathf.Repeat(_offset * ch.Speed, 1f);
                for (int i = 0; i < ch.Uv.Length; i++) ch.Uv[i] = new Vector2(ch.BaseUv[i].x + shift, ch.BaseUv[i].y);
                ch.Mesh.SetUVs(0, ch.Uv);
                ch.Material.color = strobe ? Palette.Glow(_flashColor, Brightness * 1.6f) : Palette.Glow(ch.Tint, Brightness);
            }
        }
    }
}
