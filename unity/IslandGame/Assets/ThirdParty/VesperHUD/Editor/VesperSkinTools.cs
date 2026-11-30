using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;

namespace Vesper.UI.Editor
{
    public static class VesperSkinTools
    {
        private const string Command = "Tools/Vesper HUD/Apply Skin to Selected UI";
        private const string MapGuid = "5e03400946165a899587ec8f04fcee1a";
        private static readonly string[] SpriteProperties = {
            "m_Sprite", "m_Texture", "artwork", "m_SpriteState.m_HighlightedSprite",
            "m_SpriteState.m_PressedSprite", "m_SpriteState.m_SelectedSprite", "m_SpriteState.m_DisabledSprite"
        };

        [MenuItem(Command, true)]
        private static bool CanApply() =>
            !EditorApplication.isPlaying && Selection.GetFiltered<GameObject>(SelectionMode.TopLevel | SelectionMode.Editable).Length > 0;

        [MenuItem(Command)]
        private static void Apply()
        {
            var text = AssetDatabase.LoadAssetAtPath<TextAsset>(AssetDatabase.GUIDToAssetPath(MapGuid));
            if (!text) { Debug.LogError("Vesper HUD sprite map missing."); return; }
            var map = new Dictionary<string, string>();
            foreach (string row in text.text.Split(new[] { '\n' }, StringSplitOptions.RemoveEmptyEntries))
            {
                string[] fields = row.Trim().Split('\t');
                if (fields.Length == 2) map[fields[0]] = fields[1];
            }

            Undo.IncrementCurrentGroup();
            int group = Undo.GetCurrentGroup();
            Undo.SetCurrentGroupName("Apply Vesper HUD skin");
            int changed = 0;
            foreach (var root in Selection.GetFiltered<GameObject>(SelectionMode.TopLevel | SelectionMode.Editable))
            {
                if (EditorUtility.IsPersistent(root)) continue;
                foreach (var comp in root.GetComponentsInChildren<Component>(true))
                {
                    if (comp == null) continue;
                    if (comp is Graphic || comp is Selectable || comp is SpriteRenderer)
                        changed += SwapArt(comp, map);
                    if (comp is Text label && Recolor(label)) changed++;
                }
            }
            Undo.CollapseUndoOperations(group);
            Debug.Log($"Vesper HUD: updated {changed} image references and text colors.");
        }

        private static int SwapArt(Component comp, Dictionary<string, string> map)
        {
            var data = new SerializedObject(comp);
            int count = 0;
            foreach (var property in SpriteProperties)
            {
                var field = data.FindProperty(property);
                if (field == null || field.propertyType != SerializedPropertyType.ObjectReference) continue;
                var old = field.objectReferenceValue;
                if (!(old is Sprite) && !(old is Texture2D)) continue;
                string key = AssetDatabase.AssetPathToGUID(AssetDatabase.GetAssetPath(old));
                if (!map.TryGetValue(key, out var next) && !map.TryGetValue("flat/" + old.name, out next)) continue;
                string path = AssetDatabase.GUIDToAssetPath(next);
                UnityEngine.Object replacement = old is Sprite
                    ? (UnityEngine.Object)AssetDatabase.LoadAssetAtPath<Sprite>(path)
                    : AssetDatabase.LoadAssetAtPath<Texture2D>(path);
                if (replacement == null || replacement == old) continue;
                field.objectReferenceValue = replacement;
                count++;
            }
            if (count > 0) data.ApplyModifiedProperties();
            return count;
        }

        private static bool Recolor(Text label)
        {
            Color32 color = label.color;
            int rgb = (color.r << 16) | (color.g << 8) | color.b;
            int replacement;
            switch (rgb)
            {
                case 0xFFF5DF: replacement = 0xEEE8E3; break;
                case 0xEFEAD9: replacement = 0xD6CDD1; break;
                case 0xF9DB91: replacement = 0xD2BBB5; break;
                default: return false;
            }
            Undo.RecordObject(label, "Apply Vesper HUD text color");
            label.color = new Color32((byte)(replacement >> 16), (byte)(replacement >> 8), (byte)replacement, color.a);
            PrefabUtility.RecordPrefabInstancePropertyModifications(label);
            EditorUtility.SetDirty(label);
            return true;
        }
    }
}
