using System;
using System.Collections.Generic;
using TopCorner.Core;
using UnityEngine;
using UnityEngine.InputSystem;
using NVector2 = System.Numerics.Vector2;

namespace TopCorner.Game
{
    /// <summary>
    /// Records one swipe at a time from the Input System pointer (finger or mouse). Presses that
    /// start on a screen button are left to the button. Times are unscaled, so slow motion never
    /// changes how hard a swipe feels.
    /// </summary>
    public sealed class SwipeInput : MonoBehaviour
    {
        readonly List<SwipeSample> _samples = new List<SwipeSample>();
        List<SwipeSample> _finished;
        bool _tracking;

        /// <summary>Returns true when a screen point is over a button; such presses never become swipes.</summary>
        public Func<Vector2, bool> IsOverUi;

        bool _enabled;
        int _enabledFrame = -1;

        /// <summary>While false, presses are ignored (no swipe is recorded). A press in the very
        /// frame input is enabled belongs to whatever enabled it (a tap to start), not to a swipe.</summary>
        public bool Enabled
        {
            get => _enabled;
            set
            {
                if (value && !_enabled) _enabledFrame = Time.frameCount;
                _enabled = value;
            }
        }

        /// <summary>True while a finger or mouse button is down and a swipe is being drawn.</summary>
        public bool Tracking => _tracking;

        /// <summary>The live swipe so far (screen pixels), for the trail and the aim preview.</summary>
        public IReadOnlyList<SwipeSample> Current => _samples;

        /// <summary>Hands over a completed swipe once; false if none is waiting.</summary>
        public bool TryTakeSwipe(out List<SwipeSample> swipe)
        {
            swipe = _finished;
            _finished = null;
            return swipe != null;
        }

        public void Cancel()
        {
            _tracking = false;
            _samples.Clear();
            _finished = null;
        }

        void Update()
        {
            Pointer p = Pointer.current;
            if (p == null) return;
            Vector2 pos = p.position.ReadValue();
            float now = Time.unscaledTime;

            if (p.press.wasPressedThisFrame)
            {
                _samples.Clear();
                _tracking = Enabled && Time.frameCount > _enabledFrame && (IsOverUi == null || !IsOverUi(pos));
                if (_tracking) Add(pos, now);
            }
            else if (_tracking && p.press.isPressed)
            {
                if (_samples.Count == 0 || (ToUnity(_samples[_samples.Count - 1].Position) - pos).sqrMagnitude > 1f) Add(pos, now);
            }

            if (_tracking && (p.press.wasReleasedThisFrame || !p.press.isPressed))
            {
                Add(pos, now);
                _tracking = false;
                if (Enabled) _finished = new List<SwipeSample>(_samples);
                _samples.Clear();
            }

            if (!Enabled && _tracking) Cancel();
        }

        void Add(Vector2 pos, float time)
        {
            if (_samples.Count >= 512) _samples.RemoveAt(1);
            _samples.Add(new SwipeSample { Position = new NVector2(pos.x, pos.y), Time = time });
        }

        static Vector2 ToUnity(NVector2 v)
        {
            return new Vector2(v.X, v.Y);
        }
    }
}
