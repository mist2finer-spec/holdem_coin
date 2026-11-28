using Newtonsoft.Json.Linq;

namespace IslandGame
{
    // Reads the tutorial marker the kernel puts on the map (rpg-tutorial-stage.ts, map.tutorialStage).
    // A tutorial map keeps the mount-zone presentation (side camera, kit hero) but has no mount zone scene to stream.
    public static class TutorialStageMap
    {
        public const string Key = "tutorialStage";

        public static bool IsActive(JObject map)
        {
            if (map == null)
            {
                return false;
            }

            var value = map[Key];
            return value != null && value.Type == JTokenType.String;
        }

        public static string StageId(JObject map)
        {
            return IsActive(map) ? (string)map[Key] : null;
        }
    }
}
