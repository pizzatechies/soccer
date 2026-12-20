using System;
using System.Numerics;

namespace TopCorner.Core.Match
{
    public sealed partial class MatchSim
    {
        const float PickupReach = 0.75f;

        void StepBall()
        {
            if (Owner >= 0)
            {
                Footballer o = Players[Owner];
                BallState s = Ball.State;
                if (o.Holding)
                {
                    s.Position = new Vector3(o.Pos.X + o.Dir.X * 0.35f, 1.05f, o.Pos.Z + o.Dir.Z * 0.35f);
                }
                else
                {
                    float lead = 0.5f + o.Vel.Length() * 0.025f;
                    var target = new Vector3(o.Pos.X + o.Dir.X * lead, R, o.Pos.Z + o.Dir.Z * lead);
                    s.Position = Vector3.Lerp(s.Position, target, 0.5f);
                    s.Position.Y = R;
                }
                s.Velocity = o.Vel;
                s.Spin = Vector3.Zero;
                Ball.State = s;
                return;
            }
            Ball.Step(Dt, Events);
            Pickup();
        }

        void Pickup()
        {
            Vector3 b = Ball.Position;
            if (b.Y > 2.5f) return;
            float ballSpeed = Ball.Velocity.Length();
            Footballer best = null;
            float bestD = float.MaxValue;
            foreach (Footballer p in Players)
            {
                if (p.IsKeeper || !p.CanAct || p.KickCooldown > 0f) continue;
                float d = MatchField.FlatDistance(p.Pos, b);
                if (b.Y < 0.9f)
                {
                    float reach = p.Id == _passTarget ? 1.0f : PickupReach;
                    if (d < reach && d < bestD)
                    {
                        best = p;
                        bestD = d;
                    }
                }
                else if (d < 0.7f && ballSpeed > 3f)
                {
                    Header(p);
                    return;
                }
            }
            if (best == null) return;
            float rel = (Ball.Velocity - best.Vel).Length();
            if (rel > 17f && best.Id != _passTarget)
            {
                Deflect(best);
                return;
            }
            TakeBall(best);
        }

        void TakeBall(Footballer p)
        {
            int prev = _possTeam;
            Owner = p.Id;
            LastTouch = p.Id;
            _possTeam = p.Team;
            _passTarget = -1;
            _shotLive = false;
            Events.Add(new MatchEvent(MatchEventKind.Possession, p.Team, p.Id, Ball.Position, prev != p.Team ? 1f : 0f));
            if (Config.UserControlled && p.Team == 0 && !p.IsKeeper) Controlled = p.Id;
        }

        void Deflect(Footballer p)
        {
            BallState s = Ball.State;
            Vector3 v = s.Velocity;
            s.Velocity = new Vector3(-v.X * 0.25f + _rng.Range(-2.5f, 2.5f), Math.Abs(v.Y) * 0.3f + 1.5f, -v.Z * 0.25f + _rng.Range(-2.5f, 2.5f));
            Ball.State = s;
            LastTouch = p.Id;
            p.KickCooldown = 0.25f;
            _shotLive = false;
            Events.Add(new MatchEvent(MatchEventKind.Clearance, p.Team, p.Id, s.Position, v.Length()));
        }

        void Header(Footballer p)
        {
            p.HeaderAnim = 0.45f;
            int end = MatchField.AttackEnd(p.Team);
            Vector3 l = MatchField.ToEnd(Ball.Position, end);
            float dist = (float)Math.Sqrt(l.X * l.X + l.Z * l.Z);
            if (dist < 16f && l.Z < -1f)
            {
                float err = 0.6f + (1f - _rating[p.Team]) * 1.2f;
                float aimX = _rng.Range(-3f, 3f) + _rng.Gaussian() * err * 0.5f;
                float aimY = _rng.Range(0.3f, 2.2f) + _rng.Gaussian() * err * 0.4f;
                BallState s = Kicks.Shot(Ball.Position, end, aimX, Math.Max(0.15f, aimY), 0.25f, 0f);
                KickBall(p, s.Velocity, Vector3.Zero, MatchEventKind.Header, -1, shot: true);
                return;
            }
            Footballer mate = PickReceiver(p, MatchField.Forward(p.Team), 25f);
            Vector3 dir = mate != null ? Normal(MatchField.Flat(mate.Pos - Ball.Position)) : MatchField.Forward(p.Team);
            if (mate != null) _passPoint = mate.Pos;
            KickBall(p, dir * 10f + new Vector3(0f, 3.5f, 0f), Vector3.Zero, MatchEventKind.Header, mate?.Id ?? -1);
        }

        void KickBall(Footballer p, Vector3 velocity, Vector3 spin, MatchEventKind kind, int target, bool shot = false)
        {
            Vector3 pos = BallFrom(p);
            Owner = -1;
            p.Holding = false;
            Ball.State = new BallState { Position = pos, Velocity = velocity, Spin = spin };
            p.KickCooldown = 0.3f;
            if (kind != MatchEventKind.Header) p.KickAnim = 0.3f;
            LastTouch = p.Id;
            _possTeam = p.Team;
            _passTarget = target;
            if (shot)
            {
                _shotLive = true;
                _shotTeam = p.Team;
                _sinceShot = 0f;
                Stats.Shots[p.Team]++;
                int defending = 1 - p.Team;
                _keeperError[defending] = Math.Abs(_rng.Gaussian()) * 0.35f * (1.1f - _rating[defending]);
            }
            else
            {
                _shotLive = false;
            }
            if (Config.UserControlled && p.Team == 0 && target >= 0 && !Players[target].IsKeeper) Controlled = target;
            if (p.Id == Controlled) ShootCharge = 0f;
            Events.Add(new MatchEvent(kind, p.Team, p.Id, pos, velocity.Length()));
        }

        void PassTo(Footballer p, Footballer to, bool through, MatchEventKind kind = MatchEventKind.Pass)
        {
            Vector3 from = BallFrom(p);
            float d = MatchField.FlatDistance(from, to.Pos);
            Vector3 dest = through
                ? to.Pos + MatchField.Forward(to.Team) * (5f + d * 0.12f) + MatchField.Flat(to.Vel) * 0.4f
                : to.Pos + MatchField.Flat(to.Vel) * (d / 18f);
            PassToPoint(p, MatchField.ClampToPitch(dest, 1.5f), to.Id, kind, false);
        }

        void PassToPoint(Footballer p, Vector3 dest, int target, MatchEventKind kind, bool loft)
        {
            Vector3 from = BallFrom(p);
            float d = MatchField.FlatDistance(from, dest);
            float pressure = NearestOpponentDistance(p) < 2f ? 0.05f : 0f;
            float err = 0.02f + (1f - _rating[p.Team]) * 0.1f + pressure;
            bool lofted = loft || d > 32f || LaneBlocked(from, dest, p.Team);
            Vector3 v;
            if (lofted)
            {
                var land = new Vector3(dest.X, R, dest.Z);
                v = Kicks.Lofted(from, land, 0.8f + d * 0.032f);
            }
            else
            {
                float speed = Kicks.GroundSpeed(Math.Max(1f, d), 6f) * (1f + _rng.Gaussian() * 0.05f);
                v = Normal(MatchField.Flat(dest - from)) * speed;
            }
            v = RotateY(v, _rng.Gaussian() * err);
            _passPoint = dest;
            KickBall(p, v, Vector3.Zero, kind, target);
            _passPoint = dest;
        }

        bool LaneBlocked(Vector3 from, Vector3 to, int team)
        {
            Vector3 seg = MatchField.Flat(to - from);
            float len2 = seg.LengthSquared();
            if (len2 < 1f) return false;
            foreach (Footballer o in Players)
            {
                if (o.Team == team) continue;
                Vector3 rel = MatchField.Flat(o.Pos - from);
                float t = Vector3.Dot(rel, seg) / len2;
                if (t < 0.15f || t > 0.9f) continue;
                if ((rel - seg * t).Length() < 1.6f) return true;
            }
            return false;
        }

        /// <summary>Shot at the goal the player attacks: aim on its goal line in that end's frame, power 0..1.</summary>
        void Shoot(Footballer p, float power, float aimX, float aimY)
        {
            int end = MatchField.AttackEnd(p.Team);
            Vector3 from = BallFrom(p);
            Vector3 l = MatchField.ToEnd(from, end);
            float dist = (float)Math.Sqrt(l.X * l.X + l.Z * l.Z);
            float pressure = NearestOpponentDistance(p) < 2f ? 1f : 0f;
            float err = 0.25f + (1f - _rating[p.Team]) * 0.9f + dist * 0.03f + pressure * 0.35f;
            aimX += _rng.Gaussian() * err;
            aimY += _rng.Gaussian() * err * 0.6f + Math.Max(0f, power - 0.8f) * 3f;
            float curl = _rng.Range(-0.25f, 0.25f);
            BallState s = Kicks.Shot(from, end, aimX, Math.Max(0.15f, aimY), power, curl);
            KickBall(p, s.Velocity, s.Spin, MatchEventKind.Shot, -1, shot: true);
        }

        void Tackle(Footballer p)
        {
            if (p.TackleCooldown > 0f || !p.CanAct) return;
            p.TackleCooldown = 0.8f;
            p.TackleAnim = 0.45f;
            if (Owner < 0) return;
            Footballer c = Players[Owner];
            if (c.Team == p.Team) return;
            float d = MatchField.FlatDistance(p.Pos, c.Pos);
            if (d > 1.7f || c.Holding)
            {
                p.Stun = 0.35f;
                return;
            }
            Vector3 from = d > 1e-3f ? MatchField.Flat(p.Pos - c.Pos) / d : -c.Dir;
            float front = Vector3.Dot(c.Dir, from);
            float chance = 0.38f + 0.35f * _rating[p.Team] - 0.2f * _rating[c.Team] + 0.22f * front;
            Events.Add(new MatchEvent(MatchEventKind.Tackle, p.Team, p.Id, c.Pos));
            if (_rng.NextFloat() < chance)
            {
                Owner = -1;
                LastTouch = p.Id;
                Ball.State = new BallState { Position = Ball.Position, Velocity = MatchField.Flat(p.Dir) * 3f + new Vector3(_rng.Range(-1f, 1f), 0f, _rng.Range(-1f, 1f)) };
                c.Stun = 0.4f;
                c.KickCooldown = 0.5f;
                if (_rng.Chance(0.5f)) TakeBall(p);
                return;
            }
            p.Stun = 0.7f;
            float foul = front < -0.3f ? 0.6f : front < 0.3f ? 0.25f : 0.1f;
            if (_rng.NextFloat() < foul) AwardFoul(c, p);
        }

        /// <summary>The teammate best placed in a direction (within about 55°), or null.</summary>
        Footballer PickReceiver(Footballer from, Vector3 dir, float maxDistance = 45f)
        {
            dir = Normal(MatchField.Flat(dir));
            bool backwards = Vector3.Dot(dir, MatchField.Forward(from.Team)) < -0.5f;
            Footballer best = null;
            float bestScore = float.MinValue;
            foreach (Footballer m in Players)
            {
                if (m.Team != from.Team || m.Id == from.Id) continue;
                if (m.IsKeeper && !backwards) continue;
                Vector3 to = MatchField.Flat(m.Pos - from.Pos);
                float d = to.Length();
                if (d < 3f || d > maxDistance) continue;
                float cos = Vector3.Dot(to / d, dir);
                if (cos < 0.57f) continue;
                float score = cos * 3f - d / 25f;
                if (score > bestScore)
                {
                    bestScore = score;
                    best = m;
                }
            }
            return best;
        }
    }
}
