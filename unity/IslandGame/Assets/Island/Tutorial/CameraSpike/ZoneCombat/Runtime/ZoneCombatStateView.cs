using Newtonsoft.Json.Linq;

namespace IslandGame
{
    // Zone combat camera spike (2026-11-25): the only place the spike reads the kernel snapshot (patch rule 3).
    // Reads: mountSunday/routeStage/room/hero.x/mobs[hp, room, pack, spawnSide] of the state and map.path[x, z].
    public sealed class ZoneCombatStateView
    {
        float[] pathX = new float[0];
        float[] pathZ = new float[0];

        // A mountain-zone map (not the boss arena). The school map counts as an ordinary map here (director 2026-11-25):
        // no special case for the tutorial; with no mob waves the shot simply stays on the side.
        public static bool IsMountZone(JObject state)
        {
            return state != null && (bool?)state["mountSunday"] == true && (string)state["routeStage"] == "mount";
        }

        // The spike drives shots (and shows its test buttons) only while a kernel combat session is live on a mountain-zone
        // map of the shot set's room (onlyRoom < 0: every room). The lobby has no live session (its last state may linger).
        public static bool IsCombatZone(bool sessionActive, JObject state, int onlyRoom)
        {
            return sessionActive && IsMountZone(state) && (onlyRoom < 0 || Room(state) == onlyRoom);
        }

        public static int Room(JObject state)
        {
            return (int)NativeCombatPresentation.N(state?["room"], -1);
        }

        // Hero x in metres (kernel cm / 100).
        public static float HeroX(JObject state)
        {
            return NativeCombatPresentation.N(state?["hero"]?["x"]) / 100f;
        }

        // Living mobs of the current room per wave.
        public static void ReadWaves(JObject state, ZoneWaveSnapshot into)
        {
            into.Clear();
            var mobs = state?["mobs"] as JArray;
            if (mobs == null)
            {
                return;
            }

            int room = Room(state);
            for (int i = 0; i < mobs.Count; i++)
            {
                var m = mobs[i];
                if (NativeCombatPresentation.N(m["hp"]) <= 0 || (int)NativeCombatPresentation.N(m["room"], room) != room)
                {
                    continue;
                }

                into.AddLiving((int)NativeCombatPresentation.N(m["pack"], -1), (int)NativeCombatPresentation.N(m["spawnSide"], 1));
            }
        }

        // Camera shot tuner (mobs from behind): x in metres of the front-most living mob of one wave in the current room.
        // seen = false when that wave has no living mob.
        public static float WaveFrontX(JObject state, int pack, out bool seen)
        {
            seen = false;
            float front = float.MinValue;
            var mobs = state?["mobs"] as JArray;
            if (mobs == null)
            {
                return front;
            }

            int room = Room(state);
            for (int i = 0; i < mobs.Count; i++)
            {
                var m = mobs[i];
                bool living = NativeCombatPresentation.N(m["hp"]) > 0 && (int)NativeCombatPresentation.N(m["room"], room) == room;
                if (living && (int)NativeCombatPresentation.N(m["pack"], -1) == pack)
                {
                    seen = true;
                    front = UnityEngine.Mathf.Max(front, NativeCombatPresentation.N(m["x"]) / 100f);
                }
            }

            return front;
        }

        // Copies map.path into the sampler (once per map). Returns false when the map has no path.
        public bool LoadPath(JObject map, PathTangentSampler into)
        {
            var points = map?["path"] as JArray;
            if (points == null || points.Count == 0)
            {
                into.Clear();
                return false;
            }

            if (pathX.Length < points.Count)
            {
                pathX = new float[points.Count];
                pathZ = new float[points.Count];
            }

            for (int i = 0; i < points.Count; i++)
            {
                pathX[i] = NativeCombatPresentation.N(points[i]["x"]);
                pathZ[i] = NativeCombatPresentation.N(points[i]["z"]);
            }

            into.Load(pathX, pathZ, points.Count);
            return true;
        }
    }
}
