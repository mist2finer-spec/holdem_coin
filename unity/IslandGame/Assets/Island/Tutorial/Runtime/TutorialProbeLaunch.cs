using System;

namespace IslandGame
{
    // Pure rule for "is this an Android validation probe launch?" (no Unity calls, covered by EditMode tests).
    // Only the intent extra keys the probes read count. Other extras do not: the generated Unity activity always
    // adds its own "unity" extra (command line), so "any extra present" would be true on every launch.
    public static class TutorialProbeLaunch
    {
        // Keep in step with the start-guard extras of Assets/Island/Runtime/*Probe.cs (checked by an EditMode test).
        public static readonly string[] ProbeExtraKeys =
        {
            "action_probe",
            "arena_probe",
            "elemental_probe",
            "environment_probe",
            "lightning_probe",
            "mount_probe",
        };

        // readStringExtra returns the string extra for a key, or null when the intent does not carry it.
        public static bool IsProbeLaunch(Func<string, string> readStringExtra)
        {
            if (readStringExtra == null)
            {
                return false;
            }

            foreach (var key in ProbeExtraKeys)
            {
                if (!string.IsNullOrEmpty(readStringExtra(key)))
                {
                    return true;
                }
            }

            return false;
        }
    }
}
