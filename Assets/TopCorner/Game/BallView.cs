using TopCorner.Core;
using UnityEngine;
using UnityEngine.Rendering;

namespace TopCorner.Game
{
    /// <summary>The ball: skin, spin, a trail, and a burning trail while the run is on fire.</summary>
    public sealed class BallView : MonoBehaviour
    {
        Transform _mesh;
        Renderer _renderer;
        TrailRenderer _trail;
        Transform _halo;
        Material _haloMat;
        BallSkin _skin;
        readonly System.Collections.Generic.Dictionary<string, Material> _skinMats = new System.Collections.Generic.Dictionary<string, Material>();
        Vector3 _lastPos;
        bool _onFire;

        public Vector3 Position => transform.position;

        public static BallView Create(Transform parent)
        {
            var go = new GameObject("Ball");
            go.transform.SetParent(parent, false);
            BallView b = go.AddComponent<BallView>();
            b.Build();
            return b;
        }

        void Build()
        {
            float d = Pitch.BallRadius * 2f;
            _mesh = Prim.Make(PrimitiveType.Sphere, "Ball mesh", transform, Vector3.zero, new Vector3(d, d, d), Mats.Lit(Palette.White));
            _renderer = _mesh.GetComponent<Renderer>();

            _trail = gameObject.AddComponent<TrailRenderer>();
            _trail.time = 0.3f;
            _trail.minVertexDistance = 0.15f;
            _trail.widthMultiplier = 0.17f;
            _trail.widthCurve = AnimationCurve.EaseInOut(0f, 1f, 1f, 0f);
            _trail.sharedMaterial = Mats.Unlit(Color.white);
            _trail.shadowCastingMode = ShadowCastingMode.Off;
            _trail.receiveShadows = false;
            _trail.emitting = false;

            _haloMat = Mats.UnlitTextured(Tex.SoftDot(), Palette.Clear);
            var quad = new MeshBuilder();
            quad.Quad(new Vector3(-1f, -1f, 0f), new Vector3(1f, -1f, 0f), new Vector3(1f, 1f, 0f), new Vector3(-1f, 1f, 0f), Vector3.back, Color.white,
                new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(1f, 1f), new Vector2(0f, 1f));
            _halo = Prim.MeshObject("Halo", transform, quad.ToMesh("Halo"), _haloMat).transform;
            _halo.localScale = Vector3.one * 0.45f;
            SetSkin(BallCatalog.Get(BallCatalog.DefaultId));
        }

        public void SetSkin(BallSkin skin)
        {
            _skin = skin ?? BallCatalog.Get(BallCatalog.DefaultId);
            Texture2D tex = BallSkins.Texture(_skin);
            // Glowing balls are drawn unlit and brighter than white so the bloom catches them.
            if (!_skinMats.TryGetValue(_skin.Id, out Material m) || m == null)
            {
                m = _skin.Glow ? Mats.UnlitTextured(tex, Palette.Glow(Color.white, 1.7f)) : Mats.LitTextured(tex, Color.white, 0.45f);
                _skinMats[_skin.Id] = m;
            }
            _renderer.sharedMaterial = m;
            _haloMat.color = _skin.Glow ? Palette.Glow(Palette.WithAlpha(Palette.Hex(_skin.Secondary), 0.55f), 2f) : Palette.Clear;
            _halo.gameObject.SetActive(_skin.Glow);
            RefreshTrail();
        }

        public void SetOnFire(bool onFire)
        {
            _onFire = onFire;
            RefreshTrail();
        }

        void RefreshTrail()
        {
            // Trail vertex colours are 8-bit, so the glow (brighter than white) comes from the material.
            Color head, tail;
            bool glowing = _onFire || (_skin != null && _skin.Glow);
            _trail.sharedMaterial = glowing ? Mats.Unlit(Palette.Glow(Color.white, 2.6f)) : Mats.Unlit(Color.white);
            if (_onFire)
            {
                head = Palette.FireCore;
                tail = Palette.WithAlpha(Palette.Fire, 0f);
                _trail.time = 0.45f;
                _trail.widthMultiplier = 0.32f;
            }
            else if (_skin != null && _skin.Glow)
            {
                Color c = Palette.Hex(_skin.Secondary);
                head = Palette.WithAlpha(c, 0.9f);
                tail = Palette.WithAlpha(c, 0f);
                _trail.time = 0.35f;
                _trail.widthMultiplier = 0.2f;
            }
            else
            {
                head = Palette.WithAlpha(Palette.White, 0.55f);
                tail = Palette.WithAlpha(Palette.White, 0f);
                _trail.time = 0.28f;
                _trail.widthMultiplier = 0.17f;
            }
            _trail.startColor = head;
            _trail.endColor = tail;
        }

        /// <summary>Puts the ball at rest on a spot, clearing its trail.</summary>
        public void Place(Vector3 position)
        {
            transform.position = position;
            _lastPos = position;
            _trail.emitting = false;
            _trail.Clear();
        }

        public void SetTrail(bool on)
        {
            _trail.emitting = on;
        }

        /// <summary>Moves the ball to the simulated state and spins it to match.</summary>
        public void Sync(BallState s, float dt)
        {
            Vector3 p = s.Position.ToUnity();
            Vector3 v = s.Velocity.ToUnity();
            Vector3 spin = s.Spin.ToUnity();
            transform.position = p;
            if (dt > 0f)
            {
                bool rolling = p.y <= Pitch.BallRadius + 0.01f;
                Vector3 flat = new Vector3(v.x, 0f, v.z);
                Vector3 rollAxis = Vector3.Cross(Vector3.up, flat);
                float rollRate = flat.magnitude / Pitch.BallRadius * (rolling ? 1f : 0.25f);
                if (rollAxis.sqrMagnitude > 1e-6f) _mesh.Rotate(rollAxis.normalized, rollRate * Mathf.Rad2Deg * dt, Space.World);
                if (spin.sqrMagnitude > 1e-4f) _mesh.Rotate(spin.normalized, spin.magnitude * Mathf.Rad2Deg * dt, Space.World);
            }
            _lastPos = p;
        }

        void LateUpdate()
        {
            Camera cam = Camera.main;
            if (cam != null && _halo.gameObject.activeSelf)
            {
                _halo.rotation = cam.transform.rotation;
                float pulse = 1f + 0.08f * Mathf.Sin(Time.unscaledTime * 6f);
                _halo.localScale = Vector3.one * 0.45f * pulse;
            }
        }
    }
}
