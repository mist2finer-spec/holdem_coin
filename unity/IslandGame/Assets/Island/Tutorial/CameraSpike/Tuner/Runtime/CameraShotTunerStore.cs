#if UNITY_EDITOR || ISLAND_CAMERA_SHOT_SPIKE
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using UnityEngine;

namespace IslandGame
{
    // Camera shot tuner: where [저장] goes.
    // - Editor (Play mode): straight into the shot set asset (ZoneCombatShots.asset), SetDirty + SaveAssetIfDirty; the next
    //   build takes it as it is. The school map uses the same asset (the spike binds to the school's IslandApp; room 0).
    //   The file's write time is checked: a save with changes that leaves the file as it was says so ("저장 실패").
    // - Device build (define ISLAND_CAMERA_SHOT_SPIKE): Application.persistentDataPath/camera_shots_tuned.json; the panel
    //   shows the path and the values, the director copies the file (adb) into the asset.
    // - Editor, Play ending with values not saved: they go to a backup JSON (limits.unsavedFolder, on G:); the next launch
    //   offers [이전 미저장 값 불러오기] while the newest backup differs from the asset.
    public static class CameraShotTunerStore
    {
        public const string FileName = "camera_shots_tuned.json";
        const string Saved = "저장함: ";
        const string Failed = "저장 실패: ";

        public static string DevicePath => Path.Combine(Application.persistentDataPath, FileName);

        public static bool WritesAsset => Application.isEditor;

        public static bool IsFailure(string status)
        {
            return status != null && status.StartsWith(Failed, StringComparison.Ordinal);
        }

        // The panel line of a save: path is the file written, fileChanged whether its write time moved, changes the values
        // that differed from the last save.
        public static string Outcome(string path, bool fileChanged, int changes)
        {
            if (string.IsNullOrEmpty(path))
            {
                return Failed + "숏 asset 경로 없음";
            }

            if (!fileChanged && changes > 0)
            {
                return Failed + "파일이 바뀌지 않음 (" + path + ") · 콘솔 확인";
            }

            return Saved + path + (changes > 0 ? " · 바뀐 값 " + changes + "개" : " · 바뀐 값 없음");
        }

        // Writes data into the asset (editor) or the device file. Returns a short Korean line for the panel.
        public static string Save(CameraShotTuneData data, ZoneCombatShotSet asset, int changes)
        {
#if UNITY_EDITOR
            if (!asset)
            {
                return Failed + "숏 asset 없음";
            }

            string path = UnityEditor.AssetDatabase.GetAssetPath(asset);
            DateTime before = WriteTime(path);
            data.ApplyTo(asset);
            UnityEditor.EditorUtility.SetDirty(asset);
            UnityEditor.AssetDatabase.SaveAssetIfDirty(asset);
            return Outcome(path, WriteTime(path) != before, changes);
#else
            try
            {
                File.WriteAllText(DevicePath, data.ToJson());
                return Outcome(DevicePath, true, changes);
            }
            catch (Exception e)
            {
                return Failed + e.Message;
            }
#endif
        }

        // The panel's save line: unsaved changes in red ("저장 안 한 변경 N개"), else the last save time in green.
        public static string SaveLine(int unsaved, string savedAt, out bool ok)
        {
            ok = unsaved <= 0;
            if (!ok)
            {
                return "저장 안 한 변경 " + unsaved + "개";
            }

            return string.IsNullOrEmpty(savedAt) ? "변경 없음 (asset 값 그대로)" : "저장됨 " + savedAt;
        }

        // ---- unsaved backup (editor: Play ended with values not saved) ----

        public static string BackupName(DateTime local)
        {
            return local.ToString("yyyyMMdd-HHmmss", CultureInfo.InvariantCulture) + ".json";
        }

        // The newest backup of a folder listing: the names are times, so the last name in ordinal order.
        public static string NewestBackup(IEnumerable<string> paths)
        {
            string newest = null;
            foreach (var path in paths)
            {
                if (newest == null || string.CompareOrdinal(Path.GetFileName(path), Path.GetFileName(newest)) > 0)
                {
                    newest = path;
                }
            }

            return newest;
        }

        // The backup folder: limits.unsavedFolder against the project folder (the parent of Assets).
        public static string BackupFolder(CameraShotTuneLimits limits)
        {
            if (limits == null || string.IsNullOrEmpty(limits.unsavedFolder))
            {
                return null;
            }

            return Path.GetFullPath(Path.Combine(Path.GetDirectoryName(Application.dataPath) ?? "", limits.unsavedFolder));
        }

        // Writes data as <folder>/<time>.json. Returns the path, or null (the reason is logged).
        public static string WriteBackup(CameraShotTuneData data, string folder, DateTime local)
        {
            if (data == null || string.IsNullOrEmpty(folder))
            {
                return null;
            }

            try
            {
                Directory.CreateDirectory(folder);
                string path = Path.Combine(folder, BackupName(local));
                File.WriteAllText(path, data.ToJson());
                return path;
            }
            catch (Exception e) when (e is IOException || e is UnauthorizedAccessException || e is ArgumentException)
            {
                Debug.LogWarning("[CameraShotTuner] 미저장 값 백업 실패: " + e.Message);
                return null;
            }
        }

        // The newest readable backup of a folder.
        public static bool TryLoadNewestBackup(string folder, out CameraShotTuneData data, out string path)
        {
            data = null;
            path = null;
            try
            {
                if (string.IsNullOrEmpty(folder) || !Directory.Exists(folder))
                {
                    return false;
                }

                path = NewestBackup(Directory.GetFiles(folder, "*.json"));
                return path != null && CameraShotTuneData.TryParse(File.ReadAllText(path), out data);
            }
            catch (Exception e) when (e is IOException || e is UnauthorizedAccessException)
            {
                return false;
            }
        }

        static DateTime WriteTime(string path)
        {
            return !string.IsNullOrEmpty(path) && File.Exists(path) ? File.GetLastWriteTimeUtc(path) : DateTime.MinValue;
        }

        // Device only: the last saved file, if any (the editor reads the asset itself).
        public static bool TryLoadDevice(out CameraShotTuneData data)
        {
            data = null;
            if (Application.isEditor || !File.Exists(DevicePath))
            {
                return false;
            }

            try
            {
                return CameraShotTuneData.TryParse(File.ReadAllText(DevicePath), out data);
            }
            catch (IOException)
            {
                return false;
            }
        }
    }
}
#endif
