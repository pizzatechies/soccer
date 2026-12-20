using System;
using System.Collections.Generic;
using System.Numerics;

namespace TopCorner.Core.Match
{
    /// <summary>
    /// A whole 11-a-side match, stepped at a fixed 1/60 s. Deterministic for a seed: the same inputs give
    /// the same match. Team 0 is yours and attacks the goal at z=0; team 1 attacks the goal at z=-105.
    /// </summary>
    public sealed partial class MatchSim
    {
        public const float Dt = 1f / 60f;
        public const float JogSpeed = 5.6f;
        public const float SprintSpeed = 7.6f;
        const float Accel = 16f;
        const float GoalPause = 3f;
        const float HalfTimePause = 2.5f;
        static readonly float R = Pitch.BallRadius;

        public readonly MatchConfig Config;
        public readonly Footballer[] Players = new Footballer[22];
        public readonly MatchBall Ball = new MatchBall();
        public readonly int[] Score = new int[2];
        public readonly MatchStats Stats = new MatchStats();
        /// <summary>What happened during the last Step.</summary>
        public readonly List<MatchEvent> Events = new List<MatchEvent>();

        public MatchPhase Phase { get; private set; }
        public float PhaseTime { get; private set; }
        public int Half { get; private set; } = 1;
        /// <summary>Seconds played in this half.</summary>
        public float Clock { get; private set; }
        public float Time { get; private set; }
        public int Owner { get; private set; } = -1;
        public int LastTouch { get; private set; } = -1;
        public RestartInfo Restart { get; private set; }
        public SetPiece PendingSetPiece { get; private set; }
        /// <summary>How charged the home player's shot is, 0..1, while they hold Shoot.</summary>
        public float ShootCharge => _charge[0];
        /// <summary>The team 0 player you control; -1 when the AI plays team 0.</summary>
        public int Controlled { get => _ctl[0]; set => _ctl[0] = value; }

        /// <summary>The player a person controls on this team, or -1.</summary>
        public int ControlledOf(int team) => _ctl[team];
        public float ShootChargeOf(int team) => _charge[team];
        /// <summary>True when a person plays this team (home: UserControlled; away: AwayHuman).</summary>
        public bool Human(int team) => team == 0 ? Config.UserControlled : Config.AwayHuman;
        public bool HasBall(int team) => Human(team) && Owner >= 0 && Owner == _ctl[team];
        public bool Defending(int team) => Owner >= 0 && Players[Owner].Team == 1 - team;
        public bool TakingRestart(int team) => Human(team) && (Phase == MatchPhase.Restart || Phase == MatchPhase.KickOff)
                                               && Restart.Team == team && Restart.Taker == _ctl[team];

        readonly int[] _ctl = { -1, -1 };
        readonly float[] _charge = new float[2];

        readonly Rng _rng;
        readonly float[] _rating = new float[2];
        readonly float[] _skill = new float[22];
        int _firstKickoff;
        int _lastGoalTeam;
        int _possTeam = -1;
        int _passTarget = -1;
        Vector3 _passPoint;
        bool _shotLive;
        int _shotTeam;
        float _sinceShot = 10f;

        public static int PlayerId(int team, int slot) => team * Formation.Slots + slot;
        public Footballer Keeper(int team) => Players[PlayerId(team, 0)];
        public float Rating(int team) => _rating[team];
        /// <summary>One player's skill on the engine's 0..1 scale (the team rating unless the config gave per-player skills).</summary>
        public float Skill(int playerId) => _skill[playerId];
        public Club ClubOf(int team) => team == 0 ? Config.Home : Config.Away;
        public int LastTouchTeam => LastTouch < 0 ? -1 : Players[LastTouch].Team;
        public int PossessionTeam => _possTeam;
        public int PassTarget => _passTarget;
        public int Minute => Math.Min(45, (int)(Clock / Config.HalfLength * 45f)) + (Half == 2 ? 45 : 0);
        public bool UserHasBall => HasBall(0);
        public bool UserDefending => Defending(0);
        public bool UserTakingRestart => TakingRestart(0);

        public MatchSim(MatchConfig config, uint seed)
        {
            Config = config ?? new MatchConfig();
            _rng = new Rng(seed == 0 ? 1u : seed);
            for (int t = 0; t < 2; t++)
            {
                float[] skills = t == 0 ? Config.HomeSkills : Config.AwaySkills;
                float team = (t == 0 ? Config.Home : Config.Away).Rating;
                float sum = 0f;
                for (int s = 0; s < Formation.Slots; s++)
                {
                    float v = skills != null && s < skills.Length ? skills[s] : team;
                    v = float.IsNaN(v) ? team : Math.Max(0.3f, Math.Min(1.1f, v));
                    _skill[PlayerId(t, s)] = v;
                    sum += v;
                }
                _rating[t] = sum / Formation.Slots;
            }
            for (int t = 0; t < 2; t++)
            for (int s = 0; s < Formation.Slots; s++)
            {
                Role role = Formation.RoleOf(s);
                Players[PlayerId(t, s)] = new Footballer
                {
                    Id = PlayerId(t, s), Team = t, Slot = s, Role = role, Number = Formation.NumberOf(s),
                    Pace = (0.86f + 0.16f * _skill[PlayerId(t, s)]) * (role == Role.Forward ? 1.03f : 1f),
                };
            }
            _firstKickoff = _rng.Chance(0.5f) ? 0 : 1;
            StartKickOff(_firstKickoff);
        }

        // ------------------------------------------------------------------ stepping

        public void Step(in MatchInput input) => Step(input, default);

        /// <summary>One step with both people's input; away is ignored unless Config.AwayHuman.</summary>
        public void Step(in MatchInput input, in MatchInput away)
        {
            Events.Clear();
            Time += Dt;
            PhaseTime += Dt;
            switch (Phase)
            {
                case MatchPhase.Goal:
                    Idle();
                    if (!Config.HoldPauses && PhaseTime >= GoalPause) ContinueAfterGoal();
                    return;
                case MatchPhase.HalfTime:
                    if (!Config.HoldPauses && PhaseTime >= HalfTimePause) ContinueAfterHalfTime();
                    return;
                case MatchPhase.FullTime:
                    Idle();
                    return;
                case MatchPhase.SwipeSetPiece:
                    if (!Config.HoldPauses && PhaseTime >= 1f) ResolveSetPiece(SetPieceOutcome.Missed);
                    return;
                case MatchPhase.KickOff:
                    StepRestart(Restart.Team == 0 ? input : away);
                    break;
                case MatchPhase.Restart:
                    Clock += Dt;
                    StepRestart(Restart.Team == 0 ? input : away);
                    break;
                case MatchPhase.Live:
                    Clock += Dt;
                    StepLive(input, away);
                    break;
            }
            if (Clock >= Config.HalfLength && (Phase == MatchPhase.Live || Phase == MatchPhase.Restart)) EndHalf();
        }

        void StepLive(in MatchInput input, in MatchInput away)
        {
            _sinceShot += Dt;
            AssignRoles();
            if (Config.UserControlled) UserControl(0, input);
            if (Phase != MatchPhase.Live) return;
            if (Config.AwayHuman) UserControl(1, away);
            if (Phase != MatchPhase.Live) return;
            foreach (Footballer p in Players)
            {
                if (IsUser(p)) continue;
                Think(p);
                if (Phase != MatchPhase.Live) return;
            }
            KeeperStep(0);
            KeeperStep(1);
            if (Phase != MatchPhase.Live) return;
            MovePlayers();
            StepBall();
            if (Phase != MatchPhase.Live) return;
            CheckOut();
            if (Owner >= 0) Stats.Possession[Players[Owner].Team] += Dt;
        }

        bool IsUser(Footballer p) => Human(p.Team) && p.Id == _ctl[p.Team];

        void Idle()
        {
            foreach (Footballer p in Players)
            {
                p.Target = p.Pos;
                p.TargetSpeed = 0f;
                p.Sprinting = false;
            }
            MovePlayers();
            Ball.Step(Dt, null);
        }

        void SetPhase(MatchPhase phase)
        {
            Phase = phase;
            PhaseTime = 0f;
            _charge[0] = _charge[1] = 0f;
        }

        // ------------------------------------------------------------------ continuing from pauses

        public void ContinueAfterGoal()
        {
            if (Phase != MatchPhase.Goal) return;
            foreach (Footballer p in Players) p.Celebrating = false;
            if (Clock >= Config.HalfLength) EndHalf();
            else StartKickOff(1 - _lastGoalTeam);
        }

        public void ContinueAfterHalfTime()
        {
            if (Phase != MatchPhase.HalfTime) return;
            Half = 2;
            Clock = 0f;
            StartKickOff(1 - _firstKickoff);
        }

        /// <summary>How your swipe free kick or penalty went.</summary>
        public void ResolveSetPiece(SetPieceOutcome outcome)
        {
            if (Phase != MatchPhase.SwipeSetPiece) return;
            Footballer taker = Players[PendingSetPiece.Taker];
            LastTouch = taker.Id;
            _possTeam = 0;
            Stats.Shots[0]++;
            if (outcome == SetPieceOutcome.Goal)
            {
                _shotLive = true;
                _shotTeam = 0;
                Ball.State = new BallState { Position = new Vector3(0f, 0.8f, 1.2f) };
                ScoreGoal(0);
            }
            else if (outcome == SetPieceOutcome.Saved)
            {
                Stats.OnTarget[0]++;
                StartRestart(RestartKind.KeeperBall, 1, MatchField.ToEnd(new Vector3(0f, 0f, -6f), MatchField.DefendEnd(1)));
            }
            else
            {
                StartRestart(RestartKind.GoalKick, 1, MatchField.ToEnd(new Vector3(_rng.Chance(0.5f) ? 5f : -5f, 0f, -MatchField.GoalAreaDepth), MatchField.DefendEnd(1)));
            }
        }

        // ------------------------------------------------------------------ rules

        void CheckOut()
        {
            Vector3 b = Ball.Position;
            for (int end = 0; end < 2; end++)
            {
                Vector3 l = MatchField.ToEnd(b, end);
                if (l.Z <= 2f * Pitch.PostRadius + R) continue;
                if (Math.Abs(l.X) < Pitch.GoalHalfWidth && l.Y < Pitch.GoalHeight)
                {
                    ScoreGoal(end);
                    return;
                }
                int attackers = end, defenders = 1 - end;
                float side = l.X >= 0f ? 1f : -1f;
                if (LastTouchTeam == defenders)
                {
                    Stats.Corners[attackers]++;
                    StartRestart(RestartKind.Corner, attackers, MatchField.ToEnd(new Vector3(side * (MatchField.HalfWidth - 0.4f), 0f, -0.4f), end));
                }
                else
                {
                    StartRestart(RestartKind.GoalKick, defenders, MatchField.ToEnd(new Vector3(side * 5f, 0f, -MatchField.GoalAreaDepth), end));
                }
                return;
            }
            if (Math.Abs(b.X) > MatchField.HalfWidth + R)
            {
                int team = LastTouchTeam == 0 ? 1 : 0;
                var spot = new Vector3(Math.Sign(b.X) * MatchField.HalfWidth, 0f, Math.Max(MatchField.FarGoalZ + 1f, Math.Min(-1f, b.Z)));
                StartRestart(RestartKind.ThrowIn, team, spot);
            }
        }

        void ScoreGoal(int team)
        {
            Score[team]++;
            int scorer = LastTouchTeam == team ? LastTouch : -1;
            Stats.Goals.Add(new GoalRecord { Team = team, Minute = Math.Max(1, Minute + 1 > 90 ? 90 : Minute + 1), Number = scorer >= 0 ? Players[scorer].Number : 0 });
            if (_shotLive && _shotTeam == team) Stats.OnTarget[team]++;
            _shotLive = false;
            _lastGoalTeam = team;
            Owner = -1;
            _passTarget = -1;
            foreach (Footballer p in Players)
            {
                p.Holding = false;
                p.Celebrating = p.Team == team;
            }
            SetPhase(MatchPhase.Goal);
            Events.Add(new MatchEvent(MatchEventKind.Goal, team, scorer, Ball.Position));
        }

        void EndHalf()
        {
            Owner = -1;
            foreach (Footballer p in Players) p.Holding = false;
            if (Half == 1)
            {
                SetPhase(MatchPhase.HalfTime);
                Events.Add(new MatchEvent(MatchEventKind.HalfTime, -1, -1, Ball.Position));
            }
            else
            {
                SetPhase(MatchPhase.FullTime);
                Events.Add(new MatchEvent(MatchEventKind.FullTime, -1, -1, Ball.Position));
            }
        }

        void AwardFoul(Footballer fouled, Footballer fouler)
        {
            Stats.Fouls[fouler.Team]++;
            Events.Add(new MatchEvent(MatchEventKind.Foul, fouler.Team, fouler.Id, fouled.Pos));
            int team = fouled.Team;
            int end = MatchField.AttackEnd(team);
            Vector3 spot = MatchField.Flat(fouled.Pos);
            if (MatchField.InBox(spot, end))
                StartRestart(RestartKind.Penalty, team, MatchField.ToEnd(new Vector3(0f, 0f, -MatchField.PenaltySpot), end));
            else
                StartRestart(RestartKind.FreeKick, team, MatchField.ClampToPitch(spot, 0.5f));
        }

        // ------------------------------------------------------------------ movement

        void MovePlayers()
        {
            foreach (Footballer p in Players) Move(p);
            Separate();
        }

        void Move(Footballer p)
        {
            p.KickCooldown = Math.Max(0f, p.KickCooldown - Dt);
            p.TackleCooldown = Math.Max(0f, p.TackleCooldown - Dt);
            p.KickAnim = Math.Max(0f, p.KickAnim - Dt);
            p.TackleAnim = Math.Max(0f, p.TackleAnim - Dt);
            p.HeaderAnim = Math.Max(0f, p.HeaderAnim - Dt);
            p.DiveAnim = Math.Max(0f, p.DiveAnim - Dt);

            if (p.Stun > 0f)
            {
                p.Stun = Math.Max(0f, p.Stun - Dt);
                p.Vel *= (float)Math.Exp(-6f * Dt);
                p.Pos += p.Vel * Dt;
                ClampPlayer(p);
                return;
            }

            Vector3 to = MatchField.Flat(p.Target - p.Pos);
            float d = to.Length();
            float top = (p.Sprinting ? SprintSpeed : JogSpeed) * p.Pace;
            if (Owner == p.Id) top *= 0.9f;
            if (IsUser(p) && _charge[p.Team] > 0f) top *= 0.6f;
            float speed = p.TargetSpeed > 0f ? Math.Min(p.TargetSpeed, top) : top;
            Vector3 want = d > 0.15f ? to / d * Math.Min(speed, d * 3f) : Vector3.Zero;
            Vector3 dv = want - p.Vel;
            float max = Accel * Dt * (p.IsKeeper ? 1.4f : 1f);
            float dvl = dv.Length();
            if (dvl > max) dv *= max / dvl;
            p.Vel += dv;
            p.Pos += p.Vel * Dt;
            ClampPlayer(p);

            float sp = p.Vel.Length();
            Vector3 face = sp > 0.5f ? p.Vel / sp : MatchField.Flat(Ball.Position - p.Pos);
            float fl = face.Length();
            if (fl > 1e-3f) p.Dir = TurnToward(p.Dir, face / fl, (sp > 0.5f ? 10f : 5f) * Dt);
            p.RunPhase += sp * Dt * 1.45f;
        }

        static void ClampPlayer(Footballer p)
        {
            p.Pos.Y = 0f;
            p.Pos.X = Math.Max(-MatchField.HalfWidth - 3f, Math.Min(MatchField.HalfWidth + 3f, p.Pos.X));
            p.Pos.Z = Math.Max(MatchField.FarGoalZ - 3f, Math.Min(3f, p.Pos.Z));
            if (!Collide.IsFinite(p.Pos)) p.Pos = new Vector3(0f, 0f, MatchField.HalfwayZ);
            if (!Collide.IsFinite(p.Vel)) p.Vel = Vector3.Zero;
        }

        static Vector3 TurnToward(Vector3 from, Vector3 to, float k)
        {
            Vector3 v = from + (to - from) * Math.Min(1f, k);
            float l = v.Length();
            return l > 1e-4f ? v / l : to;
        }

        void Separate()
        {
            const float min = 0.7f;
            for (int i = 0; i < Players.Length; i++)
            for (int j = i + 1; j < Players.Length; j++)
            {
                Footballer a = Players[i], b = Players[j];
                Vector3 d = MatchField.Flat(b.Pos - a.Pos);
                float l = d.Length();
                if (l >= min || l < 1e-4f) continue;
                Vector3 push = d / l * ((min - l) * 0.5f);
                a.Pos -= push;
                b.Pos += push;
            }
        }

        // ------------------------------------------------------------------ helpers

        Footballer NearestToBall(int team, int exclude)
        {
            Footballer best = null;
            float bd = float.MaxValue;
            Vector3 b = Ball.Position;
            foreach (Footballer p in Players)
            {
                if (p.Team != team || p.IsKeeper || p.Id == exclude) continue;
                float d = MatchField.FlatDistance(p.Pos, b);
                if (d < bd) { bd = d; best = p; }
            }
            return best;
        }

        float NearestOpponentDistance(Footballer p)
        {
            float best = 99f;
            foreach (Footballer o in Players)
            {
                if (o.Team == p.Team) continue;
                best = Math.Min(best, MatchField.FlatDistance(o.Pos, p.Pos));
            }
            return best;
        }

        Vector3 BallFrom(Footballer p)
        {
            if (Owner == p.Id && !p.Holding) return new Vector3(p.Pos.X + p.Dir.X * 0.45f, R, p.Pos.Z + p.Dir.Z * 0.45f);
            return Ball.Position;
        }

        static Vector3 RotateY(Vector3 v, float angle)
        {
            float c = (float)Math.Cos(angle), s = (float)Math.Sin(angle);
            return new Vector3(v.X * c + v.Z * s, v.Y, -v.X * s + v.Z * c);
        }

        static Vector3 Normal(Vector3 v)
        {
            float l = v.Length();
            return l > 1e-5f ? v / l : Vector3.UnitZ;
        }

        // ------------------------------------------------------------------ test and debugging hooks

        public void DebugPlaceBall(Vector3 pos, Vector3 vel, int lastTouchPlayer)
        {
            SetPhase(MatchPhase.Live);
            Owner = -1;
            foreach (Footballer p in Players) p.Holding = false;
            Ball.State = new BallState { Position = pos, Velocity = vel };
            LastTouch = lastTouchPlayer;
            _passTarget = -1;
            _shotLive = false;
        }

        public void DebugGiveBall(int playerId)
        {
            if (Phase != MatchPhase.Live) SetPhase(MatchPhase.Live);
            Footballer p = Players[playerId];
            Ball.State = new BallState { Position = new Vector3(p.Pos.X + p.Dir.X * 0.45f, R, p.Pos.Z + p.Dir.Z * 0.45f) };
            TakeBall(p);
        }

        public void DebugFoul(int fouledId, int foulerId) => AwardFoul(Players[fouledId], Players[foulerId]);

        public void DebugKick(int playerId, BallState launch, MatchEventKind kind)
        {
            if (Phase != MatchPhase.Live) SetPhase(MatchPhase.Live);
            Footballer p = Players[playerId];
            p.Pos = MatchField.Flat(launch.Position);
            Owner = -1;
            Ball.State = launch;
            KickBall(p, launch.Velocity, launch.Spin, kind, -1, kind == MatchEventKind.Shot);
        }
    }
}
