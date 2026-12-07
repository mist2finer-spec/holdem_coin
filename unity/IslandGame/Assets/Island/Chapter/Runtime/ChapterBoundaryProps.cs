using System;
using System.Collections.Generic;
using UnityEngine;

namespace IslandGame {
 // The visible walk boundary of a chapter tile (U3, phone feedback #4; design data.json tile_props.A.boundary, BOUNDARY_A_KO.md):
 // more placements of the plain's own source props, so the hero meets a shrub, a rock or a log before the walk edge stops her.
 // Each placement streams with the scenery chunk whose centre is nearest its pivot: when that chunk loads (VisualChunkCreated) the
 // placements are instantiated under one container in it and processed like the chunk's own props (layer 30, SourceEnvironmentProps,
 // BattleOccluder); they go away with the chunk. Pivot on the drawn ground, yaw (deg) about Y, uniform scale of the template.
 // Display only: the 32 blocking ones are kernel tile props (circles). Shown with the road (SetRoad, on by default). Never writes an asset.
 public sealed class ChapterBoundaryProps {
  public const string ContainerName="Chapter boundary";public const int SceneryLayer=30;
  readonly List<ChapterSceneryEditData.Placement> placements;readonly Func<string,GameObject> template;readonly Func<Transform,Vector3?> chunkCenter;
  readonly Func<Vector3,float> ground;readonly List<Vector3> centers;readonly int[] owner;
  readonly Dictionary<Transform,GameObject> containers=new Dictionary<Transform,GameObject>();
  public bool Shown{get;private set;}=true;
  // Placements instantiated now (live chunks) and placements without a template (counted once each).
  public int Live{get;private set;}public int MissingTemplates{get;private set;}
  // centers: every chunk centre of the scenery; chunkCenter(root) = the centre of a live chunk root, null for any other root.
  // ground(world point) = the drawn ground height (m), null = the placement's own height (the kernel terrain).
  public ChapterBoundaryProps(List<ChapterSceneryEditData.Placement> placements,Func<string,GameObject> template,List<Vector3> centers,
   Func<Transform,Vector3?> chunkCenter,Func<Vector3,float> ground){
   this.placements=placements;this.template=template;this.centers=centers;this.chunkCenter=chunkCenter;this.ground=ground;
   owner=new int[placements.Count];for(int i=0;i<owner.Length;i++)owner[i]=Nearest(centers,placements[i].at);
   foreach(var p in placements)if(template(p.source)==null)MissingTemplates++;
  }
  // Index of the centre nearest p on the ground plane (-1 when there is none).
  public static int Nearest(List<Vector3> centers,Vector3 p){
   int best=-1;float d=float.PositiveInfinity;
   for(int i=0;i<centers.Count;i++){float dx=centers[i].x-p.x,dz=centers[i].z-p.z,e=dx*dx+dz*dz;if(e<d){d=e;best=i;}}
   return best;
  }
  public void AddRoot(Transform root){
   if(!root||containers.ContainsKey(root))return;var c=chunkCenter(root);if(c==null)return;
   int chunk=centers.IndexOf(c.Value);if(chunk<0)return;GameObject box=null;
   for(int i=0;i<placements.Count;i++){if(owner[i]!=chunk)continue;var t=template(placements[i].source);if(!t)continue;
    if(!box){box=new GameObject(ContainerName);box.layer=SceneryLayer;box.transform.SetParent(root,false);}
    Place(t,box.transform,placements[i],ground);Live++;}
   if(!box)return;containers[root]=box;Process(box.transform);box.SetActive(Shown);
  }
  // A chunk about to unload: its container goes with it.
  public void RemoveRoot(Transform root){
   if(!root||!containers.TryGetValue(root,out var box))return;containers.Remove(root);if(box)Live-=box.transform.childCount;
  }
  public void SetShown(bool on){if(on==Shown)return;Shown=on;foreach(var box in containers.Values)if(box)box.SetActive(on);}
  // One placement: a copy of the template at the pivot (ground height), turned by yaw, scaled uniformly; named like a chunk prop.
  public static Transform Place(GameObject template,Transform parent,ChapterSceneryEditData.Placement p,Func<Vector3,float> ground){
   var go=UnityEngine.Object.Instantiate(template,parent,false);go.name=p.source+"(Clone)";var t=go.transform;
   var at=p.at;if(ground!=null)at.y=ground(at);
   t.SetPositionAndRotation(at,Quaternion.Euler(0,p.yaw,0));float k=parent.lossyScale.x;t.localScale=Vector3.one*(p.scale/Mathf.Max(1e-4f,k));
   foreach(var x in go.GetComponentsInChildren<Transform>(true))x.gameObject.layer=SceneryLayer;
   if(!go.activeSelf)go.SetActive(true);return t;
  }
  // Same as NatureAuthoredEnvironment does for a loaded chunk: source visuals for trees / rocks, an occluder on every visible prop.
  static void Process(Transform box){
   SourceEnvironmentProps.Apply(box);
   foreach(Transform prop in box)
    if(prop.GetComponentInChildren<Renderer>()&&!prop.GetComponent<BattleOccluder>())prop.gameObject.AddComponent<BattleOccluder>();
  }
  public void Dispose(){foreach(var box in containers.Values)if(box)UnityEngine.Object.Destroy(box);containers.Clear();Live=0;}
 }
}
