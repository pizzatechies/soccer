using UnityEngine;

namespace TopCorner.Game
{
    /// <summary>
    /// The only thing that touches Time.timeScale: slow motion and hit-stops ease back to full
    /// speed on their own, so no caller can leave the game stuck in slow motion.
    /// </summary>
    public sealed class TimeFx : MonoBehaviour
    {
        static TimeFx _instance;
        float _slowScale = 1f;
        float _slowLeft;
        float _slowLength;
        float _stopLeft;

        void Awake()
        {
            _instance = this;
            Time.timeScale = 1f;
        }

        void OnDestroy()
        {
            if (_instance == this) _instance = null;
            Time.timeScale = 1f;
        }

        /// <summary>Runs at `scale` speed for `seconds` of real time, easing back at the end.</summary>
        public static void SlowMo(float scale, float seconds)
        {
            if (_instance == null) return;
            _instance._slowScale = Mathf.Clamp(scale, 0.05f, 1f);
            _instance._slowLeft = Mathf.Max(_instance._slowLeft, seconds);
            _instance._slowLength = Mathf.Max(seconds, 0.01f);
        }

        /// <summary>Freezes for a split second on an impact.</summary>
        public static void HitStop(float seconds)
        {
            if (_instance == null) return;
            _instance._stopLeft = Mathf.Max(_instance._stopLeft, Mathf.Min(seconds, 0.15f));
        }

        public static void Clear()
        {
            if (_instance == null) return;
            _instance._slowLeft = 0f;
            _instance._stopLeft = 0f;
            Time.timeScale = 1f;
        }

        void Update()
        {
            float udt = Time.unscaledDeltaTime;
            float scale = 1f;
            if (_stopLeft > 0f)
            {
                _stopLeft -= udt;
                scale = 0.02f;
            }
            else if (_slowLeft > 0f)
            {
                _slowLeft -= udt;
                // Hold the slow speed, then ease back over the last 30%.
                float k = Mathf.Clamp01(_slowLeft / (_slowLength * 0.3f));
                scale = Mathf.Lerp(1f, _slowScale, Ease.InOutSine(k));
            }
            Time.timeScale = scale;
        }
    }
}
