using UnityEngine;
namespace IslandGame {
 // U1 (phone feedback 2026-11-30): the one Resources bundle of the field feel (shadows, occluder fade, dust, sheath bob).
 // The shaders are referenced here so a player build includes them (they are only created from code).
 [CreateAssetMenu(menuName="Island/Field feel assets")]
 public sealed class FieldFeelAssets:ScriptableObject {
  public const string ResourcePath="FieldFeelAssets";
  public Shader occluderFade,dust;
  // Leaf of the source trees and its translucent twin, swapped in while a tree is faded in front of the hero (OccluderFadeMaterials).
  public Shader leaf,occluderLeaf;
  // Dust colour (road earth); alpha is the puff's peak opacity. DUST2 (user): no dust on grass, so there is no grass colour.
  public Color earthDust=new Color(.97f,.88f,.72f,.72f);
  public static FieldFeelAssets Load()=>Resources.Load<FieldFeelAssets>(ResourcePath);
 }
}
