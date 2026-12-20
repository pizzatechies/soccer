using System.Collections.Generic;
using TopCorner.Core;
using UnityEngine;

namespace TopCorner.Game
{
    /// <summary>Glowing bonus rings hanging in the goal mouth. They pulse, and burst when hit.</summary>
    public sealed class TargetView : MonoBehaviour
    {
        sealed class Ring
        {
            public Transform Root;
            public float Radius;
            public float Burst = -1f;
        }

        readonly List<Ring> _rings = new List<Ring>();
        Mesh _ringMesh;
        Mesh _discMesh;
        Material _ringMat;
        Material _discMat;
        int _count;

        public static TargetView Create(Transform parent)
        {
            var go = new GameObject("Targets");
            go.transform.SetParent(parent, false);
            TargetView t = go.AddComponent<TargetView>();
            t._ringMesh = Prim.Ring(0.84f, 1f, 48, Color.white, Color.white);
            t._discMesh = Prim.Ring(0f, 0.84f, 48, Palette.WithAlpha(Color.white, 0.32f), Palette.WithAlpha(Color.white, 0.08f));
            t._ringMat = Mats.UnlitTextured(null, Palette.Glow(Palette.Accent, 2.8f));
            t._discMat = Mats.UnlitTextured(null, Palette.Glow(Palette.Accent, 1.4f));
            return t;
        }

        public void Show(IReadOnlyList<Target> targets)
        {
            _count = targets?.Count ?? 0;
            while (_rings.Count < _count)
            {
                var root = new GameObject("Target").transform;
                root.SetParent(transform, false);
                Prim.MeshObject("Ring", root, _ringMesh, _ringMat);
                Prim.MeshObject("Disc", root, _discMesh, _discMat);
                _rings.Add(new Ring { Root = root });
            }
            for (int i = 0; i < _rings.Count; i++)
            {
                Ring r = _rings[i];
                bool on = i < _count;
                r.Root.gameObject.SetActive(on);
                r.Burst = -1f;
                if (!on) continue;
                r.Radius = targets[i].Radius;
                r.Root.localPosition = new Vector3(targets[i].X, targets[i].Y, -0.03f);
                r.Root.localScale = Vector3.one * r.Radius;
            }
        }

        public void Hide()
        {
            Show(null);
        }

        /// <summary>The target at index was hit: it expands and fades.</summary>
        public void Hit(int index)
        {
            if (index < 0 || index >= _count) return;
            _rings[index].Burst = 0f;
        }

        public Vector3 WorldCenter(int index)
        {
            return index >= 0 && index < _count ? _rings[index].Root.position : Vector3.zero;
        }

        void Update()
        {
            float t = Time.unscaledTime;
            for (int i = 0; i < _count; i++)
            {
                Ring r = _rings[i];
                if (r.Burst >= 0f)
                {
                    r.Burst += Time.unscaledDeltaTime;
                    float k = r.Burst / 0.45f;
                    r.Root.localScale = Vector3.one * r.Radius * (1f + k * 1.6f);
                    if (k >= 1f) r.Root.gameObject.SetActive(false);
                    continue;
                }
                float pulse = 1f + 0.07f * Mathf.Sin(t * 5f + i * 1.7f);
                r.Root.localScale = Vector3.one * r.Radius * pulse;
            }
        }
    }
}
