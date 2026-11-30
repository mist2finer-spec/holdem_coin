using System.Collections.Generic;
using Newtonsoft.Json.Linq;
using UnityEngine;

namespace IslandGame {
 // The chapter tile map (kernel map of island-chapter-v1, sent once per tile) read once into world-space values.
 // Kernel cm -> Unity m: x / 100, elevation / 100, z = (y - laneY) / 100 (same as NativeBattle's hero depth).
 public sealed class ChapterMapView {
  public struct Corridor{public string region;public Vector3[] points;public float halfWidth;public Vector3[] clearings;public float[] clearingHalfWidths;}
  public struct Marker{public string id;public Vector3 position;}
  // kind: fork | region | tile | boss. radius in m.
  public struct Gate{public string region,kind,marker,to;public Vector3 position;public float radius;}
  public readonly string Tile,TileSource;public readonly float LaneY;
  public readonly List<Corridor> Corridors=new List<Corridor>();
  public readonly List<Marker> Markers=new List<Marker>();
  public readonly List<Gate> Gates=new List<Gate>();
  readonly JObject map;
  public ChapterMapView(JObject map){
   this.map=map;Tile=(string)map?["chapterTile"];TileSource=(string)map?["tileSource"];LaneY=NativeCombatPresentation.N(map?["laneY"],5000);
   foreach(var c in map?["corridors"] as JArray??new JArray())Corridors.Add(ReadCorridor(c));
   foreach(var m in map?["markers"] as JArray??new JArray())Markers.Add(new Marker{id=(string)m["id"],position=World(m)});
   foreach(var g in map?["regionGates"] as JArray??new JArray())Gates.Add(new Gate{region=(string)g["region"],kind=(string)g["kind"],marker=(string)g["marker"],
    to=(string)g["to"],position=World(g),radius=NativeCombatPresentation.N(g["radius"])/100});
  }
  Corridor ReadCorridor(JToken c){
   var pts=c["points"] as JArray??new JArray();var cl=c["clearings"] as JArray??new JArray();
   var corridor=new Corridor{region=(string)c["region"],halfWidth=NativeCombatPresentation.N(c["halfWidth"])/100,points=new Vector3[pts.Count],
    clearings=new Vector3[cl.Count],clearingHalfWidths=new float[cl.Count]};
   for(int i=0;i<pts.Count;i++)corridor.points[i]=World(pts[i]);
   for(int i=0;i<cl.Count;i++){corridor.clearings[i]=World(cl[i]);corridor.clearingHalfWidths[i]=NativeCombatPresentation.N(cl[i]["halfWidth"])/100;}
   return corridor;
  }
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
