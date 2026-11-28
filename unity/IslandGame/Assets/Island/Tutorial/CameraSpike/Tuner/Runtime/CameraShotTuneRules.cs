using System;
using UnityEngine;

namespace IslandGame
{
    // Camera shot tuner (maintenance/camera-tuner-school-long-20261125): the values one slider, key pair or mouse gesture changes.
    // Height = the pivot height above the hero's ground (pivotOffset.y). Blend = the shot change time (smoothSeconds, all shots).
    // PivotSide / PivotDepth = the ground part of pivotOffset seen from the camera: side along the screen right (+ = the look
    // point right of the hero, so the hero sits left of centre), depth along the view (+ = the look point beyond the hero).
    // They are stored as world x / z (pivotOffset, the rig convention); a yaw change orbits the pivot with the camera, so the
    // hero keeps its place on screen.
    public enum TuneField
    {
        Pitch,
        Yaw,
        Fov,
        Distance,
        Height,
        PivotSide,
        PivotDepth,
        Blend,
    }

    // Ranges and speeds of the tuner (kept in the shot set, ZoneCombatShotSet.tuner). Ranges are (min, max).
    [Serializable]
    public sealed class CameraShotTuneLimits
    {
        public Vector2 pitch = new Vector2(-10, 80);
        public Vector2 yaw = new Vector2(-180, 180);
        public Vector2 fov = new Vector2(10, 90);
        public Vector2 distance = new Vector2(2, 40);
        public Vector2 height = new Vector2(-1, 5);
        public Vector2 pivotSide = new Vector2(-4, 4);
        public Vector2 pivotDepth = new Vector2(-4, 6);
        public Vector2 blend = new Vector2(0, 3);

        [Tooltip("Right drag: degrees per screen pixel (x -> yaw, y -> pitch).")]
        public float dragDegreesPerPixel = .2f;
        [Tooltip("Middle drag: metres of height per screen pixel (y).")]
        public float heightPerPixel = .01f;
        [Tooltip("Middle drag x: metres of pivot side per pixel; Shift + middle drag y: metres of pivot depth per pixel.")]
        public float pivotPerPixel = .01f;
        [Tooltip("Wheel: metres of distance per notch (wheel up = closer).")]
        public float distancePerNotch = .5f;
        [Tooltip("Shift + wheel: degrees of FOV per notch (wheel up = narrower).")]
        public float fovPerNotch = 1;

        [Tooltip("Keys held: change per second for pitch, yaw, fov, distance, height, pivot side / depth, blend.")]
        public float pitchPerSecond = 20;
        public float yawPerSecond = 30;
        public float fovPerSecond = 10;
        public float distancePerSecond = 3;
        public float heightPerSecond = .6f;
        public float pivotPerSecond = 1;
        public float blendPerSecond = .5f;

        [Tooltip("Mobs from behind: longest run (seconds) to get past the first wave before giving up.")]
        public float runPastSeconds = 8;
        [Tooltip("Mobs from behind: the run ends when every mob of the wave is this far (m) behind the hero.")]
        public float passMargin = 1.5f;
        [Tooltip("Mobs from behind: no forward progress for this long (s) = blocked by a mob; the hero evades through it.")]
        public float stallSeconds = .3f;
        public float evadeCooldown = .7f;

        [Tooltip("Editor: folder (relative to the project folder) that gets the tuned values not saved when Play ends (JSON).")]
        public string unsavedFolder = "../../../../maintenance/camera-tuner-school-long-20261125/tuner/unsaved";

        public Vector2 RangeOf(TuneField field)
        {
            switch (field)
            {
                case TuneField.Pitch: return pitch;
                case TuneField.Yaw: return yaw;
                case TuneField.Fov: return fov;
                case TuneField.Distance: return distance;
                case TuneField.Height: return height;
                case TuneField.PivotSide: return pivotSide;
                case TuneField.PivotDepth: return pivotDepth;
                default: return blend;
            }
        }

        public float RateOf(TuneField field)
        {
            switch (field)
            {
                case TuneField.Pitch: return pitchPerSecond;
                case TuneField.Yaw: return yawPerSecond;
                case TuneField.Fov: return fovPerSecond;
                case TuneField.Distance: return distancePerSecond;
                case TuneField.Height: return heightPerSecond;
                case TuneField.PivotSide:
                case TuneField.PivotDepth: return pivotPerSecond;
                default: return blendPerSecond;
            }
        }
    }

    // One frame of tuner input, already read from the devices (the rules never read Input).
    public struct TuneGesture
    {
        public Vector2 rightDrag;   // pixels, y up
        public Vector2 middleDrag;  // pixels, y up
        public float wheel;         // notches, up > 0
        public bool shift;          // wheel changes FOV instead of distance; middle drag y changes pivot depth, not height
    }

    // Pure value math of the camera shot tuner: clamping, mouse / key deltas, Korean labels. No Unity objects, no state.
    public static class CameraShotTuneRules
    {
        // Yaw wraps into [-180, 180) first, then every field clamps into its range.
        public static float Clamp(TuneField field, float value, CameraShotTuneLimits limits)
        {
            if (field == TuneField.Yaw)
            {
                value = Mathf.Repeat(value + 180, 360) - 180;
            }

            var range = limits.RangeOf(field);
            return Mathf.Clamp(value, range.x, range.y);
        }

        public static float Get(BattleCameraController.Preset shot, TuneField field)
        {
            switch (field)
            {
                case TuneField.Pitch: return shot.pitch;
                case TuneField.Yaw: return shot.yaw;
                case TuneField.Fov: return shot.verticalFov;
                case TuneField.Distance: return shot.distance;
                case TuneField.Height: return shot.pivotOffset.y;
                case TuneField.PivotSide: return PivotOnScreen(shot).x;
                case TuneField.PivotDepth: return PivotOnScreen(shot).y;
                default: return 0;
            }
        }

        // The ground part of the pivot offset in camera terms: x = along the camera right (cos yaw, 0, -sin yaw), y = along the
        // view on the ground (sin yaw, 0, cos yaw). Yaw 0 = the side (right = +x, view = +z).
        public static Vector2 PivotOnScreen(BattleCameraController.Preset shot)
        {
            float r = shot.yaw * Mathf.Deg2Rad;
            float x = shot.pivotOffset.x;
            float z = shot.pivotOffset.z;
            return new Vector2(x * Mathf.Cos(r) - z * Mathf.Sin(r), x * Mathf.Sin(r) + z * Mathf.Cos(r));
        }

        // The shot with its ground pivot set from camera terms (inverse of PivotOnScreen at the shot's yaw).
        public static BattleCameraController.Preset WithPivotOnScreen(BattleCameraController.Preset shot, Vector2 screen)
        {
            float r = shot.yaw * Mathf.Deg2Rad;
            float c = Mathf.Cos(r);
            float s = Mathf.Sin(r);
            shot.pivotOffset.x = screen.x * c + screen.y * s;
            shot.pivotOffset.z = -screen.x * s + screen.y * c;
            return shot;
        }

        // The shot with one field set (clamped). Blend is not part of a shot: the shot comes back unchanged.
        public static BattleCameraController.Preset With(BattleCameraController.Preset shot, TuneField field, float value, CameraShotTuneLimits limits)
        {
            value = Clamp(field, value, limits);
            var screen = PivotOnScreen(shot);
            switch (field)
            {
                case TuneField.Pitch: shot.pitch = value; break;
                case TuneField.Yaw:
                    // The pivot orbits with the camera: the hero stays where it was on screen.
                    shot.yaw = value;
                    shot = WithPivotOnScreen(shot, screen);
                    break;
                case TuneField.PivotSide: shot = WithPivotOnScreen(shot, new Vector2(value, screen.y)); break;
                case TuneField.PivotDepth: shot = WithPivotOnScreen(shot, new Vector2(screen.x, value)); break;
                case TuneField.Fov: shot.verticalFov = value; break;
                case TuneField.Distance: shot.distance = value; break;
                case TuneField.Height: shot.pivotOffset.y = value; break;
            }

            return shot;
        }

        public static BattleCameraController.Preset ClampShot(BattleCameraController.Preset shot, CameraShotTuneLimits limits)
        {
            for (var f = TuneField.Pitch; f <= TuneField.PivotDepth; f++)
            {
                shot = With(shot, f, Get(shot, f), limits);
            }

            return shot;
        }

        // Mouse: right drag right = yaw +, up = pitch + (camera higher, looking down more); middle drag up = height +,
        // right = pivot side +; Shift + middle drag up = pivot depth + (instead of height);
        // wheel up = distance - (closer); Shift + wheel up = FOV - (narrower).
        public static BattleCameraController.Preset ApplyGesture(BattleCameraController.Preset shot, TuneGesture g, CameraShotTuneLimits limits)
        {
            shot = With(shot, TuneField.Yaw, shot.yaw + g.rightDrag.x * limits.dragDegreesPerPixel, limits);
            shot = With(shot, TuneField.Pitch, shot.pitch + g.rightDrag.y * limits.dragDegreesPerPixel, limits);
            if (g.middleDrag.x != 0)
            {
                shot = With(shot, TuneField.PivotSide, Get(shot, TuneField.PivotSide) + g.middleDrag.x * limits.pivotPerPixel, limits);
            }

            if (g.middleDrag.y != 0)
            {
                shot = g.shift
                    ? With(shot, TuneField.PivotDepth, Get(shot, TuneField.PivotDepth) + g.middleDrag.y * limits.pivotPerPixel, limits)
                    : With(shot, TuneField.Height, shot.pivotOffset.y + g.middleDrag.y * limits.heightPerPixel, limits);
            }

            if (g.shift)
            {
                return With(shot, TuneField.Fov, shot.verticalFov - g.wheel * limits.fovPerNotch, limits);
            }

            return With(shot, TuneField.Distance, shot.distance - g.wheel * limits.distancePerNotch, limits);
        }

        // Held keys: axis -1 / 0 / +1 for one field over dt seconds.
        public static float StepKey(TuneField field, float value, int axis, float dt, CameraShotTuneLimits limits)
        {
            if (axis == 0)
            {
                return value;
            }

            return Clamp(field, value + Math.Sign(axis) * limits.RateOf(field) * dt, limits);
        }

        public static int Axis(bool minus, bool plus)
        {
            return (plus ? 1 : 0) - (minus ? 1 : 0);
        }

        public static string ShotName(ZoneShotKind shot)
        {
            switch (shot)
            {
                case ZoneShotKind.Side: return "사이드";
                case ZoneShotKind.FrontDiagonal: return "앞 대각";
                case ZoneShotKind.BackDiagonal: return "뒤 대각";
                case ZoneShotKind.QuarterMirrored: return "높은 쿼터 (반전)";
                default: return "높은 쿼터";
            }
        }

        // The stored shot whose values a shot shows: the mirrored quarter is the high quarter.
        public static ZoneShotKind StoredShot(ZoneShotKind shot)
        {
            return shot == ZoneShotKind.QuarterMirrored ? ZoneShotKind.Event : shot;
        }

        public static string FieldName(TuneField field)
        {
            switch (field)
            {
                case TuneField.Pitch: return "위아래 각도";
                case TuneField.Yaw: return "좌우 각도";
                case TuneField.Fov: return "화각";
                case TuneField.Distance: return "거리";
                case TuneField.Height: return "높이";
                case TuneField.PivotSide: return "피벗 좌우";
                case TuneField.PivotDepth: return "피벗 앞뒤";
                default: return "전환 시간";
            }
        }

        public static string Format(TuneField field, float value)
        {
            bool metres = field == TuneField.Distance || field == TuneField.Height || field == TuneField.PivotSide || field == TuneField.PivotDepth;
            return metres || field == TuneField.Blend ? value.ToString("0.00") : value.ToString("0.0");
        }
    }
}
