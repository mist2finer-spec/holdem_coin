using System.Collections.Generic;
using UnityEngine;

namespace IslandGame {
 // Worn-earth weight of a chapter tile's road (1e): 1 on the road core, 0 in the meadow, a soft noisy edge between. Built from the tile
 // map's corridors (centre line + half width) and clearings, the data the kernel walks, so the drawn road is the walkable band.
 // Pure C# (no scene objects); the ground dressing paints it into the terrain splat and hides the grass it covers.
 public sealed class ChapterPathMask : IGrassMask {
  // Earth fades from full at CoreFraction of the corridor half width to none at EdgeFraction (clearings: their own pair).
  // 1e2 (2026-11-30, user): wider than 1e (.4/.9, clearings .35/.8) so manual play off the centre line stays on earth: the full-earth core
  // covers 65% of the walkable half width and the fade runs 15% past its edge (clearings 60% -> 105%).
  public const float CoreFraction=.65f,EdgeFraction=1.15f,ClearingCore=.6f,ClearingEdge=1.05f;
  // Edge wobble (m) and its noise frequency (1/m), so the border reads as trodden ground rather than a ruled band.
  public const float EdgeNoise=.3f,NoiseFrequency=.45f;
  // Grass: none where the earth weight is at least GrassClear, untouched at or below GrassKeep, thinned by a position hash between.
  public const float GrassClear=.5f,GrassKeep=.12f;
  const float Cell=4;

  struct Segment{public Vector2 a,b;public float core,edge;public Rect bounds;}
  readonly List<Segment> segments=new List<Segment>();
  readonly Dictionary<Vector2Int,List<int>> grid=new Dictionary<Vector2Int,List<int>>();
  public Rect Bounds{get;private set;}
  public int SegmentCount=>segments.Count;

  public ChapterPathMask(ChapterMapView map){
   if(map==null)return;
   foreach(var c in map.Corridors){
    for(int i=1;i<c.points.Length;i++)Add(Flat(c.points[i-1]),Flat(c.points[i]),c.halfWidth*CoreFraction,c.halfWidth*EdgeFraction);
    for(int i=0;i<c.clearings.Length;i++){var p=Flat(c.clearings[i]);float hw=c.clearingHalfWidths[i];Add(p,p,hw*ClearingCore,hw*ClearingEdge);}
   }
  }
  static Vector2 Flat(Vector3 p)=>new Vector2(p.x,p.z);
  void Add(Vector2 a,Vector2 b,float core,float edge){
   float r=edge+EdgeNoise;var min=Vector2.Min(a,b)-Vector2.one*r;var max=Vector2.Max(a,b)+Vector2.one*r;
   var s=new Segment{a=a,b=b,core=core,edge=edge,bounds=Rect.MinMaxRect(min.x,min.y,max.x,max.y)};int index=segments.Count;segments.Add(s);
   var all=Bounds;
   Bounds=index==0?s.bounds:Rect.MinMaxRect(Mathf.Min(all.xMin,min.x),Mathf.Min(all.yMin,min.y),Mathf.Max(all.xMax,max.x),Mathf.Max(all.yMax,max.y));
   for(int gx=Mathf.FloorToInt(min.x/Cell);gx<=Mathf.FloorToInt(max.x/Cell);gx++)for(int gz=Mathf.FloorToInt(min.y/Cell);gz<=Mathf.FloorToInt(max.y/Cell);gz++){
    var key=new Vector2Int(gx,gz);if(!grid.TryGetValue(key,out var list)){list=new List<int>();grid.Add(key,list);}list.Add(index);
   }
  }

  // Earth weight 0..1 at world x/z.
  public float Weight(float x,float z){
   if(!grid.TryGetValue(new Vector2Int(Mathf.FloorToInt(x/Cell),Mathf.FloorToInt(z/Cell)),out var list))return 0;
   var p=new Vector2(x,z);float noise=(Mathf.PerlinNoise(x*NoiseFrequency+31.7f,z*NoiseFrequency+12.3f)-.5f)*2*EdgeNoise,best=0;
   for(int i=0;i<list.Count;i++){
    var s=segments[list[i]];if(!s.bounds.Contains(p))continue;float d=SegmentDistance(p,s.a,s.b)+noise;
    float w=d<=s.core?1:d>=s.edge?0:1-Mathf.SmoothStep(0,1,(d-s.core)/(s.edge-s.core));if(w>best){best=w;if(best>=1)break;}
   }
   return best;
  }
  public bool Hides(Vector3 point){
   float w=Weight(point.x,point.z);if(w>=GrassClear)return true;if(w<=GrassKeep)return false;
   return Hash(point.x,point.z)<(w-GrassKeep)/(GrassClear-GrassKeep);
  }
  public static float SegmentDistance(Vector2 p,Vector2 a,Vector2 b){
   var ab=b-a;float len=ab.sqrMagnitude;float t=len>1e-8f?Mathf.Clamp01(Vector2.Dot(p-a,ab)/len):0;return Vector2.Distance(p,a+ab*t);
  }
  static float Hash(float x,float z){float h=Mathf.Sin(x*127.1f+z*311.7f)*43758.5453f;return h-Mathf.Floor(h);}
 }
}
