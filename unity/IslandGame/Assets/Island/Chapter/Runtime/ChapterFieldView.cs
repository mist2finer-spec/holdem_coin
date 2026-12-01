using System.Collections.Generic;
using Newtonsoft.Json.Linq;
using UnityEngine;

namespace IslandGame {
 // Field camera of a chapter tile (user decision 2026-11-30: QuarterView plane movement, the camera's rotation fixed per tile).
 // 1e: the field shots of ChapterCameraShots (tile yaw, fixed zoom, lead toward the hero's facing) replace 1c's boss QuarterView preset.
 public static class ChapterCamera {
  public static void Configure(BattleCameraController rig,string tile,ChapterShot shot){
   if(!rig)return;var p=ChapterCameraShots.Preset(shot,tile);rig.quarter=p;rig.fixedQuarterDistance=p.distance;rig.heroCentricBoss=false;
   rig.quarterLead=ChapterCameraShots.Values(shot).lead;rig.SetViewMode(ViewMode.QuarterView);rig.ResetPose();
  }
  public static Quaternion Rotation(string tile,ChapterShot shot){var p=ChapterCameraShots.Preset(shot,tile);return Quaternion.Euler(p.pitch,p.yaw,0);}
 }

 // Chapter run presentation owned by Battle3DView while the world is a chapter tile (TECH_PLAN 7-2): the tile scenery
 // (instead of the boss arena and the mount-zone stream), the tile camera, the readyTile check and the debug lines.
 public sealed class ChapterFieldView {
  public readonly ChapterMapView Map;public readonly ChapterTileEnvironment Tile;public ChapterDebugLines DebugLines{get;private set;}
  // 1e: the road on the tile scenery (null when the tile has no terrain) and the field shot in use (dev HUD switches it for review).
  public ChapterGroundDressing Ground{get;private set;}public ChapterShot Shot{get;private set;}=ChapterCameraShots.Default;
  // Map collision plan 2: the tile's props hidden / moved off the roads (null when the map has no edits). Shown with the road.
  public ChapterSceneryEdits Edits{get;private set;}
  // U3 (phone feedback #4): the visible walk boundary (more plain props along the walk edge), null when the map or the assets have none.
  public ChapterBoundaryProps Boundary{get;private set;}
  readonly Transform root;BattleCameraController rig;NatureAuthoredEnvironment scenery;bool lightsTurned;
  // U1 (phone feedback #3): one shadow cascade over the field camera's reach while the tile is shown (FieldShadowPolicy).
  FieldShadowRange shadowRange;
  ChapterFieldView(Transform root,JObject map){this.root=root;Map=new ChapterMapView(map);Tile=new ChapterTileEnvironment(Map.Tile);}
  // null when the map is not a chapter tile map (every other mode keeps its path).
  public static ChapterFieldView For(Transform root,JObject map)=>ChapterSnapshotView.IsChapterMap(map)?new ChapterFieldView(root,map):null;
  public NatureAuthoredEnvironment BuildTile(){scenery=Tile.Build(root,Map.TileSource);return scenery;}
  // Called by Battle3DView after the diorama look swapped in its terrain data, so the road is painted on the data actually drawn.
  public void Configure(BattleCameraController rig){
   this.rig=rig;ChapterCamera.Configure(rig,Map.Tile,Shot);TurnLights();shadowRange??=new FieldShadowRange();DebugLines?.FaceCamera(Rotation);
   if(Ground==null)Ground=ChapterGroundDressing.Apply(scenery,Map);
   if(Edits==null&&Map.Edits!=null&&scenery)AttachEdits();
  }
  void AttachEdits(){
   Edits=new ChapterSceneryEdits(Map.Edits,ChapterSceneryEdits.TerrainGround(scenery.Ground));
   foreach(Transform child in scenery.transform)Edits.AddRoot(child);
   scenery.VisualChunkCreated+=Edits.AddRoot;scenery.VisualChunkRemoving+=Edits.RemoveRoot;Edits.SetShown(true);
   var assets=ChapterBoundaryAssets.Load();if(!assets||Map.Edits.Boundary.Count==0)return;
   var centers=new List<Vector3>();scenery.ChunkCenters(centers);
   Boundary=new ChapterBoundaryProps(Map.Edits.Boundary,assets.Find,centers,scenery.ChunkCenterOf,ChapterSceneryEdits.TerrainGround(scenery.Ground));
   foreach(Transform child in scenery.transform)Boundary.AddRoot(child);
   scenery.VisualChunkCreated+=Boundary.AddRoot;scenery.VisualChunkRemoving+=Boundary.RemoveRoot;
  }
  // The review "길" toggle (F7): the painted road, the prop edits and the boundary props together.
  public bool RoadShown=>Ground!=null?Ground.Shown:Edits!=null&&Edits.Shown;
  public void SetRoad(bool on){Ground?.SetShown(on);Edits?.SetShown(on);Boundary?.SetShown(on);}
  public void SetShot(ChapterShot shot){Shot=shot;if(rig)ChapterCamera.Configure(rig,Map.Tile,shot);DebugLines?.FaceCamera(Rotation);}
  Quaternion Rotation=>ChapterCamera.Rotation(Map.Tile,Shot);
  // The battle key / fill lights (Battle3DView, under the same root) turn once with the tile yaw, so shadows keep their screen direction.
  void TurnLights(){
   if(lightsTurned)return;lightsTurned=true;var turn=Quaternion.Euler(0,ChapterCameraShots.LightYawDelta(Map.Tile),0);
   foreach(var light in root.GetComponentsInChildren<Light>())if(light.type==LightType.Directional)light.transform.rotation=turn*light.transform.rotation;
  }
  public bool TileReady(string tile,Vector3 hero)=>Tile.IsReady(tile,hero,MountZoneStream.Current?MountZoneStream.Current.LoadedCount:0);
  // Built on first use (the pack ids come from the run snapshot); kept until the world is cleared.
  public ChapterDebugLines EnsureDebugLines(JObject state){
   if(DebugLines!=null)return DebugLines;
   var ids=new List<string>();var packs=ChapterSnapshotView.RoutePacks(state);if(packs!=null)foreach(var p in packs.Properties())ids.Add(p.Name);
   DebugLines=new ChapterDebugLines(root,Map,ids);DebugLines.FaceCamera(Rotation);return DebugLines;
  }
  public void Dispose(){
   DebugLines?.Dispose();DebugLines=null;Ground?.Dispose();Ground=null;shadowRange?.Dispose();shadowRange=null;
   if(Edits!=null){if(scenery){scenery.VisualChunkCreated-=Edits.AddRoot;scenery.VisualChunkRemoving-=Edits.RemoveRoot;}Edits.Dispose();Edits=null;}
   if(Boundary!=null){
    if(scenery){scenery.VisualChunkCreated-=Boundary.AddRoot;scenery.VisualChunkRemoving-=Boundary.RemoveRoot;}Boundary.Dispose();Boundary=null;
   }
  }
 }
}
