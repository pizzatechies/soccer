using System;
using System.Numerics;

namespace TopCorner.Core.Match
{
    public sealed partial class MatchSim
    {
        readonly float[] _keeperError = new float[2];
        readonly float[] _holdTime = new float[2];

        /// <summary>The keeper of `team`, guarding the goal at DefendEnd(team): positioning, diving, catching, parrying, distributing.</summary>
        void KeeperStep(int team)
        {
            Footballer k = Keeper(team);
            if (!k.CanAct) return;
            int end = MatchField.DefendEnd(team);
            float r = _rating[team];

            if (k.Holding)
            {
                k.Target = k.Pos;
                k.TargetSpeed = 0f;
                _holdTime[team] += Dt;
                if (_holdTime[team] > 1.3f) KeeperDistribute(k);
                return;
            }
            _holdTime[team] = 0f;

            Vector3 lb = MatchField.ToEnd(Ball.Position, end);
            Vector3 lv = MatchField.DirToEnd(Ball.Velocity, end);
            Vector3 lk = MatchField.ToEnd(k.Pos, end);
            bool threat = false;

            if (Owner < 0 && lv.Z > 4f && lb.Z < lk.Z + 0.4f && LastTouchTeam != team)
            {
                float t = (lk.Z - lb.Z) / lv.Z;
                if (t > 0f && t < 2.2f)
                {
                    float px = lb.X + lv.X * t;
                    float py = Math.Max(R, lb.Y + lv.Y * t - 0.5f * BallPhysics.Gravity * t * t);
                    if (Math.Abs(px) < Pitch.GoalHalfWidth + 1.5f && py < 3.2f)
                    {
                        threat = true;
                        float reaction = 0.36f - 0.16f * r;
                        if (_sinceShot > reaction)
                        {
                            float dx = px - lk.X;
                            if (Math.Abs(dx) > 0.8f && k.DiveAnim <= 0f)
                            {
                                k.DiveAnim = 1.0f;
                                k.DiveSide = Math.Sign(dx);
                                k.DiveHeight = Math.Max(0f, Math.Min(1f, py / 2.3f));
                            }
                            float diveSpeed = 3.0f + 1.9f * r;
                            lk.X += Math.Max(-diveSpeed * Dt, Math.Min(diveSpeed * Dt, dx));
                            k.Pos = MatchField.ToEnd(new Vector3(lk.X, 0f, lk.Z), end);
                        }
                        k.Vel = Vector3.Zero;
                        k.Target = k.Pos;
                        k.TargetSpeed = 0f;
                    }
                }
            }

            if (!threat)
            {
                Vector3 target;
                float dist = (float)Math.Sqrt(lb.X * lb.X + lb.Z * lb.Z);
                bool loose = Owner < 0;
                bool inBox = MatchField.InBox(Ball.Position, end);
                if (loose && inBox && lb.Y < 2.4f && KeeperIsNearest(k))
                {
                    target = new Vector3(lb.X, 0f, Math.Min(-0.3f, lb.Z));
                    k.Sprinting = true;
                }
                else
                {
                    float d = Math.Max(0.6f, Math.Min(3.5f, 0.6f + dist * 0.05f));
                    if (Owner >= 0 && Players[Owner].Team != team && inBox && dist < 12f) d = Math.Min(dist * 0.45f, 5f);
                    Vector3 dir = dist > 0.1f ? new Vector3(lb.X, 0f, lb.Z) / dist : -Vector3.UnitZ;
                    target = dir * d;
                    target.X = Math.Max(-3f, Math.Min(3f, target.X));
                    target.Z = Math.Min(-0.3f, target.Z);
                    k.Sprinting = MatchField.FlatDistance(MatchField.ToEnd(target, end), k.Pos) > 3f;
                }
                k.Target = MatchField.ToEnd(target, end);
                k.TargetSpeed = 0f;
            }

            TrySave(k, team, end, lb, lv, lk);
        }

        bool KeeperIsNearest(Footballer k)
        {
            float mine = MatchField.FlatDistance(k.Pos, Ball.Position);
            foreach (Footballer p in Players)
            {
                if (p == k || p.Team == k.Team) continue;
                if (MatchField.FlatDistance(p.Pos, Ball.Position) < mine + 0.5f) return false;
            }
            return true;
        }

        void TrySave(Footballer k, int team, int end, Vector3 lb, Vector3 lv, Vector3 lk)
        {
            if (Owner >= 0 || (LastTouch == k.Id && k.KickCooldown > 0f)) return;
            if (!MatchField.InBox(Ball.Position, end) && lb.Z < -MatchField.BoxDepth) return;
            float r = _rating[team];
            bool diving = k.DiveAnim > 0f;
            float reach = (diving ? 1.15f : 0.8f) * (0.85f + 0.25f * r) - (_shotLive ? _keeperError[team] : 0f);
            float top = diving ? 1.6f + 1.2f * k.DiveHeight : 2.45f;
            float dz = Math.Abs(lb.Z - lk.Z);
            float dx = Math.Abs(lb.X - lk.X);
            if (dz > 0.5f || dx > reach || lb.Y > top) return;

            float speed = lv.Length();
            float catchChance = (speed < 14f ? 0.95f : speed < 22f ? 0.7f : 0.35f) * (0.7f + 0.3f * r);
            if (lb.Y > 2.2f || (diving && dx > 1f)) catchChance *= 0.5f;
            bool wasShot = _shotLive && _shotTeam != team;
            if (wasShot) Stats.OnTarget[_shotTeam]++;
            _shotLive = false;

            if (_rng.NextFloat() < catchChance)
            {
                Owner = k.Id;
                k.Holding = true;
                LastTouch = k.Id;
                _possTeam = team;
                _passTarget = -1;
                Events.Add(new MatchEvent(MatchEventKind.Catch, team, k.Id, Ball.Position, speed));
                return;
            }
            float side = lb.X - lk.X;
            if (Math.Abs(side) < 0.1f) side = _rng.Chance(0.5f) ? 1f : -1f;
            var lvNew = new Vector3(Math.Sign(side) * _rng.Range(3f, 7f), _rng.Range(1f, 4f), -Math.Abs(lv.Z) * _rng.Range(0.15f, 0.35f));
            var s = Ball.State;
            s.Velocity = MatchField.DirToEnd(lvNew, end);
            s.Spin = Vector3.Zero;
            Ball.State = s;
            LastTouch = k.Id;
            k.KickCooldown = 0.4f;
            Events.Add(new MatchEvent(MatchEventKind.Save, team, k.Id, Ball.Position, speed));
        }

        void KeeperDistribute(Footballer k)
        {
            _holdTime[k.Team] = 0f;
            Footballer shortBest = null, longBest = null;
            float shortScore = float.MinValue, longScore = float.MinValue;
            foreach (Footballer m in Players)
            {
                if (m.Team != k.Team || m.IsKeeper) continue;
                float space = 99f;
                foreach (Footballer o in Players)
                    if (o.Team != k.Team) space = Math.Min(space, MatchField.FlatDistance(o.Pos, m.Pos));
                float d = MatchField.FlatDistance(m.Pos, k.Pos);
                if (m.Role == Role.Defender && d < 35f && space > 8f)
                {
                    float s = space + _rng.Range(0f, 3f);
                    if (s > shortScore) { shortScore = s; shortBest = m; }
                }
                if (m.Role != Role.Defender)
                {
                    float s = Math.Min(space, 10f) + MatchField.Depth(m.Pos, m.Team) * 8f + _rng.Range(0f, 3f);
                    if (s > longScore) { longScore = s; longBest = m; }
                }
            }
            if (shortBest != null && _rng.Chance(0.6f)) PassTo(k, shortBest, false);
            else if (longBest != null) PassToPoint(k, longBest.Pos, longBest.Id, MatchEventKind.Clearance, true);
            else Clear(k);
        }
    }
}
