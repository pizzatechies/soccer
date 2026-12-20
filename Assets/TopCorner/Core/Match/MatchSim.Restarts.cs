using System;
using System.Numerics;

namespace TopCorner.Core.Match
{
    public sealed partial class MatchSim
    {
        const float SetupTime = 1.2f;
        const float AiRestartDelay = 2f;
        const float UserRestartTimeout = 6f;

        static readonly Vector2[] CornerAttack = { new Vector2(-4f, -7f), new Vector2(4f, -6f), new Vector2(0f, -11f), new Vector2(-2f, -4f), new Vector2(3f, -9.5f), new Vector2(-6f, -12f) };
        static readonly int[] CornerAttackSlots = { 2, 3, 6, 7, 9, 10 };
        static readonly Vector2[] CornerDefend = { new Vector2(-3f, -3f), new Vector2(3f, -3f), new Vector2(0f, -6f), new Vector2(-5f, -8f), new Vector2(5f, -8f), new Vector2(0f, -10f), new Vector2(-7f, -5f), new Vector2(7f, -5f) };

        void StartKickOff(int team)
        {
            foreach (Footballer p in Players)
            {
                p.Pos = Formation.KickoffSpot(p.Team, p.Slot, p.Team == team);
                p.Vel = Vector3.Zero;
                p.Dir = MatchField.Forward(p.Team);
                p.Target = p.Pos;
                p.Stun = 0f;
                p.KickCooldown = 0f;
                p.TackleCooldown = 0f;
                p.Holding = false;
                p.Celebrating = false;
            }
            var centre = new Vector3(0f, 0f, MatchField.HalfwayZ);
            Ball.State = new BallState { Position = new Vector3(0f, R, MatchField.HalfwayZ) };
            Owner = -1;
            LastTouch = -1;
            _passTarget = -1;
            _shotLive = false;
            Restart = new RestartInfo { Kind = RestartKind.KickOff, Team = team, Spot = centre, Taker = PlayerId(team, Formation.KickoffTaker) };
            for (int t = 0; t < 2; t++)
                if (Human(t)) _ctl[t] = team == t ? Restart.Taker : PlayerId(t, Formation.KickoffTaker);
            SetPhase(MatchPhase.KickOff);
            Events.Add(new MatchEvent(MatchEventKind.KickOff, team, Restart.Taker, centre));
        }

        void StartRestart(RestartKind kind, int team, Vector3 spot)
        {
            spot.Y = 0f;
            Owner = -1;
            foreach (Footballer p in Players) p.Holding = false;
            _passTarget = -1;
            _shotLive = false;
            int taker = ChooseTaker(kind, team, spot);
            Restart = new RestartInfo { Kind = kind, Team = team, Spot = spot, Taker = taker };
            Ball.State = new BallState { Position = new Vector3(spot.X, R, spot.Z) };

            if (kind == RestartKind.KeeperBall)
            {
                Footballer k = Players[taker];
                k.Pos = spot;
                k.Holding = true;
                Owner = k.Id;
                LastTouch = k.Id;
                _possTeam = team;
            }
            if (Human(team) && !Players[taker].IsKeeper) _ctl[team] = taker;

            MatchEventKind ev = kind switch
            {
                RestartKind.ThrowIn => MatchEventKind.ThrowIn,
                RestartKind.Corner => MatchEventKind.Corner,
                RestartKind.GoalKick => MatchEventKind.GoalKick,
                RestartKind.FreeKick => MatchEventKind.FreeKick,
                RestartKind.Penalty => MatchEventKind.Penalty,
                _ => MatchEventKind.Possession,
            };
            if (kind != RestartKind.KeeperBall) Events.Add(new MatchEvent(ev, team, taker, spot));

            if (Config.UserControlled && Config.SwipeSetPieces && team == 0 &&
                (kind == RestartKind.Penalty || (kind == RestartKind.FreeKick && InShootingRange(spot))))
            {
                PendingSetPiece = new SetPiece
                {
                    Kind = kind, BallPos = Ball.Position, Taker = taker, WallCount = kind == RestartKind.Penalty ? 0 : WallFor(spot),
                };
                PlaceForSetPiece();
                SetPhase(MatchPhase.SwipeSetPiece);
                Events.Add(new MatchEvent(MatchEventKind.SetPieceSwipe, 0, taker, Ball.Position));
                return;
            }
            SetPhase(MatchPhase.Restart);
        }

        /// <summary>A free kick you can shoot from: within 32 m of the goal you attack (end 0) and not too wide.</summary>
        public static bool InShootingRange(Vector3 spot)
        {
            float d = (float)Math.Sqrt(spot.X * spot.X + spot.Z * spot.Z);
            return d < 32f && spot.Z < -MatchField.BoxDepth + 0.5f && Math.Abs(spot.X) < d * 0.7f;
        }

        static int WallFor(Vector3 spot)
        {
            float d = (float)Math.Sqrt(spot.X * spot.X + spot.Z * spot.Z);
            return d < 20f ? 4 : d < 26f ? 3 : 2;
        }

        int ChooseTaker(RestartKind kind, int team, Vector3 spot)
        {
            switch (kind)
            {
                case RestartKind.KickOff: return PlayerId(team, Formation.KickoffTaker);
                case RestartKind.GoalKick:
                case RestartKind.KeeperBall: return PlayerId(team, 0);
                case RestartKind.Penalty: return PlayerId(team, 10);
            }
            Footballer best = null;
            float bd = float.MaxValue;
            foreach (Footballer p in Players)
            {
                if (p.Team != team || p.IsKeeper) continue;
                float d = MatchField.FlatDistance(p.Pos, spot);
                if (d < bd) { bd = d; best = p; }
            }
            return best.Id;
        }

        /// <summary>Snap everyone into place for a swipe set piece; the game's own wall and keeper take over the view.</summary>
        void PlaceForSetPiece()
        {
            foreach (Footballer p in Players)
            {
                p.Pos = MatchField.ClampToPitch(RestartTarget(p), 0.5f);
                p.Vel = Vector3.Zero;
                p.Target = p.Pos;
            }
            Footballer taker = Players[Restart.Taker];
            taker.Pos = TakePosition();
            taker.Dir = Normal(MatchField.Flat(-Restart.Spot));
        }

        Vector3 AimOf()
        {
            Vector3 spot = Restart.Spot;
            switch (Restart.Kind)
            {
                case RestartKind.ThrowIn: return new Vector3(-Math.Sign(spot.X), 0f, 0f);
                case RestartKind.KickOff: return Normal(new Vector3(1f, 0f, 0f) * (Restart.Team == 0 ? 1f : -1f) - MatchField.Forward(Restart.Team) * 0.3f);
                default: return Normal(MatchField.Flat(MatchField.GoalCenter(MatchField.AttackEnd(Restart.Team)) - spot));
            }
        }

        Vector3 TakePosition()
        {
            Vector3 spot = Restart.Spot;
            if (Restart.Kind == RestartKind.ThrowIn) return new Vector3(spot.X + Math.Sign(spot.X) * 0.3f, 0f, spot.Z);
            return spot - AimOf() * 0.55f;
        }

        Vector3 RestartTarget(Footballer p)
        {
            Vector3 spot = Restart.Spot;
            bool attacking = p.Team == Restart.Team;
            Vector3 t = Formation.Target(p.Team, p.Slot, spot, attacking);
            switch (Restart.Kind)
            {
                case RestartKind.KickOff:
                    return Formation.KickoffSpot(p.Team, p.Slot, attacking);
                case RestartKind.Corner:
                {
                    int end = MatchField.AttackEnd(Restart.Team);
                    if (attacking)
                    {
                        int i = Array.IndexOf(CornerAttackSlots, p.Slot);
                        if (i >= 0) t = MatchField.ToEnd(new Vector3(CornerAttack[i].X, 0f, CornerAttack[i].Y), end);
                    }
                    else if (!p.IsKeeper && p.Slot <= 8)
                    {
                        Vector2 c = CornerDefend[(p.Slot - 1) % CornerDefend.Length];
                        t = MatchField.ToEnd(new Vector3(c.X, 0f, c.Y), end);
                    }
                    break;
                }
                case RestartKind.Penalty:
                {
                    int end = MatchField.AttackEnd(Restart.Team);
                    if (p.IsKeeper && !attacking) return MatchField.ToEnd(new Vector3(0f, 0f, -0.3f), end);
                    if (MatchField.InBox(t, end))
                    {
                        Vector3 l = MatchField.ToEnd(t, end);
                        t = MatchField.ToEnd(new Vector3(l.X, 0f, -MatchField.BoxDepth - 2f - (p.Slot % 3)), end);
                    }
                    break;
                }
                case RestartKind.FreeKick:
                {
                    int defEnd = MatchField.AttackEnd(Restart.Team);
                    Vector3 goal = MatchField.GoalCenter(defEnd);
                    if (!attacking && !p.IsKeeper && MatchField.FlatDistance(spot, goal) < 30f && p.Slot >= 5 && p.Slot <= 7)
                    {
                        Vector3 dir = Normal(MatchField.Flat(goal - spot));
                        Vector3 side = new Vector3(dir.Z, 0f, -dir.X);
                        return spot + dir * 9.15f + side * ((p.Slot - 6) * 0.6f);
                    }
                    break;
                }
            }
            if (!attacking && Restart.Kind != RestartKind.ThrowIn)
            {
                Vector3 away = MatchField.Flat(t - spot);
                float d = away.Length();
                if (d < 9.3f) t = spot + (d > 0.1f ? away / d : -MatchField.Forward(Restart.Team)) * 9.3f;
            }
            return MatchField.ClampToPitch(t, 0.5f);
        }

        void StepRestart(in MatchInput input)
        {
            Footballer taker = Players[Restart.Taker];
            foreach (Footballer p in Players)
            {
                if (p == taker) continue;
                p.Target = RestartTarget(p);
                p.TargetSpeed = 0f;
                p.Sprinting = MatchField.FlatDistance(p.Pos, p.Target) > 4f;
            }
            Vector3 take = TakePosition();
            taker.Target = take;
            taker.Sprinting = true;
            MovePlayers();

            BallState hold = Ball.State;
            if (taker.Holding) hold.Position = new Vector3(taker.Pos.X + taker.Dir.X * 0.35f, 1.05f, taker.Pos.Z + taker.Dir.Z * 0.35f);
            else hold.Position = new Vector3(Restart.Spot.X, R, Restart.Spot.Z);
            hold.Velocity = Vector3.Zero;
            hold.Spin = Vector3.Zero;
            Ball.State = hold;

            bool inPlace = MatchField.FlatDistance(taker.Pos, take) < 0.6f;
            if (!inPlace && PhaseTime > 3.5f)
            {
                taker.Pos = take;
                inPlace = true;
            }
            if (!inPlace || PhaseTime < SetupTime) return;
            taker.Vel = Vector3.Zero;
            taker.Target = taker.Pos;
            taker.Dir = AimOf();

            int rt = Restart.Team;
            bool user = TakingRestart(rt) && !taker.IsKeeper;
            if (user)
            {
                Vector3 move = MatchField.Flat(input.Move);
                Vector3 aim = move.Length() > 0.2f ? Normal(move) : taker.Dir;
                if (input.Pass || input.Through)
                {
                    GoLive();
                    UserRestartKick(taker, aim, input.Through, false, 0f);
                    return;
                }
                if (input.ShootHeld) _charge[rt] = Math.Min(1f, _charge[rt] + Dt / 0.9f);
                else if (_charge[rt] > 0f)
                {
                    float power = _charge[rt];
                    GoLive();
                    UserRestartKick(taker, aim, false, true, power);
                    return;
                }
                if (PhaseTime > UserRestartTimeout + SetupTime) { GoLive(); AiRestart(taker); }
                return;
            }
            if (PhaseTime > AiRestartDelay)
            {
                GoLive();
                AiRestart(taker);
            }
        }

        void GoLive()
        {
            if (Restart.Kind == RestartKind.KickOff || Restart.Kind == RestartKind.FreeKick || Restart.Kind == RestartKind.Penalty)
                Events.Add(new MatchEvent(MatchEventKind.Whistle, Restart.Team, Restart.Taker, Restart.Spot));
            SetPhase(MatchPhase.Live);
        }

        void UserRestartKick(Footballer taker, Vector3 aim, bool through, bool shoot, float power)
        {
            switch (Restart.Kind)
            {
                case RestartKind.ThrowIn:
                    Throw(taker, PickReceiver(taker, aim, 25f) ?? NearestMate(taker));
                    return;
                case RestartKind.Corner:
                    Cross(taker, PickReceiver(taker, aim, 50f));
                    return;
                case RestartKind.Penalty:
                    UserShoot(taker, shoot ? power : 0.7f, aim, 1f);
                    return;
            }
            if (shoot)
            {
                UserShoot(taker, power, aim, 1f);
                return;
            }
            Footballer to = PickReceiver(taker, aim);
            if (to != null) PassTo(taker, to, through);
            else PassToPoint(taker, MatchField.ClampToPitch(taker.Pos + aim * 14f, 1f), -1, MatchEventKind.Pass, false);
        }

        void AiRestart(Footballer taker)
        {
            switch (Restart.Kind)
            {
                case RestartKind.KickOff:
                    PassTo(taker, Players[PlayerId(taker.Team, 10)], false);
                    return;
                case RestartKind.ThrowIn:
                    Throw(taker, BestThrowTarget(taker));
                    return;
                case RestartKind.Corner:
                    Cross(taker, null);
                    return;
                case RestartKind.GoalKick:
                case RestartKind.KeeperBall:
                    KeeperDistribute(taker);
                    return;
                case RestartKind.Penalty:
                    Shoot(taker, _rng.Range(0.6f, 0.85f), (_rng.Chance(0.5f) ? 1f : -1f) * _rng.Range(1.6f, 3.1f), _rng.Range(0.3f, 1.9f));
                    return;
                case RestartKind.FreeKick:
                {
                    Vector3 l = MatchField.ToEnd(taker.Pos, MatchField.AttackEnd(taker.Team));
                    float d = (float)Math.Sqrt(l.X * l.X + l.Z * l.Z);
                    if (d < 28f && Math.Abs(l.X) < d * 0.6f && _rng.Chance(0.55f))
                    {
                        AiShoot(taker);
                        return;
                    }
                    EvaluatePasses(taker, out Footballer best, out bool through, out _);
                    if (best != null) PassTo(taker, best, through);
                    else Clear(taker);
                    return;
                }
            }
        }

        Footballer NearestMate(Footballer p)
        {
            Footballer best = null;
            float bd = float.MaxValue;
            foreach (Footballer m in Players)
            {
                if (m.Team != p.Team || m.Id == p.Id || m.IsKeeper) continue;
                float d = MatchField.FlatDistance(m.Pos, p.Pos);
                if (d < bd) { bd = d; best = m; }
            }
            return best;
        }

        Footballer BestThrowTarget(Footballer taker)
        {
            Footballer best = null;
            float bestScore = float.MinValue;
            foreach (Footballer m in Players)
            {
                if (m.Team != taker.Team || m.Id == taker.Id || m.IsKeeper) continue;
                float d = MatchField.FlatDistance(m.Pos, taker.Pos);
                if (d > 22f || d < 4f) continue;
                float space = 99f;
                foreach (Footballer o in Players)
                    if (o.Team != taker.Team) space = Math.Min(space, MatchField.FlatDistance(o.Pos, m.Pos));
                float score = Math.Min(space, 8f) + (MatchField.Depth(m.Pos, m.Team) - MatchField.Depth(taker.Pos, taker.Team)) * 10f + _rng.Range(0f, 1.5f);
                if (score > bestScore) { bestScore = score; best = m; }
            }
            return best ?? NearestMate(taker);
        }

        void Throw(Footballer taker, Footballer to)
        {
            Vector3 from = new Vector3(Restart.Spot.X, 2.1f, Restart.Spot.Z);
            Vector3 dest = to.Pos + MatchField.Flat(to.Vel) * 0.5f + new Vector3(0f, 0.6f, 0f);
            float d = MatchField.FlatDistance(from, dest);
            Vector3 v = Kicks.Lofted(from, dest, 0.45f + d * 0.03f);
            float s = v.Length();
            if (s > 17f) v *= 17f / s;
            Ball.State = new BallState { Position = from };
            _passPoint = dest;
            KickBall(taker, v, Vector3.Zero, MatchEventKind.Pass, to.Id);
            _passPoint = dest;
        }

        void Cross(Footballer taker, Footballer to)
        {
            int end = MatchField.AttackEnd(taker.Team);
            if (to == null)
            {
                float bestD = float.MaxValue;
                Vector3 aim = MatchField.ToEnd(new Vector3(_rng.Range(-3f, 3f), 0f, -_rng.Range(6f, 10f)), end);
                foreach (Footballer m in Players)
                {
                    if (m.Team != taker.Team || m.Id == taker.Id || m.IsKeeper || !MatchField.InBox(m.Pos, end)) continue;
                    float d = MatchField.FlatDistance(m.Pos, aim) + _rng.Range(0f, 3f);
                    if (d < bestD) { bestD = d; to = m; }
                }
            }
            Vector3 dest = to != null ? to.Pos : MatchField.ToEnd(new Vector3(_rng.Range(-5f, 5f), 0f, -_rng.Range(5f, 11f)), end);
            dest.Y = 1.6f;
            Vector3 v = Kicks.Lofted(Ball.Position, dest, 1.25f);
            v = RotateY(v, _rng.Gaussian() * (0.02f + (1f - _skill[taker.Id]) * 0.05f));
            _passPoint = dest;
            KickBall(taker, v, Vector3.Zero, MatchEventKind.Pass, to?.Id ?? -1);
            _passPoint = dest;
        }
    }
}
