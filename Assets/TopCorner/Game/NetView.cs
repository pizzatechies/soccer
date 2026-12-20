using System.Collections.Generic;
using TopCorner.Core;
using UnityEngine;
using UnityEngine.Rendering;

namespace TopCorner.Game
{
    /// <summary>
    /// The goal net: four panels (back, sides, roof) whose nodes ripple like a drum skin when the
    /// ball hits. Edges are tied to the frame. Matches the simulator's net box exactly.
    /// </summary>
    public sealed class NetView : MonoBehaviour
    {
        const float Cell = 0.25f;      // node spacing for the ripple
        const float Tile = 0.12f;      // size of one net mesh hole
        const float WaveSpeed2 = 30f;  // (m/s)^2
        const float Spring = 45f;
        const float Damping = 3.2f;
        const float Step = 1f / 120f;

        sealed class Panel
        {
            public int Nu, Nv, First;
            public Vector3 Origin, Du, Dv, Normal;
            public float[] Disp, Vel;
        }

        readonly List<Panel> _panels = new List<Panel>();
        Mesh _mesh;
        Vector3[] _verts;
        float _acc;
        bool _awake;

        public static NetView Build(Transform parent)
        {
            var go = new GameObject("Net");
            go.transform.SetParent(parent, false);
            NetView net = go.AddComponent<NetView>();
            net.Create();
            return net;
        }

        void Create()
        {
            float px = Pitch.GoalHalfWidth + Pitch.PostRadius;
            float bar = Pitch.GoalHeight + Pitch.PostRadius;
            float front = Pitch.PostRadius;
            float back = Pitch.NetDepth;

            AddPanel(new Vector3(-px, 0f, back), new Vector3(2f * px, 0f, 0f), new Vector3(0f, bar, 0f), Vector3.forward);
            AddPanel(new Vector3(-px, 0f, front), new Vector3(0f, 0f, back - front), new Vector3(0f, bar, 0f), Vector3.left);
            AddPanel(new Vector3(px, 0f, front), new Vector3(0f, 0f, back - front), new Vector3(0f, bar, 0f), Vector3.right);
            AddPanel(new Vector3(-px, bar, front), new Vector3(2f * px, 0f, 0f), new Vector3(0f, 0f, back - front), Vector3.up);

            var verts = new List<Vector3>();
            var uvs = new List<Vector2>();
            var normals = new List<Vector3>();
            var tris = new List<int>();
            foreach (Panel p in _panels)
            {
                p.First = verts.Count;
                float lu = p.Du.magnitude * (p.Nu - 1), lv = p.Dv.magnitude * (p.Nv - 1);
                for (int j = 0; j < p.Nv; j++)
                for (int i = 0; i < p.Nu; i++)
                {
                    verts.Add(p.Origin + p.Du * i + p.Dv * j);
                    normals.Add(p.Normal);
                    uvs.Add(new Vector2(i / (float)(p.Nu - 1) * lu / Tile, j / (float)(p.Nv - 1) * lv / Tile));
                }
                for (int j = 0; j < p.Nv - 1; j++)
                for (int i = 0; i < p.Nu - 1; i++)
                {
                    int a = p.First + j * p.Nu + i;
                    tris.Add(a); tris.Add(a + p.Nu); tris.Add(a + 1);
                    tris.Add(a + 1); tris.Add(a + p.Nu); tris.Add(a + p.Nu + 1);
                }
            }

            _verts = verts.ToArray();
            _mesh = new Mesh { name = "Net" };
            _mesh.MarkDynamic();
            _mesh.SetVertices(_verts);
            _mesh.SetNormals(normals);
            _mesh.SetUVs(0, uvs);
            _mesh.SetTriangles(tris, 0);
            _mesh.bounds = new Bounds(new Vector3(0f, bar * 0.5f, back * 0.5f), new Vector3(px * 2f + 2f, bar + 2f, back + 2f));

            gameObject.AddComponent<MeshFilter>().sharedMesh = _mesh;
            var r = gameObject.AddComponent<MeshRenderer>();
            r.sharedMaterial = Mats.UnlitTextured(Tex.NetCell(), Palette.Net);
            r.shadowCastingMode = ShadowCastingMode.Off;
            r.receiveShadows = false;
        }

        void AddPanel(Vector3 origin, Vector3 u, Vector3 v, Vector3 normal)
        {
            int nu = Mathf.Max(3, Mathf.RoundToInt(u.magnitude / Cell) + 1);
            int nv = Mathf.Max(3, Mathf.RoundToInt(v.magnitude / Cell) + 1);
            _panels.Add(new Panel
            {
                Nu = nu, Nv = nv, Origin = origin, Du = u / (nu - 1), Dv = v / (nv - 1), Normal = normal,
                Disp = new float[nu * nv], Vel = new float[nu * nv],
            });
        }

        /// <summary>Pushes the net outward around a world point. Strength is in metres per second.</summary>
        public void Punch(Vector3 worldPoint, float strength)
        {
            Vector3 local = transform.InverseTransformPoint(worldPoint);
            strength = Mathf.Clamp(strength, 0f, 6f);
            foreach (Panel p in _panels)
            {
                for (int j = 1; j < p.Nv - 1; j++)
                for (int i = 1; i < p.Nu - 1; i++)
                {
                    Vector3 rest = p.Origin + p.Du * i + p.Dv * j;
                    float d2 = (rest - local).sqrMagnitude;
                    if (d2 > 1.5f) continue;
                    p.Vel[j * p.Nu + i] += strength * Mathf.Exp(-d2 / 0.18f);
                }
            }
            _awake = true;
        }

        void Update()
        {
            if (!_awake) return;
            _acc += Mathf.Min(Time.deltaTime, 0.05f);
            float energy = 0f;
            while (_acc >= Step)
            {
                _acc -= Step;
                energy = 0f;
                foreach (Panel p in _panels) energy = Mathf.Max(energy, Simulate(p, Step));
            }

            foreach (Panel p in _panels)
            {
                for (int j = 0; j < p.Nv; j++)
                for (int i = 0; i < p.Nu; i++)
                {
                    int k = j * p.Nu + i;
                    _verts[p.First + k] = p.Origin + p.Du * i + p.Dv * j + p.Normal * p.Disp[k];
                }
            }
            _mesh.SetVertices(_verts);

            if (energy < 1e-4f)
            {
                foreach (Panel p in _panels)
                {
                    System.Array.Clear(p.Disp, 0, p.Disp.Length);
                    System.Array.Clear(p.Vel, 0, p.Vel.Length);
                }
                _awake = false;
            }
        }

        static float Simulate(Panel p, float h)
        {
            float hu2 = p.Du.sqrMagnitude, hv2 = p.Dv.sqrMagnitude;
            float energy = 0f;
            for (int j = 1; j < p.Nv - 1; j++)
            for (int i = 1; i < p.Nu - 1; i++)
            {
                int k = j * p.Nu + i;
                float d = p.Disp[k];
                float lap = (p.Disp[k - 1] + p.Disp[k + 1] - 2f * d) / hu2 + (p.Disp[k - p.Nu] + p.Disp[k + p.Nu] - 2f * d) / hv2;
                p.Vel[k] += (WaveSpeed2 * lap - Spring * d - Damping * p.Vel[k]) * h;
            }
            for (int j = 1; j < p.Nv - 1; j++)
            for (int i = 1; i < p.Nu - 1; i++)
            {
                int k = j * p.Nu + i;
                p.Disp[k] = Mathf.Clamp(p.Disp[k] + p.Vel[k] * h, -0.6f, 0.9f);
                energy = Mathf.Max(energy, p.Disp[k] * p.Disp[k] + p.Vel[k] * p.Vel[k] * 0.01f);
            }
            return energy;
        }
    }
}
