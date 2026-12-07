using Newtonsoft.Json.Linq;

namespace IslandGame
{
    // Builds the local kernel boot for a tutorial stage. The stage geometry (start, end, walk half width) comes from
    // the scene's stage anchors; the hero kit and run options use the same helpers as the practice boot
    // (Battle3DAssets.WithHeroKit / WithRunOptions), so the tutorial hero is the current game hero.
    public static class TutorialStageBoot
    {
        public const string TraversalProfile = "source-run-v2";
        public const int Seed = 111;

        public static JObject Build(string stageId, float startX, float endX, float halfWidth)
        {
            var stage = new JObject
            {
                { "id", stageId },
                { "startX", startX },
                { "endX", endX },
                { "halfWidth", halfWidth },
            };

            var boot = new JObject
            {
                { "mode", "mount" },
                { "seed", Seed },
                { "traversalProfile", TraversalProfile },
                { "tutorial", stage },
            };

            return Battle3DAssets.WithRunOptions(Battle3DAssets.WithHeroKit(boot));
        }

        public static JObject Build(TutorialStageEnvironment environment)
        {
            return Build(environment.StageId, environment.StartPoint.x, environment.EndPoint.x, environment.WalkHalfWidth);
        }
    }
}
