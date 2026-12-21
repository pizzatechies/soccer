using System;
using System.Numerics;

namespace TopCorner.Core.Match
{
    public sealed partial class MatchSim
    {
        readonly float[] _idle = new float[2];

        /// <summary>One person's control of team t: move, switch, press, tackle, pass and shoot.</summary>
        void UserControl(int t, in MatchInput input)
        {
            if (_ctl[t] < 0 || Players[_ctl[t]].Team != t || Players[_ctl[t]].IsKeeper)
                _ctl[t] = NearestToBall(t, -1).Id;
            Footballer c = Players[_ctl[t]];

            Vector3 move = MatchField.Flat(input.Move);
            float m = move.Length();
            if (m > 1f)
            {
                move /= m;
                m = 1f;
            }
            _idle[t] = m < 0.15f ? _idle[t] + Dt : 0f;
            bool haveBall = Owner == c.Id;
            bool defending = Defending(t);

            if (!haveBall)
            {
                Footballer nearest = NearestToBall(t, -1);
                if (input.Switch)
                {
                    Footballer next = NearestToBall(t, c.Id);
                    if (next != null) _ctl[t] = next.Id;
                }
                else if ((defending || Owner < 0) && _idle[t] > 0.5f && nearest != null && nearest.Id != c.Id &&
                         MatchField.FlatDistance(nearest.Pos, Ball.Position) + 3f < MatchField.FlatDistance(c.Pos, Ball.Position) &&
                         nearest.Id != _passTarget)
                {
                    _ctl[t] = nearest.Id;
                }
                c = Players[_ctl[t]];
            }
            if (!c.CanAct) return;

            if (input.PressHeld && defending)
            {
                Footballer carrier = Players[Owner];
                c.Target = carrier.Pos + MatchField.Flat(carrier.Vel) * 0.25f;
                c.Sprinting = true;
                c.TargetSpeed = 0f;
                if (MatchField.FlatDistance(c.Pos, carrier.Pos) < 1.1f && c.TackleCooldown <= 0f) Tackle(c);
            }
            else if (m > 0.1f)
            {
                c.Target = c.Pos + move * 4f;
                c.Sprinting = input.Sprint;
                c.TargetSpeed = m * (input.Sprint ? SprintSpeed : JogSpeed) * c.Pace;
            }
            else
            {
                c.Target = c.Pos;
                c.Sprinting = false;
                c.TargetSpeed = 0f;
            }

            if (input.Tackle && defending) Tackle(c);
            if (Phase != MatchPhase.Live) return;

            if (haveBall)
            {
                Vector3 aim = m > 0.2f ? move : c.Dir;
                if (input.Pass || input.Through)
                {
                    Footballer to = PickReceiver(c, aim);
                    if (to != null) PassTo(c, to, input.Through);
                    else PassToPoint(c, MatchField.ClampToPitch(c.Pos + aim * 14f, 1f), -1, MatchEventKind.Pass, false);
                    return;
                }
                if (input.ShootHeld) _charge[t] = Math.Min(1f, _charge[t] + Dt / 0.9f);
                else if (_charge[t] > 0f)
                {
                    float power = _charge[t];
                    _charge[t] = 0f;
                    UserShoot(c, power, move, m);
                }
            }
            else
            {
                _charge[t] = 0f;
            }
        }

        /// <summary>Your shot: power from how long Shoot was held; the stick's sideways part picks the side of the goal.</summary>
        void UserShoot(Footballer c, float power, Vector3 move, float stick)
        {
            int end = MatchField.AttackEnd(c.Team);
            float aimX;
            if (stick > 0.2f) aimX = Math.Max(-3.2f, Math.Min(3.2f, MatchField.DirToEnd(move, end).X / Math.Max(0.2f, stick) * 3.2f));
            else aimX = MatchField.ToEnd(Keeper(1 - c.Team).Pos, end).X > 0f ? -2.4f : 2.4f;
            float aimY = 0.3f + power * 1.7f;
            Shoot(c, 0.2f + 0.8f * power, aimX, aimY);
        }
    }
}
