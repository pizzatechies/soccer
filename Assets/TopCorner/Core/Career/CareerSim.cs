using TopCorner.Core.Match;

namespace TopCorner.Core.Career
{
    /// <summary>
    /// Plays a whole league game with the real match engine, AI against AI, and returns the score.
    /// It touches nothing shared, so several can run on background threads at once.
    /// </summary>
    public static class CareerSim
    {
        /// <summary>Steps allowed before giving up: two halves plus generous stoppage time.</summary>
        const int StepLimit = 60 * 60 * 12;

        public static void Play(Club home, Club away, uint seed, out int homeGoals, out int awayGoals, float[] homeSkills = null, float[] awaySkills = null)
        {
            var config = new MatchConfig
            {
                Home = home, Away = away, UserControlled = false, HoldPauses = false, SwipeSetPieces = false,
                HomeSkills = homeSkills, AwaySkills = awaySkills,
            };
            var sim = new MatchSim(config, seed == 0 ? 1u : seed);
            var none = default(MatchInput);
            for (int i = 0; i < StepLimit && sim.Phase != MatchPhase.FullTime; i++) sim.Step(none);
            homeGoals = sim.Score[0];
            awayGoals = sim.Score[1];
        }
    }
}
