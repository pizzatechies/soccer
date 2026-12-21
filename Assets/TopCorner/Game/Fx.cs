using UnityEngine;
using UnityEngine.Rendering;

namespace TopCorner.Game
{
    /// <summary>
    /// Particle bursts made in code: confetti, dust, sparks, colour bursts and fire embers.
    /// Each kind is one always-running particle system with emission off; effects call Emit.
    /// </summary>
    public sealed class Fx : MonoBehaviour
    {
        static Fx _instance;
        ParticleSystem _confetti, _dust, _sparks, _burst, _embers;
        static readonly Color[] ConfettiColors =
        {
            Palette.Accent, Palette.Home, Palette.White, Palette.Good, Palette.Fire, Palette.Hex("#4C7DFF"), Palette.Hex("#FF7AC8"),
        };

        public static Fx Create(Transform parent)
        {
            var go = new GameObject("Effects");
            go.transform.SetParent(parent, false);
            Fx fx = go.AddComponent<Fx>();
            _instance = fx;
            fx.Build();
            return fx;
        }

        void OnDestroy()
        {
            if (_instance == this) _instance = null;
        }

        void Build()
        {
            Mesh quad = QuadMesh();
            _confetti = MakeSystem("Confetti", Mats.Unlit(Color.white), 600, gravity: 0.55f);
            var cr = _confetti.GetComponent<ParticleSystemRenderer>();
            cr.renderMode = ParticleSystemRenderMode.Mesh;
            cr.mesh = quad;
            cr.alignment = ParticleSystemRenderSpace.World;
            var limit = _confetti.limitVelocityOverLifetime;
            limit.enabled = true;
            limit.limit = 2.2f;
            limit.dampen = 0.08f;
            var rot = _confetti.rotationOverLifetime;
            rot.enabled = true;
            rot.separateAxes = true;
            rot.x = new ParticleSystem.MinMaxCurve(-8f, 8f);
            rot.y = new ParticleSystem.MinMaxCurve(-6f, 6f);
            rot.z = new ParticleSystem.MinMaxCurve(-4f, 4f);
            var main = _confetti.main;
            main.startRotation3D = true;

            _dust = MakeSystem("Dust", Mats.UnlitTextured(Tex.SoftDot(), Color.white), 200, gravity: -0.05f);
            Grow(_dust, 0.6f, 1.8f);
            Fade(_dust);

            _sparks = MakeSystem("Sparks", Mats.UnlitTextured(Tex.SoftDot(), Palette.Glow(Color.white, 3.5f)), 200, gravity: 1.2f);
            var sr = _sparks.GetComponent<ParticleSystemRenderer>();
            sr.renderMode = ParticleSystemRenderMode.Stretch;
            sr.velocityScale = 0.035f;
            sr.lengthScale = 1f;
            Fade(_sparks);

            _burst = MakeSystem("Burst", Mats.UnlitTextured(Tex.SoftDot(), Palette.Glow(Color.white, 2.6f)), 300, gravity: 0f);
            Grow(_burst, 1f, 0.2f);
            Fade(_burst);

            _embers = MakeSystem("Embers", Mats.UnlitTextured(Tex.SoftDot(), Palette.Glow(Color.white, 3f)), 400, gravity: -0.3f);
            Grow(_embers, 1f, 0.1f);
            Fade(_embers);
        }

        ParticleSystem MakeSystem(string name, Material material, int max, float gravity)
        {
            var go = new GameObject(name);
            go.transform.SetParent(transform, false);
            var ps = go.AddComponent<ParticleSystem>();
            var main = ps.main;
            main.loop = true;
            main.playOnAwake = true;
            main.maxParticles = max;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.gravityModifier = gravity;
            main.startSpeed = 0f;
            main.startLifetime = 1f;
            main.scalingMode = ParticleSystemScalingMode.Hierarchy;
            var emission = ps.emission;
            emission.enabled = false;
            var shape = ps.shape;
            shape.enabled = false;
            var r = go.GetComponent<ParticleSystemRenderer>();
            r.sharedMaterial = material;
            r.shadowCastingMode = ShadowCastingMode.Off;
            r.receiveShadows = false;
            ps.Play();
            return ps;
        }

        static void Grow(ParticleSystem ps, float from, float to)
        {
            var size = ps.sizeOverLifetime;
            size.enabled = true;
            size.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Linear(0f, from, 1f, to));
        }

        static void Fade(ParticleSystem ps)
        {
            var col = ps.colorOverLifetime;
            col.enabled = true;
            var g = new Gradient();
            g.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                      new[] { new GradientAlphaKey(1f, 0f), new GradientAlphaKey(0.8f, 0.5f), new GradientAlphaKey(0f, 1f) });
            col.color = g;
        }

        static Mesh QuadMesh()
        {
            var mb = new MeshBuilder();
            mb.Quad(new Vector3(-0.5f, -0.3f, 0f), new Vector3(0.5f, -0.3f, 0f), new Vector3(0.5f, 0.3f, 0f), new Vector3(-0.5f, 0.3f, 0f), Vector3.back, Color.white, Vector2.zero);
            return mb.ToMesh("Confetti");
        }

        static float R(float a, float b) => Random.Range(a, b);

        /// <summary>Confetti showering over the goal. amount 1 = a normal goal.</summary>
        public static void Confetti(Vector3 center, float amount = 1f)
        {
            if (_instance == null) return;
            int n = Mathf.RoundToInt(110 * Mathf.Clamp(amount, 0.3f, 3f));
            var p = new ParticleSystem.EmitParams();
            for (int i = 0; i < n; i++)
            {
                p.position = center + new Vector3(R(-4.5f, 4.5f), R(2.2f, 3.4f), R(-0.5f, 1.5f));
                p.velocity = new Vector3(R(-3f, 3f), R(3f, 9f), R(-4f, 1f));
                p.startSize = R(0.1f, 0.18f);
                p.startLifetime = R(2.2f, 3.4f);
                p.startColor = ConfettiColors[Random.Range(0, ConfettiColors.Length)];
                p.rotation3D = new Vector3(R(0f, 360f), R(0f, 360f), R(0f, 360f));
                _instance._confetti.Emit(p, 1);
            }
        }

        /// <summary>A puff of grass and dust.</summary>
        public static void Dust(Vector3 at, float amount = 1f)
        {
            if (_instance == null) return;
            int n = Mathf.RoundToInt(14 * Mathf.Clamp(amount, 0.2f, 3f));
            var p = new ParticleSystem.EmitParams();
            Color tint = Color.Lerp(Palette.PitchLight, Palette.Chalk, 0.45f);
            for (int i = 0; i < n; i++)
            {
                p.position = at + new Vector3(R(-0.1f, 0.1f), R(0f, 0.05f), R(-0.1f, 0.1f));
                p.velocity = new Vector3(R(-1.2f, 1.2f), R(0.3f, 1.4f), R(-1.2f, 1.2f));
                p.startSize = R(0.12f, 0.28f);
                p.startLifetime = R(0.45f, 0.8f);
                p.startColor = Palette.WithAlpha(tint, R(0.35f, 0.6f));
                _instance._dust.Emit(p, 1);
            }
        }

        /// <summary>Bright sparks off the woodwork.</summary>
        public static void Sparks(Vector3 at)
        {
            if (_instance == null) return;
            var p = new ParticleSystem.EmitParams();
            for (int i = 0; i < 30; i++)
            {
                p.position = at;
                p.velocity = Random.onUnitSphere * R(3f, 9f);
                p.startSize = R(0.04f, 0.08f);
                p.startLifetime = R(0.25f, 0.5f);
                p.startColor = Color.Lerp(Palette.FireCore, Palette.White, R(0f, 1f));
                _instance._sparks.Emit(p, 1);
            }
        }

        /// <summary>A flat ring of light facing the shooter (targets, goals).</summary>
        public static void Burst(Vector3 at, Color color, float radius = 1f)
        {
            if (_instance == null) return;
            var p = new ParticleSystem.EmitParams();
            const int n = 36;
            for (int i = 0; i < n; i++)
            {
                float a = i / (float)n * Mathf.PI * 2f;
                var dir = new Vector3(Mathf.Cos(a), Mathf.Sin(a), 0f);
                p.position = at + dir * 0.1f;
                p.velocity = dir * R(4f, 6f) * radius;
                p.startSize = R(0.18f, 0.3f) * radius;
                p.startLifetime = R(0.35f, 0.5f);
                p.startColor = color;
                _instance._burst.Emit(p, 1);
            }
        }

        /// <summary>A couple of embers trailing a ball that's on fire.</summary>
        public static void Embers(Vector3 at, Vector3 velocity)
        {
            if (_instance == null) return;
            var p = new ParticleSystem.EmitParams();
            for (int i = 0; i < 2; i++)
            {
                p.position = at + Random.insideUnitSphere * 0.1f;
                p.velocity = velocity * 0.1f + Random.insideUnitSphere * 0.6f + Vector3.up * 0.4f;
                p.startSize = R(0.07f, 0.16f);
                p.startLifetime = R(0.2f, 0.45f);
                p.startColor = Color.Lerp(Palette.Fire, Palette.FireCore, R(0f, 1f));
                _instance._embers.Emit(p, 1);
            }
        }
    }
}
