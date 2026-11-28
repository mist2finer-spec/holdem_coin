using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace IslandGame.EditorTools
{
    // Zone combat camera spike (2026-11-25, throwaway): editor-only entry. Opens Island.unity (not saved), enters Play,
    // starts the zone-1 practice (StartReferenceTraining(0)) and adds ZoneCombatCameraSpike to a run-time object.
    // Nothing is written to a scene; Build Settings are untouched.
    public static class ZoneCombatSpikeBootstrap
    {
        public const string ShotSetPath = "Assets/Island/Tutorial/CameraSpike/ZoneCombat/Resources/IslandCameraShotSpike/ZoneCombatShots.asset";
        const string EntryScene = "Assets/Island/Scenes/Island.unity";
        const string PendingKey = "Island.ZoneCombatSpike.Pending";
        const string ZoneKey = "Island.ZoneCombatSpike.Zone";

        [MenuItem("Island/Camera Spike/Zone 1 combat shots (Play)")]
        public static void PlayZoneOne()
        {
            Play(0);
        }

        public static void Play(int zone)
        {
            if (EditorApplication.isPlaying)
            {
                return;
            }

            if (EditorSceneManager.GetActiveScene().path != EntryScene)
            {
                if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())
                {
                    return;
                }

                EditorSceneManager.OpenScene(EntryScene, OpenSceneMode.Single);
            }

            SessionState.SetBool(PendingKey, true);
            SessionState.SetInt(ZoneKey, zone);
            EditorApplication.EnterPlaymode();
        }

        [InitializeOnLoadMethod]
        static void Hook()
        {
            EditorApplication.update -= Poll;
            EditorApplication.update += Poll;
        }

        // Waits for the app (it may need a frame), then starts the practice and adds the spike once.
        static void Poll()
        {
            if (!SessionState.GetBool(PendingKey, false))
            {
                return;
            }

            if (!EditorApplication.isPlaying)
            {
                if (!EditorApplication.isPlayingOrWillChangePlaymode)
                {
                    SessionState.EraseBool(PendingKey);
                }

                return;
            }

            var app = Object.FindFirstObjectByType<IslandApp>();
            if (!app || !app.enabled || app.HudSession == null || app.HudBattle == null)
            {
                return;
            }

            SessionState.EraseBool(PendingKey);
            var set = AssetDatabase.LoadAssetAtPath<ZoneCombatShotSet>(ShotSetPath);
            if (!set)
            {
                Debug.LogError("Zone combat spike: no shot set at " + ShotSetPath);
                return;
            }

            app.StartReferenceTraining(SessionState.GetInt(ZoneKey, 0));
            if (!Object.FindFirstObjectByType<ZoneCombatCameraSpike>())
            {
                // With the define the run-time host adds one too; only one spike may filter the pad.
                new GameObject("Zone combat camera spike").AddComponent<ZoneCombatCameraSpike>().Initialize(app, set);
            }
        }
    }
}
