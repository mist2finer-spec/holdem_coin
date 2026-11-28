using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace IslandGame.Tests
{
    // Zone combat camera spike (maintenance/camera-shot-combat-spike-20261125): wave data -> shot, path tangent,
    // camera-relative pad on a bent path, and the hero-relative cue blend.
    public sealed class ZoneCombatSpikeTests
    {
        ZoneCombatShotSet set;

        [SetUp]
        public void MakeSet()
        {
            set = ScriptableObject.CreateInstance<ZoneCombatShotSet>();
        }

        [TearDown]
        public void DropSet()
        {
            Object.DestroyImmediate(set);
        }

        static ZoneWaveSnapshot Waves(params int[] packSideCount)
        {
            var w = new ZoneWaveSnapshot();
            for (int i = 0; i + 2 < packSideCount.Length; i += 3)
            {
                for (int n = 0; n < packSideCount[i + 2]; n++)
                {
                    w.AddLiving(packSideCount[i], packSideCount[i + 1]);
                }
            }

            return w;
        }

        [Test]
        public void FrontWaveGivesTheQuarterAndBehindWaveGivesTheMirroredQuarter()
        {
            var plan = new ZoneWaveShotPlan(.8f);
            Assert.AreEqual(ZoneShotKind.Side, plan.Shot);
            Assert.IsTrue(plan.Step(.02f, Waves(0, 1, 6), set));
            Assert.AreEqual(ZoneShotKind.Event, plan.Shot);

            var other = new ZoneWaveShotPlan(.8f);
            other.Step(.02f, Waves(1, -1, 6), set);
            Assert.AreEqual(ZoneShotKind.QuarterMirrored, other.Shot);
            Assert.AreEqual(1, other.ActiveWave);
        }

        // The wave shots are data: the diagonals stay selectable and the old mapping is two fields away.
        [Test]
        public void WaveShotsComeFromTheShotSet()
        {
            set.frontWaveShot = ZoneShotKind.BackDiagonal;
            set.behindWaveShot = ZoneShotKind.FrontDiagonal;
            Assert.AreEqual(ZoneShotKind.BackDiagonal, set.ShotFor(WaveApproach.Front));
            Assert.AreEqual(ZoneShotKind.FrontDiagonal, set.ShotFor(WaveApproach.Behind));
            var plan = new ZoneWaveShotPlan(.8f);
            plan.Step(.02f, Waves(0, -1, 6), set);
            Assert.AreEqual(ZoneShotKind.FrontDiagonal, plan.Shot);
        }

        // Mirror across the travel direction: yaw and pivot x flip; pitch, FOV, distance, height and depth stay. It is
        // derived from the high quarter on every read, so tuning the quarter tunes the mirror.
        [Test]
        public void MirroredQuarterIsTheHighQuarterFlippedAlongThePath()
        {
            set.highQuarter = new BattleCameraController.Preset(40, 35, 35, 14, new Vector3(.5f, 1.2f, 1.8f));
            var m = set.PresetFor(ZoneShotKind.QuarterMirrored);
            Assert.AreEqual(-35, m.yaw);
            Assert.AreEqual(new Vector3(-.5f, 1.2f, 1.8f), m.pivotOffset);
            Assert.AreEqual(40, m.pitch);
            Assert.AreEqual(35, m.verticalFov);
            Assert.AreEqual(14, m.distance);

            set.highQuarter.pitch = 50;
            set.highQuarter.yaw = 20;
            Assert.AreEqual(50, set.PresetFor(ZoneShotKind.QuarterMirrored).pitch);
            Assert.AreEqual(-20, set.PresetFor(ZoneShotKind.QuarterMirrored).yaw);

            // The view direction swaps ahead/behind along +x and keeps its depth (+z) and its drop.
            Vector3 view = Quaternion.Euler(set.highQuarter.pitch, set.highQuarter.yaw, 0) * Vector3.forward;
            Vector3 mirrored = Quaternion.Euler(50, -20, 0) * Vector3.forward;
            Assert.AreEqual(-view.x, mirrored.x, 1e-5f);
            Assert.AreEqual(view.y, mirrored.y, 1e-5f);
            Assert.AreEqual(view.z, mirrored.z, 1e-5f);
            Assert.AreEqual(set.highQuarter.yaw, ZoneCombatShotSet.MirrorAcrossTravel(ZoneCombatShotSet.MirrorAcrossTravel(set.highQuarter)).yaw);
            Assert.IsTrue(ZoneCombatShotSet.IsQuarter(ZoneShotKind.QuarterMirrored));
            Assert.IsFalse(ZoneCombatShotSet.IsQuarter(ZoneShotKind.BackDiagonal));
        }

        [Test]
        public void LaterWaveFromTheOtherSideDoesNotSwingTheShot()
        {
            var plan = new ZoneWaveShotPlan(.8f);
            plan.Step(.02f, Waves(0, 1, 3), set);
            Assert.IsFalse(plan.Step(.02f, Waves(0, 1, 2, 1, -1, 6), set), "mobs mixed: the first wave keeps the shot");
            Assert.AreEqual(ZoneShotKind.Event, plan.Shot);
            Assert.AreEqual(0, plan.ActiveWave);
        }

        [Test]
        public void NextLivingWaveTakesOverWhenTheActiveWaveDies()
        {
            var plan = new ZoneWaveShotPlan(.8f);
            plan.Step(.02f, Waves(0, 1, 1, 1, -1, 6), set);
            Assert.IsTrue(plan.Step(.02f, Waves(1, -1, 6), set));
            Assert.AreEqual(1, plan.ActiveWave);
            Assert.AreEqual(ZoneShotKind.QuarterMirrored, plan.Shot);
        }

        [Test]
        public void BackToTheSideOnlyAfterTheReturnDelay()
        {
            var plan = new ZoneWaveShotPlan(.8f);
            plan.Step(.02f, Waves(0, 1, 6), set);
            var none = new ZoneWaveSnapshot();
            for (int i = 0; i < 39; i++)
            {
                Assert.IsFalse(plan.Step(.02f, none, set), "frame " + i);
            }

            Assert.IsTrue(plan.Step(.02f, none, set));
            Assert.AreEqual(ZoneShotKind.Side, plan.Shot);
            Assert.AreEqual(-1, plan.ActiveWave);

            // A wave inside the delay keeps the shot and restarts the wait.
            plan.Step(.02f, Waves(2, -1, 6), set);
            plan.Step(.5f, none, set);
            plan.Step(.02f, Waves(3, -1, 1), set);
            Assert.AreEqual(ZoneShotKind.QuarterMirrored, plan.Shot);
        }

        [Test]
        public void AuthoredWaveWinsOverTheKernelSide()
        {
            set.waves = new[] { new ZoneWaveShotEntry(0, WaveApproach.Behind) };
            Assert.AreEqual(WaveApproach.Behind, set.ApproachOf(0, 1));
            Assert.AreEqual(WaveApproach.Front, set.ApproachOf(1, 1), "unlisted: kernel side");
            set.unlistedWaves = WaveApproach.Front;
            Assert.AreEqual(WaveApproach.Front, set.ApproachOf(2, -1));

            var plan = new ZoneWaveShotPlan(.8f);
            plan.Step(.02f, Waves(0, 1, 6), set);
            Assert.AreEqual(ZoneShotKind.QuarterMirrored, plan.Shot);
        }

        [Test]
        public void EventShotOverridesAndTheWaveShotComesBack()
        {
            var plan = new ZoneWaveShotPlan(.8f);
            plan.Step(.02f, Waves(0, -1, 6), set);
            plan.BeginEvent();
            Assert.AreEqual(ZoneShotKind.Event, plan.Shot);
            plan.Step(.02f, Waves(0, -1, 6), set);
            plan.EndEvent();
            Assert.AreEqual(ZoneShotKind.QuarterMirrored, plan.Shot);
        }

        [Test]
        public void TangentIsTheSegmentUnderTheHeroLikeCenterZ()
        {
            var p = new PathTangentSampler();
            p.Load(new[] { 0f, 2f, 4f }, new[] { 0f, 0f, 2f }, 3);
            Assert.AreEqual(Vector2.right, p.TangentAt(1));
            Assert.AreEqual(Vector2.right, p.TangentAt(2), "a vertex belongs to the segment before it");
            Vector2 bent = p.TangentAt(3);
            Assert.AreEqual(.7071f, bent.x, 1e-3f);
            Assert.AreEqual(.7071f, bent.y, 1e-3f);
            Assert.AreEqual(bent, p.TangentAt(9), "past the end: the last segment");
            Assert.AreEqual(Vector2.right, p.TangentAt(-5), "before the start: the first segment");
            Assert.AreEqual(-45, PathTangentSampler.YawOf(bent), 1e-3f, "path toward +z: the camera turns left");
        }

        // On a bent path the pad direction that walks forward turns with the path on screen.
        [Test]
        public void BentPathTurnsTheScreenWalkDirection()
        {
            var back = new BattleCameraController.Preset(9, 40, 22, 7.5f, new Vector3(0, 1.3f, 0));
            Vector2 tangent = new Vector2(Mathf.Cos(30 * Mathf.Deg2Rad), Mathf.Sin(30 * Mathf.Deg2Rad));
            Vector2 straight = CameraRelativeMoveInput.ScreenPathDirection(back, Vector2.right);
            Vector2 bent = CameraRelativeMoveInput.ScreenPathDirection(back, tangent);
            Assert.Greater(Vector2.Angle(straight, bent), 10f);
            float sin = Mathf.Sin(15 * Mathf.Deg2Rad);
            Assert.AreEqual(1, CameraRelativeMoveInput.Project(bent, back, tangent, sin), 1e-5f);
            Assert.AreEqual(-1, CameraRelativeMoveInput.Project(-bent, back, tangent, sin), 1e-5f);
        }

        [Test]
        public void SpikeAssetHasTheMirroredBackDiagonal()
        {
            var asset = AssetDatabase.LoadAssetAtPath<ZoneCombatShotSet>(IslandGame.EditorTools.ZoneCombatSpikeBootstrap.ShotSetPath);
            Assert.IsNotNull(asset);
            Assert.Greater(asset.backDiagonal.yaw, 0, "camera behind the hero");
            Assert.Less(asset.frontDiagonal.yaw, 0, "camera ahead of the hero");
            Assert.That(asset.backDiagonal.pitch, Is.InRange(8f, 10f));
            Assert.AreEqual(ZoneShotKind.Event, asset.frontWaveShot, "a wave from the front: the high quarter");
            Assert.AreEqual(ZoneShotKind.QuarterMirrored, asset.behindWaveShot, "a wave from behind: the quarter mirrored");
        }

        // A smooth cue change while the hero runs: the pivot blends from the old pivot relative to the hero, so the
        // hero is not left behind (the old blend went from a fixed world point and lagged ~2 m at 6 m/s).
        [Test]
        public void CueBlendKeepsUpWithARunningHero()
        {
            var go = new GameObject("rig");
            try
            {
                var rig = go.AddComponent<BattleCameraController>();
                var cam = new GameObject("cam").AddComponent<Camera>();
                rig.Bind(cam);
                rig.keepGroundFraming = false;
                rig.lookAheadDistanceX = 0;
                rig.velocityLookAheadMultiplier = 0;
                float x = 0;
                rig.SetPose(new Vector3(x, 0, 0), 1, 0, 0);
                rig.ResetPose();
                for (int i = 0; i < 30; i++)
                {
                    rig.Tick(.02f);
                }

                rig.PushCue(new BattleCameraController.Preset(9, 40, 22, 7.5f, new Vector3(0, 1.3f, 0)), .8f);
                float worst = 0;
                for (int i = 0; i < 60; i++)
                {
                    x += 6 * .02f;
                    rig.SetPose(new Vector3(x, 0, 0), 1, 0, 6);
                    rig.Tick(.02f);
                    worst = Mathf.Max(worst, Mathf.Abs(rig.transform.position.x - x));
                }

                Assert.Less(worst, 1f, "pivot x stays near the hero through the blend");
            }
            finally
            {
                Object.DestroyImmediate(go);
            }
        }

        // Device build gate: without ISLAND_CAMERA_SHOT_SPIKE nothing of the spike starts at run time (no host type, no
        // RuntimeInitializeOnLoadMethod in any spike type); the hub hooks stay inert because no cue/filter is ever set.
        [Test]
        public void RunTimeEntryExistsOnlyWithTheDefine()
        {
            var assembly = typeof(ZoneCombatCameraSpike).Assembly;
            var host = assembly.GetType("IslandGame.ZoneCombatSpikeRuntimeHost");
#if ISLAND_CAMERA_SHOT_SPIKE
            Assert.IsNotNull(host);
#else
            Assert.IsNull(host);
            const System.Reflection.BindingFlags all = System.Reflection.BindingFlags.Static | System.Reflection.BindingFlags.Public
                | System.Reflection.BindingFlags.NonPublic;
            foreach (var type in assembly.GetTypes())
            {
                bool spikeType = type.Name.Contains("ZoneCombat") || type.Name.Contains("CameraSpike") || type.Name.Contains("CameraShot");
                if (!spikeType)
                {
                    continue;
                }

                foreach (var method in type.GetMethods(all))
                {
                    Assert.IsFalse(method.IsDefined(typeof(RuntimeInitializeOnLoadMethodAttribute), false), type.Name + "." + method.Name);
                }
            }
#endif
            Assert.IsNotNull(ZoneCombatShotSet.Load(), "shot set reachable through its one Resources path");
        }

        [Test]
        public void RetargetCueKeepsTheRunningBlend()
        {
            var go = new GameObject("rig");
            try
            {
                var rig = go.AddComponent<BattleCameraController>();
                rig.Bind(new GameObject("cam").AddComponent<Camera>());
                rig.SetPose(Vector3.zero, 1, 0, 0);
                rig.ResetPose();
                rig.Tick(.02f);
                rig.PushCue(new BattleCameraController.Preset(9, 40, 22, 7.5f, Vector3.up), .8f);
                rig.Tick(.2f);
                int serial = rig.TransitionSerial;
                float progress = rig.TransitionProgress;
                rig.RetargetCue(new BattleCameraController.Preset(9, 35, 22, 7.5f, Vector3.up));
                Assert.AreEqual(serial, rig.TransitionSerial);
                Assert.AreEqual(progress, rig.TransitionProgress, 1e-6f);
                Assert.AreEqual(35, rig.CueShot.yaw);
            }
            finally
            {
                Object.DestroyImmediate(go);
            }
        }

        // The school map is an ordinary map (director 2026-11-25): no tutorial special case. Shots need a live kernel
        // combat session (the lobby has none, even if its last state lingers) and the shot set's room.
        [Test]
        public void ShotsNeedALiveCombatSessionAndTheSchoolMapIsOrdinary()
        {
            var school = Newtonsoft.Json.Linq.JObject.Parse("{\"mountSunday\":true,\"routeStage\":\"mount\",\"room\":0}");
            var zoneTwo = Newtonsoft.Json.Linq.JObject.Parse("{\"mountSunday\":true,\"routeStage\":\"mount\",\"room\":1}");
            var boss = Newtonsoft.Json.Linq.JObject.Parse("{\"mountSunday\":true,\"routeStage\":\"boss\",\"room\":0}");
            Assert.IsTrue(ZoneCombatStateView.IsCombatZone(true, school, 0), "school / zone 1: shots and buttons");
            Assert.IsFalse(ZoneCombatStateView.IsCombatZone(false, school, 0), "lobby: no live session");
            Assert.IsFalse(ZoneCombatStateView.IsCombatZone(true, null, 0));
            Assert.IsFalse(ZoneCombatStateView.IsCombatZone(true, zoneTwo, 0), "outside the shot set's room");
            Assert.IsTrue(ZoneCombatStateView.IsCombatZone(true, zoneTwo, -1));
            Assert.IsFalse(ZoneCombatStateView.IsCombatZone(true, boss, -1));
        }

        // The school's IslandApp is destroyed when Island.unity loads; the DontDestroyOnLoad spike must bind to the new app.
        [Test]
        public void SpikeRebindsWhenTheAppIsReplaced()
        {
            var host = new GameObject("host");
            var first = new GameObject("tutorial app");
            var second = new GameObject("island app");
            try
            {
                var appA = first.AddComponent<IslandApp>();
                var spike = ZoneCombatSpikeBinding.Ensure(null, appA, set, host.transform);
                Assert.IsTrue(spike.IsBoundTo(appA));
                Assert.AreSame(host.transform, spike.transform.parent);
                Assert.IsFalse(ZoneCombatSpikeBinding.ShowsTestHud(spike, appA), "not driving a zone yet: no buttons");
                spike.SetManual((int)ZoneShotKind.BackDiagonal);
                var planA = spike.Plan;
                Assert.AreSame(spike, ZoneCombatSpikeBinding.Ensure(spike, appA, set, host.transform));
                Assert.AreSame(planA, spike.Plan, "same app: kept as it is");

                Object.DestroyImmediate(first);
                var appB = second.AddComponent<IslandApp>();
                Assert.IsFalse(spike.IsBoundTo(appB));
                Assert.AreSame(spike, ZoneCombatSpikeBinding.Ensure(spike, appB, set, host.transform), "one spike, rebound");
                Assert.IsTrue(spike.IsBoundTo(appB));
                Assert.AreNotSame(planA, spike.Plan, "fresh wave state for the new app");
                Assert.IsFalse(spike.Applied);
                Assert.AreEqual((int)ZoneShotKind.BackDiagonal, spike.Manual, "the tester's shot choice survives the scene change");
                Assert.IsFalse(ZoneCombatSpikeBinding.ShowsTestHud(spike, null));
            }
            finally
            {
                Object.DestroyImmediate(host);
                Object.DestroyImmediate(second);
                if (first)
                {
                    Object.DestroyImmediate(first);
                }
            }
        }
    }
}
