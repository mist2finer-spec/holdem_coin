using UnityEngine;

namespace IslandGame
{
    // Camera spike (2026-11-24): camera-relative pad for a one-dimensional path.
    // The path tangent is seen through the shot (a pinhole camera built from the shot preset, the same model as
    // IslandApp.ScreenPadToWorld) to get the direction the path runs on screen at the hero's feet. The pad is projected on
    // that screen direction. Only the sign is kept: the path is 1D, so any push within (90 - deadzone) degrees of the
    // on-screen path walks at the pad strength; a push almost square to the on-screen path gives no move.
    // Why on screen and not on the ground: under a pitched camera the ground perpendicular of the path is not
    // perpendicular on screen (23 deg off in the high quarter shot), so a ground deadzone would sit askew on the pad.
    // Latch: the shot used for the mapping is taken when the pad is pressed and kept until it is released, so a shot
    // change under a held pad never turns the hero around.
    public sealed class CameraRelativeMoveInput
    {
        public const float ReleaseLength = .05f;

        readonly float deadzoneSin;
        bool held;
        BattleCameraController.Preset latched;

        public CameraRelativeMoveInput(float deadzoneDegrees)
        {
            deadzoneSin = Mathf.Sin(Mathf.Clamp(deadzoneDegrees, 0, 89) * Mathf.Deg2Rad);
        }

        public bool Held => held;
        public float LatchedYaw => latched.yaw;

        // shot: the shot the player sees now (its target values, not the blending camera). Returns -1..1 along the path.
        public float Resolve(Vector2 pad, BattleCameraController.Preset shot, Vector2 pathTangent)
        {
            if (pad.magnitude <= ReleaseLength)
            {
                held = false;
                return 0;
            }

            if (!held)
            {
                held = true;
                latched = shot;
            }

            return Project(pad, latched, pathTangent, deadzoneSin);
        }

        // Evade: a held pad already decided the direction (currentMove); otherwise the screen key is mapped through the
        // shot. 0 = the kernel keeps the hero's facing.
        public int Evade(int screenDirection, float currentMove, BattleCameraController.Preset shot, Vector2 pathTangent)
        {
            if (Mathf.Abs(currentMove) > .1f)
            {
                return currentMove < 0 ? -1 : 1;
            }

            float along = Project(new Vector2(screenDirection, 0), shot, pathTangent, deadzoneSin);
            return along == 0 ? 0 : (along < 0 ? -1 : 1);
        }

        public static float Project(Vector2 pad, BattleCameraController.Preset shot, Vector2 pathTangent, float deadzoneSin)
        {
            float strength = Mathf.Min(1, pad.magnitude);
            Vector2 screenPath = ScreenPathDirection(shot, pathTangent);
            if (strength < 1e-5f || screenPath == Vector2.zero)
            {
                return 0;
            }

            float along = Vector2.Dot(pad / pad.magnitude, screenPath);
            if (Mathf.Abs(along) < deadzoneSin)
            {
                return 0;
            }

            return along < 0 ? -strength : strength;
        }

        // Unit screen direction (x right, y up) of a small ground step along pathTangent (world x, z) at the hero's feet,
        // through the shot's target framing: Euler(pitch, yaw, 0) looking at hero + pivotOffset from distance.
        // Zero when the path runs straight through the camera.
        public static Vector2 ScreenPathDirection(BattleCameraController.Preset shot, Vector2 pathTangent)
        {
            var inverse = Quaternion.Inverse(Quaternion.Euler(shot.pitch, shot.yaw, 0));
            Vector3 hero = inverse * (-shot.pivotOffset) + Vector3.forward * Mathf.Max(.5f, shot.distance);
            if (hero.z < .1f)
            {
                return Vector2.zero;
            }

            Vector3 step = inverse * new Vector3(pathTangent.x, 0, pathTangent.y);
            float zz = hero.z * hero.z;
            var screen = new Vector2((step.x * hero.z - hero.x * step.z) / zz, (step.y * hero.z - hero.y * step.z) / zz);
            return screen.sqrMagnitude < 1e-12f ? Vector2.zero : screen.normalized;
        }
    }
}
