using System;
using System.Collections.Generic;
using UnityEngine;

namespace IslandGame
{
    // Camera shot tuner: the tuned values of the zone combat shot set (and nothing else: wave rules, room and switches are
    // not tuned). The editor writes them into ZoneCombatShots.asset; a device writes them as JSON
    // (Application.persistentDataPath/camera_shots_tuned.json) for the director to copy into the asset.
    [Serializable]
    public sealed class CameraShotTuneData
    {
        public const int Version = 1;

        public int version = Version;
        public bool overrideSide;
        public BattleCameraController.Preset side;
        public BattleCameraController.Preset frontDiagonal;
        public BattleCameraController.Preset backDiagonal;
        public BattleCameraController.Preset highQuarter;
        public float smoothSeconds;

        public static CameraShotTuneData From(ZoneCombatShotSet set)
        {
            return new CameraShotTuneData
            {
                overrideSide = set.overrideSide,
                side = set.side,
                frontDiagonal = set.frontDiagonal,
                backDiagonal = set.backDiagonal,
                highQuarter = set.highQuarter,
                smoothSeconds = set.smoothSeconds,
            };
        }

        public void ApplyTo(ZoneCombatShotSet set)
        {
            set.overrideSide = overrideSide;
            set.side = side;
            set.frontDiagonal = frontDiagonal;
            set.backDiagonal = backDiagonal;
            set.highQuarter = highQuarter;
            set.smoothSeconds = smoothSeconds;
        }

        public CameraShotTuneData Copy()
        {
            return (CameraShotTuneData)MemberwiseClone();
        }

        public BattleCameraController.Preset Get(ZoneShotKind shot)
        {
            switch (shot)
            {
                case ZoneShotKind.Side: return side;
                case ZoneShotKind.FrontDiagonal: return frontDiagonal;
                case ZoneShotKind.BackDiagonal: return backDiagonal;
                case ZoneShotKind.QuarterMirrored: return ZoneCombatShotSet.MirrorAcrossTravel(highQuarter);
                default: return highQuarter;
            }
        }

        public void Set(ZoneShotKind shot, BattleCameraController.Preset value)
        {
            switch (shot)
            {
                case ZoneShotKind.Side: side = value; break;
                case ZoneShotKind.FrontDiagonal: frontDiagonal = value; break;
                case ZoneShotKind.BackDiagonal: backDiagonal = value; break;
                // The mirrored quarter is not stored: a value set on it lands on the high quarter, mirrored back.
                case ZoneShotKind.QuarterMirrored: highQuarter = ZoneCombatShotSet.MirrorAcrossTravel(value); break;
                default: highQuarter = value; break;
            }
        }

        public float Value(ZoneShotKind shot, TuneField field)
        {
            return field == TuneField.Blend ? smoothSeconds : CameraShotTuneRules.Get(Get(shot), field);
        }

        // Sets one value (clamped). Changing a side value turns the side override on: the tuned side is what the user sees.
        public void SetValue(ZoneShotKind shot, TuneField field, float value, CameraShotTuneLimits limits)
        {
            if (field == TuneField.Blend)
            {
                smoothSeconds = CameraShotTuneRules.Clamp(TuneField.Blend, value, limits);
                return;
            }

            Set(shot, CameraShotTuneRules.With(Get(shot), field, value, limits));
            overrideSide |= shot == ZoneShotKind.Side;
        }

        public string ToJson()
        {
            return JsonUtility.ToJson(this, true);
        }

        public static bool TryParse(string json, out CameraShotTuneData data)
        {
            data = null;
            if (string.IsNullOrEmpty(json))
            {
                return false;
            }

            try
            {
                data = JsonUtility.FromJson<CameraShotTuneData>(json);
            }
            catch (ArgumentException)
            {
                data = null;
            }

            return data != null && data.version == Version;
        }

        // Korean lines "shot field before -> now" for every value that differs (the compare view).
        public int ListChanges(CameraShotTuneData before, List<string> into)
        {
            int count = 0;
            if (before.overrideSide != overrideSide)
            {
                into.Add("사이드 덮어쓰기 " + OnOff(before.overrideSide) + " → " + OnOff(overrideSide));
                count++;
            }

            for (var shot = ZoneShotKind.Side; shot <= ZoneShotKind.Event; shot++)
            {
                for (var field = TuneField.Pitch; field <= TuneField.PivotDepth; field++)
                {
                    count += AddChange(CameraShotTuneRules.ShotName(shot) + " ", field, before.Value(shot, field), Value(shot, field), into);
                }
            }

            return count + AddChange("", TuneField.Blend, before.smoothSeconds, smoothSeconds, into);
        }

        // One Korean line per shot (the values shown on a device after a save).
        public void Summary(List<string> into)
        {
            for (var shot = ZoneShotKind.Side; shot <= ZoneShotKind.Event; shot++)
            {
                var p = Get(shot);
                string off = shot == ZoneShotKind.Side && !overrideSide ? " (덮어쓰기 끔: 리그 값 사용)" : "";
                into.Add(CameraShotTuneRules.ShotName(shot) + ": 위아래 " + p.pitch.ToString("0.0") + " 좌우 " + p.yaw.ToString("0.0") + " 화각 "
                    + p.verticalFov.ToString("0.0") + " 거리 " + p.distance.ToString("0.00") + " 높이 " + p.pivotOffset.y.ToString("0.00")
                    + PivotText(p) + off);
            }

            into.Add("전환 시간 " + smoothSeconds.ToString("0.00"));
        }

        static string PivotText(BattleCameraController.Preset p)
        {
            var screen = CameraShotTuneRules.PivotOnScreen(p);
            if (Mathf.Abs(screen.x) < 1e-3f && Mathf.Abs(screen.y) < 1e-3f)
            {
                return "";
            }

            return " 피벗 좌우 " + screen.x.ToString("0.00") + " 앞뒤 " + screen.y.ToString("0.00");
        }

        static int AddChange(string prefix, TuneField field, float before, float now, List<string> into)
        {
            if (Mathf.Abs(before - now) < 1e-4f)
            {
                return 0;
            }

            into.Add(prefix + CameraShotTuneRules.FieldName(field) + " " + CameraShotTuneRules.Format(field, before) + " → "
                + CameraShotTuneRules.Format(field, now));
            return 1;
        }

        static string OnOff(bool on)
        {
            return on ? "켬" : "끔";
        }
    }
}
