using UnityEngine;

namespace IslandGame
{
    // Zone combat camera spike (2026-11-25, throwaway): keeps exactly one spike bound to the live game client.
    // The first run goes TutorialSchool (its own IslandApp) -> Island.unity (a new IslandApp); the run-time host
    // survives the scene change, so its spike must follow the new app (camshot-build-20261125 first-run FAIL).
    public static class ZoneCombatSpikeBinding
    {
        public const string SpikeName = "Zone combat camera spike";

        // Returns the spike bound to app: the given one (rebound when its app was replaced or destroyed) or a new one
        // under parent.
        public static ZoneCombatCameraSpike Ensure(ZoneCombatCameraSpike spike, IslandApp app, ZoneCombatShotSet set, Transform parent)
        {
            if (!app || !set)
            {
                return spike;
            }

            if (!spike)
            {
                var go = new GameObject(SpikeName);
                go.transform.SetParent(parent, false);
                spike = go.AddComponent<ZoneCombatCameraSpike>();
            }

            if (!spike.IsBoundTo(app))
            {
                spike.Initialize(app, set);
            }

            return spike;
        }

        // Test buttons and the wave label: only while the spike drives a combat map of this very app
        // (ZoneCombatStateView.IsCombatZone: hidden in the lobby and in rooms outside the shot set's room).
        public static bool ShowsTestHud(ZoneCombatCameraSpike spike, IslandApp app)
        {
            return spike && spike.IsBoundTo(app) && spike.Applied;
        }
    }
}
