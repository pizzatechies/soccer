using System.Collections.Generic;
using TopCorner.Core;
using UnityEngine;

namespace TopCorner.Game
{
    /// <summary>Paints each ball design into a texture for Unity's sphere (longitude by latitude).</summary>
    public static class BallSkins
    {
        const int W = 256, H = 128;
        static readonly Dictionary<string, Texture2D> _cache = new Dictionary<string, Texture2D>();
        static Vector3[] _pentagons;
        static Vector3[] _hexagons;

        public static Texture2D Texture(BallSkin skin)
        {
            if (skin == null) skin = BallCatalog.Get(BallCatalog.DefaultId);
            if (_cache.TryGetValue(skin.Id, out Texture2D t) && t != null) return t;

            Color a = Palette.Hex(skin.Primary);
            Color b = Palette.Hex(skin.Secondary);
            t = new Texture2D(W, H, TextureFormat.RGBA32, true) { wrapMode = TextureWrapMode.Repeat, filterMode = FilterMode.Trilinear, anisoLevel = 2, name = "Ball " + skin.Id };
            var px = new Color[W * H];
            var rng = new System.Random(StableHash(skin.Id));
            Vector3[] spots = RandomDirs(rng, 26);
            for (int y = 0; y < H; y++)
            for (int x = 0; x < W; x++)
            {
                float lon = (x + 0.5f) / W * Mathf.PI * 2f;
                float lat = ((y + 0.5f) / H - 0.5f) * Mathf.PI;
                var d = new Vector3(Mathf.Cos(lat) * Mathf.Cos(lon), Mathf.Sin(lat), Mathf.Cos(lat) * Mathf.Sin(lon));
                px[y * W + x] = Paint(skin.Pattern, d, lon, lat, a, b, spots);
            }
            t.SetPixels(px);
            t.Apply(true);
            _cache[skin.Id] = t;
            return t;
        }

        static Color Paint(BallPattern pattern, Vector3 d, float lon, float lat, Color a, Color b, Vector3[] spots)
        {
            switch (pattern)
            {
                case BallPattern.Stripes:
                {
                    float band = Mathf.Sin(lat * 7f + Mathf.Sin(lon * 2f) * 0.6f);
                    float seam = Mathf.Abs(band) < 0.12f ? 0.75f : 1f;
                    return (band > 0f ? a : b) * seam;
                }
                case BallPattern.Spots:
                {
                    float best = -1f;
                    foreach (Vector3 s in spots) best = Mathf.Max(best, Vector3.Dot(d, s));
                    return best > 0.93f ? b : a;
                }
                case BallPattern.Swirl:
                {
                    float s = Mathf.Sin(lon * 3f + lat * 6f);
                    return Color.Lerp(a, b, Mathf.SmoothStep(0f, 1f, s * 0.5f + 0.5f));
                }
                default:
                    return Panels(d, a, b);
            }
        }

        /// <summary>A real football: 12 pentagons and 20 hexagons with dark seams.</summary>
        static Color Panels(Vector3 d, Color primary, Color secondary)
        {
            if (_pentagons == null) BuildPanels();
            // Angular distance to each panel centre; pentagons are smaller than hexagons, so their
            // distances are padded to put each seam where it sits on a real ball.
            const float Pad = 0.0387f;
            float best = 10f, second = 10f;
            bool pent = false;
            foreach (Vector3 c in _pentagons) Consider(Angle(d, c) + Pad, true, ref best, ref second, ref pent);
            foreach (Vector3 c in _hexagons) Consider(Angle(d, c) - Pad, false, ref best, ref second, ref pent);
            Color fill = pent ? secondary : primary;
            return second - best < 0.035f ? Color.Lerp(fill, Palette.Shadow, 0.55f) : fill;
        }

        static float Angle(Vector3 a, Vector3 b)
        {
            return Mathf.Acos(Mathf.Clamp(Vector3.Dot(a, b), -1f, 1f));
        }

        static void Consider(float distance, bool isPent, ref float best, ref float second, ref bool pent)
        {
            if (distance < best)
            {
                second = best;
                best = distance;
                pent = isPent;
            }
            else if (distance < second)
            {
                second = distance;
            }
        }

        static void BuildPanels()
        {
            float g = (1f + Mathf.Sqrt(5f)) * 0.5f;
            var ico = new List<Vector3>();
            foreach (float s1 in new[] { -1f, 1f })
            foreach (float s2 in new[] { -1f, 1f })
            {
                ico.Add(new Vector3(0f, s1, s2 * g).normalized);
                ico.Add(new Vector3(s1, s2 * g, 0f).normalized);
                ico.Add(new Vector3(s2 * g, 0f, s1).normalized);
            }
            _pentagons = ico.ToArray();

            // Hexagon centres: the centres of the icosahedron's 20 faces (triples of mutual neighbours).
            float edge = float.MaxValue;
            for (int i = 0; i < ico.Count; i++)
            for (int j = i + 1; j < ico.Count; j++)
                edge = Mathf.Min(edge, (ico[i] - ico[j]).magnitude);
            var hex = new List<Vector3>();
            for (int i = 0; i < ico.Count; i++)
            for (int j = i + 1; j < ico.Count; j++)
            for (int k = j + 1; k < ico.Count; k++)
            {
                if ((ico[i] - ico[j]).magnitude > edge * 1.01f) continue;
                if ((ico[j] - ico[k]).magnitude > edge * 1.01f) continue;
                if ((ico[i] - ico[k]).magnitude > edge * 1.01f) continue;
                hex.Add((ico[i] + ico[j] + ico[k]).normalized);
            }
            _hexagons = hex.ToArray();
        }

        static int StableHash(string s)
        {
            unchecked
            {
                int h = 23;
                foreach (char c in s) h = h * 31 + c;
                return h;
            }
        }

        static Vector3[] RandomDirs(System.Random rng, int n)
        {
            var dirs = new Vector3[n];
            for (int i = 0; i < n; i++)
            {
                float z = (float)rng.NextDouble() * 2f - 1f;
                float a = (float)rng.NextDouble() * Mathf.PI * 2f;
                float r = Mathf.Sqrt(1f - z * z);
                dirs[i] = new Vector3(r * Mathf.Cos(a), z, r * Mathf.Sin(a));
            }
            return dirs;
        }
    }
}
