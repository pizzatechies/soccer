using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace TopCorner.Game
{
    /// <summary>
    /// Accumulates boxes, quads and cylinders into one mesh. Faces get their winding from the
    /// normal they are given, so callers never think about triangle order.
    /// </summary>
    public sealed class MeshBuilder
    {
        readonly List<Vector3> _v = new List<Vector3>();
        readonly List<Vector3> _n = new List<Vector3>();
        readonly List<Color> _c = new List<Color>();
        readonly List<Vector2> _uv = new List<Vector2>();
        readonly List<int> _t = new List<int>();

        public int VertexCount => _v.Count;

        /// <summary>A quad from four corners in order around its edge, facing along normal.</summary>
        public void Quad(Vector3 p0, Vector3 p1, Vector3 p2, Vector3 p3, Vector3 normal, Color color, Vector2 uv)
        {
            Quad(p0, p1, p2, p3, normal, color, uv, uv, uv, uv);
        }

        public void Quad(Vector3 p0, Vector3 p1, Vector3 p2, Vector3 p3, Vector3 normal, Color color,
                         Vector2 uv0, Vector2 uv1, Vector2 uv2, Vector2 uv3)
        {
            int i = _v.Count;
            _v.Add(p0); _v.Add(p1); _v.Add(p2); _v.Add(p3);
            for (int k = 0; k < 4; k++) { _n.Add(normal); _c.Add(color); }
            _uv.Add(uv0); _uv.Add(uv1); _uv.Add(uv2); _uv.Add(uv3);
            bool flip = Vector3.Dot(Vector3.Cross(p1 - p0, p2 - p0), normal) < 0f;
            if (flip)
            {
                _t.Add(i); _t.Add(i + 2); _t.Add(i + 1);
                _t.Add(i); _t.Add(i + 3); _t.Add(i + 2);
            }
            else
            {
                _t.Add(i); _t.Add(i + 1); _t.Add(i + 2);
                _t.Add(i); _t.Add(i + 2); _t.Add(i + 3);
            }
        }

        /// <summary>An oriented box. Skip faces nobody will see (bottoms, backs) to save vertices.</summary>
        public void Box(Vector3 center, Vector3 size, Quaternion rot, Color color, Vector2 uv, bool bottom = false, bool back = true)
        {
            Vector3 h = size * 0.5f;
            Vector3 x = rot * Vector3.right * h.x;
            Vector3 y = rot * Vector3.up * h.y;
            Vector3 z = rot * Vector3.forward * h.z;
            // +Y top, -Y bottom, +X, -X, -Z front (faces the pitch for stands built along +z), +Z back
            Face(center + y, x, z, (rot * Vector3.up), color, uv);
            if (bottom) Face(center - y, x, z, (rot * Vector3.down), color, uv);
            Face(center + x, y, z, (rot * Vector3.right), color, uv);
            Face(center - x, y, z, (rot * Vector3.left), color, uv);
            Face(center - z, x, y, (rot * Vector3.back), color, uv);
            if (back) Face(center + z, x, y, (rot * Vector3.forward), color, uv);
        }

        void Face(Vector3 c, Vector3 a, Vector3 b, Vector3 normal, Color color, Vector2 uv)
        {
            Quad(c - a - b, c + a - b, c + a + b, c - a + b, normal.normalized, color, uv);
        }

        /// <summary>A capped cylinder from a to b.</summary>
        public void Cylinder(Vector3 a, Vector3 b, float radius, int segments, Color color, Vector2 uv, bool caps = true)
        {
            Vector3 axis = (b - a).normalized;
            Vector3 p1 = Vector3.Cross(axis, Mathf.Abs(axis.y) < 0.9f ? Vector3.up : Vector3.right).normalized;
            Vector3 p2 = Vector3.Cross(axis, p1);
            for (int i = 0; i < segments; i++)
            {
                float t0 = i / (float)segments * Mathf.PI * 2f;
                float t1 = (i + 1) / (float)segments * Mathf.PI * 2f;
                Vector3 d0 = Mathf.Cos(t0) * p1 + Mathf.Sin(t0) * p2;
                Vector3 d1 = Mathf.Cos(t1) * p1 + Mathf.Sin(t1) * p2;
                Vector3 mid = (d0 + d1).normalized;
                Quad(a + d0 * radius, a + d1 * radius, b + d1 * radius, b + d0 * radius, mid, color, uv);
                if (caps)
                {
                    Tri(a, a + d1 * radius, a + d0 * radius, -axis, color, uv);
                    Tri(b, b + d0 * radius, b + d1 * radius, axis, color, uv);
                }
            }
        }

        public void Tri(Vector3 p0, Vector3 p1, Vector3 p2, Vector3 normal, Color color, Vector2 uv)
        {
            int i = _v.Count;
            _v.Add(p0); _v.Add(p1); _v.Add(p2);
            for (int k = 0; k < 3; k++) { _n.Add(normal); _c.Add(color); _uv.Add(uv); }
            bool flip = Vector3.Dot(Vector3.Cross(p1 - p0, p2 - p0), normal) < 0f;
            _t.Add(i);
            _t.Add(flip ? i + 2 : i + 1);
            _t.Add(flip ? i + 1 : i + 2);
        }

        /// <summary>A triangle with a colour per corner (for unlit vertex-coloured meshes such as the sky).</summary>
        public void TriColors(Vector3 p0, Vector3 p1, Vector3 p2, Vector3 normal, Color c0, Color c1, Color c2)
        {
            int i = _v.Count;
            _v.Add(p0); _v.Add(p1); _v.Add(p2);
            _c.Add(c0); _c.Add(c1); _c.Add(c2);
            for (int k = 0; k < 3; k++) { _n.Add(normal); _uv.Add(Vector2.zero); }
            bool flip = Vector3.Dot(Vector3.Cross(p1 - p0, p2 - p0), normal) < 0f;
            _t.Add(i);
            _t.Add(flip ? i + 2 : i + 1);
            _t.Add(flip ? i + 1 : i + 2);
        }

        public Mesh ToMesh(string name)
        {
            var mesh = new Mesh { name = name };
            if (_v.Count > 65000) mesh.indexFormat = IndexFormat.UInt32;
            mesh.SetVertices(_v);
            mesh.SetNormals(_n);
            // Vertex colours reach the unlit shader untouched; in a linear-space project they must be
            // converted here, or the sky and markers would render washed out.
            if (QualitySettings.activeColorSpace == ColorSpace.Linear)
            {
                var linear = new List<Color>(_c.Count);
                foreach (Color c in _c) linear.Add(c.linear);
                mesh.SetColors(linear);
            }
            else
            {
                mesh.SetColors(_c);
            }
            mesh.SetUVs(0, _uv);
            mesh.SetTriangles(_t, 0);
            mesh.RecalculateBounds();
            return mesh;
        }

        /// <summary>Makes a GameObject that renders the built mesh.</summary>
        public GameObject Spawn(string name, Transform parent, Material material, bool castShadows = true)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.AddComponent<MeshFilter>().sharedMesh = ToMesh(name);
            var r = go.AddComponent<MeshRenderer>();
            r.sharedMaterial = material;
            r.shadowCastingMode = castShadows ? ShadowCastingMode.On : ShadowCastingMode.Off;
            return go;
        }
    }
}
