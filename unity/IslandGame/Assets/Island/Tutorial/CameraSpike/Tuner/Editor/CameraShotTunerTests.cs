using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;

namespace IslandGame.Tests
{
    // Camera shot tuner (maintenance/camera-tuner-school-long-20261125): value math, mouse / key deltas, JSON round trip,
    // side override selection and the behind-wave run.
    public sealed class CameraShotTunerTests
    {
        ZoneCombatShotSet set;
        CameraShotTuneLimits limits;

        [SetUp]
        public void MakeSet()
        {
            set = ScriptableObject.CreateInstance<ZoneCombatShotSet>();
            limits = new CameraShotTuneLimits();
        }

        [TearDown]
        public void DropSet()
        {
            Object.DestroyImmediate(set);
        }

        static BattleCameraController.Preset Shot()
        {
            return new BattleCameraController.Preset(10, 40, 22, 7.5f, new Vector3(0, .7f, 0));
        }

        [Test]
        public void ValuesClampAndYawWraps()
        {
            Assert.AreEqual(80, CameraShotTuneRules.Clamp(TuneField.Pitch, 95, limits));
            Assert.AreEqual(-10, CameraShotTuneRules.Clamp(TuneField.Pitch, -30, limits));
            Assert.AreEqual(-170, CameraShotTuneRules.Clamp(TuneField.Yaw, 190, limits), 1e-4f);
            Assert.AreEqual(170, CameraShotTuneRules.Clamp(TuneField.Yaw, -190, limits), 1e-4f);
            Assert.AreEqual(10, CameraShotTuneRules.Clamp(TuneField.Fov, 2, limits));
            Assert.AreEqual(40, CameraShotTuneRules.Clamp(TuneField.Distance, 99, limits));
            Assert.AreEqual(-1, CameraShotTuneRules.Clamp(TuneField.Height, -4, limits));
            Assert.AreEqual(3, CameraShotTuneRules.Clamp(TuneField.Blend, 9, limits));

            var shot = CameraShotTuneRules.With(Shot(), TuneField.Height, 1.25f, limits);
            Assert.AreEqual(1.25f, shot.pivotOffset.y, 1e-6f);
            Assert.AreEqual(0, shot.pivotOffset.x);
            var same = CameraShotTuneRules.With(Shot(), TuneField.Blend, 2, limits);
            Assert.AreEqual(Shot().distance, same.distance, "blend is not a shot value");
            var wild = CameraShotTuneRules.ClampShot(new BattleCameraController.Preset(200, 400, 1, 0, new Vector3(0, 9, 0)), limits);
            Assert.AreEqual(80, wild.pitch);
            Assert.AreEqual(40, wild.yaw, 1e-4f);
            Assert.AreEqual(10, wild.verticalFov);
            Assert.AreEqual(2, wild.distance);
            Assert.AreEqual(5, wild.pivotOffset.y);
        }

        [Test]
        public void MouseGesturesMoveTheRightValues()
        {
            var g = new TuneGesture { rightDrag = new Vector2(10, 5) };
            var shot = CameraShotTuneRules.ApplyGesture(Shot(), g, limits);
            Assert.AreEqual(42, shot.yaw, 1e-4f, "drag right = yaw +");
            Assert.AreEqual(11, shot.pitch, 1e-4f, "drag up = pitch +");
            Assert.AreEqual(7.5f, shot.distance, 1e-6f);

            shot = CameraShotTuneRules.ApplyGesture(Shot(), new TuneGesture { wheel = 2 }, limits);
            Assert.AreEqual(6.5f, shot.distance, 1e-5f, "wheel up = closer");
            Assert.AreEqual(22, shot.verticalFov);

            shot = CameraShotTuneRules.ApplyGesture(Shot(), new TuneGesture { wheel = 2, shift = true }, limits);
            Assert.AreEqual(20, shot.verticalFov, 1e-5f, "Shift + wheel up = narrower FOV");
            Assert.AreEqual(7.5f, shot.distance, 1e-6f, "Shift + wheel leaves the distance");

            shot = CameraShotTuneRules.ApplyGesture(Shot(), new TuneGesture { middleDrag = new Vector2(30, 50) }, limits);
            Assert.AreEqual(1.2f, shot.pivotOffset.y, 1e-5f, "middle drag up = higher");
            Assert.AreEqual(40, shot.yaw, "middle drag does not turn");
            Assert.AreEqual(.3f, CameraShotTuneRules.Get(shot, TuneField.PivotSide), 1e-4f, "middle drag right = pivot side +");
            Assert.AreEqual(0, CameraShotTuneRules.Get(shot, TuneField.PivotDepth), 1e-4f);

            shot = CameraShotTuneRules.ApplyGesture(Shot(), new TuneGesture { middleDrag = new Vector2(0, 50), shift = true }, limits);
            Assert.AreEqual(.7f, shot.pivotOffset.y, 1e-5f, "Shift + middle drag leaves the height");
            Assert.AreEqual(.5f, CameraShotTuneRules.Get(shot, TuneField.PivotDepth), 1e-4f, "Shift + middle drag up = pivot depth +");

            shot = CameraShotTuneRules.ApplyGesture(Shot(), new TuneGesture { wheel = 100 }, limits);
            Assert.AreEqual(limits.distance.x, shot.distance, "clamped");
        }

        [Test]
        public void HeldKeysStepByRateAndClamp()
        {
            Assert.AreEqual(1, CameraShotTuneRules.Axis(false, true));
            Assert.AreEqual(-1, CameraShotTuneRules.Axis(true, false));
            Assert.AreEqual(0, CameraShotTuneRules.Axis(true, true));
            Assert.AreEqual(20, CameraShotTuneRules.StepKey(TuneField.Pitch, 10, 1, .5f, limits), 1e-5f);
            Assert.AreEqual(25, CameraShotTuneRules.StepKey(TuneField.Yaw, 40, -1, .5f, limits), 1e-5f);
            Assert.AreEqual(.8f, CameraShotTuneRules.StepKey(TuneField.Blend, .8f, 0, 1, limits));
            Assert.AreEqual(0, CameraShotTuneRules.StepKey(TuneField.Blend, .1f, -1, 1, limits), 1e-6f);
        }

        [Test]
        public void JsonRoundTripKeepsEveryTunedValue()
        {
            var data = CameraShotTuneData.From(set);
            data.SetValue(ZoneShotKind.BackDiagonal, TuneField.Yaw, 33, limits);
            data.SetValue(ZoneShotKind.Event, TuneField.Height, 1.6f, limits);
            data.SetValue(ZoneShotKind.Side, TuneField.Distance, 13.5f, limits);
            data.SetValue(ZoneShotKind.FrontDiagonal, TuneField.Blend, .45f, limits);

            Assert.IsTrue(CameraShotTuneData.TryParse(data.ToJson(), out var back));
            var changes = new List<string>();
            Assert.AreEqual(0, back.ListChanges(data, changes), string.Join("\n", changes));
            Assert.AreEqual(33, back.backDiagonal.yaw, 1e-5f);
            Assert.AreEqual(1.6f, back.highQuarter.pivotOffset.y, 1e-5f);
            Assert.IsTrue(back.overrideSide);
            Assert.AreEqual(13.5f, back.side.distance, 1e-5f);
            Assert.AreEqual(.45f, back.smoothSeconds, 1e-5f);

            Assert.IsFalse(CameraShotTuneData.TryParse("", out _));
            Assert.IsFalse(CameraShotTuneData.TryParse("{\"version\":99}", out _), "another file version is refused");
            Assert.IsFalse(CameraShotTuneData.TryParse("not json", out _));
        }

        [Test]
        public void ApplyToWritesOnlyTheTunedValues()
        {
            set.onlyRoom = 4;
            set.waves = new[] { new ZoneWaveShotEntry(0, WaveApproach.Behind) };
            set.frontWaveShot = ZoneShotKind.BackDiagonal;
            var data = CameraShotTuneData.From(set);
            data.SetValue(ZoneShotKind.FrontDiagonal, TuneField.Pitch, 12, limits);
            data.ApplyTo(set);
            Assert.AreEqual(12, set.frontDiagonal.pitch);
            Assert.AreEqual(4, set.onlyRoom);
            Assert.AreEqual(1, set.waves.Length, "wave rules are never tuned");
            Assert.AreEqual(ZoneShotKind.BackDiagonal, set.frontWaveShot, "nor the wave -> shot mapping");

            var changes = new List<string>();
            Assert.AreEqual(1, data.ListChanges(CameraShotTuneData.From(ScriptableObject.CreateInstance<ZoneCombatShotSet>()), changes));
            StringAssert.Contains("앞 대각 위아래 각도", changes[0]);
        }

        // The mirrored quarter is shown and tuned as it looks (yaw -35 for a quarter at 35) but stored as the high quarter:
        // a value set on it lands on the quarter mirrored back, nothing else is stored, and the change list names the quarter.
        [Test]
        public void TuningTheMirroredQuarterTunesTheHighQuarter()
        {
            var data = CameraShotTuneData.From(set);
            var before = data.Copy();
            Assert.AreEqual(-set.highQuarter.yaw, data.Get(ZoneShotKind.QuarterMirrored).yaw);
            data.SetValue(ZoneShotKind.QuarterMirrored, TuneField.Yaw, -50, limits);
            data.SetValue(ZoneShotKind.QuarterMirrored, TuneField.Pitch, 45, limits);
            Assert.AreEqual(50, data.highQuarter.yaw, 1e-5f);
            Assert.AreEqual(45, data.highQuarter.pitch, 1e-5f);
            Assert.AreEqual(-50, data.Get(ZoneShotKind.QuarterMirrored).yaw, 1e-5f);
            Vector2 screenBefore = CameraShotTuneRules.PivotOnScreen(before.highQuarter);
            Vector2 screenNow = CameraShotTuneRules.PivotOnScreen(data.highQuarter);
            Assert.AreEqual(screenBefore.x, screenNow.x, 1e-4f, "the yaw orbits the pivot: the hero keeps its place");
            Assert.AreEqual(screenBefore.y, screenNow.y, 1e-4f);
            Assert.AreEqual(before.highQuarter.pivotOffset.y, data.highQuarter.pivotOffset.y);
            Assert.IsFalse(data.overrideSide);

            var changes = new List<string>();
            Assert.AreEqual(2, data.ListChanges(before, changes), string.Join(", ", changes));
            StringAssert.StartsWith("높은 쿼터 ", changes[0]);
            Assert.AreEqual("높은 쿼터 (반전)", CameraShotTuneRules.ShotName(ZoneShotKind.QuarterMirrored));
            Assert.AreEqual(ZoneShotKind.Event, CameraShotTuneRules.StoredShot(ZoneShotKind.QuarterMirrored));
            Assert.AreEqual(ZoneShotKind.BackDiagonal, CameraShotTuneRules.StoredShot(ZoneShotKind.BackDiagonal));
        }

        // Pivot side / depth are the pivot's ground offset in camera terms (stored as world x / z). The old quarter pivot
        // (0, 1.2, 1.8) at yaw 35 has 1.03 m across the screen (the hero off centre); the shipped default has none and keeps
        // the same depth along the view (same vertical framing). The mirror flips the side and keeps the depth.
        [Test]
        public void PivotSideAndDepthAreCameraTermsAndTheQuarterIsCentred()
        {
            var old = new BattleCameraController.Preset(40, 35, 35, 14, new Vector3(0, 1.2f, 1.8f));
            Vector2 oldScreen = CameraShotTuneRules.PivotOnScreen(old);
            Assert.AreEqual(-1.8f * Mathf.Sin(35 * Mathf.Deg2Rad), oldScreen.x, 1e-4f, "look point left of the hero: hero right");
            Assert.AreEqual(1.8f * Mathf.Cos(35 * Mathf.Deg2Rad), oldScreen.y, 1e-4f);

            Vector2 centred = CameraShotTuneRules.PivotOnScreen(set.highQuarter);
            Assert.AreEqual(0, centred.x, 2e-3f, "default quarter: no sideways pivot");
            Assert.AreEqual(oldScreen.y, centred.y, 2e-3f, "same depth along the view");
            Vector2 mirrored = CameraShotTuneRules.PivotOnScreen(ZoneCombatShotSet.MirrorAcrossTravel(old));
            Assert.AreEqual(-oldScreen.x, mirrored.x, 1e-4f);
            Assert.AreEqual(oldScreen.y, mirrored.y, 1e-4f);

            var shot = CameraShotTuneRules.With(old, TuneField.PivotSide, 0, limits);
            Assert.AreEqual(0, CameraShotTuneRules.Get(shot, TuneField.PivotSide), 1e-4f);
            Assert.AreEqual(oldScreen.y, CameraShotTuneRules.Get(shot, TuneField.PivotDepth), 1e-4f);
            Assert.AreEqual(1.2f, shot.pivotOffset.y);
            shot = CameraShotTuneRules.With(shot, TuneField.PivotDepth, 9, limits);
            Assert.AreEqual(limits.pivotDepth.y, CameraShotTuneRules.Get(shot, TuneField.PivotDepth), 1e-4f, "clamped");

            var turned = CameraShotTuneRules.With(old, TuneField.Yaw, -20, limits);
            Assert.AreEqual(oldScreen.x, CameraShotTuneRules.Get(turned, TuneField.PivotSide), 1e-4f, "yaw orbits the pivot");
            Assert.AreEqual(oldScreen.y, CameraShotTuneRules.Get(turned, TuneField.PivotDepth), 1e-4f);
            Assert.AreEqual("피벗 좌우", CameraShotTuneRules.FieldName(TuneField.PivotSide));
            Assert.AreEqual(1, CameraShotTuneRules.StepKey(TuneField.PivotSide, .5f, 1, .5f, limits), 1e-5f);
        }

        // [저장] reports what happened to the file: a save with changes that leaves the file as it was is a failure on screen
        // and in the console, not a silent "saved".
        [Test]
        public void SaveOutcomeNamesAFileThatDidNotChange()
        {
            StringAssert.StartsWith("저장함", CameraShotTunerStore.Outcome("Assets/a.asset", true, 2));
            StringAssert.StartsWith("저장함", CameraShotTunerStore.Outcome("Assets/a.asset", false, 0), "nothing to change");
            StringAssert.StartsWith("저장 실패", CameraShotTunerStore.Outcome("Assets/a.asset", false, 3));
            StringAssert.StartsWith("저장 실패", CameraShotTunerStore.Outcome("", true, 1), "no asset path");
            Assert.IsTrue(CameraShotTunerStore.IsFailure(CameraShotTunerStore.Outcome("Assets/a.asset", false, 3)));
            Assert.IsFalse(CameraShotTunerStore.IsFailure(CameraShotTunerStore.Outcome("Assets/a.asset", true, 3)));
        }

        // The panel's save line: red with the unsaved count, green with the last save time.
        [Test]
        public void SaveLineIsRedWithUnsavedChangesAndGreenWhenSaved()
        {
            Assert.AreEqual("저장 안 한 변경 3개", CameraShotTunerStore.SaveLine(3, "20:41", out bool ok));
            Assert.IsFalse(ok);
            Assert.AreEqual("저장됨 20:41", CameraShotTunerStore.SaveLine(0, "20:41", out ok));
            Assert.IsTrue(ok);
            StringAssert.StartsWith("변경 없음", CameraShotTunerStore.SaveLine(0, null, out ok));
            Assert.IsTrue(ok);
            StringAssert.Contains("[저장](F11)", CameraShotTunerPanel.SaveHint);
        }

        // Play ending with unsaved values: a JSON named by the time; the next launch reads the newest one back.
        [Test]
        public void UnsavedBackupRoundTripsAndTheNewestWins()
        {
            Assert.AreEqual("20261125-204105.json", CameraShotTunerStore.BackupName(new System.DateTime(2026, 11, 25, 20, 41, 5)));
            Assert.AreEqual("d/20261125-204105.json", CameraShotTunerStore.NewestBackup(new[]
            {
                "d/20261125-091500.json", "d/20261125-204105.json", "d/20261124-235959.json",
            }));
            Assert.IsNull(CameraShotTunerStore.NewestBackup(new string[0]));

            string folder = System.IO.Path.Combine(System.IO.Path.GetTempPath(), "camera-shot-tuner-test-" + System.Guid.NewGuid().ToString("N"));
            try
            {
                Assert.IsFalse(CameraShotTunerStore.TryLoadNewestBackup(folder, out _, out _), "no folder yet");
                var older = CameraShotTuneData.From(set);
                older.SetValue(ZoneShotKind.Event, TuneField.Pitch, 30, limits);
                var newer = CameraShotTuneData.From(set);
                newer.SetValue(ZoneShotKind.Event, TuneField.Pitch, 55, limits);
                Assert.IsNotNull(CameraShotTunerStore.WriteBackup(older, folder, new System.DateTime(2026, 11, 25, 20, 9, 0)));
                string path = CameraShotTunerStore.WriteBackup(newer, folder, new System.DateTime(2026, 11, 25, 20, 27, 0));
                StringAssert.EndsWith("20261125-202700.json", path);

                Assert.IsTrue(CameraShotTunerStore.TryLoadNewestBackup(folder, out var back, out string from));
                Assert.AreEqual(path, from);
                Assert.AreEqual(55, back.highQuarter.pitch, 1e-5f);
            }
            finally
            {
                if (System.IO.Directory.Exists(folder))
                {
                    System.IO.Directory.Delete(folder, true);
                }
            }
        }

        // Normal zones keep the rig's side; the tuned side is a cue only with its override on (spike only).
        [Test]
        public void SideOverrideSelectsTheCue()
        {
            Assert.IsFalse(set.overrideSide);
            Assert.IsFalse(set.UsesCue(ZoneShotKind.Side), "default: the rig's side, no cue");
            Assert.IsTrue(set.UsesCue(ZoneShotKind.FrontDiagonal));
            Assert.IsTrue(set.UsesCue(ZoneShotKind.BackDiagonal));
            Assert.IsTrue(set.UsesCue(ZoneShotKind.Event));
            set.overrideSide = true;
            set.side = new BattleCameraController.Preset(14, 5, 20, 11, Vector3.up);
            Assert.IsTrue(set.UsesCue(ZoneShotKind.Side));
            Assert.AreEqual(14, set.PresetFor(ZoneShotKind.Side).pitch);
            Assert.AreEqual(set.highQuarter.pitch, set.PresetFor(ZoneShotKind.Event).pitch);

            var data = CameraShotTuneData.From(ScriptableObject.CreateInstance<ZoneCombatShotSet>());
            data.SetValue(ZoneShotKind.BackDiagonal, TuneField.Pitch, 20, limits);
            Assert.IsFalse(data.overrideSide, "tuning a diagonal leaves the side alone");
            data.SetValue(ZoneShotKind.Side, TuneField.Pitch, 12, limits);
            Assert.IsTrue(data.overrideSide, "tuning the side turns its override on");

            var shipped = ZoneCombatShotSet.Load();
            Assert.IsNotNull(shipped);
            Assert.IsNotNull(shipped.tuner);
        }

        [Test]
        public void BehindRunWaitsRunsEvadesWhenBlockedAndStopsPastTheWave()
        {
            var run = new BehindWaveRunner(limits);
            Assert.IsFalse(run.Running);
            Assert.AreEqual(0, run.Step(.1f, 0, true, 7).move, "idle: no input");
            run.Begin();
            Assert.AreEqual(0, run.Step(.1f, 0, false, 0).move, "no wave yet: wait");
            Assert.AreEqual(BehindWaveRunner.Phase.WaitWave, run.State);

            var o = run.Step(.05f, 0, true, 7);
            Assert.AreEqual(1, o.move);
            Assert.AreEqual(BehindWaveRunner.Phase.Run, run.State);
            o = run.Step(.05f, .3f, true, 7);
            Assert.IsFalse(o.evade, "moving: no evade");

            bool evaded = false;
            for (int i = 0; i < 8; i++)
            {
                evaded |= run.Step(.05f, .3f, true, 7).evade;
            }

            Assert.IsTrue(evaded, "blocked for stallSeconds: one forward evade");
            Assert.IsFalse(run.Step(.05f, .3f, true, 7).evade, "evade cooldown");

            o = run.Step(.05f, 9, true, 7);
            Assert.AreEqual(0, o.move);
            Assert.AreEqual(BehindWaveRunner.Phase.Passed, run.State, "every mob of the wave is behind");

            run.Begin();
            run.Step(.05f, 0, true, 7);
            run.Step(.05f, .5f, false, 0);
            Assert.AreEqual(BehindWaveRunner.Phase.Lost, run.State, "the wave died before the hero passed it");

            run.Begin();
            run.Step(.05f, 0, true, 7);
            for (float t = 0; t < limits.runPastSeconds + 1; t += .1f)
            {
                run.Step(.1f, 0, true, 7);
            }

            Assert.AreEqual(BehindWaveRunner.Phase.GaveUp, run.State);
        }
    }
}
