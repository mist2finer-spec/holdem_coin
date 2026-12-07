using System;
using UnityEngine;

namespace IslandGame {
 // Chapter 1 colour against Pink Glass (color-unify stage 2). Each proposal is one switch on this asset so the chosen one can stay
 // the default. A = monsters drawn as PG's character layer, B = Willowford as the stage layer (+ its thin ink line),
 // C = one light colour and one grade for PG, monsters and buildings. The asset also holds the tuning values and the A assets.
 [CreateAssetMenu(menuName = "Island/Chapter Look Settings")]
 public sealed class ChapterLookSettings : ScriptableObject {
  public const string ResourcePath = "Chapter1Look/ChapterLookSettings";

  [Serializable]
  public sealed class Monster {
   public string name;
   [Tooltip("Mesh copy with welded, smoothed normals (clean shade shapes, unbroken outline).")] public Mesh mesh;
   [Tooltip("Body materials per submesh, then the outline material as one extra slot.")] public Material[] materials;
  }

  [Header("Switches")]
  [Tooltip("A: flat Base, tinted shade, flat ILM G, PG outline.")] public bool monsterRule;
  [Tooltip("B: big faces, blue shade, muted props on Willowford.")] public bool stageRule;
  [Tooltip("B: thin navy ink line around Willowford buildings, props and residents.")] public bool stageInk;
  [Tooltip("C: one key / fill colour on the field lights and the lit side of Willowford (PG and monsters keep their cel colours).")]
  public bool commonLight;

  [Header("A")]
  public Monster[] monsters = new Monster[0];

  [Header("B")]
  [Tooltip("World width of the stage ink in metres.")] public float inkWidth = .012f;
  public Color inkColor = new Color(.13f, .15f, .27f, 1);
  [Tooltip("Saturation taken out of small props (0 keeps them).")] [Range(0, 1)] public float propMute = .3f;
  [Tooltip("Atlas renderers whose largest bounds side is under this (m) count as props.")] public float propHeight = 2.2f;

  [Header("C")]
  [Tooltip("Shared key light: field key light colour and the lit side of the town paint. Near PG's own white light.")]
  public Color keyColor = new Color(1, .95f, .86f, 1);
  public Color fillColor = new Color(.52f, .66f, .88f, 1);
  [Tooltip("Stage saturation x, contrast y under C (1 = unchanged).")] public Vector2 stageGrade = new Vector2(1, 1);

  public static ChapterLookSettings Load() => Resources.Load<ChapterLookSettings>(ResourcePath);

  public Monster Find(string name) {
   foreach (var m in monsters) if (m != null && m.name == name) return m;
   return null;
  }
 }
}
