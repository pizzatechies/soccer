using TopCorner.Core;
using UnityEngine;
using UnityEngine.Rendering;

namespace TopCorner.Game
{
    /// <summary>While swiping: a glowing trail under the finger and a reticle where the ball is going.</summary>
    public sealed class AimView : MonoBehaviour
    {
        const float TrailDepth = 1.2f;
        LineRenderer _line;
        Transform _reticle;
        float _fade;
        bool _live;

        public static AimView Create(Transform parent)
        {
            var go = new GameObject("Aim");
            go.transform.SetParent(parent, false);
            AimView a = go.AddComponent<AimView>();
            a.Build();
            return a;
        }

        void Build()
        {
            _line = gameObject.AddComponent<LineRenderer>();
            _line.useWorldSpace = true;
            _line.positionCount = 0;
            _line.widthMultiplier = 0.018f;
            _line.widthCurve = AnimationCurve.Linear(0f, 0.3f, 1f, 1f);
            _line.numCapVertices = 4;
            _line.numCornerVertices = 2;
            _line.sharedMaterial = Mats.Unlit(Palette.Glow(Color.white, 1.8f));
            _line.startColor = Palette.WithAlpha(Palette.Accent, 0.1f);
            _line.endColor = Palette.WithAlpha(Palette.Accent, 0.95f);
            _line.shadowCastingMode = ShadowCastingMode.Off;
            _line.receiveShadows = false;

            _reticle = new GameObject("Reticle").transform;
            _reticle.SetParent(transform, false);
            Material m = Mats.UnlitTextured(null, Palette.Glow(Color.white, 2.2f));
            Prim.MeshObject("Ring", _reticle, Prim.Ring(0.78f, 1f, 40, Color.white, Color.white), m);
            Prim.MeshObject("Dot", _reticle, Prim.Ring(0f, 0.22f, 20, Color.white, Color.white), m);
            _reticle.gameObject.SetActive(false);
        }

        /// <summary>Draws the swipe so far and the aim it would give.</summary>
        public void Draw(System.Collections.Generic.IReadOnlyList<SwipeSample> samples, CameraRig rig)
        {
            Camera cam = rig.Camera;
            if (samples == null || samples.Count == 0 || cam == null)
            {
                Release();
                return;
            }
            _fade = 1f;
            _live = true;
            int n = samples.Count;
            int start = Mathf.Max(0, n - 48);
            _line.positionCount = n - start;
            for (int i = start; i < n; i++)
            {
                Vector2 s = samples[i].Position.ToUnity();
                _line.SetPosition(i - start, cam.ScreenToWorldPoint(new Vector3(s.x, s.y, TrailDepth)));
            }
            _line.startColor = Palette.WithAlpha(Palette.Accent, 0.1f);
            _line.endColor = Palette.WithAlpha(Palette.Accent, 0.95f);

            Vector2 last = samples[n - 1].Position.ToUnity();
            Vector2 first = samples[0].Position.ToUnity();
            bool upward = (last - first).y > Screen.height * 0.03f;
            _reticle.gameObject.SetActive(upward);
            if (upward)
            {
                Vector3 aim = rig.AimPoint(last);
                _reticle.position = aim + new Vector3(0f, 0f, -0.05f);
                _reticle.localScale = Vector3.one * (0.26f + 0.03f * Mathf.Sin(Time.unscaledTime * 14f));
            }
        }

        /// <summary>The finger lifted: let the trail fade.</summary>
        public void Release()
        {
            _live = false;
            _reticle.gameObject.SetActive(false);
        }

        void Update()
        {
            if (_live || _fade <= 0f || _line.positionCount == 0) return;
            _fade -= Time.unscaledDeltaTime * 4f;
            if (_fade <= 0f)
            {
                _line.positionCount = 0;
                return;
            }
            _line.startColor = Palette.WithAlpha(Palette.Accent, 0.1f * _fade);
            _line.endColor = Palette.WithAlpha(Palette.Accent, 0.95f * _fade);
        }
    }
}
