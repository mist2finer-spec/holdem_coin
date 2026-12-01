using UnityEngine;
namespace IslandGame {
 public sealed class BattleOccluder:MonoBehaviour {
  Renderer[] renderers;bool[] original;bool hidden;
  public Bounds Bounds{get{var b=renderers[0].bounds;for(int i=1;i<renderers.Length;i++)b.Encapsulate(renderers[i].bounds);return b;}}
  void OnEnable(){if(renderers==null){renderers=GetComponentsInChildren<Renderer>(true);original=new bool[renderers.Length];}if(renderers.Length>0)BattleForegroundOcclusion.Targets.Add(this);}
  public void SetHidden(bool value){if(hidden==value)return;hidden=value;for(int i=0;i<renderers.Length;i++){if(!renderers[i])continue;if(value){original[i]=renderers[i].forceRenderingOff;renderers[i].forceRenderingOff=true;}else renderers[i].forceRenderingOff=original[i];}}
  // U1 (phone feedback #8): QuarterView screen-door fade instead of the side view's hide. Fade 0..1 (OccluderFadeTiming); while above 0
  // the renderers draw OccluderFadeMaterials' fade materials with the value in a property block. Material arrays are read on the
  // swap only (not per frame).
  public float Fade{get;private set;}
  Material[][] solid,faded;bool[] hadBlock;OccluderFadeMaterials owner;
  public void StepFade(bool want,float dt,OccluderFadeMaterials materials){
   float next=OccluderFadeTiming.Step(Fade,want&&materials!=null&&materials.Ready,dt);if(next==Fade)return;
   if(Fade<=0&&next>0)Swap(materials);Fade=next;
   for(int i=0;i<renderers.Length;i++)owner?.Apply(renderers[i],Fade,hadBlock[i]);
   if(Fade<=0)Restore();
  }
  void Swap(OccluderFadeMaterials materials){
   owner=materials;
   if(solid==null){
    solid=new Material[renderers.Length][];faded=new Material[renderers.Length][];
    hadBlock=new bool[renderers.Length];
   }
   for(int i=0;i<renderers.Length;i++){
    var r=renderers[i];if(!r)continue;
    var s=r.sharedMaterials;solid[i]=s;
    hadBlock[i]=r.HasPropertyBlock();
    if(faded[i]==null||faded[i].Length!=s.Length)faded[i]=new Material[s.Length];
    for(int k=0;k<s.Length;k++)faded[i][k]=materials.Faded(s[k]);
    r.sharedMaterials=faded[i];
   }
  }
  void Restore(){
   if(solid==null)return;
   for(int i=0;i<renderers.Length;i++){
    var r=renderers[i];if(!r||solid[i]==null)continue;
    owner?.Apply(r,0,hadBlock[i]);
    r.sharedMaterials=solid[i];solid[i]=null;
   }
  }
  public void ClearFade(){if(Fade<=0)return;Fade=0;Restore();}
  void OnDisable(){SetHidden(false);ClearFade();BattleForegroundOcclusion.Targets.Remove(this);}
 }
}
