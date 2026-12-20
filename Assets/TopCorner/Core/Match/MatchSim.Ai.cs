using System;
using System.Numerics;

namespace TopCorner.Core.Match
{
    public sealed partial class MatchSim
    {
        readonly int[] _chaser = { -1, -1 };
        readonly int[] _presser = { -1, -1 };
        readonly int[] _cover = { -1, -1 };
        readonly float[] _nextDecision = new float[22];
        readonly float[] _runUntil = new float[22];
        readonly Vector3[] _runTarget = new Vector3[22];
        readonly Vector3[] _dribbleDir = new Vector3[22];

        /// <summary>Per team: who chases a loose ball, who presses the carrier, who covers behind.</summary>
        void AssignRoles()
        {
            for (int t = 0; t < 2; t++)
            {
                _chaser[t] = _presser[t] = _cover[t] = -1;
                int user = Config.UserControlled && t == 0 ? Controlled : -1;
                if (Owner >= 0 && Players[Owner].Team == t) continue;

                Vector3 focus = Owner >= 0 ? Players[Owner].Pos : Ball.Position + MatchField.Flat(Ball.Velocity) * 0.4f;
                Footballer first = null, second = null;
                float d1 = float.MaxValue, d2 = float.MaxValue;
                foreach (Footballer p in Players)
                {
                    if (p.Team != t || p.IsKeeper || !p.CanAct) continue;
                    float d = MatchField.FlatDistance(p.Pos, focus) / p.Pace;
                    if (d < d1) { second = first; d2 = d1; first = p; d1 = d; }
                    else if (d < d2) { second = p; d2 = d; }
                }
                if (first == null) continue;
                if (Owner < 0)
                {
                    _chaser[t] = first.Id == user ? -1 : first.Id;
                    continue;
                }
                if (first.Id == user)
                {
                    _cover[t] = second?.Id ?? -1;
                }
                else
                {
                    _presser[t] = first.Id;
                    _cover[t] = second != null && second.Id != user ? second.Id : -1;
                }
            }
        }

        void Think(Footballer p)
        {
            if (p.IsKeeper || !p.CanAct) return;
            int t = p.Team;
            if (Owner == p.Id)
            {
                CarrierThink(p);
                return;
            }
            p.Sprinting = false;
            p.TargetSpeed = 0f;
            if (Owner < 0)
            {
                if (p.Id == _passTarget)
                {
                    p.Target = ReceivePoint(p);
                    p.Sprinting = true;
                    return;
                }
                if (p.Id == _chaser[t])
                {
                    p.Target = InterceptPoint(p);
                    p.Sprinting = true;
                    return;
                }
                p.Target = Formation.Target(t, p.Slot, Ball.Position, _possTeam == t);
                p.Sprinting = MatchField.FlatDistance(p.Pos, p.Target) > 8f;
                return;
            }
            Footballer carrier = Players[Owner];
            if (carrier.Team == t) Support(p, carrier);
            else Defend(p, carrier);
        }

        Vector3 ReceivePoint(Footballer p)
        {
            Vector3 b = Ball.Position;
            if (b.Y > 1.2f) return _passPoint;
            Vector3 v = MatchField.Flat(Ball.Velocity);
            float s = v.Length();
            if (s < 0.5f) return MatchField.Flat(b);
            Vector3 dir = v / s;
            float along = Math.Max(0f, Vector3.Dot(MatchField.Flat(p.Pos - b), dir));
            return MatchField.Flat(b) + dir * along;
        }

        Vector3 InterceptPoint(Footballer p)
        {
            Vector3 b = MatchField.Flat(Ball.Position);
            Vector3 v = MatchField.Flat(Ball.Velocity);
            float speed = SprintSpeed * p.Pace;
            for (float tau = 0f; tau <= 2f; tau += 0.1f)
            {
                Vector3 at = b + v * tau * Math.Max(0.3f, 1f - 0.25f * tau);
                if (MatchField.FlatDistance(p.Pos, at) <= speed * tau + 0.5f) return MatchField.ClampToPitch(at, -1f);
            }
            return MatchField.ClampToPitch(b + v * 1.2f, -1f);
        }

        void Support(Footballer p, Footballer carrier)
        {
            int t = p.Team;
            Vector3 target = Formation.Target(t, p.Slot, Ball.Position, true);
            bool runner = p.Role == Role.Forward || p.Slot == 5 || p.Slot == 8;
            if (runner)
            {
                if (Time < _runUntil[p.Id])
                {
                    target = _runTarget[p.Id];
                    p.Sprinting = true;
                }
                else if (MatchField.Depth(carrier.Pos, t) > 0.3f && MatchField.Depth(p.Pos, t) > MatchField.Depth(carrier.Pos, t) - 0.05f && _rng.NextFloat() < 0.3f * Dt)
                {
                    float line = Math.Min(LastLineDepth(t) + 0.06f, 0.94f);
                    _runTarget[p.Id] = MatchField.FromTeamFrame(t, MatchField.Across(p.Pos, t) * 0.8f, line);
                    _runUntil[p.Id] = Time + 2.5f;
                    target = _runTarget[p.Id];
                    p.Sprinting = true;
                }
            }
            // Give the carrier room.
            Vector3 away = MatchField.Flat(target - carrier.Pos);
            float d = away.Length();
            if (d < 7f && d > 0.1f) target = carrier.Pos + away / d * 7f;
            p.Target = MatchField.ClampToPitch(target, 1f);
            if (!p.Sprinting) p.Sprinting = MatchField.FlatDistance(p.Pos, p.Target) > 10f;
        }

        /// <summary>The depth (from team t's view) of the opposing outfield player furthest back.</summary>
        float LastLineDepth(int t)
        {
            float best = 0f;
            foreach (Footballer o in Players)
            {
                if (o.Team == t || o.IsKeeper) continue;
                best = Math.Max(best, MatchField.Depth(o.Pos, t));
            }
            return best;
        }

        void Defend(Footballer p, Footballer carrier)
        {
            int t = p.Team;
            Vector3 goal = MatchField.GoalCenter(MatchField.DefendEnd(t));
            if (p.Id == _presser[t])
            {
                Vector3 cp = carrier.Pos + MatchField.Flat(carrier.Vel) * 0.3f;
                p.Target = cp + Normal(MatchField.Flat(goal - cp)) * 0.7f;
                float d = MatchField.FlatDistance(p.Pos, carrier.Pos);
                p.Sprinting = d > 3f;
                if (d < 1.4f && p.TackleCooldown <= 0f && Time >= _nextDecision[p.Id])
                {
                    _nextDecision[p.Id] = Time + 0.25f + (1f - _skill[p.Id]) * 0.3f;
                    float will = (0.3f + 0.35f * _skill[p.Id]) * (Config.UserControlled && t == 0 ? 0.6f : 1f);
                    if (_rng.NextFloat() < will) Tackle(p);
                }
                return;
            }
            if (p.Id == _cover[t])
            {
                p.Target = carrier.Pos + Normal(MatchField.Flat(goal - carrier.Pos)) * 6f;
                p.Sprinting = MatchField.FlatDistance(p.Pos, p.Target) > 4f;
                return;
            }
            Vector3 target = Formation.Target(t, p.Slot, Ball.Position, false);
            Footballer mark = null;
            float md = 9f;
            foreach (Footballer o in Players)
            {
                if (o.Team == t || o.IsKeeper || o.Id == Owner) continue;
                float d = MatchField.FlatDistance(o.Pos, target);
                if (d < md) { md = d; mark = o; }
            }
            if (mark != null) target = mark.Pos + Normal(MatchField.Flat(goal - mark.Pos)) * 1.8f;
            p.Target = MatchField.ClampToPitch(target, 0.5f);
            p.Sprinting = MatchField.FlatDistance(p.Pos, p.Target) > 6f;
        }

        void CarrierThink(Footballer p)
        {
            int t = p.Team;
            if (Time < _nextDecision[p.Id])
            {
                p.Target = MatchField.ClampToPitch(p.Pos + _dribbleDir[p.Id] * 4f, 1.5f);
                return;
            }
            float rating = _skill[p.Id];
            _nextDecision[p.Id] = Time + 0.25f + (1f - rating) * 0.35f + _rng.Range(0f, 0.15f);

            int end = MatchField.AttackEnd(t);
            Vector3 l = MatchField.ToEnd(p.Pos, end);
            float dist = (float)Math.Sqrt(l.X * l.X + l.Z * l.Z);
            float pressure = NearestOpponentDistance(p);

            if (MatchField.Depth(p.Pos, t) < 0.2f && pressure < 3.5f)
            {
                Clear(p);
                return;
            }
            if (dist < 27f && Math.Abs(l.X) < 17f && l.Z < -3f)
            {
                float chance = dist < 11f ? 0.85f : dist < 17f ? 0.55f : dist < 22f ? 0.32f : 0.14f;
                if (pressure < 2.5f) chance += 0.15f;
                if (FreeAhead(p) > 8f) chance += 0.1f;
                if (_rng.NextFloat() < chance)
                {
                    AiShoot(p);
                    return;
                }
            }

            EvaluatePasses(p, out Footballer best, out bool through, out float bestScore);
            float dribble = Math.Min(FreeAhead(p), 14f) * 0.14f + (dist < 30f ? 0.4f : 0f);
            if (best != null && (bestScore > dribble || (pressure < 2f && bestScore > dribble - 1.2f)))
            {
                PassTo(p, best, through);
                return;
            }
            Vector3 dir = DribbleDir(p);
            _dribbleDir[p.Id] = dir;
            p.Target = MatchField.ClampToPitch(p.Pos + dir * 4f, 1.5f);
            p.Sprinting = FreeAhead(p) > 6f;
            p.TargetSpeed = 0f;
        }

        void AiShoot(Footballer p)
        {
            int end = MatchField.AttackEnd(p.Team);
            float kx = MatchField.ToEnd(Keeper(1 - p.Team).Pos, end).X;
            float side = kx > 0f ? -1f : 1f;
            if (_rng.Chance(0.3f)) side = -side;
            Shoot(p, _rng.Range(0.5f, 0.9f), side * _rng.Range(1.8f, 3.2f), _rng.Range(0.3f, 2.0f));
        }

        void Clear(Footballer p)
        {
            int t = p.Team;
            Vector3 dest = MatchField.FromTeamFrame(t, _rng.Range(-22f, 22f), Math.Min(0.85f, MatchField.Depth(p.Pos, t) + _rng.Range(0.3f, 0.45f)));
            PassToPoint(p, dest, -1, MatchEventKind.Clearance, true);
        }

        void EvaluatePasses(Footballer p, out Footballer best, out bool bestThrough, out float bestScore)
        {
            best = null;
            bestThrough = false;
            bestScore = float.MinValue;
            int t = p.Team;
            float myDepth = MatchField.Depth(p.Pos, t);
            float pressure = NearestOpponentDistance(p);
            foreach (Footballer m in Players)
            {
                if (m.Team != t || m.Id == p.Id) continue;
                if (m.IsKeeper && !(myDepth < 0.35f && pressure < 3f)) continue;
                for (int k = 0; k < 2; k++)
                {
                    bool through = k == 1;
                    if (through && !(Time < _runUntil[m.Id] || Vector3.Dot(m.Vel, MatchField.Forward(t)) > 3f)) continue;
                    Vector3 dest = through ? m.Pos + MatchField.Forward(t) * 6f + MatchField.Flat(m.Vel) * 0.4f : m.Pos;
                    dest = MatchField.ClampToPitch(dest, 1.5f);
                    float d = MatchField.FlatDistance(p.Pos, dest);
                    if (d < 5f || d > 40f) continue;
                    float progress = MatchField.Depth(dest, t) - myDepth;
                    float lane = 99f, space = 99f;
                    Vector3 seg = MatchField.Flat(dest - p.Pos);
                    float len2 = Math.Max(1f, seg.LengthSquared());
                    foreach (Footballer o in Players)
                    {
                        if (o.Team == t) continue;
                        space = Math.Min(space, MatchField.FlatDistance(o.Pos, dest));
                        Vector3 rel = MatchField.Flat(o.Pos - p.Pos);
                        float u = Vector3.Dot(rel, seg) / len2;
                        if (u > 0.05f && u < 1f) lane = Math.Min(lane, (rel - seg * u).Length());
                    }
                    float score = progress * 6f + Math.Min(space, 8f) * 0.25f + Math.Min(lane, 5f) * 0.3f - d * 0.02f;
                    if (lane < 1.5f) score -= 3f;
                    if (space < 2f) score -= 1.5f;
                    if (MatchField.Depth(dest, t) > 0.8f) score += 1f;
                    score += _rng.Range(-0.3f, 0.3f) * (1.4f - _skill[p.Id]);
                    if (score > bestScore)
                    {
                        bestScore = score;
                        best = m;
                        bestThrough = through;
                    }
                }
            }
        }

        /// <summary>Distance to the nearest opponent within 50° ahead (towards the goal attacked), up to 30 m.</summary>
        float FreeAhead(Footballer p)
        {
            Vector3 fwd = Normal(MatchField.Flat(MatchField.GoalCenter(MatchField.AttackEnd(p.Team)) - p.Pos));
            float best = 30f;
            foreach (Footballer o in Players)
            {
                if (o.Team == p.Team) continue;
                Vector3 rel = MatchField.Flat(o.Pos - p.Pos);
                float d = rel.Length();
                if (d < 0.1f || d > best) continue;
                if (Vector3.Dot(rel / d, fwd) > 0.64f) best = d;
            }
            return best;
        }

        Vector3 DribbleDir(Footballer p)
        {
            Vector3 dir = Normal(MatchField.Flat(MatchField.GoalCenter(MatchField.AttackEnd(p.Team)) - p.Pos));
            Vector3 avoid = Vector3.Zero;
            foreach (Footballer o in Players)
            {
                if (o.Team == p.Team) continue;
                Vector3 rel = MatchField.Flat(o.Pos - p.Pos);
                float d = rel.Length();
                if (d > 6f || d < 0.05f || Vector3.Dot(rel, dir) < 0f) continue;
                var side = new Vector3(dir.Z, 0f, -dir.X);
                float s = Vector3.Dot(rel, side) > 0f ? -1f : 1f;
                avoid += side * s * (6f - d) / 6f;
            }
            if (Math.Abs(p.Pos.X) > MatchField.HalfWidth - 4f) avoid += new Vector3(-Math.Sign(p.Pos.X), 0f, 0f);
            return Normal(dir + avoid * 1.2f);
        }
    }
}
