using System;
using Newtonsoft.Json.Linq;
using UnityEngine;
namespace IslandGame {
 // Zone-10 arena inner rocks (BRIEF_STORM_BOSSROCKS_KO.md B). The kernel circles are the one source (src/lib/rpg-zone-ten-rocks.ts, added
 // to the arena map obstacles): one source rock per obstacle whose `source` starts with Prefix, placed the way ZoneTenArenaAuthoring
 // placed the boundary boulders: diameter = radius / 42 m (radius = 0.42 x diameter), height = the obstacle height, bottom at
 // baseElevation, its yaw and prefab index (SourceEnvironmentAssets.rocks), layer 30, colliders off, a BattleOccluder (the boulders' fade).
 // Built once under the arena scene root; this class is the only reader of those map keys.
 public static class ZoneTenInnerRocks {
  // The holder's name must not hold "rock", "stone" or "tree": SourceEnvironmentProps swaps such direct children of a zone for one
  // source visual (and hides their renderers) when the zone is enabled again.
  public const string Prefix="Arena inner rock",Holder="Arena inner boulders";
  const int Layer=30;const float RadiusPerDiameter=42f,LaneY=5000f;
  // Places the rocks under parent once; returns how many stand there (0 = none in the map, no holder made).
  public static int Ensure(Transform parent,JObject map){
   if(!parent||!(map?["obstacles"] is JArray obstacles))return 0;
   var holder=parent.Find(Holder);if(holder)return holder.childCount;
   var assets=Resources.Load<SourceEnvironmentAssets>("SourceEnvironmentAssets");
   if(!assets||assets.rocks==null||assets.rocks.Length==0)return 0;
   foreach(var o in obstacles){
    var source=(string)o["source"];if(source==null||!source.StartsWith(Prefix,StringComparison.Ordinal))continue;
    if(!holder){holder=new GameObject(Holder).transform;holder.SetParent(parent,false);holder.gameObject.layer=Layer;}
    var prefab=assets.rocks[Mathf.Abs((int?)o["prefab"]??0)%assets.rocks.Length];
    if(prefab)Place(UnityEngine.Object.Instantiate(prefab,holder),source,o);
   }
   return holder?holder.childCount:0;
  }
  // Sized unturned (footprint diameter x diameter, as tall as the obstacle), then turned to its yaw and set on its foot point.
  static void Place(GameObject g,string source,JToken o){
   g.name=source;float diameter=N(o["radius"])/RadiusPerDiameter,height=N(o["height"])/100f;
   var foot=new Vector3(N(o["x"])/100f,N(o["baseElevation"])/100f,(N(o["y"])-LaneY)/100f);
   g.transform.SetPositionAndRotation(foot,Quaternion.identity);
   var rr=g.GetComponentsInChildren<Renderer>(true);if(rr.Length==0)return;
   var b=Bounds(rr);var fit=new Vector3(diameter/Mathf.Max(.01f,b.size.x),height/Mathf.Max(.01f,b.size.y),diameter/Mathf.Max(.01f,b.size.z));
   g.transform.localScale=Vector3.Scale(g.transform.localScale,fit);
   g.transform.rotation=Quaternion.Euler(0,N(o["yaw"]),0);
   b=Bounds(rr);g.transform.position+=new Vector3(foot.x-b.center.x,foot.y-b.min.y,foot.z-b.center.z);
   foreach(var t in g.GetComponentsInChildren<Transform>(true))t.gameObject.layer=Layer;
   foreach(var c in g.GetComponentsInChildren<Collider>(true))c.enabled=false;
   if(!g.GetComponent<BattleOccluder>())g.AddComponent<BattleOccluder>();
  }
  static Bounds Bounds(Renderer[] rr){var b=rr[0].bounds;for(int i=1;i<rr.Length;i++)b.Encapsulate(rr[i].bounds);return b;}
  static float N(JToken v)=>NativeCombatPresentation.N(v);
 }
}
