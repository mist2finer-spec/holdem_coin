using UnityEngine;
using UnityEngine.Rendering;
namespace IslandGame {
 [CreateAssetMenu(menuName="Island/Battle diorama settings")]
 public sealed class BattleDioramaSettings:ScriptableObject {
  public Material hero,boss,lit,cutout,normal,transparent,terrain;
  public TerrainData groundPalette;public VolumeProfile volume;
  public Color keyColor=new Color(1,.87f,.69f),fillColor=new Color(.48f,.65f,.87f);
  // Ambient (shade) colours: rocks and props in a real shadow keep only this light, so a blue sky turned them navy (phone feedback
  // 2026-11-30, "too blue"). Kept a cool gray (blue/red <= MaxShadeBlueRatio); grass and the characters' cel shade barely move.
  public const float MaxShadeBlueRatio=1.2f;
  public Color sky=new Color(.37f,.40f,.43f),equator=new Color(.26f,.28f,.30f),ground=new Color(.17f,.14f,.13f),farColor=new Color(.23f,.36f,.39f);
  public float keyIntensity=1.12f,fillIntensity=.12f,fogStart=30,fogEnd=85;
 }
}
