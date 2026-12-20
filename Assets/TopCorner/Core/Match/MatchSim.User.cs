using System;
using System.Numerics;

namespace TopCorner.Core.Match
{
    public sealed partial class MatchSim
    {
        float _idle;

        void UserControl(in MatchInput input)
        {
            if (Controlled < 0 || Players[Controlled].Team != 0 || Players[Controlled].IsKeeper)
                Controlled = NearestToBall(0, -1).Id;
            Footballer c = Players[Controlled];

            Vector3 move = MatchField.Flat(input.Move);
            float m = move.Length();
            if (m > 1f)
            {
                move /= m;
                m = 1f;
            }
            _idle = m < 0.15f ? _idle + Dt : 0f;
            bool haveBall = Owner == c.Id;
            bool defending = UserDefending;

            if (!haveBall)
            {
                Footballer nearest = NearestToBall(0, -1);
                if (input.Switch)
                {
                    Footballer next = NearestToBall(0, c.Id);
                    if (next != null) Controlled = next.Id;
                }
                else if ((defending || Owner < 0) && _idle > 0.5f && nearest != null && nearest.Id != c.Id &&
                         MatchField.FlatDistance(nearest.Pos, Ball.Position) + 3f < MatchField.FlatDistance(c.Pos, Ball.Position) &&
                         nearest.Id != _passTarget)
                {
                    Controlled = nearest.Id;
                }
                c = Players[Controlled];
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
                if (input.ShootHeld) ShootCharge = Math.Min(1f, ShootCharge + Dt / 0.9f);
                else if (ShootCharge > 0f)
                {
                    float power = ShootCharge;
                    ShootCharge = 0f;
                    UserShoot(c, power, move, m);
                }
            }
            else
            {
                ShootCharge = 0f;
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
