using System;
using System.Collections.Generic;
using System.IO;
using System.Numerics;

namespace TopCorner.Core.Match
{
    /// <summary>One player as the screen needs them: where they are and how they are moving and posing.</summary>
    public struct PlayerFrame
    {
        public Vector3 Pos, Vel, Dir;
        public float RunPhase, KickAnim, TackleAnim, HeaderAnim, DiveAnim, DiveSide, DiveHeight;
        public bool Holding, Celebrating;
    }

    /// <summary>A match event with the host's running number, so the guest can tell new events from repeats.</summary>
    public struct NumberedEvent
    {
        public uint Seq;
        public MatchEvent Event;
    }

    /// <summary>
    /// Everything a guest's screen needs from the host's match at one moment: clock, phase, score, ball,
    /// all 22 players, stats, and the latest events. About 600 bytes once written, so it fits one packet.
    /// </summary>
    public sealed class SnapshotFrame
    {
        public const byte FormatVersion = 2;

        public uint Seq;
        /// <summary>Which match between these two phones: 0 for the first, then one more for each rematch.</summary>
        public byte Round;
        public float Time, PhaseTime, Clock;
        public MatchPhase Phase;
        public int Half;
        public int Score0, Score1;
        public int Owner = -1, PassTarget = -1, Controlled0 = -1, Controlled1 = -1;
        public float Charge0, Charge1;
        public RestartKind RestartKind;
        public int RestartTeam, RestartTaker;
        public BallState Ball;
        public readonly PlayerFrame[] Players = new PlayerFrame[22];
        public readonly int[] Shots = new int[2], OnTarget = new int[2], Fouls = new int[2], Corners = new int[2];
        public readonly float[] Possession = new float[2];
        public readonly List<GoalRecord> Goals = new List<GoalRecord>();
        public readonly List<NumberedEvent> Events = new List<NumberedEvent>();

        // ------------------------------------------------------------------ writing and reading

        public byte[] ToBytes()
        {
            using var ms = new MemoryStream(768);
            using var w = new BinaryWriter(ms);
            w.Write(FormatVersion);
            w.Write(Seq);
            w.Write(Round);
            w.Write(Time);
            w.Write(PhaseTime);
            w.Write(Clock);
            w.Write((byte)Phase);
            w.Write((byte)Half);
            w.Write((byte)Score0);
            w.Write((byte)Score1);
            w.Write((sbyte)Owner);
            w.Write((sbyte)PassTarget);
            w.Write((sbyte)Controlled0);
            w.Write((sbyte)Controlled1);
            w.Write(Unit(Charge0));
            w.Write(Unit(Charge1));
            w.Write((byte)RestartKind);
            w.Write((byte)RestartTeam);
            w.Write((sbyte)RestartTaker);
            Vec(w, Ball.Position, 100f);
            Vec(w, Ball.Velocity, 100f);
            Vec(w, Ball.Spin, 100f);
            foreach (PlayerFrame p in Players)
            {
                Vec(w, p.Pos, 100f);
                w.Write(Short(p.Vel.X * 100f));
                w.Write(Short(p.Vel.Z * 100f));
                w.Write(Short(MathF.Atan2(p.Dir.X, p.Dir.Z) * 10000f));
                w.Write(p.RunPhase);
                w.Write(Unit(p.KickAnim));
                w.Write(Unit(p.TackleAnim));
                w.Write(Unit(p.HeaderAnim));
                w.Write(Unit(p.DiveAnim));
                w.Write((sbyte)Math.Sign(p.DiveSide));
                w.Write(Unit(p.DiveHeight));
                w.Write((byte)((p.Holding ? 1 : 0) | (p.Celebrating ? 2 : 0)));
            }
            for (int t = 0; t < 2; t++)
            {
                w.Write((byte)Math.Min(255, Shots[t]));
                w.Write((byte)Math.Min(255, OnTarget[t]));
                w.Write((byte)Math.Min(255, Fouls[t]));
                w.Write((byte)Math.Min(255, Corners[t]));
                w.Write(Possession[t]);
            }
            int goals = Math.Min(40, Goals.Count);
            w.Write((byte)goals);
            for (int i = Goals.Count - goals; i < Goals.Count; i++)
            {
                w.Write((byte)Goals[i].Team);
                w.Write((byte)Goals[i].Minute);
                w.Write((byte)Goals[i].Number);
            }
            int events = Math.Min(32, Events.Count);
            w.Write((byte)events);
            for (int i = Events.Count - events; i < Events.Count; i++)
            {
                NumberedEvent e = Events[i];
                w.Write(e.Seq);
                w.Write((byte)e.Event.Kind);
                w.Write((sbyte)e.Event.Team);
                w.Write((sbyte)e.Event.Player);
                Vec(w, e.Event.Pos, 100f);
                w.Write(e.Event.Value);
            }
            w.Flush();
            return ms.ToArray();
        }

        /// <summary>Reads a frame, or returns null for anything that isn't a whole frame of this version.</summary>
        public static SnapshotFrame FromBytes(byte[] data, int offset, int count)
        {
            try
            {
                using var ms = new MemoryStream(data, offset, count, false);
                using var r = new BinaryReader(ms);
                if (r.ReadByte() != FormatVersion) return null;
                var f = new SnapshotFrame
                {
                    Seq = r.ReadUInt32(),
                    Round = r.ReadByte(),
                    Time = r.ReadSingle(),
                    PhaseTime = r.ReadSingle(),
                    Clock = r.ReadSingle(),
                    Phase = (MatchPhase)r.ReadByte(),
                    Half = r.ReadByte(),
                    Score0 = r.ReadByte(),
                    Score1 = r.ReadByte(),
                    Owner = r.ReadSByte(),
                    PassTarget = r.ReadSByte(),
                    Controlled0 = r.ReadSByte(),
                    Controlled1 = r.ReadSByte(),
                    Charge0 = r.ReadByte() / 255f,
                    Charge1 = r.ReadByte() / 255f,
                    RestartKind = (RestartKind)r.ReadByte(),
                    RestartTeam = r.ReadByte(),
                    RestartTaker = r.ReadSByte(),
                };
                f.Ball = new BallState { Position = ReadVec(r, 100f), Velocity = ReadVec(r, 100f), Spin = ReadVec(r, 100f) };
                for (int i = 0; i < 22; i++)
                {
                    var p = new PlayerFrame { Pos = ReadVec(r, 100f) };
                    p.Vel = new Vector3(r.ReadInt16() / 100f, 0f, r.ReadInt16() / 100f);
                    float a = r.ReadInt16() / 10000f;
                    p.Dir = new Vector3(MathF.Sin(a), 0f, MathF.Cos(a));
                    p.RunPhase = r.ReadSingle();
                    p.KickAnim = r.ReadByte() / 255f;
                    p.TackleAnim = r.ReadByte() / 255f;
                    p.HeaderAnim = r.ReadByte() / 255f;
                    p.DiveAnim = r.ReadByte() / 255f;
                    p.DiveSide = r.ReadSByte();
                    p.DiveHeight = r.ReadByte() / 255f;
                    byte flags = r.ReadByte();
                    p.Holding = (flags & 1) != 0;
                    p.Celebrating = (flags & 2) != 0;
                    f.Players[i] = p;
                }
                for (int t = 0; t < 2; t++)
                {
                    f.Shots[t] = r.ReadByte();
                    f.OnTarget[t] = r.ReadByte();
                    f.Fouls[t] = r.ReadByte();
                    f.Corners[t] = r.ReadByte();
                    f.Possession[t] = r.ReadSingle();
                }
                int goals = r.ReadByte();
                for (int i = 0; i < goals; i++) f.Goals.Add(new GoalRecord { Team = r.ReadByte(), Minute = r.ReadByte(), Number = r.ReadByte() });
                int events = r.ReadByte();
                for (int i = 0; i < events; i++)
                {
                    uint seq = r.ReadUInt32();
                    var kind = (MatchEventKind)r.ReadByte();
                    int team = r.ReadSByte(), player = r.ReadSByte();
                    Vector3 pos = ReadVec(r, 100f);
                    float value = r.ReadSingle();
                    f.Events.Add(new NumberedEvent { Seq = seq, Event = new MatchEvent(kind, team, player, pos, value) });
                }
                if (!Valid(f)) return null;
                return f;
            }
            catch (EndOfStreamException)
            {
                return null;
            }
        }

        static bool Valid(SnapshotFrame f)
        {
            if (!Enum.IsDefined(typeof(MatchPhase), f.Phase) || !Enum.IsDefined(typeof(RestartKind), f.RestartKind)) return false;
            bool Id(int id) => id >= -1 && id < 22;
            return Id(f.Owner) && Id(f.PassTarget) && Id(f.Controlled0) && Id(f.Controlled1) && Id(f.RestartTaker) && f.RestartTeam <= 1 &&
                   float.IsFinite(f.Time) && float.IsFinite(f.Clock) && float.IsFinite(f.PhaseTime);
        }

        static byte Unit(float v) => (byte)Math.Round(Math.Max(0f, Math.Min(1f, v)) * 255f);
        static short Short(float v) => (short)Math.Max(short.MinValue, Math.Min(short.MaxValue, Math.Round(v)));

        static void Vec(BinaryWriter w, Vector3 v, float scale)
        {
            w.Write(Short(v.X * scale));
            w.Write(Short(v.Y * scale));
            w.Write(Short(v.Z * scale));
        }

        static Vector3 ReadVec(BinaryReader r, float scale) => new Vector3(r.ReadInt16() / scale, r.ReadInt16() / scale, r.ReadInt16() / scale);
    }

    public sealed partial class MatchSim
    {
        /// <summary>The host's match as a frame for the guest, with the given recent events.</summary>
        public SnapshotFrame Capture(uint seq, IEnumerable<NumberedEvent> recentEvents, byte round = 0)
        {
            var f = new SnapshotFrame
            {
                Seq = seq, Round = round, Time = Time, PhaseTime = PhaseTime, Clock = Clock, Phase = Phase, Half = Half,
                Score0 = Score[0], Score1 = Score[1], Owner = Owner, PassTarget = _passTarget,
                Controlled0 = _ctl[0], Controlled1 = _ctl[1], Charge0 = _charge[0], Charge1 = _charge[1],
                RestartKind = Restart.Kind, RestartTeam = Restart.Team, RestartTaker = Restart.Taker,
                Ball = Ball.State,
            };
            for (int i = 0; i < 22; i++)
            {
                Footballer p = Players[i];
                f.Players[i] = new PlayerFrame
                {
                    Pos = p.Pos, Vel = p.Vel, Dir = p.Dir, RunPhase = p.RunPhase, KickAnim = p.KickAnim, TackleAnim = p.TackleAnim,
                    HeaderAnim = p.HeaderAnim, DiveAnim = p.DiveAnim, DiveSide = p.DiveSide, DiveHeight = p.DiveHeight,
                    Holding = p.Holding, Celebrating = p.Celebrating,
                };
            }
            for (int t = 0; t < 2; t++)
            {
                f.Shots[t] = Stats.Shots[t];
                f.OnTarget[t] = Stats.OnTarget[t];
                f.Fouls[t] = Stats.Fouls[t];
                f.Corners[t] = Stats.Corners[t];
                f.Possession[t] = Stats.Possession[t];
            }
            f.Goals.AddRange(Stats.Goals);
            if (recentEvents != null) f.Events.AddRange(recentEvents);
            return f;
        }

        /// <summary>
        /// Makes this match look like the host's, blending from frame a to frame b by t (0..1) for smooth
        /// movement between packets. Used only on the guest, whose match is never stepped. Positions blend;
        /// everything else (phase, score, who has the ball) comes from b.
        /// </summary>
        public void ApplyFrame(SnapshotFrame a, SnapshotFrame b, float t)
        {
            if (b == null) return;
            if (a == null || a.Phase != b.Phase || a.Half != b.Half) a = b;
            t = Math.Max(0f, Math.Min(1f, t));
            Time = Lerp(a.Time, b.Time, t);
            PhaseTime = Lerp(a.PhaseTime, b.PhaseTime, t);
            Clock = Lerp(a.Clock, b.Clock, t);
            Phase = b.Phase;
            Half = b.Half;
            Score[0] = b.Score0;
            Score[1] = b.Score1;
            Owner = b.Owner;
            _passTarget = b.PassTarget;
            _ctl[0] = b.Controlled0;
            _ctl[1] = b.Controlled1;
            _charge[0] = b.Charge0;
            _charge[1] = b.Charge1;
            Restart = new RestartInfo { Kind = b.RestartKind, Team = b.RestartTeam, Taker = b.RestartTaker, Spot = Restart.Spot };

            bool jump = Vector3.Distance(a.Ball.Position, b.Ball.Position) > 8f;
            Ball.State = jump ? b.Ball : new BallState
            {
                Position = Vector3.Lerp(a.Ball.Position, b.Ball.Position, t),
                Velocity = Vector3.Lerp(a.Ball.Velocity, b.Ball.Velocity, t),
                Spin = b.Ball.Spin,
            };
            for (int i = 0; i < 22; i++)
            {
                PlayerFrame pa = a.Players[i], pb = b.Players[i];
                Footballer p = Players[i];
                bool teleport = Vector3.Distance(pa.Pos, pb.Pos) > 6f;
                float k = teleport ? 1f : t;
                p.Pos = Vector3.Lerp(pa.Pos, pb.Pos, k);
                p.Vel = Vector3.Lerp(pa.Vel, pb.Vel, k);
                Vector3 dir = Vector3.Lerp(pa.Dir, pb.Dir, k);
                p.Dir = dir.LengthSquared() > 1e-4f ? Vector3.Normalize(dir) : pb.Dir;
                p.RunPhase = Lerp(pa.RunPhase, pb.RunPhase, k);
                p.KickAnim = Lerp(pa.KickAnim, pb.KickAnim, k);
                p.TackleAnim = Lerp(pa.TackleAnim, pb.TackleAnim, k);
                p.HeaderAnim = Lerp(pa.HeaderAnim, pb.HeaderAnim, k);
                p.DiveAnim = Lerp(pa.DiveAnim, pb.DiveAnim, k);
                p.DiveSide = pb.DiveSide;
                p.DiveHeight = pb.DiveHeight;
                p.Holding = pb.Holding;
                p.Celebrating = pb.Celebrating;
                p.Target = p.Pos;
            }
            for (int s = 0; s < 2; s++)
            {
                Stats.Shots[s] = b.Shots[s];
                Stats.OnTarget[s] = b.OnTarget[s];
                Stats.Fouls[s] = b.Fouls[s];
                Stats.Corners[s] = b.Corners[s];
                Stats.Possession[s] = b.Possession[s];
            }
            Stats.Goals.Clear();
            Stats.Goals.AddRange(b.Goals);
        }

        static float Lerp(float a, float b, float t) => a + (b - a) * t;
    }
}
