using UnityEngine;
using UnityEngine.UI;

namespace IslandGame {
 // Writes the per-vertex data the HudLiquid shader moves (TEXCOORD1/2) onto a ThirdParty liquid or glass graphic, without
 // touching its own mesh code. Runs only when that graphic rebuilds its mesh (a fill change, or a slosh kick); the idle swell,
 // the carrying tilt and the slosh decay are animated by the shader from time and globals.
 //  uv1 = (follow weight, span -1..1, v per height unit (0 = band keeps its own v), square size in canvas units)
 //  uv2 = (slosh start, slosh A, slosh B, layer + phase / 2pi)
 [DisallowMultipleComponent]
 public sealed class HudLiquidMesh : BaseMeshEffect {
  LiquidSlosh slosh;
  HudVesselShape shape;
  HudLiquidLayer role;
  float phase;

  // fixedRole: Glass for the highlight images; Body for the ThirdParty fill graphics (body or surface band is read from the mesh).
  public void Initialize(LiquidSlosh source,HudVesselShape vesselShape,HudLiquidLayer fixedRole,float phase01){
   slosh=source;
   shape=vesselShape;
   role=fixedRole;
   phase=Mathf.Repeat(phase01,.999f);
   if(graphic)graphic.SetVerticesDirty();
  }

  public override void ModifyMesh(VertexHelper mesh){
   if(!IsActive()||slosh==null||mesh.currentVertCount==0)return;
   var rect=graphic.GetPixelAdjustedRect();
   float size=Mathf.Min(rect.width,rect.height);
   if(size<=0)return;
   var origin=rect.min+Vector2.Scale(rect.size-Vector2.one*size,graphic.rectTransform.pivot);
   float units=size*CanvasScale();
   bool fill=role==HudLiquidLayer.Body||role==HudLiquidLayer.Surface;
   var layer=!fill?role:HasFloor(mesh,origin.y,size)?HudLiquidLayer.Body:HudLiquidLayer.Surface;
   var motion=new Vector4(slosh.Start,slosh.A,slosh.B,(float)layer+phase);
   var vertex=new UIVertex();
   for(int i=0;i<mesh.currentVertCount;i++){
    mesh.PopulateUIVertex(ref vertex,i);
    float x=(vertex.position.x-origin.x)/size,y=(vertex.position.y-origin.y)/size;
    float weight=fill?HudLiquidShape.Weight(x,y,shape):0;
    float follow=fill&&HudLiquidShape.TextureFollows(vertex.uv0.y,y)?1:0;
    vertex.uv1=new Vector4(weight,HudLiquidShape.Span(x,y,shape),follow,units);
    vertex.uv2=motion;
    mesh.SetUIVertex(vertex,i);
   }
  }

  static bool HasFloor(VertexHelper mesh,float floor,float size){
   var vertex=new UIVertex();
   float limit=floor+size*1e-4f;
   for(int i=0;i<mesh.currentVertCount;i++){
    mesh.PopulateUIVertex(ref vertex,i);
    if(vertex.position.y<=limit)return true;
   }
   return false;
  }

  // Canvas vertices are batched in canvas space: scale the graphic's local units by any scale between it and the canvas.
  float CanvasScale(){
   var canvas=graphic.canvas;
   if(!canvas)return 1;
   float root=canvas.transform.lossyScale.y;
   return root>0?transform.lossyScale.y/root:1;
  }
 }
}
