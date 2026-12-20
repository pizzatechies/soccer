using System;
using System.Collections.Generic;
using System.Numerics;

namespace TopCorner.Core
{
    /// <summary>One kick's challenge: where the ball sits and what stands between it and the net.</summary>
    public sealed class KickPlan
    {
        public Vector3 BallPos;
        public int WallCount;
        public KeeperSkill Keeper;
        public float KeeperHomeX;
        public List<Target> Targets = new List<Target>();
        public Vector3 Wind;
    }

    /// <summary>The difficulty curve: everything gets harder as the run's goals pile up.</summary>
    public static class Difficulty
    {
        /// <summary>Goals at which the curve tops out.</summary>
        public const int FullDifficultyGoals = 25;
        public const float WallSpacing = 0.55f;
        public const float TargetRadius = 0.5f;
        /// <summary>The first few kicks are open, so a new player scores before meeting a wall.</summary>
        public const int FirstWallGoals = 4;

        public static KickPlan Plan(int goals, Rng rng)
        {
            float t = Clamp01(goals / (float)FullDifficultyGoals);
            var plan = new KickPlan();

            float distance = Math.Max(14f, Math.Min(32f, Lerp(16f, 30f, t) + rng.Range(-1.5f, 1.5f)));
            float maxAngle = Lerp(0f, 35f, t) * (float)Math.PI / 180f;
            float angle = maxAngle > 0f ? rng.Range(-maxAngle, maxAngle) : 0f;
            plan.BallPos = new Vector3(distance * (float)Math.Sin(angle), Pitch.BallRadius, -distance * (float)Math.Cos(angle));

            plan.WallCount = WallCountFor(goals);
            plan.Keeper = new KeeperSkill
            {
                Reaction = Lerp(0.5f, 0.16f, t),
                DiveSpeed = Lerp(2.6f, 6f, t),
                SlideMax = Lerp(0.8f, 1.5f, t),
                JumpReach = 0.55f,
                ErrorStd = Lerp(0.8f, 0.15f, t),
                CurlRead = Lerp(0f, 0.6f, t),
            };

            // The keeper edges toward the ball's side, and back toward the far post when a wall guards the near one.
            float home = Clamp(plan.BallPos.X * 0.12f, -0.9f, 0.9f);
            if (plan.WallCount > 0 && Math.Abs(plan.BallPos.X) > 0.5f) home -= Math.Sign(plan.BallPos.X) * 0.4f;
            plan.KeeperHomeX = Clamp(home, -1.2f, 1.2f);

            int targets = goals >= 10 ? 2 : goals >= 3 ? 1 : 0;
            var corners = new List<Vector2>
            {
                new Vector2(-3.1f, 1.95f), new Vector2(3.1f, 1.95f), new Vector2(-3.1f, 0.5f), new Vector2(3.1f, 0.5f),
            };
            for (int i = 0; i < targets; i++)
            {
                int pick = rng.Range(0, corners.Count);
                plan.Targets.Add(new Target { X = corners[pick].X, Y = corners[pick].Y, Radius = TargetRadius });
                corners.RemoveAt(pick);
            }

            if (goals >= 12)
            {
                float speed = rng.Range(1f, Lerp(2f, 6f, t));
                plan.Wind = new Vector3(rng.Chance(0.5f) ? speed : -speed, 0f, 0f);
            }

            return plan;
        }

        public static int WallCountFor(int goals)
        {
            if (goals < FirstWallGoals) return 0;
            return Math.Min(5, 2 + (goals - FirstWallGoals) / 4);
        }

        /// <summary>
        /// A wall 9.15 m from the ball, square to the line to the goal's centre, its outer man on the
        /// line from the ball to the near post and the rest stepping across toward the far post.
        /// </summary>
        public static List<WallPlayer> BuildWall(Vector3 ballPos, int count)
        {
            var wall = new List<WallPlayer>();
            if (count <= 0) return wall;

            Vector2 ball = new Vector2(ballPos.X, ballPos.Z);
            Vector2 dir = Vector2.Normalize(-ball);
            Vector2 right = new Vector2(dir.Y, -dir.X);
            Vector2 center = ball + dir * Pitch.WallDistance;

            Vector2 first;
            Vector2 step;
            if (Math.Abs(ballPos.X) < 1f)
            {
                // Straight on: a wall centred on the line to goal.
                first = center - right * (WallSpacing * (count - 1) * 0.5f);
                step = right * WallSpacing;
            }
            else
            {
                float side = Math.Sign(ballPos.X);
                Vector2 post = new Vector2(side * Pitch.GoalHalfWidth, 0f);
                Vector2 toPost = Vector2.Normalize(post - ball);
                // Where the ball-to-near-post line meets the wall line.
                float along = Pitch.WallDistance / Vector2.Dot(toPost, dir);
                Vector2 onLine = ball + toPost * along;
                float outward = Vector2.Dot(post - center, right) >= 0f ? 1f : -1f;
                first = onLine + right * (outward * 0.15f);
                step = -right * (outward * WallSpacing);
            }

            for (int i = 0; i < count; i++)
            {
                Vector2 p = first + step * i;
                wall.Add(new WallPlayer { X = p.X, Z = p.Y });
            }
            return wall;
        }

        public static ShotSetup ToSetup(KickPlan plan, Rng rng)
        {
            return new ShotSetup
            {
                BallStart = plan.BallPos,
                Wind = plan.Wind,
                Wall = BuildWall(plan.BallPos, plan.WallCount),
                Targets = new List<Target>(plan.Targets),
                Keeper = new KeeperBrain(plan.Keeper, plan.KeeperHomeX, new Rng(rng.NextUInt())),
            };
        }

        static float Lerp(float a, float b, float t)
        {
            return a + (b - a) * t;
        }

        static float Clamp01(float v)
        {
            return v < 0f ? 0f : v > 1f ? 1f : v;
        }

        static float Clamp(float v, float min, float max)
        {
            return Math.Max(min, Math.Min(max, v));
        }
    }
}
