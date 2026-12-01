using System.Collections.Generic;
using Newtonsoft.Json.Linq;
using UnityEngine;

namespace IslandGame {
 // The chapter tile map (kernel map of island-chapter-v1, sent once per tile) read once into world-space values.
 // Kernel cm -> Unity m: x / 100, elevation / 100, z = (y - laneY) / 100 (same as NativeBattle's hero depth).
 public sealed class ChapterMapView {
  // margin (m): walk width past halfWidth (map collision plan 2). minX / minZ: the margin only where world x / z is at least this.
  public struct Corridor{public string region;public Vector3[] points;public float halfWidth;public Vector3[] clearings;public float[] clearingHalfWidths;
   public float margin,minX,minZ;}
  public struct Marker{public string id;public Vector3 position;}
  // kind: fork | region | tile | boss. radius in m.
  public struct Gate{public string region,kind,marker,to;public Vector3 position;public float radius;}
  // A kernel obstacle (m). height < 0 = none given (a source trunk).
  public struct Obstacle{public Vector3 position;public float radius,height;}
  // A circle with no walk margin (the fork cut, inclusive).
  public struct Cut{public Vector3 position;public float radius;}
  public readonly string Tile,TileSource;public readonly float LaneY;
  public readonly List<Corridor> Corridors=new List<Corridor>();
  public readonly List<Marker> Markers=new List<Marker>();
  public readonly List<Gate> Gates=new List<Gate>();
  public readonly List<Obstacle> Obstacles=new List<Obstacle>();
  public readonly List<Cut> MarginCuts=new List<Cut>();
  // The tile's scenery edits (hide / move / ground decor / gates / boundary placements), null when the map has none.
  public readonly ChapterSceneryEditData Edits;
  readonly JObject map;
  public ChapterMapView(JObject map){
   this.map=map;Tile=(string)map?["chapterTile"];TileSource=(string)map?["tileSource"];LaneY=NativeCombatPresentation.N(map?["laneY"],5000);
   foreach(var c in map?["corridors"] as JArray??new JArray())Corridors.Add(ReadCorridor(c));
   foreach(var m in map?["markers"] as JArray??new JArray())Markers.Add(new Marker{id=(string)m["id"],position=World(m)});
   foreach(var g in map?["regionGates"] as JArray??new JArray())Gates.Add(new Gate{region=(string)g["region"],kind=(string)g["kind"],marker=(string)g["marker"],
    to=(string)g["to"],position=World(g),radius=NativeCombatPresentation.N(g["radius"])/100});
   foreach(var o in map?["obstacles"] as JArray??new JArray())Obstacles.Add(new Obstacle{position=World(o),radius=NativeCombatPresentation.N(o["radius"])/100,
    height=o["height"]!=null?NativeCombatPresentation.N(o["height"])/100:-1});
   foreach(var k in map?["marginCuts"] as JArray??new JArray())MarginCuts.Add(new Cut{position=World(k),radius=NativeCombatPresentation.N(k["radius"])/100});
   if(map?["dressing"] is JObject dressing)Edits=ReadEdits(dressing);
  }
  Corridor ReadCorridor(JToken c){
   var pts=c["points"] as JArray??new JArray();var cl=c["clearings"] as JArray??new JArray();
   var corridor=new Corridor{region=(string)c["region"],halfWidth=NativeCombatPresentation.N(c["halfWidth"])/100,points=new Vector3[pts.Count],
    clearings=new Vector3[cl.Count],clearingHalfWidths=new float[cl.Count],margin=NativeCombatPresentation.N(c["margin"])/100,
    minX=float.NegativeInfinity,minZ=float.NegativeInfinity};
   for(int i=0;i<pts.Count;i++)corridor.points[i]=World(pts[i]);
   for(int i=0;i<cl.Count;i++){corridor.clearings[i]=World(cl[i]);corridor.clearingHalfWidths[i]=NativeCombatPresentation.N(cl[i]["halfWidth"])/100;}
   foreach(var k in c["marginClip"] as JArray??new JArray()){float min=NativeCombatPresentation.N(k["min"]);
    if((string)k["axis"]=="x")corridor.minX=min/100;else corridor.minZ=(min-LaneY)/100;}
   return corridor;
  }
  // Kernel dressing (cm points under "at" / "to" / "a" / "b") -> world.
  ChapterSceneryEditData ReadEdits(JObject d){
   var e=new ChapterSceneryEditData();
   foreach(var p in d["hide"] as JArray??new JArray())e.Hide.Add(Piece(p));
   foreach(var p in d["move"] as JArray??new JArray())e.Moves.Add(new ChapterSceneryEditData.Move{piece=Piece(p),to=World(p["to"]),yaw=NativeCombatPresentation.N(p["yaw"])});
   foreach(var p in d["groundDecor"] as JArray??new JArray())e.GroundDecor.Add(new ChapterSceneryEditData.Decor{kind=(string)p["kind"],at=World(p["at"]),
    tolerance=NativeCombatPresentation.N(p["tolerance"])/100});
   foreach(var p in d["boundary"] as JArray??new JArray())e.Boundary.Add(new ChapterSceneryEditData.Placement{id=(string)p["id"],source=(string)p["source"],
    at=World(p["at"]),yaw=NativeCombatPresentation.N(p["yaw"]),scale=NativeCombatPresentation.N(p["scale"],1)});
   foreach(var g in d["gates"] as JArray??new JArray()){var posts=new List<Vector3>();foreach(var p in g["posts"] as JArray??new JArray())posts.Add(World(p["at"]));
    e.Gates.Add(new ChapterSceneryEditData.Gate{region=(string)g["at"],a=World(g["a"]),b=World(g["b"]),posts=posts.ToArray()});}
   return e;
  }
  ChapterSceneryEditData.Piece Piece(JToken p)=>new ChapterSceneryEditData.Piece{id=(string)p["id"],kind=(string)p["kind"],name=(string)p["name"],at=World(p["at"])};
  // Kernel point -> world. A point without elevation takes the tile ground (the kernel's terrain table).
  public Vector3 World(JToken p){
   float x=NativeCombatPresentation.N(p["x"]),z=(NativeCombatPresentation.N(p["y"])-LaneY)/100;
   float e=p["elevation"]!=null?NativeCombatPresentation.N(p["elevation"]):NativeCombatPresentation.UnityGroundHeight(map,x,z);
   return new Vector3(x/100,e/100,z);
  }
  // Ground height (m) at a world x/z: the same terrain table the kernel walks on.
  public float Ground(float x,float z)=>NativeCombatPresentation.UnityGroundHeight(map,x*100,z)/100;
  public bool TryMarker(string id,out Vector3 position){foreach(var m in Markers)if(m.id==id){position=m.position;return true;}position=default;return false;}
 }
}
