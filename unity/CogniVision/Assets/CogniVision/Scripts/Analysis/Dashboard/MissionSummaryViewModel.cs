using System.Collections.Generic;

namespace CogniVision.Analysis.Dashboard
{
    /// <summary>SPEC.md section 13.4 "Mission Summary card": galaxy, mission status, rocket
    /// skin, newly unlocked content, scenery asteroids and mission events shown. A separate,
    /// visually distinct card at the bottom of either the Results Dashboard or the Training
    /// Report -- never among the assessment cards, never uses band colors, and carries no
    /// computation of its own: every field here is already decided elsewhere (session
    /// record, mission-progression unlock rule section 2.5, scenery log) and simply passed
    /// through.</summary>
    public static class MissionSummaryViewModel
    {
        public sealed class Model
        {
            public string Galaxy;
            public bool MissionCompleted;
            public bool MissionStatusKnown;
            public string RocketSkin;
            public List<string> NewlyUnlocked; // e.g. "New galaxy unlocked: Crystal Expanse.", "New ship: Explorer."
            public int SceneryAsteroidsShown;
            public int MissionEventsShown;
        }

        public static Model Build(
            string galaxy,
            bool missionCompleted,
            bool missionStatusKnown,
            string rocketSkin,
            List<string> newlyUnlocked,
            int sceneryAsteroidsShown,
            int missionEventsShown)
        {
            return new Model
            {
                Galaxy = galaxy,
                MissionCompleted = missionCompleted,
                MissionStatusKnown = missionStatusKnown,
                RocketSkin = rocketSkin,
                NewlyUnlocked = newlyUnlocked ?? new List<string>(),
                SceneryAsteroidsShown = sceneryAsteroidsShown,
                MissionEventsShown = missionEventsShown,
            };
        }
    }
}
