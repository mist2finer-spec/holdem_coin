using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace IslandGame.Tests
{
    // Tutorial camera spike (maintenance/haeeon-tutorial-map-20261124/camera-spike): camera-relative pad on the 1D path,
    // the held-pad latch across a shot change, the section trigger track and the rig cue channel.
    public sealed class TutorialCameraSpikeTests
    {
        const string ShotSetPath = "Assets/Island/Tutorial/CameraSpike/TutorialCameraShots.asset";
        static readonly Vector2 PathX = Vector2.right;
        static readonly BattleCameraController.Preset Side = new BattleCameraController.Preset(10, 0, 20, 12, new Vector3(0, 2, 0));
        static readonly BattleCameraController.Preset Back = new BattleCameraController.Preset(8, 90, 30, 4.5f, new Vector3(0, 1.5f, 0));
        static readonly BattleCameraController.Preset Mirror = new BattleCameraController.Preset(10, 180, 20, 12, new Vector3(0, 2, 0));

        static float Sin(float degrees)
        {
            return Mathf.Sin(degrees * Mathf.Deg2Rad);
        }

        [Test]
        public void SideShotWalksWithLeftAndRightAndIgnoresUp()
        {
            Assert.AreEqual(1, CameraRelativeMoveInput.Project(Vector2.right, Side, PathX, Sin(15)), 1e-5f);
            Assert.AreEqual(-1, CameraRelativeMoveInput.Project(Vector2.left, Side, PathX, Sin(15)), 1e-5f);
            Assert.AreEqual(0, CameraRelativeMoveInput.Project(Vector2.up, Side, PathX, Sin(15)));
        }

        [Test]
        public void BackShotWalksIntoTheCorridorWithUp()
        {
            Assert.AreEqual(1, CameraRelativeMoveInput.Project(Vector2.up, Back, PathX, Sin(15)), 1e-5f);
            Assert.AreEqual(-1, CameraRelativeMoveInput.Project(Vector2.down, Back, PathX, Sin(15)), 1e-5f);
            Assert.AreEqual(0, CameraRelativeMoveInput.Project(Vector2.right, Back, PathX, Sin(15)), "square to the path");
        }

        [Test]
        public void DeadzoneBandAroundSquareToThePath()
        {
            Vector2 inside = Rotate(Vector2.up, -10); // up, 10 deg toward screen right
            Vector2 outside = Rotate(Vector2.up, -25);
            Assert.AreEqual(0, CameraRelativeMoveInput.Project(inside, Side, PathX, Sin(15)));
            Assert.AreEqual(1, CameraRelativeMoveInput.Project(outside, Side, PathX, Sin(15)), 1e-5f);
            Assert.AreEqual(.5f, CameraRelativeMoveInput.Project(outside * .5f, Side, PathX, Sin(15)), 1e-5f, "pad strength kept");

            // High quarter: the band sits square to the path as seen on screen (the ground perpendicular is ~23 deg off there).
            var quarter = new BattleCameraController.Preset(40, 35, 35, 17, new Vector3(0, 1.2f, 1.8f));
            Vector2 path = ScreenPathDirection(quarter);
            Vector2 square = new Vector2(-path.y, path.x);
            Assert.AreEqual(0, CameraRelativeMoveInput.Project(Rotate(square, -10), quarter, PathX, Sin(15)), "10 deg off square");
            Assert.AreEqual(1, CameraRelativeMoveInput.Project(Rotate(square, -20), quarter, PathX, Sin(15)), 1e-5f, "20 deg toward the path");
            Assert.AreEqual(-1, CameraRelativeMoveInput.Project(Rotate(square, 20), quarter, PathX, Sin(15)), 1e-5f, "20 deg away");
        }

        // Every shot of the spike asset: pushing the pad the way the path runs on screen walks +X, the other way -X.
        [Test]
        public void EveryShotWalksTheWayThePathRunsOnScreen()
        {
            var set = AssetDatabase.LoadAssetAtPath<TutorialCameraShotSet>(ShotSetPath);
            Assert.IsNotNull(set, ShotSetPath);
            foreach (var shot in set.shots)
            {
                var preset = shot.useRig ? Side : shot.preset;
                Vector2 screen = ScreenPathDirection(preset);
                float forward = CameraRelativeMoveInput.Project(screen, preset, PathX, Sin(set.deadzoneDegrees));
                float backward = CameraRelativeMoveInput.Project(-screen, preset, PathX, Sin(set.deadzoneDegrees));
                TestContext.WriteLine(shot.label + " screen path dir " + screen.ToString("F3") + " -> " + forward + " / " + backward);
                Assert.AreEqual(1, forward, 1e-5f, shot.label);
                Assert.AreEqual(-1, backward, 1e-5f, shot.label);
            }
        }

        [Test]
        public void HeldPadKeepsThePreviousShotUntilReleased()
        {
            var input = new CameraRelativeMoveInput(15);
            Assert.AreEqual(1, input.Resolve(Vector2.right, Side, PathX), 1e-5f);
            Assert.AreEqual(1, input.Resolve(Vector2.right, Mirror, PathX), 1e-5f, "held through the shot change: no turn-around");
            Assert.AreEqual(1, input.Resolve(Vector2.right, Back, PathX), 1e-5f, "still the side mapping");
            Assert.AreEqual(0, input.Resolve(Vector2.zero, Mirror, PathX));
            Assert.IsFalse(input.Held);
            Assert.AreEqual(-1, input.Resolve(Vector2.right, Mirror, PathX), 1e-5f, "new press: the new shot");
        }

        [Test]
        public void EvadeFollowsTheHeldMoveThenTheShotThenFacing()
        {
            var input = new CameraRelativeMoveInput(15);
            Assert.AreEqual(-1, input.Evade(1, -.6f, Side, PathX), "held pad decides");
            Assert.AreEqual(-1, input.Evade(-1, 0, Side, PathX), "side: screen left = -X");
            Assert.AreEqual(1, input.Evade(-1, 0, Mirror, PathX), "mirrored shot: screen left = +X");
            Assert.AreEqual(0, input.Evade(1, 0, Back, PathX), "back shot: screen right is square to the path -> facing");
        }

        [Test]
        public void TrackPicksTheLastPassedTriggerAndHonoursManual()
        {
            var triggers = new[]
            {
                new TutorialShotTrigger(10, 1), new TutorialShotTrigger(0, 0), new TutorialShotTrigger(20, 3),
                new TutorialShotTrigger(32, 0), new TutorialShotTrigger(40, 2),
            };
            var track = new TutorialCameraShotTrack(triggers, 4);
            Assert.AreEqual(0, track.ShotAt(-3), "before the first trigger");
            Assert.AreEqual(0, track.ShotAt(5));
            Assert.AreEqual(1, track.ShotAt(10));
            Assert.AreEqual(3, track.ShotAt(25));
            Assert.AreEqual(0, track.ShotAt(35));
            Assert.AreEqual(2, track.ShotAt(59));
            track.SetManual(3);
            Assert.AreEqual(3, track.ShotAt(5));
            track.SetManual(-1);
            Assert.AreEqual(0, track.ShotAt(5));
            track.SetManual(9);
            Assert.AreEqual(-1, track.Manual, "out of range = triggers");
        }

        [Test]
        public void CueCutFramesTheShotExactlyAndPopReturnsToTheSideRig()
        {
            var cue = new BattleCameraController.Preset(5, -40, 20, 7, new Vector3(0, 1.2f, 0));
            WithRig((rig, cam) =>
            {
                Run(rig, 120);
                Quaternion sideRotation = rig.transform.rotation;
                rig.PushCue(cue, 0);
                Run(rig, 1);
                Assert.Less(Quaternion.Angle(rig.transform.rotation, Quaternion.Euler(cue.pitch, cue.yaw, 0)), .01f, "cut: rotation");
                Vector3 expected = new Vector3(3, 0, 0) + cue.pivotOffset - rig.transform.forward * cue.distance;
                Assert.Less(Vector3.Distance(cam.transform.position, expected), .01f, "cut: no look-ahead, no ground framing");
                Run(rig, 60);
                Assert.Less(Vector3.Distance(cam.transform.position, expected), .01f, "held: the side look-ahead stays off");
                rig.PopCue(0);
                Run(rig, 120);
                Assert.Less(Quaternion.Angle(rig.transform.rotation, sideRotation), .01f, "back on the side rig");
                Assert.IsFalse(rig.HasCue);
            });
        }

        [Test]
        public void SmoothCueBlendsOverItsOwnTimeAndAModeChangeUsesTheRigTime()
        {
            var cue = new BattleCameraController.Preset(8, 90, 30, 4.5f, new Vector3(0, 1.5f, 0));
            WithRig((rig, cam) =>
            {
                Run(rig, 60);
                rig.PushCue(cue, .5f);
                Run(rig, 15);
                Assert.That(rig.TransitionProgress, Is.EqualTo(.5f).Within(.02f), "half of 0.5 s");
                float halfAngle = Quaternion.Angle(rig.transform.rotation, Quaternion.Euler(cue.pitch, cue.yaw, 0));
                Assert.Greater(halfAngle, 5f, "still blending");
                Run(rig, 20);
                Assert.Less(Quaternion.Angle(rig.transform.rotation, Quaternion.Euler(cue.pitch, cue.yaw, 0)), .01f, "done after 0.5 s");
                rig.PopCue(0);
                rig.SetViewMode(ViewMode.QuarterView);
                Run(rig, 36);
                Assert.Less(rig.TransitionProgress, 1, "0.6 s into a mode change: still the rig's 1.2 s");
            });
        }

        static void WithRig(System.Action<BattleCameraController, Camera> body)
        {
            var rigObject = new GameObject("spike rig test");
            var camObject = new GameObject("cam");
            camObject.transform.SetParent(rigObject.transform, false);
            var cam = camObject.AddComponent<Camera>();
            try
            {
                cam.aspect = 1080f / 2340f;
                var rig = rigObject.AddComponent<BattleCameraController>();
                rig.Bind(cam);
                rig.externallyDriven = true;
                rig.side = Side;
                rig.SetPose(new Vector3(3, 0, 0), 1, 0, 0);
                rig.ResetPose();
                body(rig, cam);
            }
            finally
            {
                Object.DestroyImmediate(rigObject);
            }
        }

        static void Run(BattleCameraController rig, int frames)
        {
            for (int i = 0; i < frames; i++)
            {
                rig.SetPose(new Vector3(3, 0, 0), 1, 0, 0);
                rig.PrepareTransition(1 / 60f);
                rig.Tick(1 / 60f);
            }
        }

        static Vector2 Rotate(Vector2 v, float degrees)
        {
            float r = degrees * Mathf.Deg2Rad;
            return new Vector2(v.x * Mathf.Cos(r) - v.y * Mathf.Sin(r), v.x * Mathf.Sin(r) + v.y * Mathf.Cos(r));
        }

        // Screen direction (x right, y up, square pixels) of a small +X step at the hero's feet, seen through the shot.
        static Vector2 ScreenPathDirection(BattleCameraController.Preset preset)
        {
            var camObject = new GameObject("path dir cam");
            try
            {
                var cam = camObject.AddComponent<Camera>();
                cam.aspect = 1080f / 2340f;
                cam.fieldOfView = preset.verticalFov;
                var rotation = Quaternion.Euler(preset.pitch, preset.yaw, 0);
                cam.transform.SetPositionAndRotation(preset.pivotOffset - rotation * Vector3.forward * preset.distance, rotation);
                Vector3 a = cam.WorldToViewportPoint(Vector3.zero);
                Vector3 b = cam.WorldToViewportPoint(new Vector3(.05f, 0, 0));
                return new Vector2((b.x - a.x) * cam.aspect, b.y - a.y).normalized;
            }
            finally
            {
                Object.DestroyImmediate(camObject);
            }
        }
    }
}
