#if UNITY_EDITOR || ISLAND_CAMERA_SHOT_SPIKE
using System;
using System.Collections.Generic;
using UnityEngine;

namespace IslandGame
{
    // Camera shot tuner: the IMGUI panel (Korean labels and numbers; the bundled Korean font, IslandFonts) and its keys.
    // Laid out on a 1080 x 2160 portrait reference, scaled to the screen: controls on the bottom (over the touch HUD, clear of
    // the hero), a text box (compare lines, saved values, key help) on the top left under the zone header.
    public sealed class CameraShotTunerPanel : IDisposable
    {
        const float ReferenceWidth = 1080;
        const float ReferenceHeight = 2160;
        const float Left = 16;
        const float InfoTop = 205;
        const float Width = 1048;
        const float Row = 60;
        const float Gap = 6;
        const float PanelHeight = Row * 11.1f + Gap * 2;
        const float HintRow = Row * .7f;
        public const string SaveHint = "값 저장은 이 패널의 [저장](F11) — Unity 메뉴 저장 아님";
        const int FontSize = 26;

        // Keyboard map (also printed on the panel). Each pair: minus key, plus key.
        public static string[] KeyHelp()
        {
            return new[]
            {
                "키보드: 위아래 각도 G-/T+ · 좌우 각도 F-/H+ · 화각 [-/]+",
                "거리 R-(가깝게)/Y+(멀게) · 높이 L-/O+ · 전환 시간 ,-/.+",
                "피벗 좌우 U-/I+ (+ = 보는 점이 오른쪽, 캐릭터는 왼쪽으로) · 피벗 앞뒤 B-/N+ (+ = 보는 점이 캐릭터 너머)",
                "숏 F1 사이드 · F2 앞 대각 · F3 뒤 대각 · F4 높은 쿼터 · M 쿼터 반전 · F5 자동",
                "몹 7 앞 · 8 뒤 · 맵 9 학교 · 0 1구역 · P 사이드 덮어쓰기",
                "F9 처음 값 · F10 비교 · F11 저장 (Ctrl+S도 이 저장) · Tab 접기/펴기",
                "Unity의 File > Save는 Play 중 숏 값을 저장하지 않음: 이 패널의 [저장]만 asset에 씀",
                "마우스: 오른쪽 드래그 각도 · 휠 거리 · Shift+휠 화각 · 가운데 드래그 위아래 높이·좌우 피벗 좌우 · Shift+가운데 위아래 피벗 앞뒤",
                "(왼쪽 Shift는 게임의 슬라이드도 누름 → 오른쪽 Shift 권장)",
            };
        }

        readonly CameraShotTuner tuner;
        readonly List<string> lines = new List<string>();
        readonly List<string> changes = new List<string>();
        readonly string[] keyHelp = KeyHelp();
        Font font;
        Texture2D shade;
        GUIStyle label;
        GUIStyle small;
        GUIStyle good;
        GUIStyle bad;
        GUIStyle button;
        GUIStyle slider;
        GUIStyle thumb;
        Rect screenRect;
        Rect infoRect;
        bool showKeys;

        public CameraShotTunerPanel(CameraShotTuner owner)
        {
            tuner = owner;
        }

        public bool Visible { get; set; } = true;

        public bool Contains(Vector2 mouseScreen)
        {
            var gui = new Vector2(mouseScreen.x, Screen.height - mouseScreen.y);
            return screenRect.Contains(gui) || infoRect.Contains(gui);
        }

        public void ReadKeys(float dt)
        {
            if (Input.GetKeyDown(KeyCode.Tab))
            {
                Visible = !Visible;
            }

            for (int i = 0; i < 4; i++)
            {
                if (Input.GetKeyDown(KeyCode.F1 + i))
                {
                    tuner.SelectShot((ZoneShotKind)i);
                }
            }

            Press(KeyCode.M, () => tuner.SelectShot(ZoneShotKind.QuarterMirrored));
            Press(KeyCode.F5, tuner.FollowWaves);
            Press(KeyCode.Alpha7, () => tuner.RequestWave(WaveApproach.Front));
            Press(KeyCode.Alpha8, () => tuner.RequestWave(WaveApproach.Behind));
            Press(KeyCode.Alpha9, tuner.GoSchool);
            Press(KeyCode.Alpha0, tuner.GoZoneOne);
            Press(KeyCode.P, () => tuner.SetSideOverride(!tuner.Edit.overrideSide));
            Press(KeyCode.F9, tuner.ResetToInitial);
            Press(KeyCode.F10, tuner.ToggleCompare);
            Press(KeyCode.F11, tuner.Save);
            // Ctrl+S (Cmd+S): the editor's own scene save does nothing in Play; here it is the tuner's save
            // (CameraShotTunerLauncher also binds it while the tuner plays, for when the editor takes the key).
            bool action = Input.GetKey(KeyCode.LeftControl) || Input.GetKey(KeyCode.RightControl)
                || Input.GetKey(KeyCode.LeftCommand) || Input.GetKey(KeyCode.RightCommand);
            if (action && Input.GetKeyDown(KeyCode.S))
            {
                tuner.Save();
            }

            Hold(TuneField.Pitch, KeyCode.G, KeyCode.T, dt);
            Hold(TuneField.Yaw, KeyCode.F, KeyCode.H, dt);
            Hold(TuneField.Fov, KeyCode.LeftBracket, KeyCode.RightBracket, dt);
            Hold(TuneField.Distance, KeyCode.R, KeyCode.Y, dt);
            Hold(TuneField.Height, KeyCode.L, KeyCode.O, dt);
            Hold(TuneField.PivotSide, KeyCode.U, KeyCode.I, dt);
            Hold(TuneField.PivotDepth, KeyCode.B, KeyCode.N, dt);
            Hold(TuneField.Blend, KeyCode.Comma, KeyCode.Period, dt);
        }

        static void Press(KeyCode key, Action action)
        {
            if (Input.GetKeyDown(key))
            {
                action();
            }
        }

        void Hold(TuneField field, KeyCode minus, KeyCode plus, float dt)
        {
            int axis = CameraShotTuneRules.Axis(Input.GetKey(minus), Input.GetKey(plus));
            if (axis != 0)
            {
                tuner.ChangeValue(field, CameraShotTuneRules.StepKey(field, tuner.ShownValue(field), axis, dt, tuner.Limits));
            }
        }

        public void Draw()
        {
            EnsureStyles();
            float scale = Mathf.Min(Screen.width / ReferenceWidth, Screen.height / ReferenceHeight);
            var matrix = GUI.matrix;
            GUI.matrix = Matrix4x4.Scale(new Vector3(scale, scale, 1));
            try
            {
                // Bottom of the scaled screen (taller than 2160 on a narrow phone): the panel sits on it.
                float bottom = Screen.height / scale - Gap;
                float top = Visible ? DrawPanel(bottom) : DrawFolded(bottom);
                screenRect = new Rect(Left * scale, top * scale, Width * scale, (bottom - top) * scale);
                var box = Visible ? DrawInfo() : Rect.zero;
                infoRect = new Rect(box.x * scale, box.y * scale, box.width * scale, box.height * scale);
            }
            finally
            {
                GUI.matrix = matrix;
            }
        }

        float DrawFolded(float bottom)
        {
            float top = bottom - Row;
            if (GUI.Button(new Rect(Left, top, 300, Row), "조정판 펴기 (Tab)", button))
            {
                Visible = true;
            }

            return top;
        }

        // The controls, on the bottom of the screen (over the touch HUD: AUTO fights meanwhile), clear of the hero.
        float DrawPanel(float bottom)
        {
            float top = bottom - PanelHeight;
            GUI.DrawTexture(new Rect(Left, top, Width, PanelHeight), shade);
            float x = Left + 10;
            float w = Width - 20;
            float half = (w - 10) / 2;
            float y = top + Gap;
            GUI.Label(new Rect(x, y, tuner.HasBackupOffer ? w - 370 : w, HintRow), SaveHint, small);
            if (tuner.HasBackupOffer && GUI.Button(new Rect(x + w - 360, y, 360, HintRow - 4), "이전 미저장 값 불러오기", button))
            {
                tuner.LoadBackup();
            }

            y += HintRow;
            var spike = tuner.Spike;
            string screen = spike && spike.Applied ? CameraShotTuneRules.ShotName(spike.ActiveShot) + (spike.Manual < 0 ? " (자동)" : " (고정)") : "-";
            GUI.Label(new Rect(x, y, w - 370, Row), "숏 조정판 · " + tuner.MapName() + " · 화면 " + screen, label);
            if (GUI.Button(new Rect(x + w - 360, y, 200, Row - 6), showKeys ? "키 안내 숨김" : "키 안내", button))
            {
                showKeys = !showKeys;
            }

            if (GUI.Button(new Rect(x + w - 150, y, 150, Row - 6), "접기", button))
            {
                Visible = false;
            }

            y += Row;
            Buttons(x, y, half, "맵", new[] { "학교", "1구역" }, -1, i =>
            {
                if (i == 0)
                {
                    tuner.GoSchool();
                }
                else
                {
                    tuner.GoZoneOne();
                }
            });
            y = Buttons(x + half + 10, y, half, "몹", new[] { "앞에서 오는 몹", "뒤에서 오는 몹" }, -1,
                i => tuner.RequestWave(i == 0 ? WaveApproach.Front : WaveApproach.Behind));
            y = Buttons(x, y, w, "숏", new[] { "사이드", "앞 대각", "뒤 대각", "높은 쿼터", "쿼터 반전", "자동(웨이브)" }, (int)tuner.Selected, i =>
            {
                if (i <= (int)ZoneShotKind.QuarterMirrored)
                {
                    tuner.SelectShot((ZoneShotKind)i);
                }
                else
                {
                    tuner.FollowWaves();
                }
            });
            GUI.Label(new Rect(x, y, half, Row), "고치는 숏: " + CameraShotTuneRules.ShotName(tuner.Selected) + SideNote() + ScreenNote(spike), small);
            if (GUI.Button(new Rect(x + half + 10, y, half, Row - 6), "사이드 덮어쓰기: " + (tuner.Edit.overrideSide ? "켬" : "끔"), button))
            {
                tuner.SetSideOverride(!tuner.Edit.overrideSide);
            }

            y += Row;
            for (var f = TuneField.Pitch; f <= TuneField.Blend; f += 2)
            {
                Slider(x, y, half, f);
                y = Slider(x + half + 10, y, half, f + 1);
            }

            y = Buttons(x, y, w, "", new[] { "처음 값", tuner.Comparing ? "비교 끄기" : "저장 전 값과 비교", "저장" }, -1, i =>
            {
                if (i == 0)
                {
                    tuner.ResetToInitial();
                }
                else if (i == 1)
                {
                    tuner.ToggleCompare();
                }
                else
                {
                    tuner.Save();
                }
            });
            changes.Clear();
            int count = tuner.Edit.ListChanges(tuner.Saved, changes);
            string where = CameraShotTunerStore.WritesAsset ? "ZoneCombatShots.asset" : "기기 파일";
            string line = CameraShotTunerStore.SaveLine(count, tuner.SavedAt, out bool ok);
            GUI.Label(new Rect(x, y, w, Row * .7f), line + " · 저장 위치: " + where, ok ? good : bad);
            GUI.Label(new Rect(x, y + Row * .7f, w, Row * .7f), tuner.Status, small);
            return top;
        }

        // The mirrored quarter is the high quarter seen from the other end: one set of values. A shot that is not the one
        // on screen is said so (auto may show another shot than the one the sliders tune).
        string ScreenNote(ZoneCombatCameraSpike spike)
        {
            string note = tuner.Selected == ZoneShotKind.QuarterMirrored ? " · 높은 쿼터와 같이 바뀜" : "";
            if (spike && spike.Applied && CameraShotTuneRules.StoredShot(spike.ActiveShot) != CameraShotTuneRules.StoredShot(tuner.Selected))
            {
                note += " · 화면 숏과 다름";
            }

            return note;
        }

        string SideNote()
        {
            if (tuner.Selected != ZoneShotKind.Side)
            {
                return "";
            }

            return tuner.Edit.overrideSide ? " (덮어쓰기 값)" : " (리그 값)";
        }

        float Buttons(float x, float y, float w, string title, string[] names, int selected, Action<int> pressed)
        {
            float titleWidth = string.IsNullOrEmpty(title) ? 0 : 60;
            if (titleWidth > 0)
            {
                GUI.Label(new Rect(x, y, titleWidth, Row), title, label);
            }

            float each = (w - titleWidth) / names.Length;
            for (int i = 0; i < names.Length; i++)
            {
                string text = i == selected ? "● " + names[i] : names[i];
                if (GUI.Button(new Rect(x + titleWidth + i * each, y, each - 4, Row - 6), text, button))
                {
                    pressed(i);
                }
            }

            return y + Row;
        }

        float Slider(float x, float y, float w, TuneField field)
        {
            var range = tuner.Limits.RangeOf(field);
            float value = tuner.ShownValue(field);
            GUI.Label(new Rect(x, y, 140, Row), CameraShotTuneRules.FieldName(field), label);
            float moved = GUI.HorizontalSlider(new Rect(x + 140, y + Row * .3f, w - 230, Row * .5f), value, range.x, range.y, slider, thumb);
            GUI.Label(new Rect(x + w - 85, y, 85, Row), CameraShotTuneRules.Format(field, value), label);
            if (Mathf.Abs(moved - value) > 1e-4f)
            {
                tuner.ChangeValue(field, moved);
            }

            return y + Row;
        }

        // Text box on the top left (under the zone header): compare lines, the values saved on a device, the key help.
        Rect DrawInfo()
        {
            lines.Clear();
            if (tuner.Comparing)
            {
                lines.Add("저장 전 값과 다른 것:");
                lines.AddRange(changes);
            }

            if (tuner.SavedLines.Count > 0)
            {
                lines.Add(CameraShotTunerStore.WritesAsset ? "저장한 값:" : "저장한 값 (" + CameraShotTunerStore.DevicePath + "):");
                for (int i = 0; i < tuner.SavedLines.Count; i++)
                {
                    lines.Add(tuner.SavedLines[i]);
                }
            }

            if (showKeys)
            {
                lines.AddRange(keyHelp);
            }

            if (lines.Count == 0)
            {
                return Rect.zero;
            }

            float w = Width - 20;
            float height = 12;
            for (int i = 0; i < lines.Count; i++)
            {
                height += small.CalcHeight(new GUIContent(lines[i]), w);
            }

            var box = new Rect(Left, InfoTop, Width, height);
            GUI.DrawTexture(box, shade);
            float y = InfoTop + 6;
            for (int i = 0; i < lines.Count; i++)
            {
                float h = small.CalcHeight(new GUIContent(lines[i]), w);
                GUI.Label(new Rect(Left + 10, y, w, h), lines[i], small);
                y += h;
            }

            return box;
        }

        void EnsureStyles()
        {
            if (label != null)
            {
                return;
            }

            font = IslandFonts.CreateGuiFont();
            shade = new Texture2D(1, 1) { hideFlags = HideFlags.DontSave };
            shade.SetPixel(0, 0, new Color(0, 0, 0, .78f));
            shade.Apply();
            label = new GUIStyle(GUI.skin.label) { font = font, fontSize = FontSize, alignment = TextAnchor.MiddleLeft };
            label.normal.textColor = Color.white;
            small = new GUIStyle(label) { fontSize = FontSize - 4, wordWrap = true, alignment = TextAnchor.UpperLeft };
            small.normal.textColor = new Color(1, .93f, .6f);
            good = new GUIStyle(label) { fontSize = FontSize - 2, fontStyle = FontStyle.Bold };
            good.normal.textColor = new Color(.45f, 1, .45f);
            bad = new GUIStyle(good);
            bad.normal.textColor = new Color(1, .35f, .3f);
            button = new GUIStyle(GUI.skin.button) { font = font, fontSize = FontSize - 2, wordWrap = true };
            slider = new GUIStyle(GUI.skin.horizontalSlider) { fixedHeight = 18 };
            thumb = new GUIStyle(GUI.skin.horizontalSliderThumb) { fixedHeight = 40, fixedWidth = 34 };
        }

        public void Dispose()
        {
            IslandFonts.ReleaseGuiFont(font);
            if (shade)
            {
                UnityEngine.Object.Destroy(shade);
            }
        }
    }
}
#endif
