using UnityEngine;
using UnityEngine.Rendering;

namespace TopCorner.Game
{
    /// <summary>Unity's built-in shapes without their colliders: the chunky toy look of the players.</summary>
    public static class Prim
    {
        public static Transform Make(PrimitiveType type, string name, Transform parent, Vector3 localPos, Vector3 localScale, Material material, bool shadows = true)
        {
            GameObject go = GameObject.CreatePrimitive(type);
            go.name = name;
            Collider col = go.GetComponent<Collider>();
            if (col != null) Object.Destroy(col);
            Transform t = go.transform;
            t.SetParent(parent, false);
            t.localPosition = localPos;
            t.localScale = localScale;
            Renderer r = go.GetComponent<Renderer>();
            r.sharedMaterial = material;
            r.shadowCastingMode = shadows ? ShadowCastingMode.On : ShadowCastingMode.Off;
            return t;
        }

        /// <summary>Stretches a capsule between two points in its parent's space.</summary>
        public static void Limb(Transform capsule, Vector3 a, Vector3 b, float thickness)
        {
            Vector3 d = b - a;
            float len = d.magnitude;
            capsule.localPosition = (a + b) * 0.5f;
            capsule.localRotation = len > 1e-4f ? Quaternion.FromToRotation(Vector3.up, d / len) : Quaternion.identity;
            capsule.localScale = new Vector3(thickness, (len + thickness) * 0.5f, thickness);
        }

        /// <summary>A flat ring (or disc when inner is 0) in the XY plane, for unlit glowing markers.</summary>
        public static Mesh Ring(float inner, float outer, int segments, Color innerColor, Color outerColor)
        {
            var mb = new MeshBuilder();
            for (int i = 0; i < segments; i++)
            {
                float a0 = i / (float)segments * Mathf.PI * 2f;
                float a1 = (i + 1) / (float)segments * Mathf.PI * 2f;
                var d0 = new Vector3(Mathf.Cos(a0), Mathf.Sin(a0), 0f);
                var d1 = new Vector3(Mathf.Cos(a1), Mathf.Sin(a1), 0f);
                mb.TriColors(d0 * inner, d1 * inner, d1 * outer, Vector3.back, innerColor, innerColor, outerColor);
                mb.TriColors(d0 * inner, d1 * outer, d0 * outer, Vector3.back, innerColor, outerColor, outerColor);
            }
            return mb.ToMesh("Ring");
        }

        public static GameObject MeshObject(string name, Transform parent, Mesh mesh, Material material)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var r = go.AddComponent<MeshRenderer>();
            r.sharedMaterial = material;
            r.shadowCastingMode = ShadowCastingMode.Off;
            r.receiveShadows = false;
            return go;
        }
    }
}
