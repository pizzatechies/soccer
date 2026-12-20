using TopCorner.Core;
using UnityEngine;

namespace TopCorner.Game
{
    /// <summary>
    /// Drives the scene's camera: a slow orbit on the title screen, the shooter's view behind the
    /// ball, a chase that follows the shot, a showcase for the locker, plus shake and FOV punches.
    /// </summary>
    public sealed class CameraRig : MonoBehaviour
    {
        /// <summary>Distance behind the ball on a portrait phone; wide screens back off to AimBackWide.</summary>
        public const float AimBack = 4.2f;
        const float AimBackWide = 6.5f;
        public const float AimHeight = 1.7f;
        const float GoalMargin = 2.6f;

        enum Mode { Orbit, Aim, Follow, Hold, Showcase, Manual }

        Camera _cam;
        Mode _mode;
        Vector3 _pos;
        Quaternion _rot = Quaternion.identity;
        float _fov = 50f;
        Vector3 _ballStart;
        Vector3 _showcase;
        BallView _ball;
        float _followTime;
        float _trauma;
        float _fovKick;
        bool _snap = true;
        Vector3 _manualPos;
        Quaternion _manualRot = Quaternion.identity;
        float _manualFov = 40f;

        public Camera Camera => _cam;

        /// <summary>Where the showcased ball sits on screen, as an offset from the centre (fractions of the screen).</summary>
        public Vector2 ShowcaseOffset { get; set; }

        public static CameraRig Create(Transform parent)
        {
            Camera cam = Camera.main;
            if (cam == null)
            {
                var go = new GameObject("Main Camera") { tag = "MainCamera" };
                cam = go.AddComponent<Camera>();
                go.AddComponent<AudioListener>();
            }
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = Palette.Fog;
            cam.nearClipPlane = 0.1f;
            cam.farClipPlane = 900f;
            var rigGo = new GameObject("Camera rig");
            rigGo.transform.SetParent(parent, false);
            CameraRig rig = rigGo.AddComponent<CameraRig>();
            rig._cam = cam;
            rig._pos = cam.transform.position;
            rig._rot = cam.transform.rotation;
            return rig;
        }

        public void Orbit()
        {
            _mode = Mode.Orbit;
        }

        /// <summary>The shooter's view from behind a ball at ballPos. snap = jump there at once.</summary>
        public void Aim(Vector3 ballPos, bool snap = false)
        {
            _mode = Mode.Aim;
            _ballStart = ballPos;
            _snap |= snap;
        }

        public void Follow(BallView ball)
        {
            _mode = Mode.Follow;
            _ball = ball;
            _followTime = 0f;
        }

        /// <summary>Hands the pose to another script (the match camera), which smooths it itself. Shake and FOV punches still apply.</summary>
        public void Manual(Vector3 pos, Quaternion rot, float fov)
        {
            _mode = Mode.Manual;
            _manualPos = pos;
            _manualRot = rot;
            _manualFov = fov;
        }

        /// <summary>Stops pushing in but keeps watching the ball.</summary>
        public void Hold()
        {
            if (_mode == Mode.Follow) _mode = Mode.Hold;
        }

        public void Showcase(Vector3 focus)
        {
            _mode = Mode.Showcase;
            _showcase = focus;
        }

        /// <summary>Adds screen shake (0..1, stacks up to 1).</summary>
        public void Shake(float amount)
        {
            _trauma = Mathf.Clamp01(_trauma + amount);
        }

        /// <summary>A quick zoom punch in degrees (negative zooms in).</summary>
        public void PunchFov(float degrees)
        {
            _fovKick += degrees;
        }

        /// <summary>Camera pose for aiming from ballPos on a screen of this aspect.</summary>
        public static void AimPose(Vector3 ballPos, float aspect, out Vector3 pos, out Quaternion rot, out float fov)
        {
            Vector3 toGoal = new Vector3(-ballPos.x, 0f, -ballPos.z);
            if (toGoal.sqrMagnitude < 1e-4f) toGoal = Vector3.forward;
            toGoal.Normalize();
            float back = Mathf.Lerp(AimBack, AimBackWide, Mathf.InverseLerp(0.8f, 1.7f, aspect));
            pos = ballPos - toGoal * back;
            pos.y = AimHeight;
            float distance = new Vector2(pos.x, pos.z).magnitude;
            float ballBelow = Mathf.Atan2(AimHeight - ballPos.y, back) * Mathf.Rad2Deg;
            float barAbove = Mathf.Atan2(Pitch.GoalHeight + Pitch.PostRadius - AimHeight, distance) * Mathf.Rad2Deg;
            fov = CameraFit.AimFov(aspect, Pitch.GoalHalfWidth + GoalMargin, distance, ballBelow + barAbove);
            // Tilt down so the ball sits about a fifth of the way up the screen.
            float pitch = ballBelow - fov * 0.29f;
            rot = Quaternion.LookRotation(toGoal) * Quaternion.Euler(pitch, 0f, 0f);
        }

        void LateUpdate()
        {
            if (_cam == null) return;
            float dt = Time.deltaTime;
            float udt = Time.unscaledDeltaTime;
            float aspect = Mathf.Max(0.2f, _cam.aspect);

            Vector3 pos;
            Quaternion rot;
            float fov;
            float sharp = 6f;
            switch (_mode)
            {
                case Mode.Orbit:
                {
                    float a = Mathf.Sin(Time.unscaledTime * 0.11f) * 50f * Mathf.Deg2Rad;
                    pos = new Vector3(Mathf.Sin(a) * 21f, 5.2f, -Mathf.Cos(a) * 21f);
                    rot = Quaternion.LookRotation(new Vector3(0f, 1.6f, 2f) - pos);
                    fov = CameraFit.VerticalFov(aspect, 9f, 21f);
                    sharp = 2f;
                    dt = udt;
                    break;
                }
                case Mode.Showcase:
                {
                    pos = _showcase + new Vector3(0f, 0.35f, -3.4f);
                    fov = CameraFit.VerticalFov(aspect, 1.4f, 3.4f);
                    Quaternion straight = Quaternion.LookRotation(_showcase - pos);
                    float dist = (_showcase - pos).magnitude;
                    float halfH = dist * Mathf.Tan(fov * 0.5f * Mathf.Deg2Rad);
                    Vector3 look = _showcase
                                   - straight * Vector3.right * (ShowcaseOffset.x * 2f * halfH * aspect)
                                   - straight * Vector3.up * (ShowcaseOffset.y * 2f * halfH);
                    rot = Quaternion.LookRotation(look - pos);
                    sharp = 4f;
                    dt = udt;
                    break;
                }
                case Mode.Follow:
                case Mode.Hold:
                {
                    AimPose(_ballStart, aspect, out Vector3 aimPos, out Quaternion aimRot, out fov);
                    Vector3 ball = _ball != null ? _ball.Position : _ballStart;
                    Vector3 toGoal = (new Vector3(0f, AimHeight, 0f) - aimPos);
                    toGoal.y = 0f;
                    float dist = toGoal.magnitude;
                    if (_mode == Mode.Follow) _followTime += dt;
                    float push = Mathf.Min(_followTime * 7f, dist * 0.32f);
                    pos = aimPos + toGoal.normalized * push + Vector3.up * Mathf.Min(_followTime, 0.6f) * 0.5f;
                    Vector3 lookAt = Vector3.Lerp(new Vector3(0f, 1.2f, 0f), ball, 0.5f);
                    rot = Quaternion.Slerp(aimRot, Quaternion.LookRotation(lookAt - pos), Mathf.Clamp01(_followTime * 3f));
                    fov -= Mathf.Min(_followTime, 0.8f) * 4f;
                    sharp = 7f;
                    break;
                }
                case Mode.Manual:
                {
                    pos = _manualPos;
                    rot = _manualRot;
                    fov = _manualFov;
                    _snap = true;
                    break;
                }
                default:
                {
                    AimPose(_ballStart, aspect, out pos, out rot, out fov);
                    sharp = 5f;
                    dt = udt;
                    break;
                }
            }

            float k = _snap ? 1f : 1f - Mathf.Exp(-sharp * dt);
            _snap = false;
            _pos = Vector3.Lerp(_pos, pos, k);
            _rot = Quaternion.Slerp(_rot, rot, k);
            _fov = Mathf.Lerp(_fov, fov, k);

            _fovKick = Mathf.Lerp(_fovKick, 0f, 1f - Mathf.Exp(-10f * udt));
            _trauma = Mathf.Max(0f, _trauma - udt * 1.6f);
            float shake = _trauma * _trauma;
            float t = Time.unscaledTime * 24f;
            Vector3 offset = new Vector3(Mathf.PerlinNoise(t, 0.3f) - 0.5f, Mathf.PerlinNoise(0.7f, t) - 0.5f, 0f) * (0.5f * shake);
            Quaternion roll = Quaternion.Euler(0f, 0f, (Mathf.PerlinNoise(t, 5.1f) - 0.5f) * 6f * shake);

            _cam.transform.SetPositionAndRotation(_pos + _rot * offset, _rot * roll);
            _cam.fieldOfView = Mathf.Clamp(_fov + _fovKick, 20f, 90f);
        }

        /// <summary>Where a screen point aims on the goal plane (z = 0), clamped to a sane target.</summary>
        public Vector3 AimPoint(Vector2 screen)
        {
            Ray ray = _cam.ScreenPointToRay(new Vector3(screen.x, screen.y, 0f));
            Vector3 hit;
            if (ray.direction.z > 1e-4f)
            {
                float t = -ray.origin.z / ray.direction.z;
                hit = ray.origin + ray.direction * t;
            }
            else
            {
                hit = new Vector3(ray.direction.x * 10f, 6f, 0f);
            }
            return ShotSolver.ClampTarget(hit.ToNumerics()).ToUnity();
        }
    }
}
