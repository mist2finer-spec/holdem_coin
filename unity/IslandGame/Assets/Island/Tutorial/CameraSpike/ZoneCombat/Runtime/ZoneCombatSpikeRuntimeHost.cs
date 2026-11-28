#if ISLAND_CAMERA_SHOT_SPIKE
using UnityEngine;

namespace IslandGame
{
    // Zone combat camera spike (2026-11-25, throwaway): run-time entry for a device build. Compiled only with the scripting
    // define ISLAND_CAMERA_SHOT_SPIKE; without it this file is empty and the game is unchanged.
    // After the first scene loads, a DontDestroyOnLoad host waits for the game client (IslandApp, Island.unity) and adds
    // ZoneCombatCameraSpike to it once; the spike only acts in the zone its shot set names (onlyRoom, zone 1).
    // TutorialSchool has its own IslandApp: the spike binds to it (the school map is an ordinary map: waves -> shots, the
    // SHOT buttons work) and rebinds when Island.unity brings a new app (ZoneCombatSpikeBinding).
    // Small test buttons (top right, ASCII labels: the IMGUI default font has no Hangul) while the spike drives a zone.
    public sealed class ZoneCombatSpikeRuntimeHost : MonoBehaviour
    {
        const float PollSeconds = .5f;
        const float ButtonWidth = 220;
        const float ButtonHeight = 84;
        const int FontSize = 28;

        static readonly string[] ShotLabels = { "SHOT: SIDE", "SHOT: FRONT DIAG", "SHOT: BACK DIAG", "SHOT: HIGH QTR", "SHOT: QTR MIRROR" };

        IslandApp bound;
        ZoneCombatCameraSpike spike;
        ZoneCombatShotSet set;
        float nextPoll;
        GUIStyle button;
        GUIStyle label;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Boot()
        {
            var host = new GameObject("Camera shot spike (runtime)");
            DontDestroyOnLoad(host);
            host.AddComponent<ZoneCombatSpikeRuntimeHost>();
        }

        // Every poll: find the live game client and keep the one spike bound to it. The tutorial's IslandApp is destroyed
        // when Island.unity loads; the spike (a child of this DontDestroyOnLoad host) then rebinds to the new app.
        void Update()
        {
            if (Time.unscaledTime < nextPoll)
            {
                return;
            }

            nextPoll = Time.unscaledTime + PollSeconds;
            if (spike && spike.IsBoundTo(bound))
            {
                return;
            }

            var app = FindFirstObjectByType<IslandApp>();
            if (!app || !app.enabled || app.HudSession == null || app.HudBattle == null)
            {
                return;
            }

            set = set ? set : ZoneCombatShotSet.Load();
            if (!set)
            {
                Debug.LogError("Camera shot spike: no shot set at Resources/" + ZoneCombatShotSet.ResourcePath);
                enabled = false;
                return;
            }

            bound = app;
            spike = ZoneCombatSpikeBinding.Ensure(spike ? spike : FindFirstObjectByType<ZoneCombatCameraSpike>(), app, set, transform);
        }

        void OnGUI()
        {
            if (!ZoneCombatSpikeBinding.ShowsTestHud(spike, bound))
            {
                return;
            }

            EnsureStyles();
            float x = Screen.width - ButtonWidth - 12;
            float y = Screen.height * .12f;
            string shot = spike.Manual < 0 ? "SHOT: AUTO (" + Short(spike.ActiveShot) + ")" : ShotLabels[spike.Manual];
            if (GUI.Button(new Rect(x, y, ButtonWidth, ButtonHeight), shot, button))
            {
                spike.SetManual(spike.Manual >= (int)ZoneShotKind.QuarterMirrored ? -1 : spike.Manual + 1);
            }

            y += ButtonHeight + 8;
            if (GUI.Button(new Rect(x, y, ButtonWidth, ButtonHeight), spike.Smooth ? "SMOOTH 0.8s" : "CUT", button))
            {
                spike.SetSmooth(!spike.Smooth);
            }

            y += ButtonHeight + 8;
            if (GUI.Button(new Rect(x, y, ButtonWidth, ButtonHeight), spike.AlignYaw ? "PATH YAW: ON" : "PATH YAW: OFF", button))
            {
                spike.SetAlignYaw(!spike.AlignYaw);
            }

            y += ButtonHeight + 8;
            if (Debug.isDebugBuild && GUI.Button(new Rect(x, y, ButtonWidth, ButtonHeight), "RESTART Z1", button))
            {
                bound.StartReferenceTraining(0);
            }

            y += ButtonHeight + 8;
            // Camera shot tuner (camera-tuner-school-long-20261125): the in-game panel, spike builds only.
            if (GUI.Button(new Rect(x, y, ButtonWidth, ButtonHeight), "TUNE", button))
            {
                CameraShotTuner.Open();
            }

            y += ButtonHeight + 8;
            int wave = spike.Plan != null ? spike.Plan.ActiveWave : -1;
            string from = wave < 0 ? "-" : set.ApproachOf(wave, spike.Waves.SideOf(wave)) == WaveApproach.Behind ? "BEHIND" : "FRONT";
            GUI.Label(new Rect(x, y, ButtonWidth, ButtonHeight), "WAVE " + wave + " " + from, label);
        }

        static string Short(ZoneShotKind shot)
        {
            return shot == ZoneShotKind.FrontDiagonal ? "FRONT" : shot == ZoneShotKind.BackDiagonal ? "BACK" : shot == ZoneShotKind.Event ? "QTR"
                : shot == ZoneShotKind.QuarterMirrored ? "QTR MIRROR" : "SIDE";
        }

        void EnsureStyles()
        {
            if (button != null)
            {
                return;
            }

            button = new GUIStyle(GUI.skin.button) { fontSize = FontSize, wordWrap = true };
            label = new GUIStyle(GUI.skin.label) { fontSize = FontSize, wordWrap = true };
            label.normal.textColor = Color.yellow;
        }
    }
}
#endif
