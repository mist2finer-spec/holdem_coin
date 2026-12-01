using System;
using System.Collections.Generic;
using UnityEngine;

namespace IslandGame {
 // The scenery edits of a chapter tile (map collision plan 2, design data.json tile_props.A), read by ChapterMapView from the tile map.
 // World positions (m). A piece names one placed prop by its source name and its pivot.
 public sealed class ChapterSceneryEditData {
  public struct Piece{public string id,kind,name;public Vector3 at;}
  public struct Move{public Piece piece;public Vector3 to;public float yaw;}
  public struct Decor{public string kind;public Vector3 at;public float tolerance;}
  // A gate in a fence: the open span a -> b of a road; posts = the remaining rail ends that frame it.
  public struct Gate{public string region;public Vector3 a,b;public Vector3[] posts;}
  public readonly List<Piece> Hide=new List<Piece>();
  public readonly List<Move> Moves=new List<Move>();
  public readonly List<Decor> GroundDecor=new List<Decor>();
  public readonly List<Gate> Gates=new List<Gate>();
  // Visible walk boundary (U3, phone feedback #4): one more placement of a plain source prop (pivot, yaw in degrees, uniform scale).
  public struct Placement{public string id,source;public Vector3 at;public float yaw,scale;}
  public readonly List<Placement> Boundary=new List<Placement>();
 }

 // Applies the edits to the tile scenery: props on the roads hidden, a few props moved (new pivot and yaw, same height above the
 // ground), low ground decor on the dirt hidden. Same Hide / Restore pattern as the road's grass (ChapterGroundDressing): Restore puts
 // back every touched prop, so the "길" review toggle (F7) shows before / after on the same frame. Streamed chunks are added as they
 // load (NatureAuthoredEnvironment.VisualChunkCreated) and dropped as they unload. Never writes an asset.
 public sealed class ChapterSceneryEdits {
  // Pivot match (m): the edit data keeps two decimals of the tile pivot.
  public const float PieceTolerance=.05f;
  struct Touched{public Transform t;public bool active;public Vector3 position;public Quaternion rotation;}
  readonly ChapterSceneryEditData data;readonly Func<Vector3,float> ground;
  readonly List<Transform> roots=new List<Transform>();readonly List<Touched> touched=new List<Touched>();
  readonly HashSet<Transform> seen=new HashSet<Transform>();
  public bool Shown{get;private set;}
  public int HiddenCount{get;private set;}public int MovedCount{get;private set;}public int DecorCount{get;private set;}
  // ground(world point) = the drawn ground height (m) there; null keeps the moved prop's height.
  public ChapterSceneryEdits(ChapterSceneryEditData data,Func<Vector3,float> ground){this.data=data;this.ground=ground;}
  public static Func<Vector3,float> TerrainGround(Terrain terrain){
   if(!terrain)return null;return p=>terrain.SampleHeight(p)+terrain.transform.position.y;
  }
  public void AddRoot(Transform root){if(!root||roots.Contains(root))return;roots.Add(root);if(Shown)Apply(root);}
  // A chunk about to unload: forget its props (they are destroyed with it).
  public void RemoveRoot(Transform root){
   roots.Remove(root);for(int i=touched.Count-1;i>=0;i--){var t=touched[i].t;if(!t||t.IsChildOf(root)){seen.Remove(t);touched.RemoveAt(i);}}
  }
  public void SetShown(bool on){
   if(on==Shown)return;Shown=on;
   if(on){foreach(var r in roots)if(r)Apply(r);}else Restore();
  }
  void Apply(Transform t){
   if(seen.Contains(t))return;
   if(TryEdit(t))return;
   for(int i=0;i<t.childCount;i++)Apply(t.GetChild(i));
  }
  // A matched prop is edited whole; its children are never matched again.
  bool TryEdit(Transform t){
   foreach(var p in data.Hide)if(Matches(t,p.name,p.at,PieceTolerance)){Touch(t);t.gameObject.SetActive(false);HiddenCount++;return true;}
   foreach(var m in data.Moves)if(Matches(t,m.piece.name,m.piece.at,PieceTolerance)){Touch(t);MoveTo(t,m);MovedCount++;return true;}
   foreach(var d in data.GroundDecor)if(Near(t.position,d.at,d.tolerance)&&t.name.IndexOf(d.kind,StringComparison.OrdinalIgnoreCase)>=0){
    Touch(t);t.gameObject.SetActive(false);DecorCount++;return true;}
   return false;
  }
  void MoveTo(Transform t,ChapterSceneryEditData.Move m){
   var from=t.position;float lift=ground!=null?from.y-ground(from):0;var to=new Vector3(m.to.x,from.y,m.to.z);if(ground!=null)to.y=ground(to)+lift;
   var e=t.eulerAngles;t.SetPositionAndRotation(to,Quaternion.Euler(e.x,m.yaw,e.z));
  }
  void Touch(Transform t){seen.Add(t);touched.Add(new Touched{t=t,active=t.gameObject.activeSelf,position=t.position,rotation=t.rotation});}
  void Restore(){
   foreach(var x in touched)if(x.t){x.t.SetPositionAndRotation(x.position,x.rotation);x.t.gameObject.SetActive(x.active);}
   touched.Clear();seen.Clear();HiddenCount=MovedCount=DecorCount=0;
  }
  // Name: the source name, or the same with Unity's "(Clone)" suffix (streamed chunk props). Position: planar distance.
  public static bool Matches(Transform t,string name,Vector3 at,float tolerance){
   if(string.IsNullOrEmpty(name)||!Near(t.position,at,tolerance))return false;var n=t.name;
   if(n==name)return true;return n.Length>name.Length&&n.StartsWith(name,StringComparison.Ordinal)&&n.Substring(name.Length).Trim()=="(Clone)";
  }
  static bool Near(Vector3 a,Vector3 b,float tolerance){float dx=a.x-b.x,dz=a.z-b.z;return dx*dx+dz*dz<=tolerance*tolerance;}
  public void Dispose(){Restore();roots.Clear();Shown=false;}
 }
}
