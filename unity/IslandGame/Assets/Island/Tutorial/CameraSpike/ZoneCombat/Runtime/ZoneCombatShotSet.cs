using System;
using UnityEngine;

namespace IslandGame
{
    // Zone combat camera spike (2026-11-25, throwaway): which side a wave comes from, in the direction of travel (+x).
    // KernelSide = the side the kernel spawned the wave on (mob spawnSide, read once when the wave starts).
    public enum WaveApproach
    {
        KernelSide,
        Front,
        Behind,
    }

    public enum ZoneShotKind
    {
        Side,
        FrontDiagonal,
        BackDiagonal,
        Event,
        // The high quarter mirrored across the travel direction (yaw and pivot x negated): derived, not stored, so
        // tuning the high quarter tunes both (camera tuner, 2026-11-25).
        QuarterMirrored,
    }

    // One wave of the zone (kernel mob `pack`: the n-th group of six spawned in this zone).
    [Serializable]
    public struct ZoneWaveShotEntry
    {
        public int pack;
        public WaveApproach approach;

        public ZoneWaveShotEntry(int packIndex, WaveApproach from)
        {
            pack = packIndex;
            approach = from;
        }
    }

    // Shot values and wave data of the zone combat spike. Shot presets follow the rig convention
    // (verticalFov at the rig reference aspect 9:8; a portrait screen keeps the horizontal coverage).
    [CreateAssetMenu(menuName = "Island/Tutorial/Zone Combat Shot Set (spike)")]
    public sealed class ZoneCombatShotSet : ScriptableObject
    {
        // The one Resources path of the spike (patch rule A-7): the run-time entry (define ISLAND_CAMERA_SHOT_SPIKE) loads it.
        public const string ResourcePath = "IslandCameraShotSpike/ZoneCombatShots";

        public static ZoneCombatShotSet Load()
        {
            return Resources.Load<ZoneCombatShotSet>(ResourcePath);
        }

        [Tooltip("Kernel room (zone index) the spike drives; -1 = every mountain zone. 0 = zone 1.")]
        public int onlyRoom;

        [Tooltip("Side shot as a fixed shot (camera tuner). Off = the rig's own side (look-ahead, hero framing), as in every zone.")]
        public bool overrideSide;
        [Tooltip("Side values used only when overrideSide is on and the spike drives the zone (no look-ahead, no ground framing).")]
        public BattleCameraController.Preset side = new BattleCameraController.Preset(10, 0, 18, 12, new Vector3(0, 2, 0));

        [Tooltip("Mobs from behind: the camera stands ahead of the hero and looks back (S1).")]
        public BattleCameraController.Preset frontDiagonal = new BattleCameraController.Preset(5, -40, 22, 7.5f, new Vector3(0, 1, 0));
        [Tooltip("Mobs from the front: the camera stands behind the hero and looks ahead.")]
        public BattleCameraController.Preset backDiagonal = new BattleCameraController.Preset(9, 40, 22, 7.5f, new Vector3(0, 1.3f, 0));
        // The pivot's ground offset lies along the view (yaw 35: 1.47 m beyond the hero, none sideways), so the hero is centred
        // left-right. The old (0, 1.2, 1.8) put 1.03 m of its world z across the screen and set the hero at about 0.64 of the
        // width (2026-11-25, forest zone 1); the tuner's pivot side / depth sliders move it in camera terms.
        [Tooltip("High quarter: the event shot and (default) the wave shot. Mirrored for a wave from behind (QuarterMirrored).")]
        public BattleCameraController.Preset highQuarter = new BattleCameraController.Preset(40, 35, 35, 14, new Vector3(.8457f, 1.2f, 1.2078f));

        [Tooltip("Shot of a wave from the front (ahead of the hero). Default: the high quarter.")]
        public ZoneShotKind frontWaveShot = ZoneShotKind.Event;
        [Tooltip("Shot of a wave from behind. Default: the high quarter mirrored (QuarterMirrored, derived from highQuarter).")]
        public ZoneShotKind behindWaveShot = ZoneShotKind.QuarterMirrored;

        [Tooltip("Authored waves; a pack not listed uses unlistedWaves.")]
        public ZoneWaveShotEntry[] waves = new ZoneWaveShotEntry[0];
        public WaveApproach unlistedWaves = WaveApproach.KernelSide;

        [Tooltip("Seconds with no living mob before the camera goes back to the side.")]
        public float returnDelay = .8f;
        public float smoothSeconds = .8f;
        public bool smooth = true;
        [Tooltip("A pad push within this angle of square to the path gives no move.")]
        public float deadzoneDegrees = 15;

        [Tooltip("Turn the diagonal shot's yaw with the path direction at the hero.")]
        public bool alignYawToPath;
        [Tooltip("Seconds the path yaw takes to follow (smoothing of segment corners).")]
        public float pathYawSmoothing = .4f;

        [Tooltip("Ranges, mouse / key speeds and the behind-wave run of the camera shot tuner.")]
        public CameraShotTuneLimits tuner = new CameraShotTuneLimits();

        public ZoneShotKind ShotFor(WaveApproach approach)
        {
            return approach == WaveApproach.Behind ? behindWaveShot : frontWaveShot;
        }

        // The mirror image of a shot across the vertical plane through the hero square to the travel direction (+x):
        // the camera swaps from behind the hero to ahead of it. Yaw turns the view about the world up axis from +z (yaw 0
        // = the side), so x of the view direction flips with -yaw; the pivot offset is in world space added to the hero,
        // so its x (along the path) flips too. y (height) and z (depth into the stage: the mirror plane holds the z axis)
        // stay, as do pitch, FOV and distance.
        public static BattleCameraController.Preset MirrorAcrossTravel(BattleCameraController.Preset shot)
        {
            shot.yaw = -shot.yaw;
            shot.pivotOffset.x = -shot.pivotOffset.x;
            return shot;
        }

        // A shot without a high-quarter view of the path (the path yaw turns only the diagonals).
        public static bool IsQuarter(ZoneShotKind shot)
        {
            return shot == ZoneShotKind.Event || shot == ZoneShotKind.QuarterMirrored;
        }

        public BattleCameraController.Preset PresetFor(ZoneShotKind shot)
        {
            if (shot == ZoneShotKind.Side)
            {
                return side;
            }

            if (shot == ZoneShotKind.QuarterMirrored)
            {
                return MirrorAcrossTravel(highQuarter);
            }

            return shot == ZoneShotKind.FrontDiagonal ? frontDiagonal : shot == ZoneShotKind.BackDiagonal ? backDiagonal : highQuarter;
        }

        // A shot pushed as a camera cue: every shot but the side; the side only with its override on.
        public bool UsesCue(ZoneShotKind shot)
        {
            return shot != ZoneShotKind.Side || overrideSide;
        }

        // Authored entry first; otherwise the unlisted rule (KernelSide = the kernel spawn side, +1 ahead).
        public WaveApproach ApproachOf(int pack, int kernelSide)
        {
            var rule = unlistedWaves;
            for (int i = 0; i < waves.Length; i++)
            {
                if (waves[i].pack == pack)
                {
                    rule = waves[i].approach;
                    break;
                }
            }

            if (rule != WaveApproach.KernelSide)
            {
                return rule;
            }

            return kernelSide < 0 ? WaveApproach.Behind : WaveApproach.Front;
        }
    }
}
