using TopCorner.Core;
using TopCorner.Core.Match;
using UnityEngine;

namespace TopCorner.Game
{
    /// <summary>
    /// Keeps the last few seconds of the match (ball and all 22 players, 30 times a second) and plays a
    /// stretch of it back, smoothly interpolated, for the goal replay.
    /// </summary>
    public sealed class MatchReplay
    {
        const float Rate = 1f / 30f;
        const int Capacity = 30 * 8;

        sealed class Frame
        {
            public float Time;
            public Vector3 Ball;
            public Vector3 BallVel;
            public readonly PlayerPose[] Players = new PlayerPose[22];
        }

        readonly Frame[] _frames = new Frame[Capacity];
        int _head;
        int _count;
        float _last = float.NegativeInfinity;

        public MatchReplay()
        {
            for (int i = 0; i < Capacity; i++) _frames[i] = new Frame();
        }

        public void Clear()
        {
            _head = 0;
            _count = 0;
            _last = float.NegativeInfinity;
        }

        public float OldestTime => _count == 0 ? 0f : At(0).Time;
        public float NewestTime => _count == 0 ? 0f : At(_count - 1).Time;
        public bool HasFrames => _count >= 2;

        Frame At(int i) => _frames[(_head + i) % Capacity];

        public void Record(MatchSim sim)
        {
            if (sim.Time - _last < Rate - 1e-4f) return;
            _last = sim.Time;
            Frame f;
            if (_count < Capacity)
            {
                f = _frames[(_head + _count) % Capacity];
                _count++;
            }
            else
            {
                f = _frames[_head];
                _head = (_head + 1) % Capacity;
            }
            f.Time = sim.Time;
            f.Ball = sim.Ball.Position.ToUnity();
            f.BallVel = sim.Ball.Velocity.ToUnity();
            for (int i = 0; i < 22; i++) f.Players[i] = PlayerPose.From(sim.Players[i]);
        }

        /// <summary>The recorded scene at time t (clamped to what is kept), written into poses.</summary>
        public void Sample(float t, PlayerPose[] poses, out BallState ball)
        {
            ball = default;
            if (_count == 0) return;
            t = Mathf.Clamp(t, OldestTime, NewestTime);
            int lo = 0;
            int hi = _count - 1;
            while (hi - lo > 1)
            {
                int mid = (lo + hi) / 2;
                if (At(mid).Time <= t) lo = mid;
                else hi = mid;
            }
            Frame a = At(lo), b = At(hi);
            float span = b.Time - a.Time;
            float k = span > 1e-5f ? Mathf.Clamp01((t - a.Time) / span) : 0f;
            ball = new BallState
            {
                Position = Vector3.Lerp(a.Ball, b.Ball, k).ToNumerics(),
                Velocity = Vector3.Lerp(a.BallVel, b.BallVel, k).ToNumerics(),
            };
            for (int i = 0; i < 22 && i < poses.Length; i++)
            {
                PlayerPose pa = a.Players[i], pb = b.Players[i];
                PlayerPose p = k < 0.5f ? pa : pb;
                p.Pos = Vector3.Lerp(pa.Pos, pb.Pos, k);
                p.Vel = Vector3.Lerp(pa.Vel, pb.Vel, k);
                p.Dir = Vector3.Slerp(pa.Dir, pb.Dir, k);
                p.RunPhase = Mathf.Lerp(pa.RunPhase, pb.RunPhase, k);
                p.KickAnim = Mathf.Lerp(pa.KickAnim, pb.KickAnim, k);
                p.TackleAnim = Mathf.Lerp(pa.TackleAnim, pb.TackleAnim, k);
                p.HeaderAnim = Mathf.Lerp(pa.HeaderAnim, pb.HeaderAnim, k);
                p.DiveAnim = Mathf.Lerp(pa.DiveAnim, pb.DiveAnim, k);
                p.DiveHeight = Mathf.Lerp(pa.DiveHeight, pb.DiveHeight, k);
                poses[i] = p;
            }
        }
    }
}
