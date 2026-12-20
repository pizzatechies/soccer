using System.Collections.Generic;
using UnityEngine;

namespace TopCorner.Game
{
    /// <summary>Textures drawn in code: grass, glows, UI shapes, LED boards and the colour swatch atlas.</summary>
    public static class Tex
    {
        static Texture2D _softDot;
        static Texture2D _rounded;
        static Texture2D _circle;
        static Sprite _roundedSprite;
        static Sprite _circleSprite;

        public static Texture2D Grass()
        {
            const int size = 128;
            var t = New(size, size, TextureWrapMode.Repeat, FilterMode.Trilinear);
            t.anisoLevel = 8;
            var px = new Color[size * size];
            var rng = new System.Random(7);
            for (int y = 0; y < size; y++)
            {
                bool light = y < size / 2;
                Color baseCol = light ? Palette.PitchLight : Palette.PitchDark;
                for (int x = 0; x < size; x++)
                {
                    float n = (float)rng.NextDouble() * 0.06f - 0.03f;
                    float streak = Mathf.PerlinNoise(x * 0.08f, y * 0.5f) * 0.05f - 0.025f;
                    px[y * size + x] = new Color(baseCol.r + n + streak, baseCol.g + n * 1.4f + streak, baseCol.b + n + streak, 1f);
                }
            }
            t.SetPixels(px);
            t.Apply(true);
            return t;
        }

        /// <summary>A soft round blob for particles and glows.</summary>
        public static Texture2D SoftDot()
        {
            if (_softDot != null) return _softDot;
            const int size = 64;
            _softDot = New(size, size, TextureWrapMode.Clamp, FilterMode.Bilinear);
            var px = new Color[size * size];
            for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
            {
                float d = Vector2.Distance(new Vector2(x + 0.5f, y + 0.5f), new Vector2(size * 0.5f, size * 0.5f)) / (size * 0.5f);
                float a = Mathf.Clamp01(1f - d);
                px[y * size + x] = new Color(1f, 1f, 1f, a * a * (3f - 2f * a));
            }
            _softDot.SetPixels(px);
            _softDot.Apply();
            return _softDot;
        }

        public static Sprite RoundedSprite()
        {
            if (_roundedSprite != null) return _roundedSprite;
            const int size = 64;
            const float radius = 22f;
            _rounded = New(size, size, TextureWrapMode.Clamp, FilterMode.Bilinear);
            var px = new Color[size * size];
            for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
            {
                float cx = Mathf.Clamp(x + 0.5f, radius, size - radius);
                float cy = Mathf.Clamp(y + 0.5f, radius, size - radius);
                float d = Vector2.Distance(new Vector2(x + 0.5f, y + 0.5f), new Vector2(cx, cy));
                px[y * size + x] = new Color(1f, 1f, 1f, Mathf.Clamp01(radius - d + 0.5f));
            }
            _rounded.SetPixels(px);
            _rounded.Apply();
            _roundedSprite = Sprite.Create(_rounded, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), 100f, 0,
                SpriteMeshType.FullRect, new Vector4(radius + 2, radius + 2, radius + 2, radius + 2));
            return _roundedSprite;
        }

        public static Sprite CircleSprite()
        {
            if (_circleSprite != null) return _circleSprite;
            const int size = 128;
            _circle = New(size, size, TextureWrapMode.Clamp, FilterMode.Bilinear);
            var px = new Color[size * size];
            for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
            {
                float d = Vector2.Distance(new Vector2(x + 0.5f, y + 0.5f), new Vector2(size * 0.5f, size * 0.5f));
                px[y * size + x] = new Color(1f, 1f, 1f, Mathf.Clamp01(size * 0.5f - d));
            }
            _circle.SetPixels(px);
            _circle.Apply();
            _circleSprite = Sprite.Create(_circle, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), 100f);
            return _circleSprite;
        }

        static Sprite _arrowSprite;

        /// <summary>A white arrow pointing right, for the wind gauge.</summary>
        public static Sprite ArrowSprite()
        {
            if (_arrowSprite != null) return _arrowSprite;
            const int size = 64;
            var t = New(size, size, TextureWrapMode.Clamp, FilterMode.Bilinear);
            var px = new Color[size * size];
            for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
            {
                float fx = (x + 0.5f) / size, fy = (y + 0.5f) / size - 0.5f;
                bool shaft = fx < 0.62f && Mathf.Abs(fy) < 0.09f && fx > 0.08f;
                bool head = fx >= 0.5f && fx < 0.94f && Mathf.Abs(fy) < (0.94f - fx) * 0.75f;
                px[y * size + x] = shaft || head ? Palette.White : Palette.Clear;
            }
            t.SetPixels(px);
            t.Apply();
            _arrowSprite = Sprite.Create(t, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), 100f);
            return _arrowSprite;
        }

        /// <summary>An LED advertising strip: chevrons in two colours.</summary>
        public static Texture2D Board(Color a, Color b)
        {
            const int w = 128, h = 16;
            var t = New(w, h, TextureWrapMode.Repeat, FilterMode.Bilinear);
            var px = new Color[w * h];
            for (int y = 0; y < h; y++)
            for (int x = 0; x < w; x++)
            {
                int v = (x + Mathf.Abs(y - h / 2)) % 32;
                bool stripe = v < 12;
                bool edge = y == 0 || y == h - 1;
                px[y * w + x] = edge ? Palette.White : stripe ? b : a;
            }
            t.SetPixels(px);
            t.Apply();
            return t;
        }

        /// <summary>One cell of goal netting: a thin white border. Mipmaps fade it to a light veil far away.</summary>
        public static Texture2D NetCell()
        {
            const int size = 32;
            var t = New(size, size, TextureWrapMode.Repeat, FilterMode.Trilinear);
            t.anisoLevel = 4;
            var px = new Color[size * size];
            for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
            {
                bool line = x < 2 || x >= size - 1 || y < 2 || y >= size - 1;
                px[y * size + x] = line ? Palette.White : Palette.Clear;
            }
            t.SetPixels(px);
            t.Apply(true);
            return t;
        }

        static Texture2D New(int w, int h, TextureWrapMode wrap, FilterMode filter)
        {
            return new Texture2D(w, h, TextureFormat.RGBA32, filter != FilterMode.Point) { wrapMode = wrap, filterMode = filter };
        }
    }

    /// <summary>
    /// A tiny colour atlas so a whole stand and its crowd, lit, share one material: each box's UVs
    /// point at its colour's texel. Call Bake() after all geometry is built.
    /// </summary>
    public sealed class Swatches
    {
        const int Size = 64;
        readonly List<Color> _colors = new List<Color>();
        readonly Texture2D _tex = new Texture2D(Size, 1, TextureFormat.RGBA32, false) { filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Clamp, name = "Swatches" };

        /// <summary>The atlas texture; its pixels are filled by Bake().</summary>
        public Texture2D Texture => _tex;

        public Vector2 UV(Color c)
        {
            int i = _colors.IndexOf(c);
            if (i < 0)
            {
                i = _colors.Count < Size ? _colors.Count : Size - 1;
                if (_colors.Count < Size) _colors.Add(c);
            }
            return new Vector2((i + 0.5f) / Size, 0.5f);
        }

        public Texture2D Bake()
        {
            var px = new Color[Size];
            for (int i = 0; i < Size; i++) px[i] = i < _colors.Count ? _colors[i] : Palette.White;
            _tex.SetPixels(px);
            _tex.Apply();
            return _tex;
        }
    }
}
