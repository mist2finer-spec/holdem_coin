using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEditor.ShortcutManagement;
using UnityEngine;

namespace IslandGame.EditorTools
{
    // Camera shot tuner (maintenance/camera-tuner-school-long-20261125): editor entry.
    // Tune-CameraShots.bat starts the Editor with -executeMethod IslandGame.EditorTools.CameraShotTunerLauncher.Launch:
    // it opens Island.unity (nothing saved), enters Play, then adds the tuner and starts zone 1. The define
    // ISLAND_CAMERA_SHOT_SPIKE is not needed in the editor: the tuner binds its own zone combat spike.
    // Leaving Play (or closing the Editor in Play) with tuned values not saved asks to save them, so a tuning session is
    // never dropped silently (2026-11-25: the user pressed Unity's own save, Ctrl+S, in Play; Unity asks to leave Play
    // first, and leaving Play dropped the tuned copy). The unsaved values are also written to a backup JSON first.
    // While the tuner plays, Ctrl+S is the tuner's [저장] (a shortcut context over the global File > Save binding).
    public static class CameraShotTunerLauncher
    {
        const string EntryScene = "Assets/Island/Scenes/Island.unity";
        const string PendingKey = "Island.CameraShotTuner.Pending";
        const string RequestKey = "Island.CameraShotTuner.Request";
        static readonly TunerPlayContext PlayContext = new TunerPlayContext();

        // Active while the Editor plays with a tuner: its shortcuts win over the global ones with the same keys.
        sealed class TunerPlayContext : IShortcutContext
        {
            public bool active => EditorApplication.isPlaying && FindTuner();
        }

        static CameraShotTuner FindTuner()
        {
            var tuner = Object.FindFirstObjectByType<CameraShotTuner>();
            return tuner && tuner.enabled ? tuner : null;
        }

        [Shortcut("Island/Camera shot tuner/Save (Play)", typeof(TunerPlayContext), KeyCode.S, ShortcutModifiers.Action)]
        static void SaveInPlay()
        {
            var tuner = FindTuner();
            if (tuner)
            {
                tuner.Save();
            }
        }

        [MenuItem("Island/Camera Spike/Camera shot tuner (Play)")]
        public static void Launch()
        {
            // -executeMethod runs while the Editor is still starting: a domain reload may follow and drop callbacks, so the
            // request is kept in SessionState and Poll retries it until the Editor is idle.
            SessionState.SetBool(RequestKey, true);
            TryStart();
        }

        static void TryStart()
        {
            if (EditorApplication.isCompiling || EditorApplication.isUpdating)
            {
                return;
            }

            SessionState.EraseBool(RequestKey);
            Start();
        }

        static void Start()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode)
            {
                Open();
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
            EditorApplication.EnterPlaymode();
        }

        [InitializeOnLoadMethod]
        static void Hook()
        {
            EditorApplication.update -= Poll;
            EditorApplication.update += Poll;
            EditorApplication.playModeStateChanged -= OnPlayMode;
            EditorApplication.playModeStateChanged += OnPlayMode;
            EditorApplication.wantsToQuit -= OnQuit;
            EditorApplication.wantsToQuit += OnQuit;
            ShortcutManager.RegisterContext(PlayContext);
            AssemblyReloadEvents.beforeAssemblyReload -= DropContext;
            AssemblyReloadEvents.beforeAssemblyReload += DropContext;
        }

        static void DropContext()
        {
            ShortcutManager.UnregisterContext(PlayContext);
        }

        static void OnPlayMode(PlayModeStateChange change)
        {
            if (change == PlayModeStateChange.ExitingPlayMode)
            {
                AskToSave();
            }
        }

        static bool OnQuit()
        {
            if (EditorApplication.isPlaying)
            {
                AskToSave();
            }

            return true;
        }

        const int ListedChanges = 12;

        static void AskToSave()
        {
            var tuner = FindTuner();
            if (!tuner || tuner.ExitAsked)
            {
                return;
            }

            tuner.ExitAsked = true;
            var changes = new List<string>();
            int count = tuner.UnsavedChanges(changes);
            if (count == 0)
            {
                return;
            }

            Debug.LogWarning("[CameraShotTuner] 저장하지 않은 값 " + count + "개: " + string.Join(" / ", changes));
            // First on disk (G:), whatever the answer: the next launch offers [이전 미저장 값 불러오기].
            string backup = tuner.WriteUnsavedBackup();
            if (Application.isBatchMode)
            {
                return;
            }

            var shown = changes.Count > ListedChanges ? changes.GetRange(0, ListedChanges) : changes;
            string kept = backup != null ? "\n\n백업: " + backup + "\n(다음 실행 때 [이전 미저장 값 불러오기])" : "";
            string text = "저장하지 않은 값이 " + count + "개 있습니다.\n\n" + string.Join("\n", shown) + kept
                + "\n\nZoneCombatShots.asset 에 저장할까요?";
            if (EditorUtility.DisplayDialog("카메라 숏 조정판", text, "저장", "저장 안 함"))
            {
                tuner.Save();
            }
            else
            {
                Debug.Log("[CameraShotTuner] 저장하지 않음" + (backup != null ? " (백업 남음: " + backup + ")" : ""));
            }
        }

        // After the domain reload of Play: add the tuner once the game is running.
        static void Poll()
        {
            if (SessionState.GetBool(RequestKey, false))
            {
                TryStart();
            }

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

            if (Time.frameCount < 3)
            {
                return;
            }

            SessionState.EraseBool(PendingKey);
            Open();
        }

        static void Open()
        {
            var tuner = CameraShotTuner.Open();
            if (tuner.enabled)
            {
                tuner.GoZoneOne();
            }
        }
    }
}
