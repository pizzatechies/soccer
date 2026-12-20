using System.Collections.Generic;
using System.Numerics;
using TopCorner.Core;

namespace TopCorner.Core.Tests
{
    static class SimTestUtil
    {
        public static readonly Vector3 Spot20 = new Vector3(0f, Pitch.BallRadius, -20f);

        public static KeeperSkill MidKeeper => new KeeperSkill
        {
            Reaction = 0.3f, DiveSpeed = 4.5f, SlideMax = 1.25f, JumpReach = 0.55f, ErrorStd = 0.35f, CurlRead = 0.3f,
        };

        public static ShotSimulator Shoot(ShotSetup setup, Vector3 target, float speed, float curl = 0f, float seconds = 5f)
        {
            var sim = new ShotSimulator(setup);
            sim.Kick(ShotSolver.Solve(setup.BallStart, target, speed, curl));
            float t = 0f;
            while (t < seconds)
            {
                sim.Advance(1f / 60f);
                t += 1f / 60f;
            }
            return sim;
        }

        public static bool HasEvent(ShotSimulator sim, ShotEventKind kind)
        {
            foreach (var e in sim.Events) if (e.Kind == kind) return true;
            return false;
        }

        public static ShotSetup Open(Vector3 start)
        {
            return new ShotSetup { BallStart = start };
        }

        public static ShotSetup WithKeeper(Vector3 start, KeeperSkill skill, uint seed)
        {
            return new ShotSetup { BallStart = start, Keeper = new KeeperBrain(skill, 0f, new Rng(seed)) };
        }

        public static List<WallPlayer> Wall(float z, params float[] xs)
        {
            var list = new List<WallPlayer>();
            foreach (float x in xs) list.Add(new WallPlayer { X = x, Z = z });
            return list;
        }
    }
}
