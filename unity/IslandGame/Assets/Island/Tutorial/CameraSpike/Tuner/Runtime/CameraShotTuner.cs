#if UNITY_EDITOR || ISLAND_CAMERA_SHOT_SPIKE
using System;
using System.Collections.Generic;
using Newtonsoft.Json.Linq;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace IslandGame
{
    // Camera shot tuner (maintenance/camera-tuner-school-long-20261125, spike only): an in-game panel that tunes the zone
    // combat shots live. Editor: opened by Tune-CameraShots.bat (CameraShotTunerLauncher). Device: the TUNE button of the
    // run-time spike host (define ISLAND_CAMERA_SHOT_SPIKE). Not in a normal build.
    // - The camera reads a run-time copy of the shot set (working); the asset is written only by [저장] (CameraShotTunerStore).
    // - It keeps one zone combat spike bound to the live app with that copy (the spike works without the define too).
    // - Maps: school (TutorialSchool scene, no mobs: the tutorial kernel spawns none) and zone 1 (reference practice).
    // - Mobs: zone-1 restart; "from the front" = the kernel's first wave (always ahead at the zone start); "from behind" =
    //   the hero is run through that wave (BehindWaveRunner) so it chases from behind. The wave rule is set on the copy only.
    // Runs after the HUD's Update (execution order) so the behind-wave move it writes is the one the session sends.
    [DefaultExecutionOrder(1000)]
    [DisallowMultipleComponent]
    public sealed class CameraShotTuner : MonoBehaviour
    {
        public const string ObjectName = "Camera shot tuner";
        const float PollSeconds = .25f;
        const int FirstWave = 0;
        const float LoadRetrySeconds = 2;
        const float SaveRepeatSeconds = .5f; // Ctrl+S reaches both the editor shortcut and the game keys

        ZoneCombatShotSet asset;
        ZoneCombatShotSet working;
        CameraShotTuneData edit;
        CameraShotTuneData initial;
        CameraShotTuneData saved;
        CameraShotTunerPanel panel;
        BehindWaveRunner runner;
        IslandApp app;
        ZoneCombatCameraSpike spike;
        float nextPoll;
        float entryLoadAt;
        bool zonePending;
        bool schoolPending;
        float schoolAt;
        bool wavePending;
        WaveApproach pendingApproach;
        bool runnerWasRunning;
        bool autoBeforeRun;
        Vector3 lastMouse;
        bool rightDrag;
        bool middleDrag;
        readonly List<string> savedLines = new List<string>();
        readonly List<string> scratch = new List<string>();
        string savedAt;
        float lastSaveTime = -10;
        string backupFolder;
        CameraShotTuneData backupOffer;
        string backupOfferPath;
#if UNITY_EDITOR
        string tutorialFlagBefore;
#endif

        public ZoneShotKind Selected { get; private set; } = ZoneShotKind.Event;
        public bool Comparing { get; private set; }
        public string Status { get; private set; } = "";
        public CameraShotTuneData Edit => edit;
        public CameraShotTuneData Saved => saved;
        public CameraShotTuneLimits Limits => asset.tuner;
        public ZoneCombatCameraSpike Spike => spike;
        public BehindWaveRunner Runner => runner;
        public IReadOnlyList<string> SavedLines => savedLines;
        // Set once the editor asked about unsaved values on leaving Play (CameraShotTunerLauncher), so it asks once.
        public bool ExitAsked { get; set; }
        public string SavedAt => savedAt;
        public bool HasBackupOffer => backupOffer != null;

        // The one tuner (DontDestroyOnLoad); opens the panel when it already exists.
        public static CameraShotTuner Open()
        {
            var tuner = FindFirstObjectByType<CameraShotTuner>();
            if (!tuner)
            {
                var go = new GameObject(ObjectName);
                DontDestroyOnLoad(go);
                tuner = go.AddComponent<CameraShotTuner>();
            }

            if (tuner.panel != null)
            {
                tuner.panel.Visible = true;
            }

            return tuner;
        }

        void Awake()
        {
#if UNITY_EDITOR
            tutorialFlagBefore = PlayerPrefs.HasKey(TutorialFlowRules.CompletedKey) ? PlayerPrefs.GetInt(TutorialFlowRules.CompletedKey).ToString() : null;
#endif
            asset = ZoneCombatShotSet.Load();
            if (!asset)
            {
                Debug.LogError("Camera shot tuner: no shot set at Resources/" + ZoneCombatShotSet.ResourcePath);
                enabled = false;
                return;
            }

            working = Instantiate(asset);
            working.name = asset.name + " (tuner)";
            working.hideFlags = HideFlags.DontSave;
            // AUTO clears zone 1 in about a minute and walks on: while tuning, the shots follow into every mountain zone
            // (copy only; the asset keeps onlyRoom).
            working.onlyRoom = -1;
            initial = CameraShotTuneData.From(asset);
            saved = initial.Copy();
            if (CameraShotTunerStore.TryLoadDevice(out var device))
            {
                saved = device;
                Status = "기기에 저장한 값을 불러옴";
            }

            edit = saved.Copy();
            OfferBackup();
            runner = new BehindWaveRunner(asset.tuner);
            panel = new CameraShotTunerPanel(this);
        }

        // ---- commands (panel buttons and keys) ----

        public void SelectShot(ZoneShotKind shot)
        {
            Selected = shot;
            spike?.SetManual((int)shot);
            Status = CameraShotTuneRules.ShotName(shot) + " 고정";
        }

        public void FollowWaves()
        {
            spike?.SetManual(-1);
            Status = "자동: 웨이브가 숏을 고름";
        }

        public void ChangeValue(TuneField field, float value)
        {
            if (Comparing)
            {
                Status = "비교 중에는 바꿀 수 없음 (비교 끄기)";
                return;
            }

            if (Selected == ZoneShotKind.Side && field != TuneField.Blend && !edit.overrideSide)
            {
                edit.side = RigSide();
            }

            edit.SetValue(Selected, field, value, Limits);
        }

        public void SetSideOverride(bool on)
        {
            if (Comparing)
            {
                return;
            }

            if (on && !edit.overrideSide)
            {
                edit.side = RigSide();
            }

            edit.overrideSide = on;
            Status = on ? "사이드 덮어쓰기 켬 (앞쪽 여유·바닥 맞춤 없이 이 값 그대로)" : "사이드 덮어쓰기 끔 (게임 기본 리그 값)";
        }

        public void ResetToInitial()
        {
            Comparing = false;
            edit = initial.Copy();
            Status = "처음 값으로 돌림 (조정판을 연 때의 asset 값)";
        }

        public void ToggleCompare()
        {
            Comparing = !Comparing;
            Status = Comparing ? "비교: 카메라가 저장 전 값을 보여 줌" : "비교 끔: 지금 값";
        }

        // Writes the edited values (CameraShotTunerStore). The result line goes on the panel and in the console; a failed
        // write keeps the values unsaved (the change count stays, leaving Play asks again).
        public void Save()
        {
            Comparing = false;
            scratch.Clear();
            int count = edit.ListChanges(saved, scratch);
            if (count == 0 && Time.unscaledTime - lastSaveTime < SaveRepeatSeconds)
            {
                return;
            }

            Status = CameraShotTunerStore.Save(edit, asset, count);
            if (CameraShotTunerStore.IsFailure(Status))
            {
                Debug.LogWarning("[CameraShotTuner] " + Status);
                return;
            }

            Debug.Log("[CameraShotTuner] " + Status + (count > 0 ? " · " + string.Join(" / ", scratch) : ""));
            savedAt = DateTime.Now.ToString("HH:mm");
            lastSaveTime = Time.unscaledTime;
            saved = edit.Copy();
            savedLines.Clear();
            saved.Summary(savedLines);
        }

        // Values that differ from the last save (or from the asset when nothing was saved yet).
        public int UnsavedChanges(List<string> into)
        {
            return edit.ListChanges(saved, into);
        }

        // Editor, Play ending: the values not saved go to <unsavedFolder>/<time>.json. Returns its path, or null.
        public string WriteUnsavedBackup()
        {
            scratch.Clear();
            if (UnsavedChanges(scratch) == 0)
            {
                return null;
            }

            string path = CameraShotTunerStore.WriteBackup(edit, backupFolder ?? CameraShotTunerStore.BackupFolder(Limits), DateTime.Now);
            if (path != null)
            {
                Debug.LogWarning("[CameraShotTuner] 미저장 값 " + scratch.Count + "개를 백업함: " + path);
            }

            return path;
        }

        // [이전 미저장 값 불러오기]: the newest backup into the edited values (not saved; [저장] writes them).
        public void LoadBackup()
        {
            if (backupOffer == null)
            {
                return;
            }

            Comparing = false;
            edit = backupOffer.Copy();
            Status = "이전 미저장 값 불러옴 (" + System.IO.Path.GetFileName(backupOfferPath) + ") · 저장하려면 [저장]";
            backupOffer = null;
        }

        // Editor: offers the newest backup while it differs from the asset (saving it once ends the offer).
        void OfferBackup()
        {
            if (!Application.isEditor)
            {
                return;
            }

            backupFolder = CameraShotTunerStore.BackupFolder(asset.tuner);
            scratch.Clear();
            if (CameraShotTunerStore.TryLoadNewestBackup(backupFolder, out var data, out string path) && data.ListChanges(saved, scratch) > 0)
            {
                backupOffer = data;
                backupOfferPath = path;
                Status = "이전 미저장 값이 있음 (" + System.IO.Path.GetFileName(path) + ", " + scratch.Count + "개) · [이전 미저장 값 불러오기]";
            }
        }

        public void GoSchool()
        {
            StopRun();
            zonePending = wavePending = schoolPending = false;
            ResetWaveRule();
            if (SceneManager.GetActiveScene().name == TutorialFlow.TutorialSceneName)
            {
                Status = "이미 학교";
                return;
            }

            // The zone scenes are additive under a DontDestroyOnLoad owner (MountZoneStream): end the run and let the owner
            // unload them first, or its unload step meets a destroyed zone after a single scene load.
            app?.HudSession?.Close();
            MountZoneStream.Current?.Release();
            schoolPending = true;
            schoolAt = Time.unscaledTime;
            Status = "학교로 이동 (학교에는 몹이 없음: 튜토리얼 커널)";
        }

        public void GoZoneOne()
        {
            StopRun();
            wavePending = false;
            ResetWaveRule();
            RestartZoneOne();
            Status = "1구역 시작";
        }

        public void RequestWave(WaveApproach approach)
        {
            if (!Debug.isDebugBuild && !Application.isEditor)
            {
                Status = "몹 버튼은 개발 빌드에서만";
                return;
            }

            StopRun();
            pendingApproach = approach;
            wavePending = true;
            // The panel tunes the shot this wave will show (front: the high quarter; behind: its mirror, same values).
            Selected = working.ShotFor(approach);
            bool school = SceneManager.GetActiveScene().name == TutorialFlow.TutorialSceneName;
            RestartZoneOne();
            Status = (school ? "학교에는 몹이 없어 1구역으로 옮김 · " : "") + (approach == WaveApproach.Behind ? "뒤에서 오는 몹 준비" : "앞에서 오는 몹");
        }

        public string MapName()
        {
            if (SceneManager.GetActiveScene().name == TutorialFlow.TutorialSceneName)
            {
                return "학교";
            }

            var session = app ? app.HudSession : null;
            var state = session != null && session.Active ? session.State : null;
            return ZoneCombatStateView.IsCombatZone(true, state, -1) ? (ZoneCombatStateView.Room(state) + 1) + "구역" : "로비";
        }

        // The values the screen shows for a shot: the side without its override is the live rig side.
        public BattleCameraController.Preset Shown(ZoneShotKind shot)
        {
            var data = Comparing ? saved : edit;
            return shot == ZoneShotKind.Side && !data.overrideSide ? RigSide() : data.Get(shot);
        }

        public float ShownValue(TuneField field)
        {
            return field == TuneField.Blend ? (Comparing ? saved : edit).smoothSeconds : CameraShotTuneRules.Get(Shown(Selected), field);
        }

        public bool PanelContains(Vector2 screenPoint)
        {
            return panel != null && panel.Contains(screenPoint);
        }

        // ---- frame ----

        void Update()
        {
            Bind();
            LoadPendingSchool();
            StartPendingZone();
            panel.ReadKeys(Time.unscaledDeltaTime);
            ReadMouse();
            (Comparing ? saved : edit).ApplyTo(working);
            StepRun();
        }

        void OnGUI()
        {
            panel?.Draw();
        }

        // Keeps one spike on the live app, reading the working copy (the define's host binds its own with the asset).
        void Bind()
        {
            if (Time.unscaledTime < nextPoll && app && spike && spike.Set == working)
            {
                return;
            }

            nextPoll = Time.unscaledTime + PollSeconds;
            if (!app || !app.enabled)
            {
                app = FindFirstObjectByType<IslandApp>();
            }

            if (!app || !app.enabled || app.HudSession == null || app.HudBattle == null)
            {
                return;
            }

            spike = ZoneCombatSpikeBinding.Ensure(spike ? spike : FindFirstObjectByType<ZoneCombatCameraSpike>(), app, working, transform);
            if (spike && spike.Set != working)
            {
                spike.Initialize(app, working);
            }
        }

        void LoadPendingSchool()
        {
            var stream = MountZoneStream.Current;
            if (!schoolPending || stream && stream.LoadedCount > 0 && Time.unscaledTime - schoolAt < LoadRetrySeconds * 2)
            {
                return;
            }

            schoolPending = false;
            SceneManager.LoadScene(TutorialFlow.TutorialSceneName, LoadSceneMode.Single);
        }

        void RestartZoneOne()
        {
            schoolPending = false;
            zonePending = true;
            entryLoadAt = -LoadRetrySeconds;
        }

        // Zone 1 needs the game client of Island.unity. Also covers the first-launch redirect (Island -> school) of the editor.
        void StartPendingZone()
        {
            if (!zonePending)
            {
                return;
            }

            if (SceneManager.GetActiveScene().name != TutorialFlow.EntrySceneName)
            {
                if (Time.unscaledTime - entryLoadAt > LoadRetrySeconds)
                {
                    entryLoadAt = Time.unscaledTime;
                    SceneManager.LoadScene(TutorialFlow.EntrySceneName, LoadSceneMode.Single);
                }

                return;
            }

            if (!app || !app.enabled || app.HudSession == null || app.HudBattle == null)
            {
                return;
            }

            zonePending = false;
            if (!Debug.isDebugBuild && !Application.isEditor)
            {
                Status = "1구역 연습은 개발 빌드에서만";
                return;
            }

            app.StartReferenceTraining(0);
            if (!wavePending)
            {
                return;
            }

            wavePending = false;
            working.waves = new[] { new ZoneWaveShotEntry(FirstWave, pendingApproach) };
            if (pendingApproach == WaveApproach.Behind)
            {
                spike?.SetManual((int)ZoneShotKind.Side);
                autoBeforeRun = app.HudSession.Auto;
                app.HudSession.Auto = false;
                runner.Begin();
                Status = "뒤에서 오는 몹: 주인공이 첫 웨이브를 지나가는 중 (사이드)";
            }
            else
            {
                spike?.SetManual(-1);
                Status = "앞에서 오는 몹: 첫 웨이브 → " + CameraShotTuneRules.ShotName(working.ShotFor(WaveApproach.Front));
            }
        }

        void StepRun()
        {
            var session = app ? app.HudSession : null;
            if (!runner.Running || session == null || !session.Active)
            {
                FinishRun(session);
                return;
            }

            runnerWasRunning = true;
            JObject state = session.State;
            float front = ZoneCombatStateView.WaveFrontX(state, FirstWave, out bool seen);
            var output = runner.Step(Time.unscaledDeltaTime, ZoneCombatStateView.HeroX(state), seen, front);
            session.Move = output.move;
            session.MoveY = 0;
            if (output.evade)
            {
                session.Command("tick", new JObject { { "dodge", true }, { "x", 1 } });
            }
        }

        void FinishRun(RpgSession session)
        {
            if (!runnerWasRunning)
            {
                return;
            }

            runnerWasRunning = false;
            if (session != null)
            {
                session.Move = 0;
                session.Auto = autoBeforeRun;
            }

            spike?.SetManual(-1);
            Status = runner.State == BehindWaveRunner.Phase.Passed
                ? "뒤에서 오는 몹: 지나감 → 자동(" + CameraShotTuneRules.ShotName(working.ShotFor(WaveApproach.Behind)) + ")"
                : runner.State == BehindWaveRunner.Phase.Lost ? "뒤에서 오는 몹: 웨이브가 먼저 쓰러짐 (다시 눌러 보기)" : "뒤에서 오는 몹: 못 지나감 (다시 눌러 보기)";
        }

        void StopRun()
        {
            if (runner.Running)
            {
                runner.Stop();
                FinishRun(app ? app.HudSession : null);
            }
        }

        void ResetWaveRule()
        {
            working.waves = (ZoneWaveShotEntry[])asset.waves.Clone();
        }

        // The rig's side as it is now (distance solved from the hero framing, pivot raised by the ground framing), so turning
        // the side override on does not jump the view (the look-ahead aside).
        BattleCameraController.Preset RigSide()
        {
            var rig = app && app.HudBattle ? app.HudBattle.CameraRig : null;
            if (!rig)
            {
                return edit.side;
            }

            var p = rig.side;
            if (!rig.HasCue)
            {
                p.distance = rig.CurrentDistance;
            }

            var state = app.HudSession != null ? app.HudSession.State : null;
            var ground = state?["hero"]?["elevation"];
            if (ground != null && !rig.HasCue)
            {
                p.pivotOffset.y = rig.transform.position.y - NativeCombatPresentation.N(ground) / 100f;
            }

            return CameraShotTuneRules.ClampShot(p, Limits);
        }

        // Mouse: right drag = angles, middle drag = height, wheel = distance, Shift + wheel = FOV. Not over the panel.
        void ReadMouse()
        {
            Vector3 mouse = Input.mousePosition;
            Vector2 delta = mouse - lastMouse;
            lastMouse = mouse;
            bool overPanel = PanelContains(mouse);
            rightDrag = Input.GetMouseButton(1) && (rightDrag || !overPanel && Input.GetMouseButtonDown(1));
            middleDrag = Input.GetMouseButton(2) && (middleDrag || !overPanel && Input.GetMouseButtonDown(2));
            var gesture = new TuneGesture
            {
                rightDrag = rightDrag && !Input.GetMouseButtonDown(1) ? delta : Vector2.zero,
                middleDrag = middleDrag && !Input.GetMouseButtonDown(2) ? delta : Vector2.zero,
                wheel = overPanel ? 0 : Input.mouseScrollDelta.y,
                shift = Input.GetKey(KeyCode.LeftShift) || Input.GetKey(KeyCode.RightShift),
            };

            if (gesture.rightDrag == Vector2.zero && gesture.middleDrag == Vector2.zero && Mathf.Abs(gesture.wheel) < .01f)
            {
                return;
            }

            var before = Shown(Selected);
            var after = CameraShotTuneRules.ApplyGesture(before, gesture, Limits);
            for (var f = TuneField.Pitch; f <= TuneField.PivotDepth; f++)
            {
                float v = CameraShotTuneRules.Get(after, f);
                if (!Mathf.Approximately(v, CameraShotTuneRules.Get(before, f)))
                {
                    ChangeValue(f, v);
                }
            }
        }

        void OnDestroy()
        {
            panel?.Dispose();
            if (working)
            {
                Destroy(working);
            }
#if UNITY_EDITOR
            // Walking the school to its end sets the completion flag; the tuner leaves the editor's flag as it found it.
            if (tutorialFlagBefore == null)
            {
                PlayerPrefs.DeleteKey(TutorialFlowRules.CompletedKey);
            }
            else
            {
                PlayerPrefs.SetInt(TutorialFlowRules.CompletedKey, int.Parse(tutorialFlagBefore));
            }

            PlayerPrefs.Save();
#endif
        }
    }
}
#endif
