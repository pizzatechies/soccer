using TopCorner.Core.Match;
using UnityEngine;

namespace TopCorner.Game
{
    /// <summary>
    /// The match's TV camera: on a gantry just in front of the +x stand's roof, looking across the
    /// pitch, sliding along the touchline with the ball. Screen right is +z, the way you attack. Also frames the goal replay
    /// from behind the net.
    /// </summary>
    public sealed class MatchCamera
    {
        const float Back = 4f;      // past the touchline, clear of the stand roof (front edge x = 42.6)
        const float Height = 15f;
        const float ViewWidth = 42f;
        const float MinZ = MatchField.FarGoalZ + 16f;
        const float MaxZ = -16f;

        Vector3 _focus;
        Vector3 _pos;
        Quaternion _rot = Quaternion.identity;
        float _fov = 35f;
        bool _snap = true;

        public void Snap() => _snap = true;

        /// <summary>The broadcast view following the ball (and leaning toward where it is going).</summary>
        public void Broadcast(Vector3 ball, Vector3 ballVel, float aspect, float dt, out Vector3 pos, out Quaternion rot, out float fov)
        {
            Vector3 lead = new Vector3(ballVel.x, 0f, ballVel.z) * 0.35f;
            Vector3 want = new Vector3(Mathf.Clamp(ball.x * 0.55f + lead.x, -14f, 14f), 0f, Mathf.Clamp(ball.z + lead.z, MinZ, MaxZ));
            float k = _snap ? 1f : 1f - Mathf.Exp(-2.6f * dt);
            _focus = Vector3.Lerp(_focus, want, k);

            pos = new Vector3(MatchField.HalfWidth + Back, Height, _focus.z);
            rot = Quaternion.LookRotation(new Vector3(_focus.x - 2f, 0f, _focus.z) - pos);
            float distance = (new Vector3(_focus.x, 0f, _focus.z) - pos).magnitude;
            fov = FovForWidth(ViewWidth, distance, aspect);
            Blend(ref pos, ref rot, ref fov, dt, 8f);
        }

        /// <summary>From behind the net at the given end, watching the ball fly in.</summary>
        public void Replay(int end, Vector3 ball, float aspect, float dt, out Vector3 pos, out Quaternion rot, out float fov)
        {
            System.Numerics.Vector3 local = MatchField.ToEnd(ball.ToNumerics(), end);
            Vector3 camLocal = new Vector3(Mathf.Clamp(local.X * 0.35f, -6f, 6f) + 2.5f, 4.2f, 9.5f);
            Vector3 lookLocal = new Vector3(local.X * 0.8f, Mathf.Clamp(local.Y, 0.3f, 3f) * 0.6f, Mathf.Max(local.Z, -30f));
            pos = MatchField.ToEnd(camLocal.ToNumerics(), end).ToUnity();
            Vector3 look = MatchField.ToEnd(lookLocal.ToNumerics(), end).ToUnity();
            rot = Quaternion.LookRotation(look - pos);
            fov = aspect >= 1f ? 30f : 50f;
            Blend(ref pos, ref rot, ref fov, dt, 6f);
        }

        void Blend(ref Vector3 pos, ref Quaternion rot, ref float fov, float dt, float sharp)
        {
            float k = _snap ? 1f : 1f - Mathf.Exp(-sharp * dt);
            _snap = false;
            _pos = Vector3.Lerp(_pos, pos, k);
            _rot = Quaternion.Slerp(_rot, rot, k);
            _fov = Mathf.Lerp(_fov, fov, k);
            pos = _pos;
            rot = _rot;
            fov = _fov;
        }

        /// <summary>Vertical FOV that shows `width` metres across at `distance` on a screen of this aspect.</summary>
        public static float FovForWidth(float width, float distance, float aspect)
        {
            float halfH = Mathf.Atan(width * 0.5f / Mathf.Max(1f, distance));
            float v = 2f * Mathf.Atan(Mathf.Tan(halfH) / Mathf.Max(0.3f, aspect)) * Mathf.Rad2Deg;
            return Mathf.Clamp(v, 18f, 70f);
        }
    }
}
