namespace IslandGame
{
    // Zone combat camera spike (2026-11-25): picks the shot from wave data, not from where the mobs stand.
    // - Side while no wave is on.
    // - The first living wave decides the shot (ZoneCombatShotSet.ShotFor; default from the front -> high quarter,
    //   from behind -> the high quarter mirrored).
    // - The shot stays while that wave lives, even when a later wave joins from the other side (no swing while mobs mix).
    // - When the active wave is dead and another wave is still alive, that wave becomes the active one (a wave boundary).
    // - With no living mob for returnDelay seconds, back to the side.
    // - An event shot (high quarter) overrides everything until it ends; the wave state keeps running beneath it.
    public sealed class ZoneWaveShotPlan
    {
        const float TimeEpsilon = 1e-4f; // summed frame times may land just under the delay

        readonly float returnDelay;
        float quiet;
        bool eventOn;
        ZoneShotKind waveShot = ZoneShotKind.Side;

        public ZoneWaveShotPlan(float returnDelaySeconds)
        {
            returnDelay = returnDelaySeconds < 0 ? 0 : returnDelaySeconds;
        }

        public int ActiveWave { get; private set; } = -1;
        public ZoneShotKind Shot => eventOn ? ZoneShotKind.Event : waveShot;

        public void BeginEvent()
        {
            eventOn = true;
        }

        public void EndEvent()
        {
            eventOn = false;
        }

        // Back to the start state (zone change, session restart).
        public void Reset()
        {
            ActiveWave = -1;
            quiet = 0;
            waveShot = ZoneShotKind.Side;
        }

        // waves: living mobs per pack this frame. set: the authored wave data. Returns true when Shot changed.
        public bool Step(float dt, ZoneWaveSnapshot waves, ZoneCombatShotSet set)
        {
            var before = Shot;
            int lead = waves.LeadPack;
            if (lead < 0)
            {
                if (ActiveWave >= 0)
                {
                    quiet += dt;
                    if (quiet >= returnDelay - TimeEpsilon)
                    {
                        ActiveWave = -1;
                        waveShot = ZoneShotKind.Side;
                    }
                }
            }
            else
            {
                quiet = 0;
                if (ActiveWave < 0 || !waves.Alive(ActiveWave))
                {
                    ActiveWave = lead;
                    waveShot = set.ShotFor(set.ApproachOf(lead, waves.SideOf(lead)));
                }
            }

            return Shot != before;
        }
    }
}
