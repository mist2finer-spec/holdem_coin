using UnityEngine;

namespace IslandGame {
 // The scenery of one chapter tile (TECH_PLAN 7-1, step 1). Tile source "nature-central-v1" = the central Polytope terrain
 // (NatureAuthoredMap prefab via NatureAuthoredEnvironment): A v2 uses its origin and terrain, so the kernel's terrain table and
 // the drawn ground agree. B and C build their ground from the kernel corridors. The shelter loads the Willowford layout.
 public sealed class ChapterTileEnvironment {
  public const string NatureCentral="nature-central-v1", Meadow="chapter-meadow-v1", Willowford="willowford-v1";
  GameObject localTile;
  ChapterMeadow meadow;
  Transform villageParent;
  ResourceRequest villageRequest;
  Camera villageCamera;
  BattleDioramaLook villageLook;
  WillowfordDaylight daylight;
  float villageStarted;
  public bool VillageLoadFailed{get;private set;}
  public readonly string Tile;public NatureAuthoredEnvironment Authored{get;private set;}
  public ChapterTileEnvironment(string tile){Tile=tile;}
  public static bool Supports(string source)=>source==NatureCentral||source==Meadow||source==Willowford;
  // Builds the scenery under root. The returned environment is owned by Battle3DView (it ticks and destroys it as before).
  public NatureAuthoredEnvironment Build(Transform root,string source){
   if(!Supports(source)){Debug.LogWarning("Chapter tile "+Tile+": no scenery for source "+source);return null;}
   if(source!=NatureCentral)return null;
   var scenery=new GameObject("Chapter tile "+Tile+" · "+source);scenery.transform.SetParent(root,false);
   Authored=scenery.AddComponent<NatureAuthoredEnvironment>();Authored.Initialize();return Authored;
  }
  // The diorama applies its authored terrain to A during initialization. Later tiles create their own ground afterwards.
  public void BuildLocal(Transform root,ChapterMapView map,Camera camera,BattleDioramaLook look){
   if(localTile||map.TileSource==NatureCentral)return;
   if(map.TileSource==Meadow){
    localTile=new GameObject("Chapter "+map.Tile+" · meadow");
    localTile.transform.SetParent(root,false);
    meadow=localTile.AddComponent<ChapterMeadow>();meadow.Build(map,camera);
    if(look)look.ApplyBranch(localTile.transform);
   }else if(map.TileSource==Willowford&&!villageParent){
    villageParent=root;
    villageCamera=camera;villageLook=look;
    LoadVillage();
   }
  }
  public void LoadVillage(){
   if(!villageParent||localTile||villageRequest!=null)return;
   VillageLoadFailed=false;
   villageStarted=Time.realtimeSinceStartup;
   Debug.Log("[ChapterTown] South gate reached, loading Willowford");
   villageRequest=Resources.LoadAsync<GameObject>("Willowford/Willowford");
   villageRequest.completed+=VillageLoaded;
  }
  void VillageLoaded(AsyncOperation operation){
   if(operation!=villageRequest)return;
   villageRequest.completed-=VillageLoaded;
   var layout=villageRequest.asset as GameObject;
   villageRequest=null;
   if(!villageParent)return;
   if(!layout){VillageLoadFailed=true;Debug.LogError("버드나루 마을 배치를 읽을 수 없습니다.");return;}

   var town=Object.Instantiate(layout,villageParent,false);
   town.name="별가림쉼터 · 버드나루";
   // Convert the GLB orientation to the placement JSON's (Blender X, Z, Y) frame.
   town.transform.localRotation=Quaternion.Euler(0,180,0);
   foreach(var child in town.GetComponentsInChildren<Transform>(true))child.gameObject.layer=ChapterBoundaryProps.SceneryLayer;
   var renderers=town.GetComponentsInChildren<MeshRenderer>();
   foreach(var renderer in renderers){
    var size=renderer.bounds.size;
    if(size.y>1.35f&&size.x<20f&&size.z<20f&&!renderer.GetComponent<BattleOccluder>())renderer.gameObject.AddComponent<BattleOccluder>();
   }
   localTile=town;
   daylight=town.AddComponent<WillowfordDaylight>();
   daylight.Initialize(villageCamera,villageLook,renderers);
   Debug.Log($"[ChapterTown] Willowford ready in {Time.realtimeSinceStartup-villageStarted:F2}s, {renderers.Length} renderers");
  }
  public void Follow(Transform hero){if(meadow&&meadow.Grass&&meadow.Grass.hero!=hero)meadow.Grass.hero=hero;}
  public void Dispose(){
   if(villageRequest!=null)villageRequest.completed-=VillageLoaded;
   villageRequest=null;villageParent=null;VillageLoadFailed=false;
   if(daylight)daylight.SetDaylight(false);
   daylight=null;villageCamera=null;villageLook=null;
   if(localTile)Object.Destroy(localTile);localTile=null;meadow=null;
  }
  // The kernel waits in its loading phase until Unity reports readyTile: the tile's chunks within 38 m of the hero exist
  // (NatureAuthoredEnvironment.IsReadyNear) and no
  // mount-zone scene from an earlier run is still loaded.
  public bool IsReady(string tile,Vector3 hero,int loadedZoneScenes)=>tile==Tile&&loadedZoneScenes==0&&(localTile||(Authored&&Authored.IsReadyNear(hero)));
 }
}
