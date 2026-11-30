using UnityEngine;

namespace IslandGame {
 // The scenery of one chapter tile (TECH_PLAN 7-1, step 1). Tile source "nature-central-v1" = the central Polytope terrain
 // (NatureAuthoredMap prefab via NatureAuthoredEnvironment): A v2 uses its origin and terrain, so the kernel's terrain table and
 // the drawn ground agree. B / C tiles (additive scenes, MountZoneStream with string keys) come in step 2.
 public sealed class ChapterTileEnvironment {
  public const string NatureCentral="nature-central-v1";
  public readonly string Tile;public NatureAuthoredEnvironment Authored{get;private set;}
  public ChapterTileEnvironment(string tile){Tile=tile;}
  public static bool Supports(string source)=>source==NatureCentral;
  // Builds the scenery under root. The returned environment is owned by Battle3DView (it ticks and destroys it as before).
  public NatureAuthoredEnvironment Build(Transform root,string source){
   if(!Supports(source)){Debug.LogWarning("Chapter tile "+Tile+": no scenery for source "+source);return null;}
   var scenery=new GameObject("Chapter tile "+Tile+" · "+source);scenery.transform.SetParent(root,false);
   Authored=scenery.AddComponent<NatureAuthoredEnvironment>();Authored.Initialize();return Authored;
  }
  // The kernel waits in its loading phase until Unity reports readyTile: the tile's chunks within 38 m of the hero exist
  // (NatureAuthoredEnvironment.IsReadyNear) and no
  // mount-zone scene from an earlier run is still loaded.
  public bool IsReady(string tile,Vector3 hero,int loadedZoneScenes)=>tile==Tile&&Authored&&Authored.IsReadyNear(hero)&&loadedZoneScenes==0;
 }
}
